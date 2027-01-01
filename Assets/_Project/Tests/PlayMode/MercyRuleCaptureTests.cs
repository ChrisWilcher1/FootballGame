using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 21 (Chris: when the mercy rule ends the game, the final screen should say so, not just that I won):
    /// starts a silent quick game, puts the home side up 35-7 and ends it the way the rules do (Final("mercy")),
    /// then films the final stats screen at iPhone and iPad sizes and checks that MERCY RULE is on it, between
    /// the scores and in the header (YOU WIN/LOSE BY MERCY RULE). Logs/mercy/*.png + report.txt.
    /// </summary>
    public class MercyRuleCaptureTests
    {
        const string Dir = "Logs/mercy";
        readonly StringBuilder _log = new StringBuilder();
        int _w, _h; string _dev; RenderTexture _rt;

        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);

        [UnityTest, Timeout(600000)]
        public IEnumerator FilmMercyRuleFinal()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f; FootballGame.Game.Menu.MenuPages.Moving = false;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            int oldHome = GameSetup.Home, oldAway = GameSetup.Away;
            try
            {
                Time.timeScale = 1f;
                yield return Game("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), 0, 8, 35, 7);
                yield return Game("ipad", 1180, 820, new Rect(0, 20f / 820, 1, 1 - 20f / 820), 3, 5, 0, 28);   // the human loses by the mercy rule
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                MatchRunner.ReplaysOn = oldReplays;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.HalfSec = 120; GameSetup.Started = false; GameSetup.Home = oldHome; GameSetup.Away = oldAway;
                SafeFrame.Override = null; MatchControls.ScreenOverride = null;
                ResumeStore.Clear();
                Unrig();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        IEnumerator Game(string dev, int w, int h, Rect safe, int home, int away, int sh, int sa)
        {
            _dev = dev + "_" + League.Teams[home].Abbr + "_" + League.Teams[away].Abbr; _w = w; _h = h;
            SafeFrame.Override = safe;
            MatchControls.ScreenOverride = new Vector2(w, h);
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(w, h, 24);
            ResumeStore.Clear();
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Drill = false; GameSetup.Practice = -1; GameSetup.HalfSec = 120;
            GameSetup.Home = home; GameSetup.Away = away;
            MatchRunner.SeedOverride = (uint)(777 + home * 31 + away);
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(0.5f);
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            var hud = Get<MatchHud>(runner, "_hud");
            var m = Get<Match>(runner, "_m");
            m.Score = new Score { H = sh, A = sa };
            typeof(Match).GetMethod("Final", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(m, new object[] { "mercy" });
            float t0 = Time.realtimeSinceStartup;
            while (!hud.MenuOpen && Time.realtimeSinceStartup - t0 < 10f) yield return Frame();
            yield return Wait(1.2f);
            Shot("final_stats");
            int hits = 0; string header = null;
            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            {
                if (!t.isActiveAndEnabled || t.text == null) continue;
                if (t.text.Contains("MERCY RULE")) hits++;
                if (t.text.StartsWith("YOU ")) header = t.text;
            }
            _log.AppendLine($"{_dev}: score {m.Score.H}-{m.Score.A} why {m.WhyFinal} menu {hud.MenuOpen} header '{header}' mercy texts {hits}");
            Assert.AreEqual("mercy", m.WhyFinal);
            Assert.IsTrue(hud.MenuOpen, _dev + ": the final screen opened");
            Assert.GreaterOrEqual(hits, 2, _dev + ": MERCY RULE between the scores and in the header");
            Assert.IsTrue(header != null && header.StartsWith(sh > sa ? "YOU WIN BY MERCY RULE" : "YOU LOSE BY MERCY RULE"), _dev + ": header " + header);
        }

        // ------------------------------------------------------------ device rig (as GameStatsCaptureTests)

        void Rig()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (cam.targetTexture != _rt) cam.targetTexture = _rt;
            float k = Mathf.Min(_w / 1920f, _h / 1080f);
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                if (c.renderMode == RenderMode.ScreenSpaceOverlay || c.worldCamera != cam)
                {
                    if (c.renderMode == RenderMode.WorldSpace) continue;
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam;
                    c.planeDistance = cam.nearClipPlane + 0.1f + 0.001f * (1000 - c.sortingOrder);
                }
                var sc = c.GetComponent<CanvasScaler>();
                if (sc != null && sc.enabled) sc.enabled = false;
                c.scaleFactor = sc != null ? k : 1f;
            }
        }

        static void Unrig()
        {
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.targetTexture = null;
        }

        IEnumerator Frame() { Rig(); yield return null; Rig(); }

        IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { Rig(); yield return null; t += Time.unscaledDeltaTime; }
            Rig();
        }

        void Shot(string name)
        {
            Rig();
            var cam = Camera.main;
            if (cam == null) { _log.AppendLine("no camera for " + name); return; }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_w, _h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes($"{Dir}/{_dev}_{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
            _log.AppendLine(_dev + "_" + name);
        }
    }
}
