using System.Linq;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>The career story layer (Dec 15): cast, arcs, week card, combine and draft, awards, abilities, reveals.</summary>
    public class CareerStoryTests
    {
        static CareerSave New(CareerPos pos = CareerPos.WR, uint seed = 77) =>
            CareerRules.NewCareer(new CreatedPlayer { First = "Sam", Last = "Reed", Number = 81, Pos = pos }, null, seed);
        static StatLine Great => new StatLine { Tgt = 8, Rec = 7, RecYd = 120, RecTd = 2 };

        [Test]
        public void CastIsNamedAndChangesWithTheClub()
        {
            var s = New();
            var cast = CareerStory.Cast(s);
            Assert.AreEqual(4, cast.Count, "coach, position coach, rival, reporter; the agent comes later");
            Assert.IsNull(CareerStory.Get(s, "agent"));
            Assert.AreEqual(cast.Count, cast.Select(m => m.Last).Distinct().Count(), "no shared last names");
            Assert.IsTrue(cast.All(m => m.Last != "Reed"));
            string coach = CareerStory.Get(s, "coach").Name;
            Assert.AreEqual(coach, CareerStory.Cast(s).First(m => m.Role == "coach").Name, "stable while you stay");
            while (CareerRules.Next(s) != null) CareerRules.RecordGame(s, 35, 7, Great, 4);
            CareerRules.NextSeason(s);
            Assert.AreNotEqual(coach, CareerStory.Get(s, "coach").Name, "a new club, a new coach");
            s.TierNo = 2; s.League = CareerRules.NewLeague(2, s.Season, s.Seed); CareerStory.Cast(s);
            Assert.IsNotNull(CareerStory.Get(s, "agent"), "an agent from the National Series up");
        }

        [Test]
        public void WomenAreReportersOnly()
        {
            // Chris, Dec 21: women as the beat reporter 40% of the time, not as coaches or teammates.
            int women = 0; const int careers = 400;
            for (uint seed = 1; seed <= careers; seed++)
            {
                var s = New(CareerPos.QB, seed);
                s.TierNo = 2; s.League = CareerRules.NewLeague(2, s.Season, s.Seed);
                foreach (var m in CareerStory.Cast(s))
                {
                    Assert.AreEqual(m.Woman, CareerStory.WomenFirsts.Contains(m.First), m.Role + " " + m.Name + ": the name matches the face");
                    if (m.Role == "reporter") women += m.Woman ? 1 : 0;
                    else Assert.IsFalse(m.Woman, m.Role + " is a man");
                }
            }
            TestContext.WriteLine($"reporter: {women * 100 / careers}% women");
            Assert.That(women, Is.InRange(careers * (CareerStory.WomanOdds - 8) / 100, careers * (CareerStory.WomanOdds + 8) / 100));
        }

        [Test]
        public void OldSavesKeepTheirFaces()
        {
            Assert.IsTrue(new CastMember { Role = "poscoach", First = "Tasha" }.Woman, "a save from before Gender existed goes by the name");
            Assert.IsFalse(new CastMember { Role = "poscoach", First = "Hank" }.Woman);
            Assert.IsTrue(new CastMember { Role = "poscoach", First = "Hank", Gender = 2 }.Woman);
            var save = New(CareerPos.QB, 9);
            var pc = CareerStory.Get(save, "poscoach"); pc.First = "Tasha"; pc.Gender = 0; pc.Mood = 4;
            CareerStory.Cast(save);
            Assert.IsFalse(CareerStory.Get(save, "poscoach").Woman, "an old save's woman coach gets a new name");
            Assert.AreEqual(4, CareerStory.Get(save, "poscoach").Mood, "and keeps how they feel about you");
        }

        [Test]
        public void EachTierHasAnArcAndChoicesAreRemembered()
        {
            var s = New();
            CareerRules.RecordGame(s, 28, 7, Great, 2);
            Assert.AreEqual("arc_local_0", s.Story.Id, "the walk-on story opens the career");
            Assert.AreEqual("rival", s.Story.Who);
            int mood = CareerStory.Get(s, "rival").Mood;
            CareerRise.ApplyStory(s, 0);
            Assert.Greater(CareerStory.Get(s, "rival").Mood, mood);
            Assert.IsTrue(CareerStory.Remembers(s, "arc_local_0:A"));
            var ids = new System.Collections.Generic.List<string>();
            while (CareerRules.Next(s) != null) { CareerRules.RecordGame(s, 28, 7, Great, 2); if (s.HasStory) { ids.Add(s.Story.Id); CareerRise.ApplyStory(s, 0); } }
            Assert.Contains("arc_local_1", ids, "the depth chart decision");
            Assert.Contains("arc_local_2", ids);
            Assert.IsTrue(CareerStory.Remembers(s, "won_job"));
            foreach (int tier in new[] { 1, 2, 3 })
            {
                var t = New(CareerPos.CB, (uint)(90 + tier));
                t.TierNo = tier; t.League = CareerRules.NewLeague(tier, 2, t.Seed); t.Trust = 85;
                CareerRules.RecordGame(t, 21, 14, new StatLine { Tkl = 5, Pbu = 2 }, 1);
                StringAssert.StartsWith("arc_", t.Story.Id, "tier " + tier + " opens with its arc");
                Assert.IsFalse(string.IsNullOrEmpty(t.Story.Who));
            }
        }

        [Test]
        public void WeekCardHasOpponentStarAndAGoalWithAReward()
        {
            var s = New();
            var c = CareerStory.Week(s);
            Assert.IsNotNull(c);
            Assert.IsFalse(string.IsNullOrEmpty(c.StarName));
            Assert.AreEqual("CB", c.StarPos, "a receiver faces their corner");
            Assert.IsNotNull(c.Goal);
            Assert.AreNotEqual(CareerRules.ChallengeFor(s.Player.Pos, s.Games).Id, c.Goal.Id.Replace("week_", ""), "a different goal from the game challenge");
            // the star really lines up across from you
            var ng = CareerRules.Next(s);
            var opp = CareerTeams.Build(s, ng.Opp, 5);
            Assert.AreEqual(c.StarName, opp.Defense[(int)DefRole.CBX].Name);
            int trust = s.Trust, fans = s.Fans;
            var o = CareerRules.RecordGame(s, 28, 7, new StatLine { Tgt = 12, Rec = 10, RecYd = 160, RecTd = 2 }, 0);
            Assert.IsTrue(o.GoalMet);
            Assert.AreEqual(c.Reward, o.GoalReward);
        }

        [Test]
        public void FortyTimesAreRealistic()
        {
            var s = New();
            double slow = CareerStory.FortyTime(s, 0.5);
            Assert.That(slow, Is.InRange(4.85, 5.15), "SPD 70");
            s.Pts.First(p => p.Rating == Rating.SPD).Pts = 29; s.Pts.First(p => p.Rating == Rating.ACL).Pts = 29;
            double fast = CareerStory.FortyTime(s, 0.5);
            Assert.That(fast, Is.InRange(4.22, 4.38), "SPD 99 runs about 4.3");
            Assert.Less(CareerStory.FortyTime(s, 1), CareerStory.FortyTime(s, 0) + 0.001);
            var dl = New(CareerPos.DL);
            Assert.Greater(CareerStory.FortyTime(dl, 0.5), slow - 0.01);
        }

        [Test]
        public void BetterCombineGoesHigherInTheDraft()
        {
            var a = New(); a.History.Add(new SeasonSummary { Grade = 80 });
            var b = New(); b.History.Add(new SeasonSummary { Grade = 80 });
            CareerStory.RunCombine(a, 1, 1, 1); CareerStory.RunCombine(b, 0, 0, 0);
            var da = CareerStory.RunDraft(a); var db = CareerStory.RunDraft(b);
            Assert.Less(da.Overall, db.Overall);
            Assert.AreEqual(a.Offers[0], da.Team);
        }

        [Test]
        public void AwardsAreGivenAndFeedTheHallOfFame()
        {
            var s = New();
            int before = CareerRise.Legacy(s);
            GameOutcome last = null;
            while (CareerRules.Next(s) != null) last = CareerRules.RecordGame(s, 35, 7, Great, 4);
            Assert.IsTrue(s.Awards.Any(a => a.Id == "pow"), "Player of the Week");
            Assert.IsTrue(s.Awards.Any(a => a.Id == "all_league"));
            Assert.IsTrue(s.Awards.Any(a => a.Id == "mvp"));
            Assert.IsTrue(last.Awards.Count >= 2, "season awards come with the last game");
            Assert.Greater(CareerStory.AwardLegacy(s), 0);
            Assert.Greater(CareerRise.Legacy(s), before);
        }

        [Test]
        public void AbilitiesUnlockAtMarksOneActiveAndBoostInGames()
        {
            var s = New();
            Assert.AreEqual(0, CareerStory.NewUnlocks(s).Count);
            var first = CareerStory.Abilities(s.Player.Pos)[0];
            s.TierNo = 1; s.Dev.Bank = 30; s.Pts.First(p => p.Rating == first.Needs).Pts = first.At - 71;
            Assert.IsFalse(CareerStory.Unlocked(s, first));
            Assert.IsTrue(CareerRules.Raise(s, first.Needs));
            var reveal = CareerStory.NewUnlocks(s);
            Assert.AreEqual(1, reveal.Count, "the reveal shows it once");
            Assert.AreEqual(0, CareerStory.NewUnlocks(s).Count);
            Assert.AreEqual(first.Id, s.Ability, "the first unlock becomes active");
            var t = CareerTeams.Build(s, 0, 9);
            var me = CareerTeams.MySpot(s, t);
            Assert.AreEqual(first.At + first.By, (int)me.Athlete.Ratings.Get(first.Boosts[0]).Value);
            Assert.IsFalse(CareerStory.SetActive(s, CareerStory.Abilities(s.Player.Pos)[2].Id), "locked ones can't be picked");
        }

        [Test]
        public void V2SavesUpgradeToTheStoryLayer()
        {
            var s = New();
            CareerRules.RecordGame(s, 28, 7, Great, 2);
            s.V = 2; s.Cast = null; s.Memory = null; s.Awards = null; s.Unlocked = null; s.Combine = null; s.Draft = null; s.ArcKey = null; s.Ability = null;
            Assert.IsTrue(CareerRules.Upgrade(s));
            Assert.AreEqual(CareerRules.Version, s.V);
            Assert.AreEqual(4, s.Cast.Count);
            Assert.IsNotNull(s.Awards); Assert.IsNotNull(s.Combine);
            CareerRules.RecordGame(s, 28, 7, Great, 2);
            Assert.AreNotEqual("arc_local_0", s.Story.Id, "an old save doesn't restart the arc from the top");
        }
    }
}
