using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using FootballGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// The menu from a fresh launch to kickoff, through its real buttons, silent: the opening screen moves on by itself,
    /// every page opens and goes back, the choices stick, and KICK OFF starts the game. Films every page and the moves
    /// between them at an iPhone 16 Pro, an iPhone SE and an iPad shape. Writes Logs/menu/*.png.
    /// </summary>
    public class MenuCaptureTests
    {
        const string Dir = "Logs/menu";
        static readonly string[] Keys = { "fg.menu.home", "fg.menu.away", "fg.menu.level", "fg.halfsec" };
        int _w, _h; string _dev; RenderTexture _rt;
        FrontEnd _menu;

        int[] _kept; int _home, _away, _half; Sim.Players.Difficulty _level; bool _offered; float _volume;

        [SetUp]
        public void Keep()
        {
            _kept = Keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetInt(k) : int.MinValue).ToArray();
            _home = GameSetup.Home; _away = GameSetup.Away; _half = GameSetup.HalfSec; _level = GameSetup.Difficulty;
            _offered = Tutorial.Offered; _volume = AudioListener.volume;
        }

        /// <summary>Puts the player's own choices back. Not a finally in the test: a failed check in a nested step skips that.</summary>
        [TearDown]
        public void PutBack()
        {
            Time.captureFramerate = 0;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (cam.targetTexture == _rt) cam.targetTexture = null;
            for (int i = 0; i < Keys.Length; i++) if (_kept[i] == int.MinValue) PlayerPrefs.DeleteKey(Keys[i]); else PlayerPrefs.SetInt(Keys[i], _kept[i]);
            GameSetup.Home = _home; GameSetup.Away = _away; GameSetup.HalfSec = _half; GameSetup.Difficulty = _level; GameSetup.Started = false;
            if (ResumeStore.PathOverride != null) ResumeStore.Clear();
            ResumeStore.PathOverride = null; CareerSession.PathOverride = null;
            Tutorial.Offered = _offered; PlayerPrefs.Save();
            AudioListener.volume = _volume; SafeFrame.Override = null; FrontEnd.Opened = true;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator FromLaunchToKickoff()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir, "*.png")) File.Delete(f);
            AudioListener.volume = 0f; Tutorial.Offered = true;
            Time.timeScale = 1f;
            foreach (var k in Keys) PlayerPrefs.DeleteKey(k);   // start from the game's own choices, whatever was last picked on this computer
            string resume = Path.Combine(Application.temporaryCachePath, "menu_capture"); Directory.CreateDirectory(resume);
            ResumeStore.PathOverride = resume; ResumeStore.Clear();
            CareerSession.PathOverride = Path.Combine(resume, "career.json");
            yield return Tour("iphone", 2340, 1080, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), true);
            yield return Tour("iphone_se", 1334, 750, new Rect(0, 0, 1, 1), false);
            yield return Tour("ipad", 1640, 1140, new Rect(0, 20f / 820, 1, 1 - 20f / 820), false);
        }

        IEnumerator Tour(string dev, int w, int h, Rect safe, bool film)
        {
            _dev = dev; _w = w; _h = h; SafeFrame.Override = safe;
            _rt = new RenderTexture(w, h, 24);
            GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Drill = false; GameSetup.Practice = -1; GameSetup.Tutorial = -1;
            MatchRunner.Autoplay = false; FrontEnd.Opened = false;
            GameSetup.Home = 0; GameSetup.Away = 1; GameSetup.HalfSec = 120; GameSetup.Difficulty = Sim.Players.Difficulty.Pro;
            yield return SceneManager.LoadSceneAsync("Match");
            _menu = null;
            float load = 0f;   // the match scene adds the menu in its first frames
            while (_menu == null || _menu.PageName == "")
            {
                Rig(); yield return null;
                _menu = Object.FindFirstObjectByType<FrontEnd>();
                load += Game.Menu.MenuMotion.Step; Assert.Less(load, 20f, "the menu comes up");
            }
            Assert.AreEqual("Opening", _menu.PageName, "a fresh launch shows the opening screen");
            yield return Wait(0.6f); Shot("1_opening");
            float t = 0f;
            while (_menu.PageName == "Opening") { Rig(); yield return null; t += Game.Menu.MenuMotion.Step; Assert.Less(t, 10f, "the opening screen moves on by itself"); }
            if (film) yield return Film("a_to_main");
            yield return Still("Main"); Shot("2_main");

            Press("Play"); if (film) yield return Film("b_to_matchup");
            yield return Still("Matchup"); Shot("3_matchup");
            Press("Next"); Press("Btn ALL-PRO"); Press("Half"); yield return Wait(0.1f); Shot("3b_matchup_changed");
            Assert.AreEqual(2, GameSetup.Home, "the arrow skips the opponent's team");
            Assert.AreEqual(Sim.Players.Difficulty.AllPro, GameSetup.Difficulty);
            Assert.AreEqual(180, GameSetup.HalfSec);
            Press("Rosters"); yield return Wait(0.8f);
            var rosters = Object.FindFirstObjectByType<RosterScreen>();
            Assert.IsNotNull(rosters, "ROSTERS opens over the matchup");
            Shot("3c_rosters");
            typeof(RosterScreen).GetMethod("Close", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(rosters, null);
            yield return Still("Matchup");
            Press("Back"); if (film) yield return Film("c_back_to_main");
            yield return Still("Main");

            Press("Training"); yield return Still("Training"); Shot("4_training");
            _menu.Back(); yield return Still("Main");
            Press("Settings"); yield return Still("Settings"); Shot("5_settings");
            _menu.Back(); yield return Still("Main");

            // two quick taps: the second page wins and nothing is left behind
            _menu.OpenTraining(); yield return Frame(); _menu.Back(); yield return Still("Main");
            Assert.AreEqual(1, _menu.GetComponentsInChildren<CanvasGroup>().Count(g => g.name.StartsWith("Backdrop")), "one page is up");

            Press("Play"); yield return Still("Matchup");
            Press("KickOff");
            Assert.IsNotNull(GameObject.Find("KickoffDoors"));
            if (film) yield return Film("d_kickoff", 60, 5); else { yield return Wait(0.45f); Shot("6_kickoff"); }
            float t0 = Time.realtimeSinceStartup;
            while (GameObject.Find("KickoffDoors") != null) { Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 60f, "the doors open again"); }
            Assert.IsTrue(GameSetup.Started); Assert.IsNull(Object.FindFirstObjectByType<FrontEnd>(), "the game is on");
            Assert.AreEqual(2, PlayerPrefs.GetInt("fg.menu.home"), "the teams are kept for next time");
            Shot("7_game");
        }

        /// <summary>Waits for the move to end.</summary>
        IEnumerator Still(string page)
        {
            float t = 0f;
            while (_menu.PageName != page || _menu.Moving) { Rig(); yield return null; t += Game.Menu.MenuMotion.Step; Assert.Less(t, 10f, "reaches " + page); }
            yield return Frame();
        }

        /// <summary>A picture every few frames, the frames forced to a sixtieth of a second so a slow computer films the real move.</summary>
        IEnumerator Film(string name, int frames = 50, int every = 5)
        {
            Time.captureFramerate = 60;
            for (int i = 0; i < frames; i++)
            {
                if (i % every == 0) Shot($"film_{name}_{i:00}");
                yield return Frame();
            }
            Time.captureFramerate = 0;
        }

        /// <summary>Taps a button by name; of two with the same name, the one further left on the screen.</summary>
        static void Press(string name)
        {
            var b = Object.FindObjectsByType<Button>(FindObjectsSortMode.InstanceID).Where(x => x.name == name).OrderBy(x => Camera.main.WorldToScreenPoint(x.transform.position).x).FirstOrDefault();
            Assert.IsNotNull(b, "button " + name);
            b.onClick.Invoke();
        }

        /// <summary>The main camera draws every canvas into the device-sized texture, scaled as on the device.</summary>
        void Rig()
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
                c.scaleFactor = Mathf.Min(_w / 1920f, _h / 1080f);
            }
        }

        IEnumerator Frame() { Rig(); yield return null; Rig(); }
        IEnumerator Wait(float s) { float t = 0; while (t < s) { Rig(); yield return null; t += Game.Menu.MenuMotion.Step; } }

        void Shot(string name)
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
