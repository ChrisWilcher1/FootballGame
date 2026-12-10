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
                typeof(FrontEnd).GetMethod("OpenOnline", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(front, null);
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
                yield return Wait(1.5f);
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
                AudioListener.volume = oldVolume;
                File.WriteAllText("Logs/online/online_report.txt", log.ToString());
            }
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
