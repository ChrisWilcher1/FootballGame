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

namespace FootballGame.Tests
{
    /// <summary>
    /// Films the Dec 15 final touches in real games, silent: the offense playbook (COACH'S PICKS, category tabs,
    /// FLIP on), the defense playbook, an instant replay with the REPLAY bug, pause > GAME OPTIONS, and in a career
    /// game the drive tracker while the other unit is on the field. Writes Logs/final_touches/*.png and report.txt.
    /// </summary>
    public class FinalTouchesCaptureTests
    {
        const int W = 1280, H = 720;
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static void Set(object o, string f, object v) => typeof(MatchRunner).GetField(f, NP).SetValue(o, v);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);
        static bool Replaying(MatchRunner r) => (bool)typeof(MatchRunner).GetProperty("Replaying", NP).GetValue(r);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmPlaybookReplayOptionsAndTracker()
        {
            Directory.CreateDirectory("Logs/final_touches");
            foreach (var f in Directory.GetFiles("Logs/final_touches")) File.Delete(f);
            Time.timeScale = 1f;   // an earlier test can leave a game paused
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            FootballGame.Game.Menu.MenuPages.Moving = false;   // only finished pages
            bool oldReplays = MatchRunner.ReplaysOn, oldLive = MatchRunner.WatchLive;
            MatchRunner.ReplaysOn = true; MatchRunner.WatchLive = false;
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "final_touches_capture.json");
            CareerSession.Delete();
            try
            {
                // ---------------------------------------------------------------- A. a quick game
                MatchRunner.Autoplay = false;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
                MatchRunner.SeedOverride = 13579;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null; yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                var hud = Get<MatchHud>(runner, "_hud");
                var ctl = Get<MatchControls>(runner, "_ctl");
                bool offDone = false, defDone = false, repDone = false, optDone = false, repStarted = false;
                int repShots = 0;
                float t0 = Time.realtimeSinceStartup, wait = 0f, liveT = 0f, repT = 0f;
                Phase last = Phase.Final;
                while (Time.realtimeSinceStartup - t0 < 240f && !(offDone && defDone && repDone && optDone))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    Diag("A", runner, hud, ctl, m);
                    if (Replaying(runner))
                    {
                        repT += Time.unscaledDeltaTime; repStarted = true;
                        if (repShots == 0 && repT > 1.4f) { Shot("a7_instant_replay"); repShots++; }
                        else if (repShots == 1 && repT > 3.0f) { Shot("a8_instant_replay_later"); repShots++; }
                        continue;
                    }
                    if (repStarted && !repDone) { repDone = true; _log.AppendLine($"replay ran {repT:0.0}s"); }
                    if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall)
                    {
                        if (!hud.MenuOpen) continue;
                        wait += Time.unscaledDeltaTime;
                        if (wait < 0.8f) continue;
                        if (!offDone)
                        {
                            Shot("a1_offense_book_coach_picks");
                            hud.SelectTab(1); yield return null; Shot("a2_offense_book_tab1");
                            hud.SelectTab(3); yield return null; Shot("a3_offense_book_tab3");
                            Set(runner, "_flip", true); Call(runner, "ShowOffenseBook", 1); yield return null; Shot("a4_offense_book_flip_on");
                            Set(runner, "_flip", false); Call(runner, "ShowOffenseBook", 0); yield return null;
                            offDone = true;
                        }
                        Call(runner, "OnOffensePick", PassPlay());
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen) continue;
                        wait += Time.unscaledDeltaTime;
                        if (wait < 0.8f) continue;
                        if (!defDone)
                        {
                            Shot("a5_defense_book_coach_picks");
                            hud.SelectTab(2); yield return null; Shot("a6_defense_book_tab2");
                            defDone = true;
                        }
                        Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                        Set(runner, "_menuShown", false); hud.HideMenu();
                        continue;
                    }
                    var marks = Get<IList>(runner, "_marks");
                    if (!repStarted && marks.Count >= 2 && m.Phase == Phase.Dead && m.PhaseT > 1.0)
                    {
                        Call(runner, "StartReplay", marks[marks.Count - 1], false);
                        repT = 0f;
                        continue;
                    }
                    if (offDone && defDone && repDone && !optDone && m.Phase == Phase.PreSnap && m.PhaseT > 1.0 && !hud.MenuOpen)
                    {
                        Call(runner, "Pause"); yield return null; yield return null;
                        Shot("a9_pause_menu");
                        Call(runner, "ShowSettingsMenu"); yield return null; yield return null;
                        Shot("a10_game_options");
                        Set(runner, "_paused", false); Time.timeScale = 1f; hud.HideMenu();
                        optDone = true;
                        continue;
                    }
                    Press(ctl, m, liveT);
                }
                _log.AppendLine($"quick game: offense book {offDone}, defense book {defDone}, replay {repDone}, options {optDone}, wall {Time.realtimeSinceStartup - t0:0}s");

                // ---------------------------------------------------------------- B. a career game: the drive tracker
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false;
                MatchRunner.SeedOverride = 4321;
                CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var screen = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(screen);
                screen.StartCareer();
                yield return Wait(0.3f);
                screen.PlayGame();
                yield return null;
                yield return Wait(6.0f);
                runner = Object.FindFirstObjectByType<MatchRunner>();
                hud = Get<MatchHud>(runner, "_hud");
                ctl = Get<MatchControls>(runner, "_ctl");
                _log.AppendLine($"career player: {CareerSession.Save.Player.Pos}");
                int cuts = 0, trackShots = 0; bool bookShot = false, cutRepShot = false, simShot = false;
                float cutRepT = 0f;
                t0 = Time.realtimeSinceStartup; wait = 0f; liveT = 0f; last = Phase.Final;
                bool wasCutting = false;
                while (Time.realtimeSinceStartup - t0 < 240f && !(trackShots >= 3 && cuts >= 2))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    Diag("B", runner, hud, ctl, m);
                    bool cutting = Get<bool>(runner, "_cutting");
                    if (cutting && !wasCutting) { cuts++; trackShots = System.Math.Min(trackShots, cuts == 2 ? 2 : trackShots); }
                    wasCutting = cutting;
                    if (cutting)
                    {
                        if (Replaying(runner))
                        {
                            cutRepT += Time.unscaledDeltaTime;
                            if (!cutRepShot && cutRepT > 1.4f) { Shot("b5_tracker_big_play_replay"); cutRepShot = true; }
                            continue;
                        }
                        cutRepT = 0f;
                        if (!hud.DriveShowing) continue;
                        bool running = Get<bool>(runner, "_cutRunning");
                        int step = Get<int>(runner, "_cutStep");
                        int rows = Get<System.Collections.Generic.List<DriveRow>>(runner, "_cutRows").Count;
                        if (running && !simShot) { Shot("b2_tracker_simulating"); simShot = true; }
                        if (!running && trackShots == 0 && step >= 2) { Shot("b3_tracker_drive_" + cuts); trackShots = 1; }
                        if (!running && trackShots == 1 && rows > 0 && step >= rows) { Shot("b4_tracker_drive_done_" + cuts); trackShots = 2; }
                        if (!running && trackShots == 2 && cuts >= 2 && step >= 3) { Shot("b6_tracker_second_series"); trackShots = 3; }
                        continue;
                    }
                    if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall || m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen) { Press(ctl, m, liveT); continue; }
                        wait += Time.unscaledDeltaTime;
                        if (wait < 0.8f) continue;
                        if (!bookShot) { Shot("b1_career_playbook_featured"); bookShot = true; }
                        if (m.NeedOffenseCall) Call(runner, "OnOffensePick", PassPlay());
                        else { Call(runner, "CallDefense", DefenseCalls.Calls[0].Id); Set(runner, "_menuShown", false); hud.HideMenu(); }
                        continue;
                    }
                    Press(ctl, m, liveT);
                }
                _log.AppendLine($"career: cut-aways {cuts}, tracker shots {trackShots}, replay in tracker {cutRepShot}, wall {Time.realtimeSinceStartup - t0:0}s");
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                MatchRunner.ReplaysOn = oldReplays; MatchRunner.WatchLive = oldLive;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Career = false; CareerSession.OpenHub = false;
                CareerSession.Delete(); CareerSession.PathOverride = null; ResumeStore.Clear();
                File.WriteAllText("Logs/final_touches/report.txt", _log.ToString());
            }
        }


        float _nextDiag;
        int _diagN;
        void Diag(string part, MatchRunner r, MatchHud hud, MatchControls ctl, Match m)
        {
            if (Time.realtimeSinceStartup < _nextDiag) return;
            _nextDiag = Time.realtimeSinceStartup + 5f;
            _log.AppendLine($"[{part}] tick {m.TickNo} phase {m.Phase} t {m.PhaseT:0.0} half {m.Half} clock {m.Clock:0} human {m.Human} off {m.HumanOnOffense} def {m.HumanOnDefense} needOff {m.NeedOffenseCall} needDef {m.NeedDefenseCall} mode {ctl.Mode} menu {hud.MenuOpen} paused {Get<bool>(r, "_paused")} ts {Time.timeScale} rep {Replaying(r)} cut {Get<bool>(r, "_cutting")} tape {(Get<object>(r, "_tape") != null)} fly {Get<float>(r, "_flyT"):0.0} menuShown {Get<bool>(r, "_menuShown")}");
            _diagN++;
        }

        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);

        /// <summary>Plays like a quick human: kicks, snaps after a beat, throws after a beat, catches.</summary>
        static void Press(MatchControls ctl, Match m, float liveT)
        {
            var p = (ControlPresses)PField.GetValue(ctl);
            switch (ctl.Mode)
            {
                case ControlMode.Kick: p.KickGo = true; p.KickPower = 0.85f; p.KickAim = 0; break;
                case ControlMode.PreSnapOffense: if (m.PhaseT > 1.6) p.Snap = true; break;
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

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
        }

        void Shot(string name)
        {
            var cam = Camera.main;
            if (cam == null) { _log.AppendLine("no camera for " + name); return; }
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                if (!canvases[i].isRootCanvas || modes[i] != RenderMode.ScreenSpaceOverlay) continue;
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = cam;
                canvases[i].planeDistance = cam.nearClipPlane + 0.1f;
            }
            var rt = RenderTexture.GetTemporary(W, H, 24);
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.aspect = W / (float)H;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = old; cam.ResetAspect();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i].isRootCanvas && modes[i] == RenderMode.ScreenSpaceOverlay) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = null; }
            File.WriteAllBytes($"Logs/final_touches/{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
            _log.AppendLine(name);
        }
    }
}
