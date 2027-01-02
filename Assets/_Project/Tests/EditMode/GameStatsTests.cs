using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 18 (end-of-game stats screen): the team totals the box score shows add up. Points by period equal the
    /// final score, the time of possession covers the game clock, and the first downs and 3rd down tries are
    /// counted and sensible.
    /// </summary>
    public class GameStatsTests
    {
        [Test]
        public void TeamTotals_AddUp()
        {
            int firstDowns = 0;
            for (int g = 0; g < 4; g++)
            {
                var m = new Match(League.Build(g, (uint)(g * 7 + 1)), League.Build(g + 4, (uint)(g * 13 + 5)), (uint)(1000 + g * 77), human: -1);
                for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) m.Tick(default, 1.0 / 60);
                Assert.AreEqual(Phase.Final, m.Phase, "game finished");
                double top = 0;
                for (int s = 0; s < 2; s++)
                {
                    var t = m.Totals[s];
                    Assert.AreEqual(m.Score[s], t.Pts[0] + t.Pts[1] + t.Pts[2], $"game {g} side {s}: points by period add up to the score");
                    Assert.LessOrEqual(t.ThirdConv, t.ThirdAtt); Assert.LessOrEqual(t.FourthConv, t.FourthAtt);
                    Assert.Greater(t.Plays, 3, "plays counted");
                    top += t.Top; firstDowns += t.FirstDowns;
                    TestContext.WriteLine($"game {g} side {s}: {t.Pts[0]}+{t.Pts[1]}+{t.Pts[2]}={m.Score[s]}  1D {t.FirstDowns}  3rd {t.ThirdConv}-{t.ThirdAtt}  4th {t.FourthConv}-{t.FourthAtt}  plays {t.Plays}  TOP {t.Top:F0}s");
                }
                int tds = 0;
                foreach (var l in m.Stats.All) tds += l.Value.Tds;
                Assert.GreaterOrEqual(m.Totals[0].FirstDowns + m.Totals[1].FirstDowns, tds, "a touchdown from scrimmage is a first down too");
                Assert.That(top, Is.InRange(m.PeriodSec * 2 * 0.95, m.PeriodSec * 2 + 0.5), "possession time covers both halves");
            }
            // over the four games: about one game in fifty has none besides its touchdowns
            Assert.Greater(firstDowns, 3, "first downs counted");
        }
    }
}
