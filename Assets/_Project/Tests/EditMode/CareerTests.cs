using System.Collections.Generic;
using System.Linq;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>Career rules (Sim/Career), the same checks the JS game's career tests made, plus the save round trip.</summary>
    public class CareerTests
    {
        static readonly CreatedPlayer Me = new CreatedPlayer { First = "Chris", Last = "W", Number = 12, Pos = CareerPos.RB };
        static readonly Dictionary<Rating, int> Pts = new Dictionary<Rating, int>
            { { Rating.SPD, 5 }, { Rating.ACL, 5 }, { Rating.AGI, 5 }, { Rating.STR, 5 }, { Rating.CAR, 5 }, { Rating.BTK, 5 }, { Rating.VIS, 5 }, { Rating.AWR, 5 } };
        static StatLine Good => new StatLine { Car = 14, RushYd = 95, RushTd = 1, Tgt = 3, Rec = 3, RecYd = 30 };
        static StatLine Bad => new StatLine { Car = 10, RushYd = 18, Fum = 2 };

        static GameOutcome Season(CareerSave s, System.Func<int, bool> winIf = null, System.Func<StatLine> stats = null)
        {
            GameOutcome o = null; int n = 0;
            while (CareerRules.Next(s) != null)
            {
                bool w = winIf == null || winIf(n++);
                o = CareerRules.RecordGame(s, w ? 21 : 7, w ? 7 : 21, (stats ?? (() => Good))());
            }
            return o;
        }

        [Test]
        public void FourTiersWithRisingCapsAndStrongerLeagues()
        {
            CollectionAssert.AreEqual(new[] { "LOCAL", "REGIONAL", "NATIONAL", "PRO" }, CareerRules.Tiers.Select(t => t.Id).ToArray());
            for (int i = 1; i < 4; i++) { Assert.Greater(CareerRules.Tiers[i].Cap, CareerRules.Tiers[i - 1].Cap); Assert.Greater(CareerRules.Tiers[i].Str, CareerRules.Tiers[i - 1].Str); }
            Assert.AreEqual(99, CareerRules.Tiers[3].Cap);
        }

        [Test]
        public void RoundRobinEveryoneMeetsOnce()
        {
            var L = CareerRules.NewLeague(0, 1, 5);
            Assert.AreEqual(8, L.Teams.Count); Assert.AreEqual(7, L.Weeks.Count);
            var met = new HashSet<string>();
            foreach (var w in L.Weeks)
            {
                var seen = new HashSet<int>();
                foreach (var p in w.Games) { Assert.IsTrue(seen.Add(p.A) && seen.Add(p.B)); met.Add(Mathf.Min(p.A, p.B) + "-" + Mathf.Max(p.A, p.B)); }
            }
            Assert.AreEqual(28, met.Count);
        }

        [Test]
        public void ProTierIsTheLeagueWithYourTeamFirst()
        {
            var L = CareerRules.NewLeague(3, 1, 5, proTeam: 4);
            Assert.AreEqual(4, L.Teams[0].LeagueTeam);
            Assert.AreEqual(8, L.Teams.Select(t => t.LeagueTeam).Distinct().Count());
            Assert.AreEqual(League.Teams[4].Abbr, L.Teams[0].Abbr);
        }

        [Test]
        public void SeasonIsSevenGamesThenSemiAndFinal()
        {
            var s = CareerRules.NewCareer(Me, Pts, 3);
            var kinds = new List<string>(); GameOutcome o = null;
            while (CareerRules.Next(s) != null) { kinds.Add(CareerRules.Next(s).Kind); o = CareerRules.RecordGame(s, 28, 7, Good); }
            CollectionAssert.AreEqual(new[] { "regular", "regular", "regular", "regular", "regular", "regular", "regular", "semi", "final" }, kinds);
            Assert.IsTrue(o.Champion); Assert.IsTrue(o.SeasonOver); Assert.AreEqual(0, s.League.Playoff.Champion);
            Assert.AreEqual(7, CareerRules.Standings(s.League).First(x => x.Id == 0).W);
        }

        [Test]
        public void LosingSeasonMissesPlayoffsButBracketFinishes()
        {
            var s = CareerRules.NewCareer(Me, Pts, 4);
            var o = Season(s, _ => false);
            Assert.IsFalse(o.Playoffs); Assert.IsFalse(o.Champion); Assert.Greater(s.League.Playoff.Champion, 0);
            Assert.IsNull(CareerRules.Next(s));
        }

        [Test]
        public void PromotionNeedsPlayoffsAndTheSeasonGrade()
        {
            var s = CareerRules.NewCareer(Me, Pts, 6); Season(s);
            Assert.IsTrue(s.History[0].Promoted);
            CareerRules.NextSeason(s); Assert.AreEqual(1, s.TierNo); Assert.AreEqual(1, s.League.Tier);
            s = CareerRules.NewCareer(Me, Pts, 6); Season(s, null, () => Bad);
            Assert.IsTrue(s.History[0].Playoffs); Assert.IsFalse(s.History[0].Promoted);   // won, but graded poorly
            CareerRules.NextSeason(s); Assert.AreEqual(0, s.TierNo);
            s = CareerRules.NewCareer(Me, Pts, 6); Season(s, _ => false);
            Assert.IsFalse(s.History[0].Promoted);   // graded well, missed the playoffs
        }

        [Test]
        public void RatingsRiseOnlyWithinTheTierCap()
        {
            var s = CareerRules.NewCareer(Me, Pts, 9); s.Dev.Bank = 100;
            while (CareerRules.Raise(s, Rating.SPD)) { }
            Assert.AreEqual(CareerRules.Tiers[0].Cap, CareerRules.RatingOf(s, Rating.SPD));
            Assert.IsFalse(CareerRules.Raise(s, Rating.ACC));   // not an RB rating
            s.TierNo = 1; Assert.IsTrue(CareerRules.Raise(s, Rating.SPD));
            var s2 = CareerRules.NewCareer(Me, Pts, 9); Assert.IsFalse(CareerRules.Raise(s2, Rating.AGI));   // no points, no raise
        }

        [Test]
        public void GradesRewardTheRolesJob()
        {
            Assert.Greater(CareerRules.Grade(CareerPos.RB, Good), CareerRules.Grade(CareerPos.RB, Bad) + 25);
            Assert.GreaterOrEqual(CareerRules.Grade(CareerPos.QB, new StatLine { Att = 12, Comp = 10, PassYd = 160, PassTd = 2 }), 90);
            Assert.Less(CareerRules.Grade(CareerPos.QB, new StatLine { Att = 12, Comp = 4, PassYd = 40, Int = 3, Sacked = 3 }), 50);
            Assert.Greater(CareerRules.Grade(CareerPos.CB, new StatLine { Tkl = 2, Pbu = 2, DefInt = 1 }), CareerRules.Grade(CareerPos.CB, new StatLine { Tkl = 1, Miss = 3, Allowed = 90 }) + 30);
            Assert.AreEqual(61, CareerRules.Grade(CareerPos.WR, new StatLine()));
            Assert.AreEqual("A+", CareerRules.Letter(96)); Assert.AreEqual("F", CareerRules.Letter(59));
        }

        [Test]
        public void DevelopmentAndTraining()
        {
            Assert.AreEqual(7, CareerRules.DevForGame(92, true, true));
            Assert.AreEqual(1, CareerRules.DevForGame(65, false, false));
            var ch = CareerRules.ChallengeFor(CareerPos.RB, 0);
            Assert.IsTrue(CareerRules.ChallengeMet(ch, new StatLine { RushYd = 60 })); Assert.IsFalse(CareerRules.ChallengeMet(ch, new StatLine { RushYd = 59 }));
            var s = CareerRules.NewCareer(Me, Pts, 10);
            Assert.AreEqual(2, CareerRules.Train(s, 5)); Assert.AreEqual(0, CareerRules.Train(s, 5));   // one drill a week, a small bonus
            CareerRules.RecordGame(s, 14, 7, Good); Assert.AreEqual(1, CareerRules.Train(s, 2));
            Assert.AreEqual(CareerRules.Drill.Pocket, CareerRules.DrillFor(CareerPos.QB));
            Assert.AreEqual(CareerRules.Drill.Tackling, CareerRules.DrillFor(CareerPos.CB));
        }

        [Test]
        public void SaveRoundTripsThroughJson()
        {
            var s = CareerRules.NewCareer(Me, Pts, 11);
            CareerRules.RecordGame(s, 14, 7, Good);
            string json = JsonUtility.ToJson(s);
            var back = JsonUtility.FromJson<CareerSave>(json);
            Assert.IsTrue(CareerRules.Upgrade(back));
            Assert.AreEqual(json, JsonUtility.ToJson(back));
            Assert.AreEqual(1, back.League.WeekNo); Assert.AreEqual(1, back.Games);
            var next = CareerRules.Next(back); Assert.IsNotNull(next); Assert.AreEqual("regular", next.Kind);
            var newer = new CareerSave { V = CareerRules.Version + 1 };
            Assert.IsFalse(CareerRules.Upgrade(newer));   // a save from a newer app is never touched
        }

        [Test]
        public void WholeCareerReachesProChampionshipInsideEveryCap()
        {
            var s = CareerRules.NewCareer(Me, Pts, 13);
            int champs = 0;
            for (int n = 0; n < 12 && !(s.TierNo == 3 && champs > 0); n++)
            {
                var o = Season(s);
                bool any = true;
                while (s.Dev.Bank > 0 && any) { any = false; foreach (var p in s.Pts) any |= CareerRules.Raise(s, p.Rating); }
                foreach (var p in s.Pts) Assert.LessOrEqual(70 + p.Pts, System.Math.Min(99, CareerRules.Tiers[s.TierNo].Cap + CareerRules.CaptainBonus));
                if (s.TierNo == 3 && o.Champion) champs++; else CareerRules.NextSeason(s);
            }
            Assert.AreEqual(3, s.TierNo); Assert.GreaterOrEqual(champs, 1);
            Assert.IsTrue(s.Achievements.Any(a => a.Id == "champ_PRO"));
        }

        [Test]
        public void HomeAndAwayAlternateAndTopSeedHosts()
        {
            var s = CareerRules.NewCareer(new CreatedPlayer { Pos = CareerPos.QB }, null, 11);
            var homes = new List<bool>();
            while (!s.League.HasPlayoff && !s.League.Over) { homes.Add(CareerRules.Next(s).Home); CareerRules.RecordGame(s, 28, 7, new StatLine()); }
            CollectionAssert.AreEqual(new[] { true, false, true, false, true, false, true }, homes);
            var ng = CareerRules.Next(s);
            Assert.AreEqual("semi", ng.Kind); Assert.IsTrue(ng.Home, "a 7-0 team is the top seed and hosts");
        }
    }
}
