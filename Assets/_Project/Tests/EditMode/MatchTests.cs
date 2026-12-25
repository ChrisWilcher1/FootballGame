using System.Collections.Generic;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Arcade rules, and whole CPU-vs-CPU games run headless through the match engine.</summary>
    public class MatchTests
    {
        static TeamInfo Home() => RosterFactory.Make("Home", "Home", "HOM", 0x1F4E9C, 0xFFFFFF, 78, 11);
        static TeamInfo Away() => RosterFactory.Make("Away", "Away", "AWY", 0xB0262B, 0xFFFFFF, 76, 22);

        static (Match m, Dictionary<string, int> stats) RunGame(uint seed, int maxTicks = 60 * 60 * 30)
        {
            var m = new Match(Home(), Away(), seed, human: -1);
            var stats = new Dictionary<string, int>();
            var input = default(MatchInput);
            for (int i = 0; i < maxTicks && m.Phase != Phase.Final; i++)
            {
                m.Tick(input, 1.0 / 60);
                foreach (var e in m.Events) { string k = e.Kind + ":" + e.Text; stats[k] = stats.TryGetValue(k, out int n) ? n + 1 : 1; }
                m.Events.Clear();
            }
            return (m, stats);
        }

        [Test]
        public void FirstDownLine_IsMidfieldThenGoal()
        {
            Assert.AreEqual(50, ArcadeRules.FirstDownLine(20));
            Assert.AreEqual(100, ArcadeRules.FirstDownLine(50));
            Assert.AreEqual(100, ArcadeRules.FirstDownLine(73));
        }

        [Test]
        public void Touchdown_ScoresSixAndGivesTheTry()
        {
            var r = ArcadeRules.After(new AfterInput { Off = 0, End = PossEnd.TD });
            Assert.AreEqual(6, r.Score.H);
            Assert.AreEqual(NextKind.Conv, r.Next);
            Assert.AreEqual(0, r.NextSide);
            var c = ArcadeRules.After(new AfterInput { Off = 0, Conv = ConvType.Two, ConvGood = true, Score = r.Score });
            Assert.AreEqual(8, c.Score.H);
            Assert.AreEqual(NextKind.Drive, c.Next);
            Assert.AreEqual(1, c.NextSide);
            Assert.AreEqual(ArcadeRules.DriveStart, c.NextStart);
        }

        [Test]
        public void MercyRule_EndsTheGameAt28()
        {
            var r = ArcadeRules.After(new AfterInput { Off = 0, End = PossEnd.TD, Score = new Score { H = 22, A = 0 } });
            Assert.IsTrue(r.Final);
            Assert.AreEqual("mercy", r.Why);
        }

        [Test]
        public void Overtime_EndsWhenOnlyOneTeamScoresInRoundOne()
        {
            var (ot, side, start) = ArcadeRules.Overtime(0, new Score { H = 14, A = 14 });
            Assert.AreEqual(1, side);
            Assert.AreEqual(50, start);
            // away scores and converts, then home fails on downs
            var a = ArcadeRules.After(new AfterInput { Off = 1, Conv = ConvType.One, ConvGood = true, Score = new Score { H = 14, A = 21 }, Ot = ot });
            Assert.AreEqual(0, a.NextSide);
            var b = ArcadeRules.After(new AfterInput { Off = 0, End = PossEnd.Downs, Start = 50, Score = a.Score, Ot = a.Ot });
            Assert.IsTrue(b.Final);
        }

        [Test]
        public void CpuGame_PlaysToAFinal()
        {
            var (m, stats) = RunGame(12345);
            Assert.AreEqual(Phase.Final, m.Phase, "the game should end");
            int snaps = stats.TryGetValue("Snap:HIKE", out int s) ? s : 0;
            Assert.Greater(snaps, 12, "a game should have a fair number of plays");
            TestContext.WriteLine($"Final {m.Score.H}-{m.Score.A} ({m.WhyFinal}), snaps {snaps}");
            foreach (var kv in stats) TestContext.WriteLine($"{kv.Key} x{kv.Value}");
        }

        [Test]
        public void CpuGame_IsDeterministicForASeed()
        {
            var (a, _) = RunGame(777);
            var (b, _) = RunGame(777);
            Assert.AreEqual(a.Score.H, b.Score.H);
            Assert.AreEqual(a.Score.A, b.Score.A);
            Assert.AreEqual(a.Rng.State, b.Rng.State);
        }

        [Test]
        public void CpuGames_ProduceCatchesIncompletionsAndTackles()
        {
            var total = new Dictionary<string, int>();
            for (uint seed = 1; seed <= 4; seed++)
            {
                var (_, st) = RunGame(seed);
                foreach (var kv in st) total[kv.Key] = (total.TryGetValue(kv.Key, out int n) ? n : 0) + kv.Value;
            }
            int Count(string prefix) { int c = 0; foreach (var kv in total) if (kv.Key.StartsWith(prefix)) c += kv.Value; return c; }
            Assert.Greater(Count("Catch:"), 10, "passes get caught");
            Assert.Greater(Count("Big:INCOMPLETE") + Count("Big:BROKEN UP") + Count("Big:DROPPED!"), 3, "some passes fall incomplete");
            Assert.Greater(Count("Hit:"), 20, "ball carriers get tackled");
            foreach (var kv in total) TestContext.WriteLine($"{kv.Key} x{kv.Value}");
        }
    
        [Test]
        public void BoxScoreAddsUp()
        {
            var (m, ev) = RunGame(4242);
            Assert.AreEqual(Phase.Final, m.Phase);
            int att = 0, comp = 0, rec = 0, tgt = 0, pyd = 0, recyd = 0, ptd = 0, rectd = 0, ints = 0, dints = 0, car = 0, tkl = 0, sacks = 0, sacked = 0, rtd = 0, runs = 0;
            foreach (var kv in m.Stats.All)
            {
                var s = kv.Value;
                att += s.Att; comp += s.Comp; rec += s.Rec; tgt += s.Tgt; pyd += s.PassYd; recyd += s.RecYd; ptd += s.PassTd; rectd += s.RecTd;
                ints += s.Int; dints += s.DefInt; car += s.Car; tkl += s.Tkl; sacks += s.Sack; sacked += s.Sacked; rtd += s.RushTd;
                Assert.LessOrEqual(s.Comp, s.Att, kv.Key.Name + " completions");
                Assert.LessOrEqual(s.Rec, s.Tgt, kv.Key.Name + " catches");
            }
            int tds = 0; ev.TryGetValue("Score:TOUCHDOWN!", out tds);
            TestContext.WriteLine($"att {att} comp {comp} pyd {pyd} ptd {ptd} int {ints} car {car} rtd {rtd} tkl {tkl} sacks {sacks} TDs {tds}");
            Assert.Greater(att, 10, "passes thrown");
            Assert.AreEqual(comp, rec, "every completion has a catcher");
            Assert.AreEqual(pyd, recyd, "passing yards = receiving yards");
            Assert.AreEqual(ptd, rectd, "every TD pass has a TD catch");
            Assert.AreEqual(ints, dints, "every interception thrown is one caught");
            Assert.AreEqual(sacks, sacked);
            // the arcade game is pass-first: about four runs a game across both teams, and none at all in about one game in
            // fifty, so runs are counted over four games
            for (uint seed = 1; seed <= 3; seed++) foreach (var kv in RunGame(seed).Item1.Stats.All) runs += kv.Value.Car;
            Assert.GreaterOrEqual(runs + car, 4, "runs");
            // seed 4242 is a short game (about 16 passes): most catches and runs still end in a tackle
            Assert.GreaterOrEqual(tkl, comp + car - ptd - rtd - 4, "tackles");
            Assert.LessOrEqual(ptd + rtd, tds, "offensive TDs never exceed touchdowns scored");
        }
    }
}
