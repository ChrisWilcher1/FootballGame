using System.Linq;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>The "Rise" career fixes: trust and role that never reset, story moments, offers, Hall of Fame, daily challenge.</summary>
    public class CareerRiseTests
    {
        static CareerSave New(CareerPos pos = CareerPos.WR, uint seed = 21) =>
            CareerRules.NewCareer(new CreatedPlayer { First = "Sam", Last = "Reed", Number = 81, Pos = pos }, null, seed);
        static StatLine Great => new StatLine { Tgt = 8, Rec = 7, RecYd = 120, RecTd = 2 };
        static StatLine Poor => new StatLine { Tgt = 6, Rec = 1, RecYd = 4, Drop = 2 };

        [Test]
        public void TrustIsEarnedInGamesAndRoleFollows()
        {
            var s = New();
            Assert.AreEqual("ROTATION", CareerRise.Role(s.Trust));
            Assert.AreEqual(2, CareerRise.FeaturedCount(s));
            var o = CareerRules.RecordGame(s, 28, 7, Great, 3);
            Assert.Greater(o.TrustDelta, 0);
            Assert.AreEqual(s.Trust, o.Trust);
            while (CareerRules.Next(s) != null && s.Trust < 55) CareerRules.RecordGame(s, 28, 7, Great, 3);
            Assert.AreEqual("STARTER", CareerRise.Role(s.Trust));
            Assert.AreEqual(3, CareerRise.FeaturedCount(s));
            int before = s.Trust;
            CareerRules.RecordGame(s, 7, 28, Poor);
            Assert.Less(s.Trust, before, "a bad game costs trust");
            Assert.That(CareerRise.TrustDelta(20, false, false, 0), Is.EqualTo(-6), "one game can't sink you");
        }

        [Test]
        public void NothingImportantResetsBetweenSeasons()
        {
            var s = New();
            while (CareerRules.Next(s) != null) CareerRules.RecordGame(s, 35, 7, Great, 4);
            int trust = s.Trust, fans = s.Fans;
            Assert.IsTrue(s.History.Last().Promoted);
            CareerRules.NextSeason(s);
            Assert.AreEqual(trust, s.Trust); Assert.AreEqual(fans, s.Fans);
            Assert.AreEqual(1, s.TierNo);
        }

        [Test]
        public void PromotionBringsOffersAndYouPickWhereToSign()
        {
            var s = New();
            while (CareerRules.Next(s) != null) CareerRules.RecordGame(s, 35, 7, Great, 4);
            Assert.That(s.Offers.Count, Is.InRange(2, 3), "a champion with a great grade gets several offers");
            Assert.AreEqual(s.Offers.Count, s.Offers.Distinct().Count());
            int pick = s.Offers.Last();
            string name = CareerRise.OfferClub(s, pick).name;
            Assert.IsTrue(CareerRise.ChooseOffer(s, pick));
            Assert.IsFalse(CareerRise.ChooseOffer(s, 99));
            CareerRules.NextSeason(s);
            Assert.AreEqual(name, s.League.Teams[0].Name, "you play for the club you picked");
            Assert.IsTrue(s.League.Teams[0].Me);
            Assert.AreEqual(8, s.League.Teams.Select(t => t.Name).Distinct().Count());
            Assert.AreEqual(0, s.Offers.Count);
        }

        [Test]
        public void TheProsComeThroughTheCombineAndTheDraft()
        {
            var s = New();
            s.TierNo = 2; s.League = CareerRules.NewLeague(2, 3, s.Seed);
            while (CareerRules.Next(s) != null) CareerRules.RecordGame(s, 35, 7, Great, 4);
            Assert.IsTrue(s.History.Last().Promoted);
            Assert.IsTrue(s.CombineDue, "no offer list before the pros: the combine and draft night instead");
            Assert.AreEqual(0, s.Offers.Count);
            var c = CareerStory.RunCombine(s, 0.9, 0.8, 0.7);
            Assert.That(c.Forty, Is.InRange(4.22, 5.4));
            var d = CareerStory.RunDraft(s);
            Assert.That(d.Team, Is.InRange(0, League.Teams.Length - 1));
            Assert.That(d.Round, Is.InRange(1, 2));
            Assert.IsFalse(s.CombineDue);
            CareerRules.NextSeason(s);
            Assert.AreEqual(3, s.TierNo);
            Assert.AreEqual(d.Team, s.ProTeam, "you play for the team that drafted you");
            Assert.AreEqual(d.Team, s.League.Teams[0].LeagueTeam);
        }

        [Test]
        public void StoryMomentsAreShortChoicesWithEffects()
        {
            var s = New();
            var o = CareerRules.RecordGame(s, 28, 7, Great, 2);
            Assert.IsTrue(s.HasStory);
            Assert.IsFalse(string.IsNullOrEmpty(s.Story.Text));
            Assert.IsFalse(string.IsNullOrEmpty(s.Story.AEffect)); Assert.IsFalse(string.IsNullOrEmpty(s.Story.BEffect));
            int trust = s.Trust, fans = s.Fans, bank = s.Dev.Bank;
            var b = s.Story;
            Assert.AreEqual(b.AEffect, CareerRise.ApplyStory(s, 0));
            Assert.AreEqual(trust + b.ATrust, s.Trust); Assert.AreEqual(fans + b.AFans, s.Fans); Assert.AreEqual(bank + b.ADev, s.Dev.Bank);
            Assert.IsFalse(s.HasStory);
            Assert.IsNull(CareerRise.ApplyStory(s, 1), "answered once");
            CareerRules.RecordGame(s, 7, 28, Poor);
            Assert.IsTrue(s.HasStory);
            trust = s.Trust;
            Assert.AreEqual("SKIPPED", CareerRise.ApplyStory(s, -1));
            Assert.AreEqual(trust, s.Trust, "skipping changes nothing");
        }

        [Test]
        public void HallOfFameMeterFills()
        {
            var s = New();
            Assert.AreEqual(0, CareerRise.Legacy(s));
            for (int season = 0; season < 6; season++)
            {
                while (CareerRules.Next(s) != null) CareerRules.RecordGame(s, 35, 7, Great, 4);
                CareerRules.NextSeason(s);
            }
            int lg = CareerRise.Legacy(s);
            TestContext.WriteLine($"legacy after 6 title seasons: {lg}, tier {s.TierNo}");
            Assert.Greater(lg, 40);
            Assert.LessOrEqual(lg, CareerRise.HallOfFame);
        }

        [Test]
        public void DailyChallengeIsGentle()
        {
            var d = CareerRise.DailyFor(20261210, CareerPos.WR);
            Assert.AreEqual(d.Text, CareerRise.DailyFor(20261210, CareerPos.WR).Text, "the same all day");
            var full = CareerRules.Challenges(CareerPos.WR).First(c => c.Stat == d.Stat);
            Assert.LessOrEqual(d.Min, full.Min, "easier than the game challenge");
            var s = New();
            var met = new StatLine { Tgt = 9, Rec = 9, RecYd = 150, RecTd = 2 };
            var o = CareerRules.RecordGame(s, 21, 14, met, 0, 20261210);
            Assert.IsTrue(o.DailyMet);
            o = CareerRules.RecordGame(s, 21, 14, met, 0, 20261210);
            Assert.IsFalse(o.DailyMet, "once a day");
            o = CareerRules.RecordGame(s, 21, 14, met, 0, 20261211);
            Assert.IsTrue(o.DailyMet, "a new day");
            Assert.AreEqual(2, s.Dailies);
        }

        [Test]
        public void OldSavesUpgrade()
        {
            var s = New();
            var json = JsonUtility.ToJson(s).Replace("\"V\":" + CareerRules.Version, "\"V\":1");
            var back = JsonUtility.FromJson<CareerSave>(json);
            Assert.IsTrue(CareerRules.Upgrade(back));
            Assert.AreEqual(CareerRules.Version, back.V);
            Assert.AreEqual(40, back.Trust);
            Assert.IsFalse(back.HasStory);
        }
    }
}
