using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Quarterback and line ratings on the field (Dec 26): throw pressure, poor balls and scrambles, and that they leave the
    /// game exactly repeatable. Fixed seeds, so a result here only changes when the simulation does.
    /// </summary>
    public class PassRatingTests
    {
        const double Dt = 1.0 / 60;

        // ================================================================ the numbers themselves

        [Test]
        public void PressureBuildsAsARusherGetsNearerAndLooser()
        {
            Assert.AreEqual(0, PassMath.Pressure(PassMath.PressWide, true, 0), "too far away");
            Assert.AreEqual(1, PassMath.Pressure(PassMath.PressClose, true, 0), 1e-12, "a free man on him");
            Assert.AreEqual(0, PassMath.Pressure(1, false, 0), "a man who is held doesn't bother him");
            Assert.AreEqual(1, PassMath.Pressure(1, false, 5), "never more than one");
            for (double d = 0; d < 5; d += 0.1)
            {
                Assert.GreaterOrEqual(PassMath.Pressure(d, true, 0), PassMath.Pressure(d + 0.1, true, 0));
                Assert.LessOrEqual(PassMath.Pressure(d, false, 0.4), PassMath.Pressure(d, false, 0.6), "nearly loose is worse than held");
                Assert.LessOrEqual(PassMath.Pressure(d, false, 0.99), PassMath.Pressure(d, true, 0), "and free is worst");
            }
        }

        [Test]
        public void APoorBallIsHarderToCatchAndGoodHandsSaveIt()
        {
            for (double miss = 0; miss < 3; miss += 0.1)
                for (double reach = 0; reach < 1.75; reach += 0.25)
                    foreach (bool traffic in new[] { false, true })
                    {
                        double c = PassMath.CatchCost(miss, reach, 78, traffic);
                        Assert.GreaterOrEqual(PassMath.CatchCost(miss + 0.1, reach, 78, traffic), c - 1e-12, "a bigger miss never helps");
                        Assert.GreaterOrEqual(PassMath.CatchCost(miss, reach + 0.25, 78, traffic), c - 1e-12, "nor a longer reach");
                        Assert.LessOrEqual(PassMath.CatchCost(miss, reach, 95, traffic), PassMath.CatchCost(miss, reach, 60, traffic) + 1e-12);
                    }
            Assert.Greater(PassMath.CatchCost(1.5, 0.5, 60, false), PassMath.CatchCost(1.5, 0.5, 95, false) * 1.8, "hands show on a hard one");
            Assert.AreEqual(0, PassMath.CatchCost(0, 0, 95, false), "a perfect ball to an open man is no surer than it was: no hidden bonus");
            Assert.AreEqual(-PassMath.Placement, PassMath.CatchCost(0, 0, 60, true), 1e-12, "with a defender on him it is out of his reach");
        }

        // ================================================================ on the field

        sealed class Result
        {
            public int Plays, Thrown, Caught, Sacks, Scrambles, GoodRuns, Tries; public double Cost, Pressure;
            public double Comp => 100.0 * Caught / Thrown; public double SackPct => 100.0 * Sacks / Plays; public double ScramblePct => 100.0 * Scrambles / Plays;
            public override string ToString() => $"{Plays} plays: completions {Comp:0.0}%, sacks {SackPct:0.0}%, scrambles {ScramblePct:0.0}%, catch chance lost {100 * Cost / Tries:0.0}, pressure {Pressure / Tries:0.00}";
        }

        static readonly string[] Passes = Playbook.Plays.Where(p => p.Type == PlayType.Pass && p.Fake == FakeKind.None && p.Id != "qbdraw" && p.Id != "fades").Select(p => p.Id).ToArray();
        static readonly string[] Calls = DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").Select(c => c.Id).ToArray();

        static TeamInfo Even(uint seed)
        {
            var t = RosterFactory.Make("A", "A", "AAA", 1, 2, 78, seed, noise: 0); var u = RosterFactory.Make("A", "A", "AAA", 1, 2, 78, 1, noise: 0);
            for (int i = 0; i < 7; i++) { t.Offense[i].Athlete.Ratings = u.Offense[i].Athlete.Ratings.Clone(); t.Defense[i].Athlete.Ratings = u.Defense[i].Athlete.Ratings.Clone(); }
            return t;
        }

        static void Rate(TeamInfo t, string group, double v, params Rating[] keys)
        {
            foreach (var s in t.Offense.Concat(t.Defense)) if (s.Group.ToString() == group) foreach (var k in keys) s.Athlete.Ratings.Set(k, v);
        }

        /// <summary>The same pass plays against the same calls, everybody 78 but for what rate changes. The CPU plays both sides.</summary>
        static Result Play(Action<TeamInfo, TeamInfo> rate, int games = 8, int each = 100)
        {
            var parts = new Result[games];
            Parallel.For(0, games, g =>
            {
                uint seed = (uint)(4000 + g * 37); var h = Even(seed); var a = Even(seed + 5); rate(h, a);
                var m = new Match(h, a, seed, new DrillMode { Kind = DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
                var r = parts[g] = new Result(); var pick = new SimRandom(seed); bool on = false, ran = false;
                m.OnCatchTry = c => { r.Tries++; r.Cost += c.Cost; r.Pressure += c.Pressure; };
                for (int i = 0; i < 60 * 60 * 60 && r.Plays < each; i++)
                {
                    if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(Passes[(int)(pick.Next() * Passes.Length)]); m.ChooseDefense(Calls[(int)(pick.Next() * Calls.Length)]); }
                    m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
                    if (m.Phase == Phase.Live) on = true;
                    foreach (var e in m.Events)
                    {
                        if (e.Kind == EvKind.Throw) r.Thrown++;
                        if (e.Kind == EvKind.Catch) r.Caught++;
                        if (e.Text == "SACKED!" || e.Text == "STRIP SACK!") r.Sacks++;
                        if (e.Text == "SCRAMBLE!") { r.Scrambles++; ran = true; }
                    }
                    m.Events.Clear();
                    if (on && m.Phase != Phase.Live) { on = false; r.Plays++; if (ran && (m.LastEnd == End.Touchdown || m.Drill.LastGain >= 4)) r.GoodRuns++; ran = false; }
                }
            });
            var t = new Result();
            foreach (var p in parts) { t.Plays += p.Plays; t.Thrown += p.Thrown; t.Caught += p.Caught; t.Sacks += p.Sacks; t.Scrambles += p.Scrambles; t.GoodRuns += p.GoodRuns; t.Tries += p.Tries; t.Cost += p.Cost; t.Pressure += p.Pressure; }
            return t;
        }

        [Test]
        public void AnAccuratePasserCompletesMore()
        {
            // 40 games: over 120 the gap from 60 to 95 is 6 points, but in 8 it came out anywhere (Dec 28)
            var low = Play((o, d) => Rate(o, "QB", 60, Rating.ACC), 40); var mid = Play((o, d) => Rate(o, "QB", 80, Rating.ACC), 40); var high = Play((o, d) => Rate(o, "QB", 95, Rating.ACC), 40);
            TestContext.WriteLine($"accuracy 60: {low}\n         80: {mid}\n         95: {high}");
            Assert.Greater(high.Comp, low.Comp + 4);
            Assert.Greater(low.Cost / low.Tries, mid.Cost / mid.Tries); Assert.Greater(mid.Cost / mid.Tries, high.Cost / high.Tries);
        }

        [Test]
        public void AFastPasserStillThrows()
        {
            var slow = Play((o, d) => Rate(o, "QB", 60, Rating.SPD), 12, 150); var fast = Play((o, d) => Rate(o, "QB", 95, Rating.SPD), 12, 150);
            TestContext.WriteLine($"speed 60: {slow}\n      95: {fast}, {fast.GoodRuns} of {fast.Scrambles} runs gained 4 yards");
            Assert.Greater(fast.GoodRuns, fast.Scrambles * 0.6, "he runs when it is worth it (it was under half)");
            Assert.Greater(fast.Scrambles, slow.Scrambles, "his legs get him away more often");
            Assert.Less(fast.ScramblePct, 6, "but only when it is the better play (Phase 2 aimed for 3 to 6%)");
            Assert.Less(fast.SackPct, slow.SackPct + 2.5, "and he isn't caught running for nothing (it was 3% against 9%)");
        }

        [Test]
        public void EachLineHelpsItsOwnSide()
        {
            var keysO = new[] { Rating.PBK, Rating.STR }; var keysD = new[] { Rating.PRS, Rating.STR };
            var even = Play((o, d) => { }); var blockers = Play((o, d) => Rate(o, "OL", 95, keysO)); var rushers = Play((o, d) => Rate(d, "DL", 95, keysD));
            var both = Play((o, d) => { Rate(o, "OL", 95, keysO); Rate(d, "DL", 95, keysD); });
            TestContext.WriteLine($"even: {even}\nblockers 95: {blockers}\nrushers 95: {rushers}\nboth 95: {both}");
            Assert.Less(blockers.SackPct, rushers.SackPct - 2); Assert.Less(blockers.Pressure / blockers.Tries, rushers.Pressure / rushers.Tries);
            Assert.Less(both.SackPct, rushers.SackPct, "a great line answers a great rush"); Assert.Greater(both.SackPct, blockers.SackPct - 0.5);
        }

        [Test]
        public void ABlockIsWonFromNoughtToOneAndOnlyEverForward()
        {
            for (uint s = 1; s <= 4; s++)
            {
                var m = new Match(League.Build((int)s, s), League.Build((int)s + 4, s + 5), s, human: -1); var was = new Dictionary<Player, (Player by, double win)>();
                for (int i = 0; i < 60 * 60 * 6; i++)
                {
                    m.Tick(default, Dt); m.Events.Clear();
                    foreach (var p in m.All)
                    {
                        if (p.Eng == null || p.BlockOn == p.Eng) { was.Remove(p); continue; }
                        Assert.That(p.BlkWin, Is.InRange(0, 1), "a man at 1 is free, so nobody on a block is past it");
                        if (was.TryGetValue(p, out var w) && w.by == p.Eng && p.BlkWin < w.win) { Assert.Less(p.BlkWin, 0.61, "only a new block starts again"); }
                        was[p] = (p.Eng, p.BlkWin);
                    }
                }
            }
        }

        // ================================================================ the same on every device

        /// <summary>A CPU game's fingerprint every half second.</summary>
        static List<ulong> Game(uint seed, bool watched = false, int minutes = 6)
        {
            var a = League.Build((int)(seed % 10), seed); var b = League.Build((int)((seed + 3) % 10), seed + 5);
            Rate(a, "QB", 95, Rating.SPD, Rating.ACC); Rate(b, "DL", 95, Rating.PRS, Rating.STR); Rate(b, "QB", 60, Rating.ACC, Rating.AWR);
            var m = new Match(a, b, seed, human: -1); var h = new List<ulong>();
            if (watched) { m.OnCatchTry = c => { }; m.OnTackleTry = t => { }; }
            for (int i = 0; i < 60 * 60 * minutes; i++) { m.Tick(default, Dt); m.Events.Clear(); if (i % 30 == 0) h.Add(m.StateHash()); }
            return h;
        }

        [Test]
        public void TheSameGameComesOutTheSameWhateverElseIsRunning()
        {
            uint[] seeds = { 3, 11, 29, 58 };
            var alone = seeds.Select(s => Game(s)).ToArray(); var together = new List<ulong>[seeds.Length];
            Parallel.For(0, seeds.Length, i => together[i] = Game(seeds[seeds.Length - 1 - i], watched: true));   // other order, other threads, with listeners
            for (int i = 0; i < seeds.Length; i++) CollectionAssert.AreEqual(alone[i], together[seeds.Length - 1 - i], "seed " + seeds[i]);
            Assert.AreEqual(seeds.Length, alone.Select(h => h[h.Count - 1]).Distinct().Count(), "the seed decides the game");
        }

        static ulong Mix(ulong h, double v) { unchecked { return (h ^ (ulong)BitConverter.DoubleToInt64Bits(v)) * 1099511628211UL; } }

        [Test]
        public void TheNewMathIsBitForBitTheSameOnEveryDevice()
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < 60; i++) for (int k = 0; k < 40; k++)
            {
                double x = i * 0.0731, y = k * 0.0437;
                h = Mix(h, PassMath.Pressure(x, false, y)); h = Mix(h, PassMath.Pressure(x, true, y));
                h = Mix(h, PassMath.CatchCost(x, y, 50 + k, false)); h = Mix(h, PassMath.CatchCost(y, x, 40 + i, true));
            }
            Assert.AreEqual("fa0a3be8b029eb69", h.ToString("x16"), "changed with the numbers in PassMath, otherwise the same everywhere: worked out on Linux x64; a device that differs would fall out of step online");
        }

        /// <summary>Prints the fingerprints of whole games, to compare a run on another machine or processor with this one.</summary>
        [Test]
        public void PrintsTheFingerprintOfWholeGames()
        {
            foreach (uint s in new uint[] { 3, 11, 29, 58 }) { ulong h = 14695981039346656037UL; foreach (var x in Game(s, minutes: 12)) h = unchecked((h ^ x) * 1099511628211UL); TestContext.WriteLine($"fingerprint rules {Match.RulesVersion} seed {s}: {h:x16}"); }
        }

        [Test]
        public void AGameFromTheRulesBeforeIsRefused()
        {
            var tape = new MatchTape(); var m = new Match(League.Build(2, 4), League.Build(5, 9), 1, human: 0);
            for (int i = 0; i < 30; i++) tape.Tick(m, default, Dt);
            var bytes = tape.ToBytes(); Assert.IsTrue(MatchTape.FromBytes(bytes).Playable);
            BitConverter.GetBytes(Match.RulesVersion - 1).CopyTo(bytes, 4);
            Assert.IsFalse(MatchTape.FromBytes(bytes).Playable, "yesterday's half-finished game or replay would play out differently");
        }
    }
}
