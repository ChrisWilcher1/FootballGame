using System;
using System.Collections;
using System.Collections.Generic;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 26: the CPU opponent's level. The three levels played the same for weeks before anybody measured it, so the
    /// first test here plays them. Chris, Dec 25: "smarter only": ratings, speed and odds are the same at every level.
    /// </summary>
    public class DifficultyTests
    {
        const double Dt = 1.0 / 60;
        static readonly Difficulty[] All = { Difficulty.Rookie, Difficulty.Pro, Difficulty.AllPro };

        static Match New(int i, Difficulty d, bool versus = false)
        {
            uint seed = (uint)(41000 + i * 101); int home = i % 10, away = (home + 1 + i / 10 % 9) % 10;
            return new Match(League.Build(home, seed), League.Build(away, seed + 5), seed, d, 0, versus);
        }

        /// <summary>Plays to the end with the CPU moving the person's players; the person's calls come from their own dice.</summary>
        static void Finish(Match m, int seed, Func<Random, string> call = null, Action<Match> snapped = null)
        {
            var r = new Random(seed); var was = Phase.PlayCall;
            for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) m.ChooseOffense(call != null ? call(r) : PlayCaller.CpuCall(m.CallSit(), OffScheme.Balanced, r.NextDouble()));
                if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[r.Next(DefenseCalls.Calls.Length)].Id);
                m.Tick(new MatchInput { Snap = true, Auto = true }, Dt); m.Events.Clear();
                if (m.Phase == Phase.Live && was != Phase.Live) snapped?.Invoke(m);
                was = m.Phase;
            }
        }

        [UnityTest, Timeout(5400000)]
        public IEnumerator HarderLevelsAreHarder()
        {
            const int games = 120;
            var margin = new double[3];
            for (int i = 0; i < games; i++)
            {
                foreach (var d in All) { var m = New(i, d); Finish(m, i); margin[(int)d] += (m.Score.H - m.Score.A) / (double)games; }
                if (i % 4 == 0) yield return null;
            }
            string s = $"your average margin over {games} games: Rookie {margin[0]:+0.0;-0.0}, Pro {margin[1]:+0.0;-0.0}, All-Pro {margin[2]:+0.0;-0.0}";
            TestContext.WriteLine(s);
            Assert.Greater(margin[0], margin[1] + 2, "Rookie is clearly easier than Pro. " + s);
            Assert.Greater(margin[1], margin[2] + 1, "All-Pro is harder than Pro. " + s);
            Assert.Greater(margin[0], margin[2] + 6, "Rookie and All-Pro are far apart. " + s);
        }

        [Test]
        public void ProChangesNothing() => Assert.AreEqual(DifficultyTuning.Even, new AttributeConfig().Pro);

        [Test]
        public void NoLevelTouchesRatingsSpeedOrOdds()
        {
            var team = League.Build(1, 5); var cpu = new AttrContext { Cpu = true };
            foreach (var d in All)
            {
                var a = new AttributeModel { Difficulty = d };
                foreach (var spots in new[] { team.Offense, team.Defense })
                    foreach (var s in spots)
                    {
                        var p = s.Athlete; var q = team.Defense[0].Athlete;
                        foreach (Rating k in Enum.GetValues(typeof(Rating))) Assert.AreEqual(a.Eff(p, k), a.Eff(p, k, cpu), $"{d} {k}");
                        Assert.AreEqual(a.TopSpeed(p), a.TopSpeed(p, cpu)); Assert.AreEqual(a.Accel(p), a.Accel(p, cpu));
                        Assert.AreEqual(a.CatchChance(p, AttributeModel.CatchMode.Normal, false, q), a.CatchChance(p, AttributeModel.CatchMode.Normal, false, q, cpu));
                        Assert.AreEqual(a.InterceptionChance(p, AttributeModel.CatchMode.Normal), a.InterceptionChance(p, AttributeModel.CatchMode.Normal, 1, cpu));
                        Assert.AreEqual(a.ThrowError(p, 15, AttributeModel.ThrowType.Touch, 0.5, 1), a.ThrowError(p, 15, AttributeModel.ThrowType.Touch, 0.5, 1, cpu));
                        Assert.AreEqual(a.FumbleMult(p), a.FumbleMult(p, cpu));
                    }
            }
        }

        /// <summary>Two people, or the CPU against itself: the level on the title screen makes no difference.</summary>
        [TestCase(true), TestCase(false)]
        public void OnlyTheCpuOpponentHasALevel(bool versus)
        {
            var end = new List<string>();
            foreach (var d in All)
            {
                var m = versus ? New(3, d, true) : new Match(League.Build(2, 9), League.Build(6, 14), 77, d, -1);
                double sum = 0; var r = new Random(5);
                for (int t = 0; t < 60 * 90; t++)
                {
                    if (versus && m.Phase == Phase.PlayCall) { m.ChooseOffense(Playbook.Plays[r.Next(Playbook.Plays.Length)].Id); m.ChooseDefense(DefenseCalls.Calls[r.Next(DefenseCalls.Calls.Length)].Id); }
                    m.Tick(new MatchInput { Snap = true, Auto = true }, Dt); m.Events.Clear();
                    foreach (var p in m.All) sum += p.B.X * 3 + p.B.Z;
                }
                end.Add($"{sum:R} {m.Score.H}-{m.Score.A} {m.Los:R}");
            }
            Assert.AreEqual(end[1], end[0]); Assert.AreEqual(end[1], end[2]);
        }

        /// <summary>Call nothing but deep shots and an All-Pro defense plays more man against them; Rookie and Pro don't notice.</summary>
        [Test]
        public void AllProLeansAgainstAHabit()
        {
            var deep = new List<string>(); foreach (var p in Playbook.Plays) if (p.Cat == PlayCat.Deep) deep.Add(p.Id);
            double Man(double adapt)
            {
                int man = 0, n = 0;
                for (int i = 0; i < 8; i++)
                {
                    var m = New(i, Difficulty.Pro); m.Attr.Config.Pro.Adapt = adapt;
                    Finish(m, i, r => deep[r.Next(deep.Count)], x => { if (x.OffHuman && x.Kick == KickKind.None) { n++; if (x.Call.Cat == "MAN") man++; } });
                }
                return (double)man / n;
            }
            Assert.AreEqual(0, new AttributeConfig().Rookie.Adapt); Assert.Greater(new AttributeConfig().AllPro.Adapt, 0);
            double plain = Man(0), leaning = Man(new AttributeConfig().AllPro.Adapt);
            Assert.Greater(leaning, plain * 1.3, $"man coverage {plain:P0} without the memory, {leaning:P0} with it");
        }
    }
}
