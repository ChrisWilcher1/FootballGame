using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using FootballGame.Franchise;
using FootballGame.FranchiseUI;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// What the My Team captures share: a save and settings of their own (put back afterwards), screens at the size of an
    /// iPhone 16 Pro, an iPhone SE and an iPad, pressing the real buttons, and pictures in <see cref="Dir"/>.
    /// </summary>
    public abstract class TeamCapture
    {
        protected static readonly (string Name, int W, int H, Rect Safe)[] Devices =
        {
            ("iphone", 2340, 1080, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393)),
            ("iphone_se", 1334, 750, new Rect(0, 0, 1, 1)),
            ("ipad", 1640, 1140, new Rect(0, 20f / 820, 1, 1 - 20f / 820)),
        };

        protected abstract string Dir { get; }
        int _w, _h, _half; string _dev, _save, _resume; float _volume; bool _offered; RenderTexture _rt;

        protected static MatchRunner Runner => Object.FindFirstObjectByType<MatchRunner>();
        protected static Match Game => Get<Match>(Runner, "_m");
        protected static MyTeamScreen Screen => Object.FindFirstObjectByType<MyTeamScreen>();
        protected static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
        protected static void Call(object o, string f, params object[] a) => o.GetType().GetMethod(f, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, a);

        [SetUp]
        public void Borrow()
        {
            Directory.CreateDirectory(Dir);
            _volume = AudioListener.volume; AudioListener.volume = 0f;
            string name = GetType().Name;
            _save = Path.Combine(Application.temporaryCachePath, name + ".json"); _resume = Path.Combine(Application.temporaryCachePath, name + "_resume");
            Directory.CreateDirectory(_resume);
            TeamSession.PathOverride = _save; ResumeStore.PathOverride = _resume;
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, name + "_career.json");
            _offered = Tutorial.Offered; Tutorial.Offered = true; _half = GameSetup.HalfSec;
            FrontEnd.Opened = true; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Practice = -1; GameSetup.Tutorial = -1; MatchRunner.Autoplay = false;
            Fresh();
        }

        [TearDown]
        public void GiveBack()
        {
            Time.timeScale = 1f;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (cam.targetTexture == _rt) cam.targetTexture = null;
            Fresh();
            MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0; GameSetup.Tutorial = -1;
            AudioListener.volume = _volume; Tutorial.Offered = _offered; GameSetup.HalfSec = _half;
            TeamSession.PathOverride = null; CareerSession.PathOverride = null; ResumeStore.PathOverride = null; SafeFrame.Override = null; MatchControls.ScreenOverride = null;
        }

        /// <summary>No team, no game to pick up, and the title screen comes next.</summary>
        void Fresh()
        {
            foreach (var f in new[] { _save, _save + ".bak", _save + ".v2", _save + ".online", _save + ".matches" }) if (File.Exists(f)) File.Delete(f);
            ResumeStore.Clear();
            GameSetup.Started = false; GameSetup.TeamGame = null; GameSetup.Resume = false; TeamMode.Reopen = false;
        }

        /// <summary>The title screen on a device, with a new team that is set up already or still has to be.</summary>
        protected IEnumerator Title((string Name, int W, int H, Rect Safe) d, bool setUp)
        {
            Fresh();
            if (setUp) Assert.IsNull(TeamSession.Open().GoToStep(SetupStep.Done));
            _dev = d.Name; _w = d.W; _h = d.H; SafeFrame.Override = d.Safe; MatchControls.ScreenOverride = new Vector2(_w, _h);
            _rt = new RenderTexture(_w, _h, 24);
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(1f);
            GameSetup.HalfSec = 120;   // whatever this computer's saved setting is (the title screen has just read it)
        }

        /// <summary>Does something that reloads the scene, and waits for the new one.</summary>
        protected static IEnumerator Reload(System.Action go)
        {
            var old = Runner; go();
            float t0 = Time.realtimeSinceStartup;
            while (Runner == null || Runner == old) { yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 120f, "the scene reloads"); }
        }

        /// <summary>The match on now ends with this score, and its final screen shows.</summary>
        protected IEnumerator Whistle(int home, int away)
        {
            Game.Score = new Sim.Rules.Score { H = home, A = away };
            Call(Game, "Final", "time");
            yield return Wait(1.5f);
        }

        protected IEnumerator Portraits()
        {
            yield return Wait(0.3f);
            var screen = Screen;
            Assert.IsNotNull(screen, "My Team is open");
            float t0 = Time.realtimeSinceStartup;
            while (!screen.PortraitsDone) { Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 60f, "portraits"); }
            yield return Wait(0.9f);
        }

        /// <summary>The leftmost button of this name. A page that is on its way out doesn't count: nobody can tap it any more.</summary>
        protected static Button Find(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.name == name && !Leaving(b)).OrderBy(Across).FirstOrDefault();
        /// <summary>How far to the right it is on its own canvas: the canvases turn with the camera here, so the world's x won't do.</summary>
        static float Across(Button b) { var c = b.GetComponentInParent<Canvas>(); return c == null ? 0f : c.rootCanvas.transform.InverseTransformPoint(b.transform.position).x; }
        static bool Leaving(Button b)
        {
            var pages = b.GetComponentInParent<FootballGame.Game.Menu.MenuPages>();
            return pages != null && pages.Page != null && !b.transform.IsChildOf(pages.Page.Root);
        }

        protected static void Press(Button b) => b.onClick.Invoke();
        protected static void Press(string name)
        {
            var b = Find(name);
            Assert.IsNotNull(b, "button " + name);
            Press(b);
        }

        /// <summary>The main camera draws every canvas into the device-sized texture, scaled as on the device.</summary>
        protected void Rig()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.targetTexture = _rt;
            // on the phone the menu is drawn after the camera's color grading, so it isn't graded; here it goes through the camera
            foreach (var v in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (v.GetType().FullName == "UnityEngine.Rendering.Volume") v.enabled = Object.FindFirstObjectByType<FrontEnd>() == null;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.1f + 0.001f * (1000 - c.sortingOrder);
                var sc = c.GetComponent<CanvasScaler>(); if (sc != null) sc.enabled = false;
                c.scaleFactor = sc != null ? Mathf.Min(_w / 1920f, _h / 1080f) : 1f;   // the touch controls lay themselves out in pixels
            }
        }

        protected IEnumerator Wait(float s) { float t = 0; while (t < s) { Rig(); yield return null; t += FootballGame.Game.Menu.MenuMotion.Step; } Rig(); }

        protected void Shot(string name)
        {
            Rig(); Canvas.ForceUpdateCanvases();
            Camera.main.Render();
            var was = RenderTexture.active; RenderTexture.active = _rt;
            var tex = new Texture2D(_w, _h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0); tex.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes($"{Dir}/{_dev}_{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
