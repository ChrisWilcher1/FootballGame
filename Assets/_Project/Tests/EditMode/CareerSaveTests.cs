using System.Collections.Generic;
using System.IO;
using FootballGame.Game;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>
    /// The plan's Phase 5 gate for career saves: a whole season of real games where the app is "closed" after every
    /// week (the save written to disk, everything in memory dropped, the save read back), and saves written by
    /// earlier builds (kept in Golden/CareerSaves) still load, upgrade and play on.
    /// </summary>
    public class CareerSaveTests
    {
        const string Fixtures = "Assets/_Project/Tests/EditMode/Golden/CareerSaves";

        static CareerSave NewSave(CareerPos pos, uint seed)
        {
            var p = new CreatedPlayer { First = "Save", Last = "Test", Number = 21, Pos = pos, Skin = 2 };
            return CareerRules.NewCareer(p, new Dictionary<Rating, int> { { CareerRules.KeyRatings(pos)[0], 6 } }, seed, 2);
        }

        static void PlayWeek(CareerSave save, uint seed)
        {
            var ng = CareerRules.Next(save);
            int hClub = ng.Home ? 0 : ng.Opp, aClub = ng.Home ? ng.Opp : 0;
            var home = CareerTeams.Build(save, hClub, seed ^ 0x51u);
            var away = CareerTeams.Build(save, aClub, seed ^ 0xA7u);
            var spot = CareerTeams.MySpot(save, ng.Home ? home : away);
            var m = new Match(home, away, seed, human: -1);
            for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) { m.Tick(default, 1.0 / 60); m.Events.Clear(); }
            Assert.AreEqual(Phase.Final, m.Phase);
            int us = ng.Home ? m.Score.H : m.Score.A, them = ng.Home ? m.Score.A : m.Score.H;
            CareerRules.RecordGame(save, us, them, m.Stats.For(spot));
        }

        /// <summary>Writes the session's save, forgets it, and reads it back as a fresh app launch would.</summary>
        static CareerSave Relaunch()
        {
            string before = JsonUtility.ToJson(CareerSession.Save);
            CareerSession.Write();
            CareerSession.Save = null; CareerSession.LastOutcome = null; CareerSession.LastScore = null; CareerSession.LastDrill = null;
            var back = CareerSession.Load();
            Assert.IsNotNull(back, "the save loads");
            Assert.AreEqual(before, JsonUtility.ToJson(back), "nothing is lost closing and reopening");
            return back;
        }

        [Test]
        public void ASeasonSurvivesTheAppClosingEveryWeek()
        {
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "career_save_test.json");
            CareerSession.Delete();
            try
            {
                CareerSession.Save = NewSave(CareerPos.QB, 4242);
                var save = Relaunch();
                int weeks = 0; uint seed = 1300;
                while (CareerRules.Next(save) != null && weeks < 12)
                {
                    if (CareerRules.CanTrain(save)) CareerRules.Train(save, weeks % 6);
                    save = Relaunch();
                    PlayWeek(save, seed += 29);
                    weeks++;
                    save = Relaunch();
                }
                Assert.IsTrue(save.League.Over, "the season plays through to the end");
                Assert.That(weeks, Is.InRange(7, 9));
                Assert.AreEqual(1, save.History.Count);
                var h = save.History[0];
                TestContext.WriteLine($"season 1: {h.W}-{h.L}, grade {h.Grade}, playoffs {h.Playoffs}, promoted {h.Promoted}; {save.Games} games, dev earned {save.Dev.Earned}, trust {save.Trust}");
                if (save.Offers.Count > 0) CareerRise.ChooseOffer(save, save.Offers[save.Offers.Count - 1]);
                CareerRules.NextSeason(save);
                save = Relaunch();
                Assert.AreEqual(2, save.Season);
                Assert.IsNotNull(CareerRules.Next(save), "season two is ready after a relaunch");
                PlayWeek(save, 77);
                save = Relaunch();
                Assert.AreEqual(1, save.League.WeekNo, "and its first week is kept");
            }
            finally { CareerSession.Delete(); CareerSession.PathOverride = null; }
        }

        /// <summary>
        /// Every save in Golden/CareerSaves was written by an earlier build. Each must still load, upgrade to this
        /// build's version and play its next game. When the folder has no save for the current save version yet, this
        /// writes one (mid-season, after a few real games) so the next build is checked against it.
        /// </summary>
        [Test]
        public void SavesFromEarlierBuildsStillLoad()
        {
            Directory.CreateDirectory(Fixtures);
            string mine = Path.Combine(Fixtures, $"career_v{CareerRules.Version}_midseason.json");
            if (!File.Exists(mine))
            {
                var s = NewSave(CareerPos.WR, 9090);
                for (int w = 0; w < 3; w++) PlayWeek(s, (uint)(500 + w * 13));
                File.WriteAllText(mine, JsonUtility.ToJson(s, true));
            }
            int n = 0;
            foreach (var f in Directory.GetFiles(Fixtures, "*.json"))
            {
                CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "career_fixture_test.json");
                CareerSession.Delete();
                try
                {
                    File.Copy(f, CareerSession.PathOverride, true);
                    var s = CareerSession.Load();
                    Assert.IsNotNull(s, Path.GetFileName(f) + " loads");
                    Assert.AreEqual(CareerRules.Version, s.V, "and is upgraded");
                    Assert.IsNotNull(s.Player);
                    if (CareerRules.Next(s) == null) { if (s.League.Over) CareerRules.NextSeason(s); }
                    int games = s.Games;
                    PlayWeek(s, 31337);
                    Assert.AreEqual(games + 1, s.Games, "it plays on");
                    CareerSession.Write(); CareerSession.Save = null;
                    Assert.IsNotNull(CareerSession.Load(), "and saves again");
                    TestContext.WriteLine($"{Path.GetFileName(f)}: v{s.V}, season {s.Season}, week {s.League.WeekNo}, {s.Games} games");
                    n++;
                }
                finally { CareerSession.Delete(); CareerSession.PathOverride = null; }
            }
            Assert.Greater(n, 0);
        }
    }
}
