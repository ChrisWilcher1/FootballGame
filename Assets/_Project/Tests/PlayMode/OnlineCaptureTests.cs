using System.Collections;
using System.IO;
using System.Reflection;
using FootballGame.Game;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Head-to-head end to end on one machine: the real title screen hosts a game (HEAD-TO-HEAD, HOST), a scripted
    /// guest joins from the invite code over a real socket, the game reloads into the online match on the "phone"
    /// and both sides play for a while in lockstep; then the guest leaves and the game says so. Films each step
    /// (Logs/online/*.png). Runs silent.
    /// </summary>
    public class OnlineCaptureTests
    {
        const int W = 960, H = 540;

        static void Bot(LockstepPeer p, SimRandom r, ref MatchInput stick)
        {
            var m = p.Match; int side = p.Side;
            bool off = side == m.Poss;
            if (off && m.NeedConvChoice) p.Call(CmdKind.Conv, "1");
            else if (off && m.NeedOffenseCall) p.Call(CmdKind.Offense, Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id);
            if (!off && m.NeedDefenseCall) p.Call(CmdKind.Defense, DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id);
            if (m.TickNo % 20 == 0) { stick.MoveX = r.Range(-1, 1); stick.MoveZ = r.Range(-0.3, 1); stick.Turbo = r.Next() < 0.4; }
            var inp = stick;
            bool kicker = m.Kick == KickKind.Kickoff ? !off : off;
            if (m.Phase == Phase.PreSnap && kicker && m.PhaseT > 1.0 && r.Next() < 0.04) inp.Snap = true;
            if (m.Phase == Phase.Live && off) { double x = r.Next(); if (x < 0.012) inp.PassX = true; else if (x < 0.02) inp.PassZ = true; }
            if (m.Phase == Phase.Live && !off && r.Next() < 0.03) inp.Action = true;
            p.Local(inp);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator HostAndPlayAGameAgainstAnotherPhone()
        {
            Directory.CreateDirectory("Logs/online");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            FootballGame.Game.Menu.MenuPages.Moving = false;   // only finished pages
            var log = new System.Text.StringBuilder();
            LanMatch guest = null;
            try
            {
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var front = Object.FindFirstObjectByType<FrontEnd>();
                Assert.IsNotNull(front);
                Shot("1_title");
                front.OpenOnline();
                yield return Wait(0.4f);
                var screen = Object.FindFirstObjectByType<OnlineScreen>();
                Assert.IsNotNull(screen, "HEAD-TO-HEAD opens the online screen");
                Shot("2_choose");
                typeof(OnlineScreen).GetMethod("HostLan", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(screen, null);
                yield return Wait(0.4f);
                var lan = (LanMatch)typeof(OnlineScreen).GetField("_lan", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(screen);
                if (lan == null) { Shot("3_host_failed"); log.AppendLine("host failed: " + screen.LastError); }
                Assert.IsNotNull(lan, "hosting failed: " + screen.LastError); Assert.AreEqual(LanMatch.State.Hosting, lan.Now, lan.Status);
                log.AppendLine("invite code " + lan.Code);
                Shot("3_code");

                // the other phone joins with the code
                guest = LanMatch.Join(lan.Code);
                float t = 0;
                while (guest.Now != LanMatch.State.Ready && guest.Now != LanMatch.State.Failed && t < 10f) { guest.Poll(); yield return null; t += Time.unscaledDeltaTime; }
                Assert.AreEqual(LanMatch.State.Ready, guest.Now, guest.Status);
                yield return Wait(4f);   // the versus screen, then the game loads
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                var m = (Match)typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runner);
                Assert.IsNotNull(OnlineSession.Peer, "the game started online");
                Assert.AreSame(OnlineSession.Peer.Match, m, "the runner plays the connection's match");
                log.AppendLine($"connected: rtt {guest.RttMs} ms, delay {guest.Peer.Delay}, host side {OnlineSession.Peer.Side}, guest side {guest.Peer.Side}");

                // play: the guest is a bot; the host phone's player does nothing but its play calls are picked here
                var g = guest.Peer; var r = new SimRandom(9); var stick = new MatchInput();
                var host = OnlineSession.Peer;
                int shots = 0; t = 0;
                bool sawCall = false;
                while (t < 45f && m.Phase != Phase.Final)
                {
                    for (int i = 0; i < 2; i++) { Bot(g, r, ref stick); g.Pump(); g.Match.Events.Clear(); }
                    if (!sawCall && (m.NeedOffenseCall || m.NeedDefenseCall) && Object.FindFirstObjectByType<MatchHud>().MenuOpen)
                    {
                        sawCall = true; yield return null; Shot("4_play_call"); shots++;
                    }
                    // the host's own play call: the first card
                    if (m.Phase == Phase.PlayCall && ((m.NeedOffenseCall && m.Poss == host.Side) || (m.NeedDefenseCall && m.Poss != host.Side)))
                        host.Call(m.Poss == host.Side ? CmdKind.Offense : CmdKind.Defense, m.Poss == host.Side ? "slant" : "cover2");
                    if (shots == 1 && m.Phase == Phase.Live && t > 8f) { Shot("5_live"); shots++; }
                    if (host.DesyncTick >= 0 || g.DesyncTick >= 0) break;
                    yield return null; t += Time.unscaledDeltaTime;
                }
                log.AppendLine($"after {t:0} s: host tick {m.TickNo}, guest tick {g.Match.TickNo}, score {m.Score.H}-{m.Score.A}, checks {host.Checked}/{g.Checked}, desync {host.DesyncTick}/{g.DesyncTick}, stalls {host.Stalls}/{g.Stalls}");
                Assert.AreEqual(-1, host.DesyncTick); Assert.AreEqual(-1, g.DesyncTick);
                Assert.Greater(m.TickNo, 60 * 20, "the online game moved");
                Assert.Greater(host.Checked, 10);
                if (shots < 2) Shot("5_live");

                // LEAVE GAME asks before it gives the game away
                typeof(MatchRunner).GetMethod("ConfirmLeaveOnline", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(runner, null);
                yield return null;
                Shot("5b_leave_confirm");
                Assert.IsNotNull(CardButton("KEEP PLAYING"));

                // the other phone leaves
                guest.Dispose(); guest = null;
                yield return Wait(2.0f);
                Assert.IsTrue(Object.FindFirstObjectByType<MatchHud>().MenuOpen, "the game says the opponent left");
                Shot("6_opponent_left");
            }
            finally
            {
                guest?.Dispose();
                OnlineSession.End();
                GameSetup.Started = false; GameSetup.Online = false;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                File.WriteAllText("Logs/online/online_report.txt", log.ToString());
            }
        }

        /// <summary>
        /// A whole head-to-head game to the final whistle on the real game screen (the CPU moves both phones'
        /// players; the play calls are real), then a rematch both phones ask for: the guest first, so the host's
        /// screen shows the request, then the host taps REMATCH and the next game kicks off over the same connection.
        /// Films the end (Logs/online/7_final.png and on). Runs silent and at 6x speed.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator AWholeGameThenARematch()
        {
            Directory.CreateDirectory("Logs/online");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            FootballGame.Game.Menu.MenuPages.Moving = false;   // only finished pages
            var log = new System.Text.StringBuilder();
            LanMatch guest = null;
            try
            {
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false;
                MatchRunner.OnlineAutopilot = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var front = Object.FindFirstObjectByType<FrontEnd>();
                front.OpenOnline();
                yield return Wait(0.4f);
                var screen = Object.FindFirstObjectByType<OnlineScreen>();
                typeof(OnlineScreen).GetMethod("HostLan", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(screen, null);
                yield return Wait(0.4f);
                var lan = (LanMatch)typeof(OnlineScreen).GetField("_lan", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(screen);
                Assert.IsNotNull(lan, "hosting failed: " + screen.LastError);
                guest = LanMatch.Join(lan.Code);
                int pick = screen.Home == 6 ? 5 : 6;
                guest.MyTeam = pick;
                float t = 0;
                while (guest.Now != LanMatch.State.Ready && guest.Now != LanMatch.State.Failed && t < 10f) { guest.Poll(); yield return null; t += Time.unscaledDeltaTime; }
                Assert.AreEqual(LanMatch.State.Ready, guest.Now, guest.Status);
                yield return Wait(4f);   // the versus screen, then the game loads
                var host = OnlineSession.Peer;
                Assert.IsNotNull(host);
                Assert.AreEqual(pick, host.Session.Log.Setup.Away, "the guest plays the team they picked");
                var m = host.Match; var g = guest.Peer;
                var r = new SimRandom(11);
                Time.timeScale = 6f;
                _longestCall = 0; _tries = 0;
                t = 0;
                while (t < 900f && (m.Phase != Phase.Final || g.Match.Phase != Phase.Final))
                {
                    for (int i = 0; i < 12; i++) { AutoBot(g, r); g.Pump(); g.Match.Events.Clear(); }
                    HostCalls(host, m, r);
                    if (host.DesyncTick >= 0 || g.DesyncTick >= 0) break;
                    yield return null; t += Time.unscaledDeltaTime;
                }
                Time.timeScale = 1f;
                log.AppendLine($"game: {m.Phase}/{g.Match.Phase} after {t:0} s, ticks {m.TickNo}/{g.Match.TickNo}, score {m.Score.H}-{m.Score.A} / {g.Match.Score.H}-{g.Match.Score.A}, overtime {m.Ot.Active}, checks {host.Checked}/{g.Checked}, desync {host.DesyncTick}/{g.DesyncTick}, delay {host.Delay}/{g.Delay}");
                Assert.AreEqual(-1, host.DesyncTick); Assert.AreEqual(-1, g.DesyncTick);
                Assert.AreEqual(Phase.Final, m.Phase, "the game reached the final whistle");
                log.AppendLine($"host's touchdown tries {_tries}, longest play call {_longestCall:0.0} s");
                Assert.Less(_longestCall, 10, "the host's player was asked for every call in time (the try after a touchdown is two calls)");
                Assert.AreEqual(m.Score.H, g.Match.Score.H); Assert.AreEqual(m.Score.A, g.Match.Score.A);
                yield return Wait(2.5f);
                var hud = Object.FindFirstObjectByType<MatchHud>();
                Assert.IsTrue(hud.MenuOpen, "the final card shows");
                Shot("7_final");
                int hs = m.Score.H > m.Score.A ? 1 : 0, aw = m.Score.A > m.Score.H ? 1 : 0;
                if (m.ForfeitSide < 0) { Assert.AreEqual(hs, OnlineSession.Series[0], "the series counts the home win"); Assert.AreEqual(aw, OnlineSession.Series[1], "the series counts the away win"); }
                Assert.IsNotNull(CardButton("REMATCH"), "the final card offers a rematch");

                // the other phone asks first
                g.AskRematch();
                yield return Wait(1.0f);
                Shot("8_opponent_wants_rematch");
                var again = CardButton("REMATCH");
                Assert.IsNotNull(again);
                again.onClick.Invoke();
                t = 0;
                while (!g.RematchReady && t < 10f) { g.Pump(0); yield return null; t += Time.unscaledDeltaTime; }
                Assert.IsTrue(g.RematchReady, "the host's rematch reached the other phone");
                guest.Rematch();
                var g2 = guest.Peer;
                Assert.AreNotSame(g, g2);
                yield return Wait(1.5f);
                var host2 = OnlineSession.Peer;
                Assert.IsNotNull(host2, "the rematch is online");
                Assert.AreNotSame(host, host2);
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                var m2 = (Match)typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runner);
                Assert.AreSame(host2.Match, m2, "the game screen plays the rematch");
                Assert.AreEqual(host2.Session.Log.Setup.Seed, g2.Session.Log.Setup.Seed, "both phones play the same new game");
                if (m.ForfeitSide < 0) Assert.AreEqual(hs + aw, OnlineSession.Series[0] + OnlineSession.Series[1], "the series carries into the rematch");
                Assert.AreNotEqual(host.Session.Log.Setup.Seed, host2.Session.Log.Setup.Seed, "a new game, not a replay");
                t = 0;
                bool shot = false;
                while (t < 20f)
                {
                    for (int i = 0; i < 2; i++) { AutoBot(g2, r); g2.Pump(); g2.Match.Events.Clear(); }
                    HostCalls(host2, m2, r);
                    if (!shot && t > 4f) { Shot("9_rematch"); shot = true; }
                    if (host2.DesyncTick >= 0 || g2.DesyncTick >= 0) break;
                    yield return null; t += Time.unscaledDeltaTime;
                }
                log.AppendLine($"rematch: ticks {m2.TickNo}/{g2.Match.TickNo}, score {m2.Score.H}-{m2.Score.A}, checks {host2.Checked}/{g2.Checked}, desync {host2.DesyncTick}/{g2.DesyncTick}");
                Assert.AreEqual(-1, host2.DesyncTick); Assert.AreEqual(-1, g2.DesyncTick);
                Assert.Greater(m2.TickNo, 60 * 8, "the rematch is being played");
                Assert.Greater(host2.Checked, 3);
            }
            finally
            {
                Time.timeScale = 1f;
                MatchRunner.OnlineAutopilot = false;
                guest?.Dispose();
                OnlineSession.End();
                GameSetup.Started = false; GameSetup.Online = false;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                File.WriteAllText("Logs/online/full_game_report.txt", log.ToString());
            }
        }

        static void AutoBot(LockstepPeer p, SimRandom r)
        {
            var m = p.Match; bool off = p.Side == m.Poss;
            if (off && m.NeedConvChoice) p.Call(CmdKind.Conv, r.Next() < 0.7 ? "1" : "2");
            else if (off && m.NeedOffenseCall) p.Call(CmdKind.Offense, m.Down == 4 && m.CanPunt ? "punt" : Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id);
            if (!off && m.NeedDefenseCall) p.Call(CmdKind.Defense, DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id);
            bool kicker = m.Kick == KickKind.Kickoff ? !off : off;
            p.Local(new MatchInput { Auto = true, Snap = m.Phase == Phase.PreSnap && kicker && m.PhaseT > 1.2 });
        }

        static double _longestCall;   // the longest play call the host phone's player sat through (20 = the game had to call it)
        static int _tries;

        /// <summary>
        /// The host phone's own play calls, made the way a tap on a card makes them: only when the runner is asking this
        /// phone for that call (so a call the screen never asks for shows up as a play clock that ran out).
        /// </summary>
        static void HostCalls(LockstepPeer host, Match m, SimRandom r)
        {
            if (m.Phase != Phase.PlayCall) return;
            _longestCall = System.Math.Max(_longestCall, m.PhaseT);
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
            bool Asked(bool offense) => (bool)typeof(MatchRunner).GetMethod("Mine", F).Invoke(runner, new object[] { offense });
            void Tap(string method, string id) => typeof(MatchRunner).GetMethod(method, F).Invoke(runner, new object[] { id });
            if (m.NeedConvChoice && Asked(true)) { _tries++; Tap("CallConv", r.Next() < 0.5 ? "1" : "2"); }
            else if (m.NeedOffenseCall && Asked(true)) Tap("CallOffense", m.Down == 4 && m.CanPunt ? "punt" : Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id);
            else if (m.NeedDefenseCall && Asked(false)) Tap("CallDefense", DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id);
        }

        /// <summary>The menu card whose title is <paramref name="title"/>, as a button the test can tap.</summary>
        static UnityEngine.UI.Button CardButton(string title)
        {
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
            {
                if (!b.gameObject.activeInHierarchy) continue;
                foreach (var tx in b.GetComponentsInChildren<UnityEngine.UI.Text>())
                    if (tx.text == title) return b;
            }
            return null;
        }

        /// <summary>The ACCOUNT button on the title screen opens the sign-in screen (Logs/online/10_title_account.png, 11_account.png).</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TheAccountScreen()
        {
            Directory.CreateDirectory("Logs/online");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            FootballGame.Game.Menu.MenuPages.Moving = false;   // only finished pages
            try
            {
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(3.0f);   // the quiet sign-in at launch
                var front = Object.FindFirstObjectByType<FrontEnd>();
                Assert.IsNotNull(Accounts.Open, "the account code is in the build");
                Shot("10_title_account");
                front.OpenAccount();
                yield return Wait(1.0f);
                Shot("11_account");
                File.WriteAllText("Logs/online/account_report.txt", "status: " + Accounts.Status());
            }
            finally { AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true; }
        }

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
        }

        /// <summary>Renders the main camera with every overlay canvas drawn into it (overlay UI isn't part of a camera render).</summary>
        static void Shot(string name)
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam);
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                if (!canvases[i].isRootCanvas || modes[i] != RenderMode.ScreenSpaceOverlay) continue;
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = cam;
                canvases[i].planeDistance = cam.nearClipPlane + 0.1f;   // in front of the whole scene; canvases still sort by order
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
            File.WriteAllBytes("Logs/online/" + name + ".png", tex.EncodeToPNG());
        }
    }
}
