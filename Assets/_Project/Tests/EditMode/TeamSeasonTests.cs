using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.FranchiseUI;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>Setting a team up and its first season (Dec 27, phase 2A): the steps, the styles, the schedule, the table and the playoffs.</summary>
    public class TeamSeasonTests
    {
        static string Dir => Path.Combine(Application.temporaryCachePath, "team_season_test");
        static string Save => Path.Combine(Dir, "team.json");

        [SetUp]
        public void Use()
        {
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            Directory.CreateDirectory(Dir);
            TeamSession.PathOverride = Save; ResumeStore.PathOverride = Dir;
        }

        [TearDown]
        public void Drop()
        {
            TeamSession.PathOverride = null; ResumeStore.PathOverride = null;
            GameSetup.TeamGame = null; GameSetup.Started = false; GameSetup.Resume = false; GameSetup.Practice = -1; GameSetup.Tutorial = -1;
            TeamGames.TakeResult();
            Directory.Delete(Dir, true);
        }

        static TeamService InSeason(int seed = 7)
        {
            var team = TeamSession.Open();
            Assert.IsNull(team.GoToStep(SetupStep.Done)); Assert.IsNull(team.StartSeason(seed));
            return team;
        }

        static void PlayNext(TeamService team, int us, int them)
        {
            var g = SeasonRules.Next(team.Season);
            Assert.IsNull(team.RecordGame(team.Season.Number, g.Round, us, them));
        }

        static TeamGame Armed() => TeamGames.Build(GameSetup.TeamGame);
        static Match Ended(TeamGame game, int home, int away) => new Match(game.Home(), game.Away(), 1, Difficulty.Pro, -1) { Score = new Score { H = home, A = away } };

        // ------------------------------------------------------------------ setting up

        [Test]
        public void EveryPairOfStylesStartsEqual()
        {
            var catalog = TeamSession.LoadCatalog(); var book = new SimRatingBook();
            foreach (OffenseStyle o in Enum.GetValues(typeof(OffenseStyle)))
                foreach (DefenseStyle d in Enum.GetValues(typeof(DefenseStyle)))
                {
                    var team = TeamSession.Open();
                    Assert.IsNull(team.SetStyles(o, d));
                    var all = team.Players(); string who = o + " " + d;
                    Assert.AreEqual(62.0, all.Take(Lineup.Starters).Average(p => p.Overall), 1e-9, who);
                    Assert.AreEqual(62.0, team.Power, 1.0, who);
                    Assert.AreEqual(Lineup.Roster, all.Select(p => p.Template.Number).Distinct().Count(), who + ": nobody shares a number");
                    Assert.AreEqual(Lineup.Roster, all.Select(p => p.Template.Name).Distinct().Count(), who);
                }
        }

        [Test]
        public void StylesPickTheFirstPlayersOnlyWhileTheTeamIsBeingMade()
        {
            var team = TeamSession.Open();
            string[] Men() => team.Players().Select(p => p.Template.Id).ToArray();
            var balanced = Men();
            team.SetStyles(OffenseStyle.PassHeavy, DefenseStyle.Balanced);
            CollectionAssert.AreNotEqual(balanced, Men());
            team.SetStyles(OffenseStyle.Balanced, DefenseStyle.Balanced);
            CollectionAssert.AreEqual(balanced, Men(), "changing your mind brings the first ones back");
            team.GoToStep(SetupStep.Roster);
            team.SetStyles(OffenseStyle.RunHeavy, DefenseStyle.Pressure);
            CollectionAssert.AreEqual(balanced, Men(), "these are your players now");
            var info = SnapshotToTeam.Build(team.Snapshot());
            Assert.AreEqual(OffScheme.Ground, info.Style.OffScheme); Assert.AreEqual(DefScheme.Pressure, info.Style.DefScheme);
        }

        [Test]
        public void TheSetupPicksUpWhereItWasLeft()
        {
            var team = TeamSession.Open();
            Assert.AreEqual(SetupStep.Identity, team.Setup);
            Assert.IsNull(team.SetIdentity(new TeamIdentity { City = "  Red   Bluff ", Name = "Foxes", Badge = 2, Primary = 0x7A1420, Secondary = 0xE9E4DA }));
            team.GoToStep(SetupStep.Defense);
            var again = TeamSession.Open();
            Assert.AreEqual(SetupStep.Defense, again.Setup);
            Assert.AreEqual("Red Bluff", again.Identity.City); Assert.AreEqual("Foxes", again.Identity.Name); Assert.AreEqual("F", again.Identity.Mono); Assert.AreEqual(2, again.Identity.Badge);
            again.GoToStep(SetupStep.Done);
            Assert.IsNotNull(again.GoToStep(SetupStep.Identity), "it happens once");
        }

        [Test]
        public void NoClubEverWearsYourBadge()
        {
            // yours has the first letter of its name, whatever that is; theirs have two
            foreach (var club in Opponents.All) Assert.AreEqual(2, club.Style.Mono.Length, club.Style.Name);
            CollectionAssert.AllItemsAreUnique(System.Array.ConvertAll(Opponents.All, c => c.Style.Mono));
        }

        [Test]
        public void ANameHasToFitAndTheTeamKeepsTheOldOneOtherwise()
        {
            var team = TeamSession.Open(); string before = team.Identity.Name;
            foreach (var (city, name) in new[] { ("", ""), ("", "X"), ("", "Thirteen Long"), ("A City Far Too Long", "Foxes"), ("", "Fo<b>xes"), ("", "-Foxes"), ("", "Fóxes") })
                Assert.IsNotNull(team.SetIdentity(new TeamIdentity { City = city, Name = name }), $"'{city}' '{name}'");
            Assert.AreEqual(before, team.Identity.Name); Assert.AreEqual(0, team.Revision);
            Assert.IsNull(team.SetIdentity(new TeamIdentity { City = "St Paul", Name = "76ers-O'B" }));
        }

        [Test]
        public void ATeamFromBeforeTheSeasonsOpensReadyToPlay()
        {
            var team = InSeason(); team.Swap("o5", "o15");
            // the same team as the version before wrote it: none of what this one added
            string old = JsonUtility.ToJson(new OldTeam
            {
                Version = 1, Revision = 9, Identity = new OldIdentity { Name = "Your Team", Mono = "Y", Primary = 0x12294D, Secondary = 0xFFC93C, Accent = 0xFFFFFF },
                Players = team.Players().Where(p => p.Template.Pos != Position.TE).Select(p => new OwnedPlayer { OwnedId = p.Id, TemplateId = p.Template.Id }).ToArray(), Starters = team.Players().Take(Lineup.TightEnd).Select(p => p.Id).ToArray()
            });
            File.WriteAllText(Save, old);
            var now = TeamSession.Open();
            Assert.AreEqual(LoadResult.Ok, now.Opened);
            Assert.AreEqual(SetupStep.Done, now.Setup, "it isn't asked to start over"); Assert.AreEqual(9, now.Revision);
            CollectionAssert.AreEqual(team.Players().Select(p => p.Id), now.Players().Select(p => p.Id));
            Assert.AreEqual(OffenseStyle.Balanced, now.OffenseStyle); Assert.AreEqual(0, now.Season.Number);
            Assert.IsNull(now.StartSeason(3)); Assert.AreEqual(1, TeamSession.Open().Season.Number);
        }

        [Serializable] sealed class OldIdentity { public string Name, Mono; public int Primary, Secondary, Accent; }
        [Serializable] sealed class OldTeam { public int Version, Revision; public OldIdentity Identity; public OwnedPlayer[] Players; public string[] Starters; }

        [Test]
        public void TheTeamLessonsFollowTheUsualOnes()
        {
            int first = Tutorial.Lessons.Length;
            for (int i = 0; i < Tutorial.TeamLessons.Length; i++)
            {
                Assert.IsTrue(Tutorial.IsTeam(first + i)); Assert.AreEqual(i, Tutorial.Place(first + i));
                Assert.AreSame(Tutorial.TeamLessons[i], Tutorial.Get(first + i));
                Assert.That(Tutorial.TeamLessons[i].Steps.Length, Is.InRange(3, 4), "short");
            }
            Assert.IsFalse(Tutorial.IsTeam(first - 1));
        }

        // ------------------------------------------------------------------ the schedule and the table

        [Test]
        public void EverybodyMeetsOnce()
        {
            var s = InSeason().Season;
            Assert.AreEqual(28, s.Games.Length);
            Assert.AreEqual(28, s.Games.Select(g => Math.Min(g.Home, g.Away) * 10 + Math.Max(g.Home, g.Away)).Distinct().Count());
            for (int t = 0; t < 8; t++)
            {
                Assert.That(s.Games.Count(g => g.Home == t), Is.InRange(3, 4), "home games of team " + t);
                CollectionAssert.AreEqual(Enumerable.Range(1, 7), s.Games.Where(g => g.Has(t)).Select(g => g.Round), "one a week");
            }
            var mine = s.Games.Where(g => g.Has(0)).Select(g => g.Home + g.Away);
            CollectionAssert.AreEqual(Enumerable.Range(1, 7), mine, "you meet the clubs in their order");
        }

        [Test]
        public void EachResultPlaysTheRestOfTheWeek()
        {
            var team = InSeason();
            PlayNext(team, 21, 14);
            Assert.AreEqual(4, team.Season.Games.Count(g => g.Played)); Assert.IsTrue(team.Season.Games.All(g => g.Played == (g.Round == 1)));
            Assert.IsNotNull(team.RecordGame(1, 1, 99, 0), "a game counts once"); Assert.IsNotNull(team.RecordGame(2, 2, 7, 0), "of this season");
            var me = SeasonRules.Table(TeamSession.Open().Season).Single(x => x.Team == 0);
            Assert.AreEqual(1, me.Won); Assert.AreEqual(21, me.For); Assert.AreEqual(14, me.Against);
        }

        [Test]
        public void TheTableRanksByRecordThenDifference()
        {
            var s = SeasonRules.Start(1, 1, new ClubBook().FirstSeason);
            void Set(int round, int a, int b, int x, int y) { var g = s.Games.Single(q => q.Has(a) && q.Has(b)); g.Played = true; g.HomeScore = g.Home == a ? x : y; g.AwayScore = g.Home == a ? y : x; }
            Set(0, 1, 2, 14, 7); Set(0, 3, 4, 21, 0); Set(0, 5, 6, 10, 10);
            CollectionAssert.AreEqual(new[] { 3, 1, 5, 6 }, SeasonRules.Table(s).Take(4).Select(x => x.Team), "bigger win first, then the tie");
            Assert.AreEqual(4, SeasonRules.Table(s).Last().Team);
        }

        [Test]
        public void WinningEveryGameWinsTheTitle()
        {
            var team = InSeason();
            for (int i = 0; i < 7; i++) PlayNext(team, 35, 0);
            var semi = SeasonRules.Next(team.Season);
            Assert.AreEqual(SeasonRules.Semifinals, semi.Round); Assert.AreEqual(0, semi.Home, "first place is at home");
            var t = SeasonRules.Table(team.Season); Assert.AreEqual(t[3].Team, semi.Away);
            Assert.IsNotNull(team.StartSeason(1), "not over yet");
            PlayNext(team, 14, 14);   // a tie sends the home side on
            var final = SeasonRules.Next(team.Season);
            Assert.AreEqual(SeasonRules.Final, final.Round); Assert.AreEqual(0, final.Home);
            Assert.AreEqual(-1, SeasonRules.Champion(team.Season));
            PlayNext(team, 20, 17);
            Assert.AreEqual(0, SeasonRules.Champion(team.Season)); Assert.IsNull(SeasonRules.Next(team.Season));
            var again = TeamSession.Open(); Assert.AreEqual(LoadResult.Ok, again.Opened); Assert.AreEqual(0, SeasonRules.Champion(again.Season));
            Assert.IsNull(again.StartSeason(2)); Assert.AreEqual(2, again.Season.Number); Assert.IsFalse(again.Season.Games.Any(g => g.Played));
        }

        [Test]
        public void MissingThePlayoffsStillEndsTheSeason()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var team = InSeasonAgain(seed);
                for (int i = 0; i < 7; i++) PlayNext(team, 0, 35);
                Assert.IsNull(SeasonRules.Next(team.Season));
                int champion = SeasonRules.Champion(team.Season);
                CollectionAssert.Contains(SeasonRules.Table(team.Season).Take(4).Select(x => x.Team), champion);
                Assert.IsNull(SeasonRules.Check(team.Season, new ClubBook()));
                Assert.AreEqual(31, team.Season.Games.Length);
            }
        }

        static TeamService InSeasonAgain(int seed) { foreach (var f in Directory.GetFiles(Dir)) File.Delete(f); return InSeason(seed); }

        [Test]
        public void OtherClubsScoresLookLikeTheEnginesAndFavorTheStronger()
        {
            var all = new List<SeasonGame>(); int strong = 0, weak = 0; var book = new ClubBook();
            for (int seed = 1; seed <= 150; seed++)
            {
                var s = SeasonRules.Start(1, seed, book.FirstSeason);
                var power = new double[8]; power[0] = 62; for (int i = 1; i < 8; i++) power[i] = book.Power(s.Clubs[i - 1]).Value;
                for (int r = 1; r <= 7; r++) SeasonRules.Record(s, SeasonRules.Next(s), 0, 0, power);
                foreach (var g in s.Games.Where(g => !g.Has(0)))
                {
                    all.Add(g); double gap = power[g.Home] - power[g.Away]; int d = g.HomeScore - g.AwayScore;
                    if (Math.Abs(gap) > 4 && d != 0) { if (Math.Sign(gap) == Math.Sign(d)) strong++; else weak++; }
                }
            }
            Assert.That(all.Average(g => g.HomeScore + g.AwayScore), Is.InRange(13.0, 17.0), "points a game");
            Assert.That(strong / (double)(strong + weak), Is.InRange(0.62, 0.80));
            Assert.IsFalse(all.Any(g => new[] { 1, 2, 4, 5, 8 }.Contains(g.HomeScore)), "football scores");
        }

        [Test]
        public void ADamagedSeasonFallsBackToTheSaveBefore()
        {
            var team = InSeason(); PlayNext(team, 21, 14); PlayNext(team, 7, 10);
            string text = File.ReadAllText(Save);
            foreach (var bad in new[] { text.Replace("\"stonebridge\"", "\"nowhere\""), text.Replace("\"Round\":3", "\"Round\":4"), text.Replace("\"HomeScore\":21", "\"HomeScore\":-1") })
            {
                Assert.AreNotEqual(text, bad);
                File.WriteAllText(Save, bad);
                var back = TeamSession.Open();
                Assert.AreEqual(LoadResult.Ok, back.Opened); Assert.AreEqual(4, back.Season.Games.Count(g => g.Played), "one game earlier");
            }
        }

        // ------------------------------------------------------------------ into a match and back

        [Test]
        public void AnAwayGamePutsYouOnTheOtherSideline()
        {
            var team = InSeason(); PlayNext(team, 21, 14);
            Assert.IsNull(team.SetIdentity(new TeamIdentity { City = "Red Bluff", Name = "Foxes" }));
            TeamGames.ArmSeason(team);
            var game = Armed();
            Assert.AreEqual(1, game.Side); Assert.IsTrue(game.Counts);
            Assert.AreEqual("Badgers", game.Home().Style.Name); Assert.AreEqual("Foxes", game.Away().Style.Name);
            Assert.AreEqual(Opponents.Find("fernwick").Ground.Name, game.Venue.Name);
            Assert.AreEqual(team.Players()[3].Template.Name, game.Away().Offense[3].Name);
            string text = GameSetup.TeamGame;
            TeamGames.Finish(game, Ended(game, 10, 24));
            var r = TeamGames.TakeResult(); Assert.IsTrue(r.Won); Assert.AreEqual("You beat the Fernwick Badgers 24 to 10.", r.Text);
            var g = TeamSession.Open().Season.Games.Single(x => x.Round == 2 && x.Has(0));
            Assert.AreEqual(10, g.HomeScore); Assert.AreEqual(24, g.AwayScore);
            TeamGames.Finish(TeamGames.Build(text), Ended(game, 0, 50));
            Assert.IsFalse(TeamGames.TakeResult().Won, "the same game can't be written down again");
            Assert.AreEqual(24, TeamSession.Open().Season.Games.Single(x => x.Round == 2 && x.Has(0)).AwayScore);
        }

        [Test]
        public void TheFirstMatchIsShortAndEndsTheSetup()
        {
            var team = TeamSession.Open(); team.GoToStep(SetupStep.FirstMatch);
            TeamGames.ArmFirst(team);
            var game = Armed();
            Assert.AreEqual(60, game.HalfSec); Assert.AreEqual(0, game.Side); Assert.AreEqual(Opponents.First.Style.Name, game.Away().Style.Name);
            TeamGames.Finish(game, Ended(game, 0, 7));
            Assert.IsFalse(TeamGames.TakeResult().Won);
            var after = TeamSession.Open();
            Assert.AreEqual(SetupStep.Done, after.Setup, "losing it is fine too"); Assert.AreEqual(0, after.Season.Number);
        }

        [Test]
        public void AFriendlyLeavesTheSeasonAlone()
        {
            var team = InSeason(); int before = team.Revision;
            TeamGames.ArmFriendly(team, Opponents.Find("granitepass"));
            var game = Armed(); Assert.IsFalse(game.Counts);
            TeamGames.Finish(game, Ended(game, 50, 0));
            Assert.AreEqual(before, TeamSession.Open().Revision);
        }
    }
}
