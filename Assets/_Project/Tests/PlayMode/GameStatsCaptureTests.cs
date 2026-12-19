using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 18 (Chris: game stats at the end of the game; each team's own logo on the score): films, silent, at
    /// iPhone and iPad sizes, the team select with the new logos, the scorebug in a live quick game, GAME STATS from
    /// the pause menu, and the final stats screen. Two pairings so all ten logos show up. Logs/gamestats/*.png.
    /// </summary>
    public class GameStatsCaptureTests
    {
        const string Dir = "Logs/gamestats";
        readonly StringBuilder _log = new StringBuilder();
        int _w, _h; string _dev; RenderTexture _rt;

        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
        static void Set(object o, string f, object v) => o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(o, v);
        static object Call(object o, string m, params object[] a) => o.GetType().GetMethod(m, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public).Invoke(o, a);

        [UnityTest, Timeout(2400000)]
        public IEnumerator FilmGameStatsAndLogos()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            int oldHome = GameSetup.Home, oldAway = GameSetup.Away;
            try
            {
                Time.timeScale = 1f;
                yield return Game("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), 0, 8, true);
                yield return Game("ipad", 1180, 820, new Rect(0, 20f / 820, 1, 1 - 20f / 820), 9, 4, false);
                yield return Game("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), 2, 6, false);
                yield return Game("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), 5, 3, false);
                yield return Game("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), 1, 7, false);
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.HalfSec = 120; GameSetup.Started = false; GameSetup.Home = oldHome; GameSetup.Away = oldAway;
                SafeFrame.Override = null; MatchControls.ScreenOverride = null;
                ResumeStore.Clear();
                Unrig();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        /// <summary>One short quick game between League.Teams[home] and [away]; full = also the title and the pause stats.</summary>
        IEnumerator Game(string dev, int w, int h, Rect safe, int home, int away, bool full)
        {
            _dev = dev + "_" + League.Teams[home].Abbr + "_" + League.Teams[away].Abbr; _w = w; _h = h;
            SafeFrame.Override = safe;
            MatchControls.ScreenOverride = new Vector2(w, h);
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(w, h, 24);
            ResumeStore.Clear();
            if (full)
            {
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Drill = false; GameSetup.Practice = -1;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.5f);
                Shot("01_title");
                var front = Object.FindFirstObjectByType<FrontEnd>();
                if (front != null)
                {
                    foreach (var mname in new[] { "OpenQuickGame", "OpenTeamSelect", "ShowTeamSelect", "QuickGame" })
                    {
                        var mi = typeof(FrontEnd).GetMethod(mname, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
                        if (mi != null && mi.GetParameters().Length == 0) { mi.Invoke(front, null); yield return Wait(0.6f); Shot("02_team_select"); break; }
                    }
                }
            }
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Drill = false; GameSetup.Practice = -1; GameSetup.HalfSec = 25;
            GameSetup.Home = home; GameSetup.Away = away;
            MatchRunner.SeedOverride = (uint)(4321 + home * 31 + away);
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(0.3f);
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            var hud = Get<MatchHud>(runner, "_hud");
            var ctl = Get<MatchControls>(runner, "_ctl");
            bool live = false, pre = false, pausedStats = !full, final = false;
            float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
            Phase last = Phase.Final;
            while (Time.realtimeSinceStartup - t0 < 600f && !final)
            {
                yield return Frame();
                var m = Get<Match>(runner, "_m");
                if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; }
                if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                if (m.Phase == Phase.Final)
                {
                    if (!hud.MenuOpen) continue;
                    wait += Time.unscaledDeltaTime;
                    if (wait < 1.2f) continue;
                    Shot("09_final_stats"); final = true;
                    var t0s = m.Totals[0]; var t1s = m.Totals[1];
                    _log.AppendLine($"{_dev}: final {m.Score.H}-{m.Score.A} by half {t0s.Pts[0]}/{t0s.Pts[1]}/{t0s.Pts[2]} - {t1s.Pts[0]}/{t1s.Pts[1]}/{t1s.Pts[2]} TOP {t0s.Top:0}/{t1s.Top:0} 1D {t0s.FirstDowns}/{t1s.FirstDowns} 3rd {t0s.ThirdConv}-{t0s.ThirdAtt}/{t1s.ThirdConv}-{t1s.ThirdAtt}");
                    break;
                }
                if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                if (m.NeedOffenseCall || m.NeedDefenseCall)
                {
                    if (!hud.MenuOpen) { Press(ctl, m, liveT); continue; }
                    wait += Time.unscaledDeltaTime;
                    if (wait < 0.6f) continue;
                    if (m.NeedOffenseCall) Call(runner, "OnOffensePick", PassPlay());
                    else { Call(runner, "CallDefense", DefenseCalls.Calls[0].Id); Set(runner, "_menuShown", false); hud.HideMenu(); }
                    continue;
                }
                if (!pre && m.Phase == Phase.PreSnap && m.PhaseT > 1.0 && !hud.MenuOpen) { Shot("03_presnap_scorebug"); pre = true; }
                if (!live && m.Phase == Phase.Live && liveT > 1.0f) { Shot("04_live_scorebug"); live = true; }
                if (live && !pausedStats && m.Phase == Phase.PreSnap && m.PhaseT > 1.0 && !hud.MenuOpen)
                {
                    Call(runner, "Pause"); yield return Frame(); yield return Frame();
                    Shot("05_pause_menu");
                    Call(runner, "ShowPauseMenu"); yield return Frame();
                    // tap GAME STATS on the pause list the way a finger would: find the row by its label
                    bool tapped = false;
                    foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                    {
                        var t = b.GetComponentInChildren<Text>();
                        if (t != null && t.text == "GAME STATS") { b.onClick.Invoke(); tapped = true; break; }
                    }
                    yield return Frame(); yield return Frame();
                    Shot("06_pause_game_stats");
                    _log.AppendLine($"{_dev}: pause GAME STATS row found {tapped}");
                    Set(runner, "_paused", false); Time.timeScale = 1f; hud.HideMenu();
                    pausedStats = true;
                    continue;
                }
                Press(ctl, m, liveT);
            }
            _log.AppendLine($"{_dev}: presnap {pre} live {live} pauseStats {pausedStats} final {final} wall {Time.realtimeSinceStartup - t0:0}s");
            Assert.IsTrue(final, _dev + " reached the final stats screen");
        }

        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", BindingFlags.NonPublic | BindingFlags.Instance);

        static void Press(MatchControls ctl, Match m, float liveT)
        {
            var p = (ControlPresses)PField.GetValue(ctl);
            switch (ctl.Mode)
            {
                case ControlMode.Kick: p.KickGo = true; p.KickPower = 0.85f; p.KickAim = 0; break;
                case ControlMode.PreSnapOffense: if (m.PhaseT > 1.8) p.Snap = true; break;
                case ControlMode.Quarterback: if (liveT > 1.9f) p.Pass1 = true; break;
                case ControlMode.Receiver: p.Catch = 1; break;
            }
            PField.SetValue(ctl, p);
        }

        static string PassPlay()
        {
            foreach (var p in Playbook.Plays) if (p.Type == PlayType.Pass) return p.Id;
            return Playbook.Plays[0].Id;
        }

        // ------------------------------------------------------------ device rig

        /// <summary>Every frame: the main camera draws into the device-sized texture, and every root canvas is drawn by
        /// it at the scale the device's CanvasScaler (1920x1080, Expand) would pick.</summary>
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
