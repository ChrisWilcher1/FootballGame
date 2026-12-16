using System.Collections.Generic;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>
    /// Career games end to end in the sim: the week's fixture becomes two real teams (yours carrying your player),
    /// a full CPU game is played, your box-score line goes into the career, and a whole season runs to the end.
    /// </summary>
    public class CareerGameTests
    {
        static CareerSave NewSave(CareerPos pos, uint seed = 77)
        {
            var p = new CreatedPlayer { First = "Test", Last = "Player", Number = 7, Pos = pos, Skin = 3 };
            return CareerRules.NewCareer(p, new Dictionary<Rating, int> { { CareerRules.KeyRatings(pos)[0], 6 } }, seed, 2);
        }

        static (int us, int them, StatLine mine) PlayNext(CareerSave save, uint seed)
        {
            var ng = CareerRules.Next(save);
            int hClub = ng.Home ? 0 : ng.Opp, aClub = ng.Home ? ng.Opp : 0;
            var home = CareerTeams.Build(save, hClub, seed ^ 0x51u);
            var away = CareerTeams.Build(save, aClub, seed ^ 0xA7u);
            var spot = CareerTeams.MySpot(save, ng.Home ? home : away);
            var m = new Match(home, away, seed, human: -1);
            for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) { m.Tick(default, 1.0 / 60); m.Events.Clear(); }
            Assert.AreEqual(Phase.Final, m.Phase, "career game finishes");
            int us = ng.Home ? m.Score.H : m.Score.A, them = ng.Home ? m.Score.A : m.Score.H;
            return (us, them, m.Stats.For(spot));
        }

        [Test]
        public void YourPlayerIsInYourLineup()
        {
            var save = NewSave(CareerPos.WR);
            var t = CareerTeams.Build(save, 0, 5);
            var spot = CareerTeams.MySpot(save, t);
            Assert.AreSame(t.Offense[(int)OffRole.X], spot);
            Assert.AreEqual("Test Player", spot.Name);
            Assert.AreEqual(7, spot.Number);
            Assert.AreEqual(76.0, spot.Athlete.Ratings.Get(Rating.SPD).Value, 1e-9, "70 + the 6 starting points");
            foreach (var o in t.Offense) if (o != spot) Assert.AreNotEqual(7, o.Number, "nobody else wears your number");
            foreach (var d in t.Defense) Assert.AreNotEqual(7, d.Number);
            Assert.AreEqual(CareerRules.Tiers[0].Str, t.Overall, "a local-league club plays at the tier's strength");

            var def = NewSave(CareerPos.CB);
            var td = CareerTeams.Build(def, 0, 5);
            Assert.AreSame(td.Defense[(int)DefRole.CBX], CareerTeams.MySpot(def, td));
        }

        [Test]
        public void LowerTierClubsHaveStableOriginalIdentitiesAndGrounds()
        {
            var save = NewSave(CareerPos.QB);
            var L = save.League;
            var seen = new HashSet<string>();
            for (int i = 0; i < 8; i++)
            {
                var a = CareerTeams.StyleFor(L, i); var b = CareerTeams.StyleFor(L, i);
                Assert.AreEqual(a.Primary, b.Primary); Assert.AreEqual(a.Shape, b.Shape);
                Assert.AreEqual(L.Teams[i].Name, a.City + " " + a.Name);
                Assert.IsTrue(seen.Add(a.City + a.Name));
                var v = CareerTeams.VenueFor(L, i);
                StringAssert.StartsWith(a.City, v.Name);
                Assert.AreEqual(1, v.Decks, "local grounds have one deck");
                Assert.Less(v.Capacity, 15000, "local-league grounds are small");
            }
            foreach (var c in L.Teams) StringAssert.IsMatch("^[A-Z]{3}$", c.Abbr, "scoreboard abbreviation for " + c.Name);
            Assert.AreEqual("RIV", L.Teams[0].Abbr, "Riverside Rams");
            Assert.AreEqual("Capital City", CareerTeams.Split("Capital City Kings").City);
            Assert.AreEqual("Kings", CareerTeams.Split("Capital City Kings").Name);
        }

        [Test]
        public void ProTierUsesTheLeagueTeamsAndTheirStadiums()
        {
            var save = NewSave(CareerPos.RB);
            save.TierNo = 3;
            save.League = CareerRules.NewLeague(3, 4, save.Seed, save.ProTeam);
            Assert.AreSame(League.Teams[2], CareerTeams.StyleFor(save.League, 0), "you join the pro team you picked");
            Assert.AreSame(Venues.ForTeam(2), CareerTeams.VenueFor(save.League, 0));
            var t = CareerTeams.Build(save, 0, 9);
            Assert.AreEqual("Test Player", CareerTeams.MySpot(save, t).Name);
        }

        [Test]
        public void AWholeSeasonOfRealGamesFeedsTheCareer()
        {
            var save = NewSave(CareerPos.RB, 1234);
            int games = 0;
            uint seed = 900;
            GameOutcome last = null;
            while (CareerRules.Next(save) != null && games < 10)
            {
                var (us, them, mine) = PlayNext(save, seed += 17);
                last = CareerRules.RecordGame(save, us, them, mine);
                games++;
                TestContext.WriteLine($"game {games}: {us}-{them}  car {mine.Car} rush {mine.RushYd} rec {mine.Rec} recyd {mine.RecYd} grade {last.Letter} dev +{last.DevPoints}");
            }
            Assert.IsTrue(save.League.Over, "the season ends");
            Assert.That(games, Is.InRange(7, 9), "seven weeks, plus up to two playoff games");
            Assert.AreEqual(games, save.Games);
            Assert.AreEqual(games, save.Grades.Count, "a grade per game this season");
            Assert.AreEqual(1, save.History.Count);
            Assert.Greater(save.Dev.Earned, 0);
            int sum = 0; foreach (var st in CareerRules.Standings(save.League)) sum += st.W + st.L;
            Assert.AreEqual(7 * 8, sum, "every club played seven regular-season games");

            // and it all survives a save and load
            var back = JsonUtility.FromJson<CareerSave>(JsonUtility.ToJson(save));
            Assert.IsTrue(CareerRules.Upgrade(back));
            Assert.AreEqual(save.History[0].W, back.History[0].W);
            Assert.AreEqual(save.CareerStats.RushYd, back.CareerStats.RushYd);
            Assert.IsTrue(back.League.Over);
            CareerRules.NextSeason(back);
            Assert.AreEqual(2, back.Season);
            Assert.IsNotNull(CareerRules.Next(back));
            TestContext.WriteLine($"season: {save.History[0].W}-{save.History[0].L}, grade {save.History[0].Grade}, playoffs {save.History[0].Playoffs}, promoted {save.History[0].Promoted}, career rush yd {save.CareerStats.RushYd}");
        }

        [Test]
        public void HumanCanPlayForTheAwayTeam()
        {
            var save = NewSave(CareerPos.LB);
            var home = CareerTeams.Build(save, 1, 3);
            var away = CareerTeams.Build(save, 0, 4);
            var m = new Match(home, away, 11, human: 1) { DefStartRole = CareerRules.Slot(CareerPos.LB) };
            Assert.AreEqual(1, m.Human);
            Assert.AreEqual(m.Poss == 1, m.HumanOnOffense);
            Assert.AreEqual(m.Poss != 1, m.HumanOnDefense);
            // a career linebacker plays only the defense: never the human's offense
            m.HumanUnit = 1;
            Assert.IsFalse(m.Poss == 1 && m.HumanOnOffense);
            Assert.AreEqual(m.Poss != 1, m.HumanOnDefense);
            m.HumanUnit = 0;
            Assert.AreEqual(m.Poss == 1, m.HumanOnOffense);
            Assert.IsFalse(m.Poss != 1 && m.HumanOnDefense, "an offensive player never plays defense");
        }
    }
}
