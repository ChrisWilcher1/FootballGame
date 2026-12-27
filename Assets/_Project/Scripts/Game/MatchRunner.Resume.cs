using System.Collections;
using System.IO;
using FootballGame.Sim.Career;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using UnityEngine;

namespace FootballGame.Game
{
    // Resume after the app closes (O2) and the tester report (O4).
    public sealed partial class MatchRunner
    {
        uint _resumeSeed;
        bool _resumed;
        int _lastSavedCall = -1;
        TapeCmd _assist0;      // the help settings at the opening kickoff
        CareerSave _squad;     // career: what the teams were built from

        /// <summary>The live match (during a replay <c>_m</c> is the replay's).</summary>
        Match LiveMatch => _rep == Rep.Playing && _live != null ? _live : _m;

        ResumeInfo MakeResumeInfo()
        {
            var m = LiveMatch;
            var i = new ResumeInfo
            {
                Seed = _resumeSeed, Career = _career != null, Home = GameSetup.Home, Away = GameSetup.Away, Difficulty = (int)GameSetup.Difficulty,
                HalfSec = (int)m.PeriodSec, BigPlays = _bigPlays, ClutchOffered = _clutchOffered, ClutchPoss = _clutchPoss, Ticks = _tape.Ticks,
                Build = ResumeStore.BuildId, Assist = _assist0.A, Reach = _assist0.B, Buffer = _assist0.C, AutoSwitch = _assist0.N != 0,
                Line = $"{m.Teams[0].Abbr} {m.Score.H} - {m.Teams[1].Abbr} {m.Score.A}  ·  {(m.Ot.Active ? "OT" : m.Half == 1 ? "1ST" : "2ND")} {(int)(m.Clock / 60)}:{(int)(m.Clock % 60):00}",
            };
            i.TeamGame = _teamGame?.Setup;
            if (_career != null) { i.Season = _career.Season; i.TierNo = _career.TierNo; i.Games = _career.Games; i.Squad = _squad; }
            return i;
        }

        void SaveForResume()
        {
            if (_tape == null || _attract || CpuOnly || Autoplay || _drill != null || _peer != null) return;
            var m = LiveMatch;
            if (m == null || m.Phase == Phase.Final || _leaving) return;
            _lastSavedCall = m.TickNo;
            ResumeStore.Save(MakeResumeInfo(), _tape);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveForResume();
            NoteAway(paused);
            // a phone call or a look at another app mid-play: the game waits on the pause menu, it doesn't pick up mid-snap
            if (paused && Application.isMobilePlatform && _peer == null && !CpuOnly && !Autoplay && _m != null && _hud != null && _flyT <= 0f) Pause();
        }
        void OnApplicationQuit() => SaveForResume();

        bool _leaving;

        /// <summary>Plays the saved tape into the new match (built from the same seed and teams), then carries on recording.</summary>
        void ResumeFromSave()
        {
            if (!ResumeStore.Load(out var info, out var tape)) return;
            bool ok = info.Seed == _resumeSeed && (info.Career == (_career != null)) && (info.TeamGame ?? "") == (_teamGame?.Setup ?? "");
            if (ok && _career != null) ok = info.Games == _career.Games && info.Season == _career.Season && info.TierNo == _career.TierNo;
            if (!ok) { ResumeStore.Clear(); return; }
            var player = new MatchTape.Player(_m, tape);
            player.RunTo(tape.Ticks, SimClock.Dt);
            _tape = tape;
            // the tape must end in the game that was saved (same score, half and clock); if it doesn't fit, start fresh
            if (_m.TickNo != tape.Ticks || MakeResumeInfo().Line != info.Line) { _tape = new MatchTape(); _m = _rebuild(); ResumeStore.Clear(); return; }
            _m.Events.Clear();
            _seenH = _m.Score.H; _seenA = _m.Score.A;
            _bigPlays = info.BigPlays; _clutchOffered = info.ClutchOffered; _clutchPoss = info.ClutchPoss;
            _resumed = true;
            ApplyAssists();   // help settings changed since then count from here on
        }

        /// <summary>After a resume, the game opens paused so you can find your feet.</summary>
        void PauseAfterResume()
        {
            if (!_resumed || _paused) return;
            _paused = true; Time.timeScale = 0f;
            ShowPauseMenu();
            _hud.Banner("WELCOME BACK", 2f, "YOUR GAME PICKS UP RIGHT WHERE IT LEFT OFF");
        }

        // ---------------------------------------------------------------- O4: tester report

        /// <summary>REPORT A PROBLEM: a screenshot, the game's tape and a short note, saved where the Files app can see them.</summary>
        void Report()
        {
            _hud.HideMenu();
            StartCoroutine(ReportRoutine());
        }

        IEnumerator ReportRoutine()
        {
            yield return new WaitForEndOfFrame();
            string folder = null;
            try
            {
                string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
                folder = Path.Combine(Application.persistentDataPath, "Reports", "report_" + stamp);
                Directory.CreateDirectory(folder);
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, "screen.png"), tex.EncodeToPNG());
                Destroy(tex);
                if (_tape != null) File.WriteAllBytes(Path.Combine(folder, "game.tape"), _tape.ToBytes());
                var m = LiveMatch;
                string note = $"FootballGame report {stamp}\nversion {Application.version}  device {SystemInfo.deviceModel}  os {SystemInfo.operatingSystem}\n" +
                              $"seed {_resumeSeed}  tick {m.TickNo}  phase {m.Phase}  {Situation()}\n" +
                              (_tape != null ? JsonUtility.ToJson(MakeResumeInfo()) : "online or drill: no tape") + "\n";
                File.WriteAllText(Path.Combine(folder, "report.txt"), note);
            }
            catch (System.Exception e) { Debug.LogWarning("Report failed: " + e.Message); folder = null; }
            ShowPauseMenu();
            if (folder == null) { _hud.Banner("REPORT FAILED", 2.4f, null); yield break; }
            // Dec 17: it goes to the developers (Unity Cloud Save); with no signal it waits on the phone and goes later
            _hud.Banner("SENDING REPORT...", 1.6f, null);
            var send = OnlineSession.SendReport != null ? OnlineSession.SendReport(folder) : System.Threading.Tasks.Task.FromResult(false);
            float t0 = Time.unscaledTime;
            while (!send.IsCompleted && Time.unscaledTime - t0 < 20f) yield return null;
            bool sent = send.IsCompleted && !send.IsFaulted && send.Result;
            _hud.Banner(sent ? "REPORT SENT · THANKS!" : "REPORT SAVED", 2.4f, sent ? null : "IT WILL SEND NEXT TIME YOU'RE ONLINE");
        }
    }
}
