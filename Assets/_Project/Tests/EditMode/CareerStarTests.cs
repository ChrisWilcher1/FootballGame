using System;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>"Your unit, starring you": featured plays, big plays and how your own play drives development.</summary>
    public class CareerStarTests
    {
        [Test]
        public void EveryPositionHasRealFeaturedPlays()
        {
            foreach (CareerPos pos in Enum.GetValues(typeof(CareerPos)))
            {
                var f = CareerStar.For(pos);
                Assert.That(f.Length, Is.InRange(2, 3), pos.ToString());
                foreach (var p in f)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(p.Why));
                    if (CareerRules.IsDefense(pos)) Assert.AreEqual(p.Id, DefenseCalls.ById(p.Id).Id, $"{pos}: {p.Id} is a defense call");
                    else Assert.AreEqual(p.Id, Playbook.ById(p.Id).Id, $"{pos}: {p.Id} is a play");
                }
            }
        }

        [Test]
        public void BigPlaysAreSpotted()
        {
            var before = new StatLine { Rec = 2, RecYd = 15 };
            Assert.AreEqual((1, "24-YARD CATCH"), CareerStar.BigPlay(CareerPos.WR, before, new StatLine { Rec = 3, RecYd = 39 }));
            Assert.AreEqual(0, CareerStar.BigPlay(CareerPos.WR, before, new StatLine { Rec = 3, RecYd = 27 }).pts, "a 12-yard catch is routine");
            Assert.AreEqual("TOUCHDOWN", CareerStar.BigPlay(CareerPos.RB, new StatLine(), new StatLine { RushYd = 30, RushTd = 1 }).label, "a touchdown beats the yardage");
            Assert.AreEqual("TOUCHDOWN PASS", CareerStar.BigPlay(CareerPos.QB, new StatLine(), new StatLine { PassYd = 8, PassTd = 1 }).label);
            Assert.AreEqual("SACK", CareerStar.BigPlay(CareerPos.DL, new StatLine(), new StatLine { Tkl = 1, Sack = 1, Tfl = 1 }).label);
            Assert.AreEqual("INTERCEPTION", CareerStar.BigPlay(CareerPos.CB, new StatLine(), new StatLine { DefInt = 1 }).label);
            Assert.AreEqual(0, CareerStar.BigPlay(CareerPos.LB, new StatLine { Tkl = 3 }, new StatLine { Tkl = 4 }).pts, "a routine tackle");
        }

        [Test]
        public void YourPlayDrivesDevelopment()
        {
            Assert.AreEqual(7, CareerRules.DevForGame(92, true, true), "no big plays: as before");
            Assert.AreEqual(10, CareerRules.DevForGame(92, true, true, 3));
            Assert.AreEqual(11, CareerRules.DevForGame(92, true, true, 9), "big plays are capped");
            // the win is the smallest part: a great losing game is worth more than a quiet win
            Assert.Greater(CareerRules.DevForGame(90, false, false, 2), CareerRules.DevForGame(70, true, false, 0));

            var s = CareerRules.NewCareer(new CreatedPlayer { Pos = CareerPos.WR }, null, 77);
            int bank = s.Dev.Bank;
            var o = CareerRules.RecordGame(s, 21, 14, new StatLine { Tgt = 6, Rec = 5, RecYd = 88, RecTd = 1 }, 6);
            Assert.AreEqual(CareerStar.BigPlayCap, o.BigPlays);
            Assert.AreEqual(bank + o.DevPoints, s.Dev.Bank);
            Assert.AreEqual(CareerRules.DevForGame(o.Grade, true, o.Met, CareerStar.BigPlayCap), o.DevPoints);
        }
    }
}
