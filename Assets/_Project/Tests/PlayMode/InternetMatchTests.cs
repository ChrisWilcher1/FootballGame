using System.Collections;
using System.IO;
using FootballGame.Game;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Head-to-head over the internet for real: one "phone" hosts through Unity Relay and gets a join code, the other
    /// joins with it, both connect through the relay servers and play 20 seconds of lockstep. Needs the project
    /// linked to Unity Cloud; until it is, the test says so and is skipped. Writes Logs/online/internet_report.txt.
    /// </summary>
    public class InternetMatchTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator TwoPhonesPlayThroughTheRelay()
        {
            Directory.CreateDirectory("Logs/online");
            var log = new System.Text.StringBuilder();
            Assert.IsTrue(OnlineSession.Internet, "internet play is registered in this build");
            var setup = new MatchSetup { Seed = 4242, Home = 2, Away = 6, HomeSeed = 7, AwaySeed = 8, Difficulty = Difficulty.Pro };
            LanMatch host = null, guest = null;
            try
            {
                host = OnlineSession.InternetHost(setup);
                float t = 0;
                while (host.Code == null && host.Now != LanMatch.State.Failed && t < 30f) { host.Poll(); yield return null; t += Time.unscaledDeltaTime; }
                log.AppendLine($"host: {host.Now} '{host.Status}' code {host.Code} after {t:0.0} s");
                if (host.Now == LanMatch.State.Failed && host.Status.Contains("SET UP")) { File.WriteAllText("Logs/online/internet_report.txt", log.ToString()); Assert.Ignore(host.Status); }
                Assert.IsNotNull(host.Code, host.Status);
                Assert.AreEqual(6, host.Code.Length, "a relay join code");

                // the other phone is another player: same process here, so sign in as a second anonymous player
                // (the host's relay connection doesn't depend on its sign-in once it has its allocation)
                var auth = AuthenticationService.Instance;
                string hostPlayer = auth.PlayerId;
                auth.SignOut();
                auth.SwitchProfile("guest" + UnityEngine.Random.Range(1000, 9999));
                var signIn = auth.SignInAnonymouslyAsync();
                while (!signIn.IsCompleted) yield return null;
                Assert.IsNull(signIn.Exception, signIn.Exception?.ToString());
                log.AppendLine($"guest player {auth.PlayerId} (host {hostPlayer})");
                Assert.AreNotEqual(hostPlayer, auth.PlayerId, "two different players");

                guest = OnlineSession.InternetJoin(host.Code);
                t = 0;
                while ((host.Now != LanMatch.State.Ready || guest.Now != LanMatch.State.Ready) && host.Now != LanMatch.State.Failed && guest.Now != LanMatch.State.Failed && t < 40f)
                { host.Poll(); guest.Poll(); yield return null; t += Time.unscaledDeltaTime; }
                log.AppendLine($"connected after {t:0.0} s: host {host.Now} '{host.Status}', guest {guest.Now} '{guest.Status}', rtt {host.RttMs} ms, delay {host.Peer?.Delay}");
                Assert.AreEqual(LanMatch.State.Ready, host.Now, host.Status); Assert.AreEqual(LanMatch.State.Ready, guest.Now, guest.Status);

                var a = host.Peer; var b = guest.Peer;
                var r = new[] { new SimRandom(3), new SimRandom(4) };
                var sticks = new MatchInput[2];
                t = 0;
                while (t < 20f)
                {
                    Bot(a, r[0], ref sticks[0]); Bot(b, r[1], ref sticks[1]);
                    a.Pump(4); b.Pump(4);
                    a.Match.Events.Clear(); b.Match.Events.Clear();
                    if (a.DesyncTick >= 0 || b.DesyncTick >= 0 || host.Link.Closed || guest.Link.Closed) break;
                    yield return null; t += Time.unscaledDeltaTime;
                }
                log.AppendLine($"after {t:0.0} s: ticks {a.Match.TickNo}/{b.Match.TickNo}, checks {a.Checked}/{b.Checked}, desync {a.DesyncTick}/{b.DesyncTick}, stalls {a.Stalls}/{b.Stalls}, closed {host.Link.Closed}/{guest.Link.Closed} {host.Link.Error}");
                Assert.IsFalse(host.Link.Closed, host.Link.Error); Assert.IsFalse(guest.Link.Closed, guest.Link.Error);
                Assert.AreEqual(-1, a.DesyncTick); Assert.AreEqual(-1, b.DesyncTick);
                Assert.Greater(a.Match.TickNo, 60 * 8, "the game moved through the relay");
                Assert.Greater(a.Checked, 5);
            }
            finally
            {
                guest?.Dispose(); host?.Dispose();
                try { var a = AuthenticationService.Instance; if (a.Profile != "default") { a.SignOut(); a.SwitchProfile("default"); } } catch { }
                File.WriteAllText("Logs/online/internet_report.txt", log.ToString());
            }
        }

        /// <summary>
        /// Two players who go to the same place find each other through a real lobby and relay, with no code, and shake
        /// hands. The place is made up for this run, so no real player is ever matched.
        /// </summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator TwoPhonesMeetWithoutACode()
        {
            Directory.CreateDirectory("Logs/online");
            var log = new System.Text.StringBuilder();
            string place = "test-" + System.Guid.NewGuid().ToString("N");
            var setup = new MatchSetup { Seed = 99, Home = 2, Away = 6, HomeSeed = 7, AwaySeed = 8, Difficulty = Difficulty.Pro };
            LanMatch first = null, second = null;
            try
            {
                first = OnlineSession.InternetMeet(place, setup);
                float t = 0;
                while (first.Code == null && first.Now != LanMatch.State.Failed && t < 40f) { first.Poll(); yield return null; t += Time.unscaledDeltaTime; }
                log.AppendLine($"first: {first.Now} '{first.Status}' code {first.Code} after {t:0.0} s");
                Assert.IsNotNull(first.Code, first.Status);
                Assert.IsTrue(first.IsHost, "nobody was there, so it hosts");

                var auth = AuthenticationService.Instance;
                auth.SignOut();
                auth.SwitchProfile("guest" + UnityEngine.Random.Range(1000, 9999));
                var signIn = auth.SignInAnonymouslyAsync();
                while (!signIn.IsCompleted) yield return null;
                Assert.IsNull(signIn.Exception, signIn.Exception?.ToString());

                second = OnlineSession.InternetMeet(place, setup);
                second.MyTeam = 4;
                t = 0;
                while ((first.Now != LanMatch.State.Ready || second.Now != LanMatch.State.Ready) && first.Now != LanMatch.State.Failed && second.Now != LanMatch.State.Failed && t < 40f)
                { first.Poll(); second.Poll(); yield return null; t += Time.unscaledDeltaTime; }
                log.AppendLine($"met after {t:0.0} s: first {first.Now} '{first.Status}' host {first.IsHost}, second {second.Now} '{second.Status}' host {second.IsHost}, rtt {first.RttMs} ms");
                Assert.AreEqual(LanMatch.State.Ready, first.Now, first.Status); Assert.AreEqual(LanMatch.State.Ready, second.Now, second.Status);
                Assert.AreEqual(0, first.Peer.Side); Assert.AreEqual(1, second.Peer.Side, "the second one joined the first");
                Assert.AreEqual(first.Peer.Session.Log.Setup.Seed, second.Peer.Session.Log.Setup.Seed);
                Assert.AreEqual(4, second.Peer.Session.Log.Setup.Away, "the guest plays the team they picked");
            }
            finally
            {
                second?.Dispose(); first?.Dispose();
                try { var a = AuthenticationService.Instance; if (a.Profile != "default") { a.SignOut(); a.SwitchProfile("default"); } } catch { }
                File.WriteAllText("Logs/online/meet_report.txt", log.ToString());
            }
        }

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
    }
}
