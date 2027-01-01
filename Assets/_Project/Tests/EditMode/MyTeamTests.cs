using System;
using System.IO;
using System.Linq;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.FranchiseUI;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>My Team (Dec 26, phase 1A): the player catalog, who may play where, swaps, Team Power and the save file.</summary>
    public class MyTeamTests
    {
        static string Dir => Path.Combine(Application.temporaryCachePath, "my_team_test");
        static string Save => Path.Combine(Dir, "team.json");

        [SetUp] public void Use() { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); Directory.CreateDirectory(Dir); TeamSession.PathOverride = Save; }
        [TearDown] public void Drop() { TeamSession.PathOverride = null; Directory.Delete(Dir, true); }

        static PlayerInfo Named(TeamService t, string last) => t.Players().Single(p => p.Template.Last == last);

        [Test]
        public void TheFranchiseRulesNeverSeeTheEngineOrUnity()
        {
            var rules = typeof(TeamService).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            Assert.IsFalse(rules.Any(n => n.StartsWith("FootballGame") || n.StartsWith("Unity")), string.Join(", ", rules));
            var engine = typeof(RosterFactory).Assembly.GetReferencedAssemblies().Select(a => a.Name);
            Assert.IsFalse(engine.Any(n => n.StartsWith("FootballGame")), "the engine knows nothing about My Team");
        }

        [Test]
        public void TheFirstTeamIsTwentyOnePlayersWithStartersAt62()
        {
            var team = TeamSession.Open();
            Assert.AreEqual(LoadResult.Missing, team.Opened);
            var all = team.Players();
            Assert.AreEqual(Lineup.Roster, all.Count);
            Assert.AreEqual(Lineup.Starters, all.Count(p => p.Spot >= 0));
            Assert.AreEqual(62.0, all.Take(Lineup.Starters).Average(p => p.Overall), 1e-9, "starters' average overall");
            Assert.AreEqual(62.0, team.Power, 0.5, "Team Power");
            Assert.AreEqual(Lineup.Roster, all.Select(p => p.Template.Number).Distinct().Count(), "nobody shares a number");
            Assert.AreEqual(Lineup.Roster, all.Select(p => p.Template.Name).Distinct().Count());
            foreach (var p in all) Assert.That(p.Template.Skin, Is.InRange(0, 6), p.Template.Name);
        }

        [Test]
        public void OverallsAreTheEnginesOwn()
        {
            foreach (var p in TeamSession.Open().Players())
            {
                var g = SimRatingBook.GroupOf(p.Job);
                var r = new PlayerRatings();
                foreach (var kv in p.Ratings) r.Set((Rating)Enum.Parse(typeof(Rating), kv.Key), kv.Value);
                Assert.AreEqual(RosterFactory.PositionOverall(r, g), p.Overall, p.Template.Name);
            }
        }

        [Test]
        public void EveryPlayerCarriesEveryRatingOfHisPosition()
        {
            // what the engine's own players carry at each spot, so a card is never short of a rating in a match
            var league = League.Build(0, 0);
            foreach (var p in TeamSession.LoadCatalog().Players)
            {
                var spot = league.Offense.Concat(league.Defense).Append(league.TightEnd).First(s => s.Group == SimRatingBook.GroupOf(p.Pos));
                var has = ((Rating[])Enum.GetValues(typeof(Rating))).Where(spot.Athlete.Ratings.Has).Select(r => r.ToString());
                CollectionAssert.AreEquivalent(has, p.Base.Keys, p.Name);
            }
        }

        [Test]
        public void ASwapNeedsBothPlayersToFitTheirNewPlaces()
        {
            var team = TeamSession.Open();
            string qb = Named(team, "Marlow").Id, back = Named(team, "Rondeau").Id, bench = Named(team, "Colley").Id, corner = Named(team, "Okoro").Id, safety = Named(team, "Adair").Id;
            Assert.IsNotNull(team.Swap(qb, bench), "a back can't play quarterback");
            Assert.IsNotNull(team.Swap(corner, safety), "Adair is trained at corner, but Okoro isn't at safety");
            Assert.IsNotNull(team.Swap(bench, Named(team, "Marsh").Id), "both are reserves");
            Assert.IsNotNull(team.Swap(back, back));
            Assert.IsNotNull(team.Swap(back, "nobody"));
            Assert.AreEqual(0, team.Revision, "a refused swap changes nothing");
            Assert.IsNull(team.Swap(back, bench));
            Assert.AreEqual(1, team.Revision);
            Assert.AreEqual(4, team.Find(bench).Spot); Assert.AreEqual(-1, team.Find(back).Spot);
        }

        [Test]
        public void TwoStartersTradePlacesAndAreRatedAtTheNewJob()
        {
            var team = TeamSession.Open();
            var s = Named(team, "Adair"); var cb = Named(team, "Quarrie");
            Assert.IsNull(team.Swap(s.Id, cb.Id));
            var after = team.Find(cb.Id);
            Assert.AreEqual(Position.S, after.Job);
            Assert.AreEqual(team.OverallAt(cb, Position.S), after.Overall);
            Assert.Less(after.Overall, cb.Overall, "a corner is a weaker safety");
        }

        [Test]
        public void ThePreviewIsWhatTheSwapDoes()
        {
            var team = TeamSession.Open();
            string a = Named(team, "Rondeau").Id, b = Named(team, "Colley").Id;
            double before = team.Power;
            var p = team.PreviewSwap(a, b);
            Assert.IsTrue(p.Allowed); Assert.AreEqual(before, team.Power, "looking changes nothing");
            team.Swap(a, b);
            Assert.AreEqual(p.PowerBefore, before); Assert.AreEqual(p.PowerAfter, team.Power);
            Assert.Less(team.Power, before, "a weaker starter lowers Team Power");
        }

        [Test]
        public void TheLineupSurvivesClosingTheGame()
        {
            var team = TeamSession.Open();
            string a = Named(team, "Rondeau").Id, b = Named(team, "Colley").Id;
            team.Swap(a, b);
            var again = TeamSession.Open();
            Assert.AreEqual(LoadResult.Ok, again.Opened);
            CollectionAssert.AreEqual(team.Players().Select(p => p.Id), again.Players().Select(p => p.Id));
            Assert.AreEqual(1, again.Revision);
        }

        [Test]
        public void ADamagedSaveFallsBackToTheOneBefore()
        {
            var team = TeamSession.Open();
            string a = Named(team, "Rondeau").Id, b = Named(team, "Colley").Id;
            team.Swap(a, b); team.Swap(a, b);   // three saves: new, swapped, swapped back
            string text = File.ReadAllText(Save);
            foreach (var bad in new[] { text.Substring(0, text.Length / 2), "", text.Replace("p005", "p999"), text.Replace("\"o4\"", "\"o3\"") })
            {
                File.WriteAllText(Save, bad);
                var back = TeamSession.Open();
                Assert.AreEqual(LoadResult.Ok, back.Opened); Assert.AreEqual(1, back.Revision, "the backup, one change earlier");
                Assert.AreEqual(4, back.Find(b).Spot);
            }
        }

        [Test]
        public void ASaveDamagedBeyondRepairIsKeptAsideAndANewTeamStarts()
        {
            TeamSession.Open();
            File.WriteAllText(Save, "not a team");
            var team = TeamSession.Open();
            Assert.AreEqual(LoadResult.Damaged, team.Opened);
            Assert.AreEqual(Lineup.Roster, team.Players().Count);
            Assert.AreEqual("not a team", File.ReadAllText(Save + ".damaged"));
        }

        [Test]
        public void ASaveFromANewerVersionIsLeftAlone()
        {
            TeamSession.Open();
            string newer = File.ReadAllText(Save).Replace($"\"Version\":{FranchiseState.CurrentVersion}", $"\"Version\":{FranchiseState.CurrentVersion + 1}");
            File.WriteAllText(Save, newer);
            var team = TeamSession.Open();
            Assert.AreEqual(LoadResult.NewerVersion, team.Opened); Assert.IsFalse(team.HasTeam);
            Assert.AreEqual(newer, File.ReadAllText(Save));
        }

        sealed class FullDisk : ITeamStore
        {
            public bool Full;
            public LoadResult Load(Func<FranchiseState, bool> valid, out FranchiseState s) { s = null; return LoadResult.Missing; }
            public void Save(FranchiseState s) { if (Full) throw new IOException("disk full"); }
            public void SetAside() { }
        }

        [Test]
        public void AChangeThatCantBeSavedDoesntHappen()
        {
            var disk = new FullDisk();
            var team = new TeamService(TeamSession.LoadCatalog(), new SimRatingBook(), disk, new ClubBook());
            team.Open(); disk.Full = true;
            Assert.IsNotNull(team.Swap(Named(team, "Rondeau").Id, Named(team, "Colley").Id));
            Assert.AreEqual(0, team.Revision); Assert.AreEqual(4, Named(team, "Rondeau").Spot);
        }

        [Test]
        public void ACatalogMistakeNamesThePlayer()
        {
            string text = Resources.Load<TextAsset>("Franchise/players").text;
            void Broken(string from, string to)
            {
                StringAssert.Contains(from, text);
                var file = JsonUtility.FromJson<CatalogFile>(text.Replace(from, to));
                var e = Assert.Throws<FormatException>(() => new Catalog(file, new SimRatingBook()));
                StringAssert.Contains("Boone Tarrant", e.Message);
            }
            Broken("STR 73, RBK 59, PBK 59, STA 49\"}", "STR 73, RBK 59, STA 49\"}");      // a rating his overall needs
            Broken("STR 73, RBK 59, PBK 59, STA 49\"}", "STR 173, RBK 59, PBK 60, STA 49\"}");
            Broken("\"Position\": \"C\", \"AlsoPlays\": \"G\"", "\"Position\": \"C\", \"AlsoPlays\": \"CB\"");
        }
    }
}
