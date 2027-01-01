using System;
using System.IO;
using System.Linq;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.FranchiseUI;
using FootballGame.Game;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>One offline match with the owner's team (Dec 27, phase 1B): who takes the field, the clubs and the way back.</summary>
    public class TeamGameTests
    {
        static string Dir => Path.Combine(Application.temporaryCachePath, "team_game_test");

        [SetUp]
        public void Use()
        {
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            Directory.CreateDirectory(Dir);
            TeamSession.PathOverride = Path.Combine(Dir, "team.json"); ResumeStore.PathOverride = Dir;
        }

        [TearDown]
        public void Drop()
        {
            TeamSession.PathOverride = null; ResumeStore.PathOverride = null;
            GameSetup.TeamGame = null; GameSetup.Started = false; GameSetup.Resume = false; GameSetup.Practice = -1; GameSetup.Tutorial = -1;
            TeamGames.TakeResult();
            Directory.Delete(Dir, true);
        }

        static RosterSpot[] Spots(TeamInfo t) => t.Offense.Concat(t.Defense).Append(t.TightEnd).ToArray();
        static PlayerInfo Named(TeamService t, string last) => t.Players().Single(p => p.Template.Last == last);

        static TeamGame Arm(TeamService team, string club = "copperbay")
        {
            TeamGames.ArmFriendly(team, Opponents.Find(club));
            return TeamGames.Build(GameSetup.TeamGame);
        }

        [Test]
        public void YourStartersTakeTheField()
        {
            var team = TeamSession.Open();
            var game = Arm(team);
            var home = game.Home(); var spots = Spots(home);
            var usual = Spots(League.Build(0, 0));
            for (int i = 0; i < Lineup.Starters; i++)
            {
                var p = team.Players()[i];
                Assert.AreEqual(p.Template.Name, spots[i].Name); Assert.AreEqual(p.Template.Number, spots[i].Number);
                Assert.AreEqual(p.Overall, spots[i].Overall, p.Template.Name);
                Assert.AreEqual(p.Template.Skin, game.Skin[Lineup.UnitOf(i), i == Lineup.TightEnd ? 7 : i % 7]);
                Assert.AreEqual(usual[i].Group, spots[i].Group, "the job the engine expects in that spot");
                Assert.AreEqual(usual[i].Athlete.Weight, spots[i].Athlete.Weight);
                foreach (Rating r in Enum.GetValues(typeof(Rating)))
                    Assert.AreEqual(p.Ratings.TryGetValue(r.ToString(), out int v) ? v : (double?)null, spots[i].Athlete.Ratings.Get(r), p.Template.Name + " " + r);
            }
            Assert.AreEqual("Your", home.Style.City); Assert.AreEqual("Team", home.Style.Name);
            Assert.AreEqual(0, game.Side); Assert.IsFalse(game.Counts); Assert.AreEqual(GameSetup.HalfSec, game.HalfSec, "a friendly uses the owner's own half length");
            Assert.AreEqual(62, home.Style.Overall);
            Assert.IsTrue(GameSetup.Started && !GameSetup.Career && !GameSetup.Online && !GameSetup.Resume);
        }

        [Test]
        public void ASwapCountsInTheNextGameAndNotInTheOneBefore()
        {
            var team = TeamSession.Open();
            var before = Arm(team);
            team.Swap(Named(team, "Rondeau").Id, Named(team, "Colley").Id);
            var after = Arm(team);
            Assert.AreEqual("Ike Rondeau", before.Home().Offense[(int)OffRole.RB].Name);
            Assert.AreEqual("Rafe Colley", after.Home().Offense[(int)OffRole.RB].Name);
        }

        [Test]
        public void TheSameKickoffIsTheSameGame()
        {
            // rematch tapes, instant replays and a game picked back up all build the teams again from this text
            Arm(TeamSession.Open());
            var a = TeamGames.Build(GameSetup.TeamGame); var b = TeamGames.Build(GameSetup.TeamGame);
            var x = new Match(a.Home(), a.Away(), 4242, Difficulty.Pro, -1); var y = new Match(b.Home(), b.Away(), 4242, Difficulty.Pro, -1);
            int n = 0;
            while (x.Phase != Phase.Final && n++ < 400000)
            {
                x.Tick(default, SimClock.Dt); y.Tick(default, SimClock.Dt);
                if (n % 60 == 0) Assert.AreEqual(x.StateHash(), y.StateHash(), "tick " + n);
            }
            Assert.AreEqual(Phase.Final, x.Phase, "the game finishes");
            Assert.AreEqual(x.StateHash(), y.StateHash());
        }

        [Test]
        public void TheSevenClubsStepUp()
        {
            double mine = TeamSession.Open().Power;
            var p = Opponents.All.Select(o => o.Power).ToArray();
            Assert.AreEqual(7, p.Length);
            Assert.That(p.Take(2).Average(), Is.InRange(mine - 5, mine - 2), "a new team should win its first games");
            Assert.That(p.Skip(2).Take(3).Average(), Is.InRange(mine - 1.5, mine + 1.5), "then it meets its equals");
            Assert.That(p.Skip(5).Average(), Is.InRange(mine + 2, mine + 6), "and the best two come last");
            Assert.Less(Opponents.First.Power, mine - 2, "the first match is one to win");
            foreach (var o in Opponents.All)
            {
                var men = Spots(o.Build());
                Assert.AreEqual(Lineup.Starters, men.Select(m => m.Name).Distinct().Count(), o.Id);
                CollectionAssert.AreEqual(men.Select(m => m.Name + m.Overall), Spots(o.Build()).Select(m => m.Name + m.Overall), "the same men every time");
                Assert.AreEqual(-1, League.IndexOf(o.Style));
            }
        }

        [Test]
        public void DamagedTextIsRefused()
        {
            var team = TeamSession.Open(); Arm(team);
            string good = GameSetup.TeamGame;
            foreach (var bad in new[] { "", "{", "{}", good.Replace("copperbay", "nowhere"), good.Replace("SPD 75", "SPD fast"), good.Replace("SPD 75", "XXX 75") })
            {
                Assert.AreNotEqual(good, bad);
                Assert.IsNull(TeamGames.Build(bad), bad.Length > 60 ? bad.Substring(0, 60) : bad);
            }
        }

        [Test]
        public void ASavedGameRemembersWhoWasPlaying()
        {
            Arm(TeamSession.Open());
            string text = GameSetup.TeamGame;
            var info = JsonUtility.FromJson<ResumeInfo>(JsonUtility.ToJson(new ResumeInfo { Seed = 5, TeamGame = text }));
            Assert.AreEqual(text, info.TeamGame);
            var plain = JsonUtility.FromJson<ResumeInfo>(JsonUtility.ToJson(new ResumeInfo { Seed = 5 }));
            Assert.IsTrue(string.IsNullOrEmpty(plain.TeamGame), "any other game carries nothing");
        }

        [Test]
        public void TheResultComesBackOnce()
        {
            var game = Arm(TeamSession.Open());
            var m = new Match(game.Home(), game.Away(), 1, Difficulty.Pro, -1) { Score = new Score { H = 21, A = 14 } };
            TeamGames.Finish(game, m);
            var won = TeamGames.TakeResult();
            Assert.AreEqual("You beat the Copper Bay Herons 21 to 14.", won.Text); Assert.IsTrue(won.Won); Assert.AreEqual(TeamGameKind.Friendly, won.Kind);
            Assert.IsNull(TeamGames.TakeResult());
            m.Score = new Score { H = 7, A = 10 }; TeamGames.Finish(game, m);
            var lost = TeamGames.TakeResult();
            Assert.AreEqual("You lost to the Copper Bay Herons 10 to 7.", lost.Text); Assert.IsFalse(lost.Won);
        }
    }
}
