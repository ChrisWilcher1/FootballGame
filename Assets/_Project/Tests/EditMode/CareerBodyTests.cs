using System;
using System.Collections.Generic;
using FootballGame.Sim.Career;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Dec 21: create-a-player body types, height and weight, and the starting points.</summary>
    public class CareerBodyTests
    {
        static bool Carries(CareerPos p, Rating r) => Array.IndexOf(CareerRules.KeyRatings(p), r) >= 0;

        [Test]
        public void EveryBodyTypeIsFairAndOnlyTouchesItsPositionsRatings()
        {
            foreach (CareerPos pos in Enum.GetValues(typeof(CareerPos)))
            {
                var types = CareerBody.Types(pos);
                Assert.AreEqual(3, types.Length, pos.ToString());
                var (h0, h1) = CareerBody.HeightRange(pos); var (w0, w1) = CareerBody.WeightRange(pos);
                foreach (var t in types)
                {
                    int sum = 0;
                    foreach (var (r, by) in t.Mods) { Assert.IsTrue(Carries(pos, r), $"{pos} {t.Name}: {r}"); sum += by; }
                    Assert.AreEqual(0, sum, $"{pos} {t.Name}: gives as much as it takes");
                    Assert.That(t.Height, Is.InRange(h0, h1), $"{pos} {t.Name} height");
                    Assert.That(t.Weight, Is.InRange(w0, w1), $"{pos} {t.Name} weight");
                }
            }
        }

        [Test]
        public void HeightAndWeightFineTuneWithinLimits()
        {
            var p = new CreatedPlayer { Pos = CareerPos.RB };
            CareerBody.Pick(p, "POWER");
            Assert.AreEqual(3, CareerBody.Mod(p, Rating.STR));
            CareerBody.SetWeight(p, p.Weight + 16);
            Assert.AreEqual(5, CareerBody.Mod(p, Rating.STR), "16 lb heavier: +2 strength");
            Assert.AreEqual(-5, CareerBody.Mod(p, Rating.SPD), "and -2 speed");
            CareerBody.SetWeight(p, 999);
            Assert.AreEqual(CareerBody.WeightRange(CareerPos.RB).Max, p.Weight, "weight is clamped");
            Assert.AreEqual(5, CareerBody.Mod(p, Rating.STR), "fine-tuning never moves more than 2");
            Assert.AreEqual("6'0\"", CareerBody.HeightText(72));
        }

        [Test]
        public void StartingPointsFollowTheRules()
        {
            var p = new CreatedPlayer { Pos = CareerPos.WR };
            CareerBody.Pick(p, "DEEP");
            var greedy = new Dictionary<Rating, int> { { Rating.SPD, 9 }, { Rating.CTH, 9 }, { Rating.RTE, 9 } };
            var pts = CareerBody.StartPts(p, greedy);
            int spent = 0;
            foreach (var k in CareerRules.KeyRatings(p.Pos)) spent += pts[k] - CareerBody.Mod(p, k);
            Assert.AreEqual(CareerBody.CreatePoints, spent, "never more than the starting points");
            Assert.AreEqual(3 + CareerBody.CreateMax, pts[Rating.SPD], "+3 deep threat, then at most 5");

            var auto = CareerBody.AutoSpend(p);
            int n = 0; foreach (var v in auto.Values) { n += v; Assert.That(v, Is.InRange(1, CareerBody.CreateMax)); }
            Assert.AreEqual(CareerBody.CreatePoints, n);
            Assert.That(CareerBody.Overall(p, auto), Is.GreaterThan(CareerBody.Overall(p, null)));
        }

        [Test]
        public void ANewCareerStartsFromTheBuild()
        {
            var p = new CreatedPlayer { First = "Sam", Last = "Ortiz", Pos = CareerPos.DL, Number = 91 };
            CareerBody.Pick(p, "NOSE");
            var spend = new Dictionary<Rating, int> { { Rating.STR, 5 }, { Rating.BSH, 5 } };
            var save = CareerRules.NewCareer(p, CareerBody.StartPts(p, spend), 7u);
            Assert.AreEqual(78, CareerRules.RatingOf(save, Rating.STR), "70 +3 body +5 points");
            Assert.AreEqual(67, CareerRules.RatingOf(save, Rating.SPD), "run stoppers are slower");
            Assert.IsFalse(CareerRules.CanRaise(save, Rating.STR), "already at the local cap");

            // your roster spot carries your weight (heavier than a usual DL) and your ratings
            var t = CareerTeams.Build(save, 0, 1u);
            var me = CareerTeams.MySpot(save, t);
            Assert.AreEqual(78, me.Athlete.Ratings.Get(Rating.STR));
            Assert.That(me.Athlete.Weight, Is.GreaterThan(1.4));
            var (tall, wide) = CareerBody.Scale(p);
            Assert.That(tall, Is.InRange(1.0, 1.07)); Assert.That(wide, Is.InRange(1.0, 1.1));
        }

        [Test]
        public void PointsWaitWhenEveryRatingIsMaxed()
        {
            var save = CareerRules.NewCareer(new CreatedPlayer { Pos = CareerPos.QB }, null, 5u);
            save.Dev.Bank = 18;
            Assert.IsTrue(CareerRules.CanSpendAny(save));
            foreach (var p in save.Pts) p.Pts = CareerRules.Cap(save) - 70;
            Assert.IsFalse(CareerRules.CanSpendAny(save), "every rating at the cap: nothing to spend on");
            Assert.AreEqual(CareerRules.Tiers[1].Cap, CareerRules.NextCap(save), "moving up raises the max");
            save.Trust = 100;
            Assert.AreEqual(CareerRules.Tiers[1].Cap + CareerRules.CaptainBonus, CareerRules.NextCap(save));
            Assert.IsTrue(CareerRules.CanSpendAny(save), "becoming captain opens 3 more");
        }

        [Test]
        public void OldSavesWithoutABodyKeepTheirWeight()
        {
            var p = new CreatedPlayer { Pos = CareerPos.TE };   // Build "STD", no height or weight: a save from before Dec 21
            var save = CareerRules.NewCareer(p, null, 3u);
            var t = CareerTeams.Build(save, 0, 1u);
            var plain = CareerTeams.Build(save, 1, 1u);
            Assert.AreEqual(plain.Offense[CareerRules.Slot(CareerPos.TE)].Athlete.Weight, CareerTeams.MySpot(save, t).Athlete.Weight, 1e-9);
            CareerBody.Ensure(p);
            Assert.AreEqual("HYBRID", p.Build); Assert.AreEqual(77, p.Height);
        }
    }
}
