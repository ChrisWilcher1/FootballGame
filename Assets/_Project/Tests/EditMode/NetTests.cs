using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Online groundwork: the input wire format, the command log, and deterministic replay. A scripted "player"
    /// plays a whole game against the CPU through <see cref="MatchSession"/>; the saved log, read back and replayed
    /// on a fresh match, must reproduce the game exactly, tick for tick; a tampered log must not.
    /// </summary>
    public class NetTests
    {
        [Test]
        public void InputSurvivesTheWire()
        {
            var r = new SimRandom(5);
            for (int i = 0; i < 500; i++)
            {
                var a = new MatchInput
                {
                    MoveX = r.Range(-1.6, 1.6), MoveZ = r.Range(-1.6, 1.6), Turbo = r.Next() < 0.5, PassX = r.Next() < 0.2, Snap = r.Next() < 0.2,
                    Action = r.Next() < 0.2, HitStick = r.Next() < 0.2, AimX = r.Range(-20, 20), AimZ = r.Range(-5, 30), JukeDir = r.Next() < 0.5 ? -1 : 1,
                    KickGo = r.Next() < 0.1, KickPower = r.Next(), KickAim = r.Range(-12, 12), PassBullet = r.Next() < 0.3, BulletPower = (int)(r.Next() * 101), StiffArm = r.Next() < 0.1,
                };
                var q = InputCodec.Quantize(a);
                Assert.AreEqual(a.MoveX, q.MoveX, 1e-4); Assert.AreEqual(a.AimZ, q.AimZ, 0.01); Assert.AreEqual(a.KickPower, q.KickPower, 1e-4);
                Assert.AreEqual(a.Turbo, q.Turbo); Assert.AreEqual(a.PassX, q.PassX); Assert.AreEqual(a.Snap, q.Snap); Assert.AreEqual(a.HitStick, q.HitStick);
                Assert.AreEqual(a.KickGo, q.KickGo); Assert.AreEqual(a.PassBullet, q.PassBullet); Assert.AreEqual(a.BulletPower, q.BulletPower); Assert.AreEqual(a.StiffArm, q.StiffArm); Assert.AreEqual(a.JukeDir, q.JukeDir);
                Assert.IsTrue(InputCodec.Same(q, InputCodec.Quantize(q)), "quantizing twice changes nothing");
            }
        }

        /// <summary>
        /// A scripted player for one side: random but plausible play calls, stick moves every few ticks, snaps and
        /// kicks, throws, jukes and tackles.
        /// </summary>
        static void Bot(MatchSession s, int side, SimRandom r, ref MatchInput stick)
        {
            var m = s.Match;
            bool off = side == m.Poss;
            if (off && m.NeedConvChoice) s.Apply(new NetCommand { Side = (byte)side, Kind = CmdKind.Conv, Id = r.Next() < 0.6 ? "1" : "2" });
            else if (off && m.NeedOffenseCall)
            {
                string id = m.Down == 4 && m.CanFieldGoal && r.Next() < 0.7 ? "fg" : m.Down == 4 && m.CanPunt && r.Next() < 0.5 ? "punt"
                          : Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id;
                s.Apply(new NetCommand { Side = (byte)side, Kind = CmdKind.Offense, Id = id });
            }
            if (!off && m.NeedDefenseCall) s.Apply(new NetCommand { Side = (byte)side, Kind = CmdKind.Defense, Id = DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id });
            if (m.TickNo % 20 == 0) { stick.MoveX = r.Range(-1, 1); stick.MoveZ = r.Range(-0.3, 1); stick.Turbo = r.Next() < 0.4; }
            var inp = stick;
            bool kicker = m.Kick == KickKind.Kickoff ? !off : off;   // a kickoff's kicking team is the defense in the match frame
            if (m.Phase == Phase.PreSnap && kicker && m.PhaseT > 1.0 && r.Next() < 0.04) inp.Snap = true;
            if (m.Phase == Phase.Live && off)
            {
                double x = r.Next();
                if (x < 0.012) inp.PassX = true; else if (x < 0.02) inp.PassZ = true; else if (x < 0.025) inp.Action = true;
            }
            if (m.Phase == Phase.Live && !off && r.Next() < 0.03) inp.Action = true;
            s.Apply(new NetCommand { Kind = CmdKind.Input, Side = (byte)side, Input = inp });
        }

        static MatchLog PlayBotGame(uint seed, bool versus = false)
        {
            var s = new MatchSession(new MatchSetup { Seed = seed, Home = 2, Away = 6, HomeSeed = 11, AwaySeed = 12, Difficulty = Difficulty.Pro, Human = 0, Versus = versus });
            var r = new[] { new SimRandom(seed * 3 + 1), new SimRandom(seed * 7 + 5) };
            var sticks = new MatchInput[2];
            int[] ctrlSeen = new int[2];
            while (s.Match.Phase != Phase.Final && s.Match.TickNo < 60 * 60 * 40)
            {
                for (int side = 0; side < (versus ? 2 : 1); side++)
                {
                    Bot(s, side, r[side], ref sticks[side]);
                    if (s.Match.Phase == Phase.Live && s.Match.CtrlOf(side) != null) ctrlSeen[side]++;
                }
                s.Step();
                s.Match.Events.Clear();
            }
            Assert.AreEqual(Phase.Final, s.Match.Phase, "the bot's game finishes");
            Assert.Greater(ctrlSeen[0], 0, "home controls a man");
            if (versus) Assert.Greater(ctrlSeen[1], 0, "away controls a man too");
            s.Finish();
            TestContext.WriteLine($"seed {seed}{(versus ? " (two players)" : "")}: final {s.Match.Score.H}-{s.Match.Score.A} after {s.Match.TickNo} ticks, {s.Log.Commands.Count} commands, {s.Log.ToBytes().Length} bytes");
            return s.Log;
        }

        [Test]
        public void TwoPlayersPlayAWholeGameAndItReplays()
        {
            var log = PlayBotGame(4242, versus: true);
            int[] calls = new int[2];
            foreach (var c in log.Commands) if (c.Kind == CmdKind.Offense || c.Kind == CmdKind.Defense) calls[c.Side]++;
            Assert.Greater(calls[0], 5, "home called plays"); Assert.Greater(calls[1], 5, "away called plays");
            var back = MatchLog.FromBytes(log.ToBytes());
            Assert.IsTrue(back.Setup.Versus);
            var (m, bad) = MatchSession.Replay(back);
            Assert.AreEqual(-1, bad, "two-player replay drifted at tick " + bad);
            Assert.IsTrue(m.Versus);
        }

        [Test]
        public void ASavedGameReplaysExactly()
        {
            foreach (uint seed in new uint[] { 31, 777 })
            {
                var log = PlayBotGame(seed);
                var back = MatchLog.FromBytes(log.ToBytes());
                Assert.AreEqual(log.Commands.Count, back.Commands.Count);
                var (m, bad) = MatchSession.Replay(back);
                Assert.AreEqual(-1, bad, "replay drifted at tick " + bad);
                Assert.AreEqual(Phase.Final, m.Phase);
                Assert.Less(log.ToBytes().Length, 400_000, "a whole game's log stays small");
            }
        }

        [Test]
        public void ATamperedLogIsCaught()
        {
            var log = MatchLog.FromBytes(PlayBotGame(31).ToBytes());
            int half = log.Commands.Count / 2;
            for (int i = half; i < log.Commands.Count; i++)
            {
                var c = log.Commands[i];
                if (c.Kind != CmdKind.Input) continue;
                c.Input.MoveX = -c.Input.MoveX; c.Input.MoveZ = 1 - c.Input.MoveZ;
                log.Commands[i] = c;
            }
            var (_, bad) = MatchSession.Replay(log);
            Assert.Greater(bad, 0, "changed inputs must change the game");
        }

        [Test]
        public void SameSeedSameInputsSameStateEveryTick()
        {
            var a = new Match(League.Build(1, 5), League.Build(4, 6), 99, human: -1);
            var b = new Match(League.Build(1, 5), League.Build(4, 6), 99, human: -1);
            for (int i = 0; i < 60 * 60 * 3; i++)
            {
                a.Tick(default, 1.0 / 60); b.Tick(default, 1.0 / 60);
                a.Events.Clear(); b.Events.Clear();
                if (i % 30 == 0) Assert.AreEqual(a.StateHash(), b.StateHash(), "tick " + i);
            }
        }
    }
}
