using System;
using System.Linq;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Dec 29: an overall counts what wins games, and five ratings are split off without changing any play.</summary>
    public class OverallTests
    {
        static readonly PositionGroup[] Groups = ((PositionGroup[])Enum.GetValues(typeof(PositionGroup))).Where(g => g != PositionGroup.K).ToArray();
        static readonly (Rating New, Rating Old)[] Split =
            { (Rating.SAC, Rating.ACC), (Rating.MAC, Rating.ACC), (Rating.DAC, Rating.ACC), (Rating.TOR, Rating.AGI), (Rating.CIT, Rating.CTH) };

        static PlayerRatings All(double v)
        {
            var r = new PlayerRatings();
            foreach (Rating k in Enum.GetValues(typeof(Rating))) if (k <= Rating.CMP) r.Set(k, v);
            return r;
        }

        [Test]
        public void EveryPositionsWeightsAddToAHundred()
        {
            foreach (var g in Groups)
            {
                var w = RosterFactory.OverallWeights(g);
                Assert.AreEqual(100, w.Sum(x => x.Percent), g.ToString());
                Assert.IsTrue(w.All(x => x.Percent > 0), g.ToString());
                Assert.AreEqual(w.Length, w.Select(x => x.Rating).Distinct().Count(), g.ToString());
                CollectionAssert.AllItemsAreUnique(RosterFactory.KeyRatings(g));
            }
        }

        [Test]
        public void OnlyTheRatingsOnTheListMoveAnOverall()
        {
            foreach (var g in Groups)
            {
                int start = RosterFactory.PositionOverall(All(70), g); var keys = RosterFactory.KeyRatings(g);
                foreach (Rating k in Enum.GetValues(typeof(Rating)))
                {
                    if (k > Rating.CMP) continue;
                    int now = RosterFactory.PositionOverall(All(70).Set(k, 99), g);
                    if (keys.Contains(k)) Assert.Greater(now, start, $"{g} {k}"); else Assert.AreEqual(start, now, $"{g} {k}");
                }
            }
        }

        [Test]
        public void ASplitOffRatingStartsAtTheOneThatDecidedThePlay()
        {
            var model = new AttributeModel();
            foreach (var spot in League.Build(2, 0).Offense.Concat(League.Build(5, 0).Defense))
                foreach (double tired in new[] { 1.0, 0.4 })
                    foreach (bool hurt in new[] { false, true })
                    {
                        var a = new Athlete { Ratings = spot.Athlete.Ratings.Clone(), Fatigue = tired, Injured = hurt };
                        foreach (var (n, o) in Split) { Assert.IsFalse(a.Ratings.Has(n)); Assert.AreEqual(model.Eff(a, o), model.Eff(a, n), $"{spot.Group} {n}"); }
                        foreach (double d in new[] { 0.0, 4, 10, 13.7, 18, 22.2, 28, 60 }) Assert.AreEqual(model.Eff(a, Rating.ACC), model.Accuracy(a, d), $"{spot.Group} {d}");
                    }
        }

        [Test]
        public void ADeepPasserAndAShortPasserDiffer()
        {
            var model = new AttributeModel();
            var deep = new Athlete { Ratings = All(70).Set(Rating.DAC, 95).Set(Rating.SAC, 55) };
            var even = new Athlete { Ratings = All(70) };
            Assert.Less(model.ThrowError(deep, 35, AttributeModel.ThrowType.Touch, 0, 0), model.ThrowError(even, 35, AttributeModel.ThrowType.Touch, 0, 0));
            Assert.Greater(model.ThrowError(deep, 6, AttributeModel.ThrowType.Touch, 0, 0), model.ThrowError(even, 6, AttributeModel.ThrowType.Touch, 0, 0));
            Assert.AreEqual(model.ThrowError(even, 18, AttributeModel.ThrowType.Touch, 0, 0), model.ThrowError(deep, 18, AttributeModel.ThrowType.Touch, 0, 0));
        }
    }
}
