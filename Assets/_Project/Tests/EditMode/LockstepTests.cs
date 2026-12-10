using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Online head-to-head by lockstep over a loopback link with real delay: both phones see the same game.</summary>
    public class LockstepTests
    {
        static MatchSetup Setup(uint seed) => new MatchSetup { Seed = seed, Home = 1, Away = 5, HomeSeed = 21, AwaySeed = 22, Difficulty = Difficulty.Pro };

        /// <summary>A scripted player that only sees its own phone's copy of the match.</summary>
        static void Bot(LockstepPeer p, SimRandom r, ref MatchInput stick)
        {
            var m = p.Match; int side = p.Side;
            bool off = side == m.Poss;
            if (off && m.NeedConvChoice) p.Call(CmdKind.Conv, r.Next() < 0.6 ? "1" : "2");
            else if (off && m.NeedOffenseCall)
                p.Call(CmdKind.Offense, m.Down == 4 && m.CanPunt && r.Next() < 0.6 ? "punt" : Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id);
            if (!off && m.NeedDefenseCall) p.Call(CmdKind.Defense, DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id);
            if (m.TickNo % 20 == 0) { stick.MoveX = r.Range(-1, 1); stick.MoveZ = r.Range(-0.3, 1); stick.Turbo = r.Next() < 0.4; }
            var inp = stick;
            bool kicker = m.Kick == KickKind.Kickoff ? !off : off;
            if (m.Phase == Phase.PreSnap && kicker && m.PhaseT > 1.0 && r.Next() < 0.04) inp.Snap = true;
            if (m.Phase == Phase.Live && off) { double x = r.Next(); if (x < 0.012) inp.PassX = true; else if (x < 0.02) inp.PassZ = true; else if (x < 0.025) inp.Action = true; }
            if (m.Phase == Phase.Live && !off && r.Next() < 0.03) inp.Action = true;
            p.Local(inp);
        }

        static int[] _snaps = new int[2];

        static (LockstepPeer a, LockstepPeer b, LoopbackLink la) Play(uint seedA, uint seedB, int latency, int delay, int maxTicks = 60 * 60 * 40)
        {
            var (la, lb) = LoopbackLink.Pair(latency);
            var a = new LockstepPeer(Setup(seedA), 0, la, delay);
            var b = new LockstepPeer(Setup(seedB), 1, lb, delay);
            var r = new[] { new SimRandom(seedA * 3 + 1), new SimRandom(seedA * 7 + 5) };
            var sticks = new MatchInput[2];
            _snaps = new int[2];
            for (int wall = 0; wall < maxTicks && (a.Match.Phase != Phase.Final || b.Match.Phase != Phase.Final); wall++)
            {
                Bot(a, r[0], ref sticks[0]); Bot(b, r[1], ref sticks[1]);
                a.Pump(); b.Pump();
                foreach (var e in a.Match.Events) if (e.Kind == EvKind.Snap) _snaps[0]++;
                foreach (var e in b.Match.Events) if (e.Kind == EvKind.Snap) _snaps[1]++;
                a.Match.Events.Clear(); b.Match.Events.Clear();
                la.Advance();
                if (a.DesyncTick >= 0 || b.DesyncTick >= 0) break;
            }
            return (a, b, la);
        }

        [Test]
        public void TwoPhonesPlayTheSameGame()
        {
            foreach (var (lat, delay) in new[] { (2, 3), (6, 3) })
            {
                // twelve minutes of wall time: what matters is that the two phones never disagree, not who wins
                var (a, b, link) = Play(77, 77, lat, delay, 60 * 60 * 12);
                var m = a.Match;
                TestContext.WriteLine($"latency {lat} delay {delay}: {m.Phase}, half {m.Half} clock {m.Clock:0.0} running {m.ClockRunning}, {m.Score.H}-{m.Score.A} after {m.TickNo}/{b.Match.TickNo} ticks; snaps {_snaps[0]}/{_snaps[1]}; stalls {a.Stalls}/{b.Stalls}; checks {a.Checked}/{b.Checked}; {link.Sent} packets, {link.Bytes} bytes from home");
                Assert.AreEqual(-1, a.DesyncTick); Assert.AreEqual(-1, b.DesyncTick);
                Assert.Greater(a.Checked, 100, "fingerprints were compared all along");
                Assert.Greater(_snaps[0], 20, "plays were run");
                Assert.LessOrEqual(System.Math.Abs(_snaps[0] - _snaps[1]), 1, "both phones saw the same plays (one may be a tick behind)");
                // each phone's record replays to the same state
                if (m.Phase != Phase.Final) a.Session.Finish();
                var bytes = a.Session.Log.ToBytes();
                Assert.AreEqual(-1, MatchSession.Replay(MatchLog.FromBytes(bytes)).firstBadTick);
                if (lat > delay) Assert.Greater(a.Stalls + b.Stalls, 0, "more latency than input delay means waiting");
                else Assert.LessOrEqual(a.Stalls, delay, "latency under the input delay only waits while the first inputs travel");
            }
        }

        [Test]
        public void ADesyncIsCaught()
        {
            // two phones that built different games (a different seed) must notice at the first fingerprint
            var (a, b, _) = Play(77, 78, 2, 3, 60 * 30);
            TestContext.WriteLine($"desync at {a.DesyncTick}/{b.DesyncTick}");
            Assert.AreEqual(MatchLog.CheckEvery, a.DesyncTick >= 0 ? a.DesyncTick : b.DesyncTick);
        }
    }
}
