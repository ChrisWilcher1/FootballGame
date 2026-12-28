using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.FranchiseUI;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>
    /// The team saved online: the server's own rules behind a pretend connection that can be cut before or after a
    /// request arrives, and phones with a save of their own.
    /// </summary>
    public class TeamAccountTests
    {
        /// <summary>What the real module does, without the network: everything goes through JSON, one record for each account.</summary>
        sealed class PretendServer
        {
            public readonly Dictionary<string, string> Records = new Dictionary<string, string>();
            public readonly AccountRules Rules = new AccountRules(TeamSession.LoadCatalog(), new SimRatingBook(), new ClubBook());
            public AccountRecord Of(string account) => Records.TryGetValue(account, out var r) ? JsonUtility.FromJson<AccountRecord>(r) : null;

            public string Answer(string account, string json)
            {
                var reply = Rules.Handle(Of(account), JsonUtility.FromJson<SyncRequest>(json), out var store);
                if (store != null) Records[account] = JsonUtility.ToJson(store);
                return JsonUtility.ToJson(reply);
            }
        }

        sealed class Phone : ITeamServer, ISyncNotesStore
        {
            readonly PretendServer _server; readonly string _file;
            public string SignedIn; public bool NoSignal, LoseAnswer; public Action OnTheWay;
            public int Sent, Replaced, Longest; public TeamSync Sync;
            string _notes;

            public Phone(PretendServer server, string file, string account)
            {
                _server = server; _file = file; SignedIn = account; Restart();
            }
            /// <summary>The game is closed and opened again.</summary>
            public void Restart() { Sync = new TeamSync(Open, this, this); Sync.Replaced += () => Replaced++; }
            public TeamService Open() { var t = new TeamService(TeamSession.LoadCatalog(), new SimRatingBook(), new TeamStore(_file), new ClubBook()); t.Open(); return t; }

            public Task<string> Account() => NoSignal ? throw new ServerUnreachable("no signal") : Task.FromResult(SignedIn);
            public Task<SyncReply> Send(SyncRequest r)
            {
                Sent++;
                string json = JsonUtility.ToJson(r); Longest = Math.Max(Longest, json.Length);
                string answer = _server.Answer(SignedIn, json);
                var way = OnTheWay; OnTheWay = null; way?.Invoke();
                if (LoseAnswer) { LoseAnswer = false; throw new ServerUnreachable("the answer got lost"); }
                return Task.FromResult(JsonUtility.FromJson<SyncReply>(answer));
            }
            public SyncNotes Load() => _notes == null ? new SyncNotes() : JsonUtility.FromJson<SyncNotes>(_notes);
            public void Save(SyncNotes n) => _notes = JsonUtility.ToJson(n);

            public void Run() { var t = Sync.Run(); Assert.IsTrue(t.IsCompleted); t.GetAwaiter().GetResult(); }
            public void Keep(bool mine) { var t = Sync.Keep(mine); Assert.IsTrue(t.IsCompleted); t.GetAwaiter().GetResult(); }
        }

        string _dir; PretendServer _server;

        [SetUp] public void Clean() { _dir = Path.Combine(Application.temporaryCachePath, "team_account_test"); if (Directory.Exists(_dir)) Directory.Delete(_dir, true); Directory.CreateDirectory(_dir); _server = new PretendServer(); }
        [TearDown] public void Tidy() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        Phone New(string name, string account = "ann") => new Phone(_server, Path.Combine(_dir, name + ".json"), account);

        static void SetUp(Phone p, string name = "Comets", OffenseStyle o = OffenseStyle.PassHeavy, DefenseStyle d = DefenseStyle.Coverage)
        {
            var t = p.Open();
            Assert.IsNull(t.SetStyles(o, d));
            Rename(t, name);
            Assert.IsNull(t.GoToStep(SetupStep.Done));
        }
        static void Rename(TeamService t, string name) { var id = t.Identity.Copy(); id.Name = name; Assert.IsNull(t.SetIdentity(id)); }
        static void Swap(TeamService t)
        {
            foreach (var a in t.Players()) foreach (var b in t.Players())
                if (a.Spot >= 0 && b.Spot < 0 && t.PreviewSwap(a.Id, b.Id).Allowed) { Assert.IsNull(t.Swap(a.Id, b.Id)); return; }
            Assert.Fail("nobody to swap");
        }
        static bool Same(FranchiseState a, FranchiseState b) => AccountRules.Same(a, b);

        [Test]
        public void ANewTeamIsSavedOnlineAndComesBackOnANewPhone()
        {
            var a = New("a"); SetUp(a); a.Run();
            Assert.AreEqual(SyncState.Saved, a.Sync.State);
            var t = a.Open(); Swap(t); Assert.IsNull(t.StartSeason(7)); Assert.IsNull(t.RecordGame(1, 1, 14, 6)); a.Run();
            Assert.IsTrue(Same(a.Open().Saved(), _server.Of("ann").Team));

            var b = New("b"); b.Open(); b.Run();
            Assert.AreEqual(SyncState.Saved, b.Sync.State); Assert.AreEqual(1, b.Replaced, "the screen is told");
            Assert.IsTrue(Same(a.Open().Saved(), b.Open().Saved()));
            Assert.AreEqual(a.Open().Power, b.Open().Power);
        }

        [Test]
        public void NothingIsSentBeforeTheTeamIsSetUp()
        {
            var a = New("a"); Rename(a.Open(), "Half Done"); a.Run();
            Assert.IsNull(_server.Of("ann")); Assert.AreEqual(SyncState.Unknown, a.Sync.State);
        }

        [Test]
        public void WithoutASignalEverythingWorksAndGoesUpLater()
        {
            var a = New("a"); SetUp(a); a.NoSignal = true; a.Run();
            Assert.AreEqual(SyncState.Offline, a.Sync.State);
            Swap(a.Open()); a.Run(); Assert.IsNull(_server.Of("ann"));
            a.NoSignal = false; a.Restart(); a.Run();
            Assert.AreEqual(SyncState.Saved, a.Sync.State);
            Assert.IsTrue(Same(a.Open().Saved(), _server.Of("ann").Team));
        }

        [Test]
        public void ALostAnswerNeverLooksLikeAnotherPhone()
        {
            var a = New("a"); SetUp(a); a.Run();
            for (int i = 0; i < 3; i++) { Rename(a.Open(), "Comets " + i); a.LoseAnswer = true; a.Run(); Assert.AreEqual(SyncState.Offline, a.Sync.State); a.Restart(); }
            Rename(a.Open(), "Meteors"); a.Run();
            Assert.AreEqual(SyncState.Saved, a.Sync.State);
            Assert.AreEqual("Meteors", _server.Of("ann").Team.Identity.Name); Assert.AreEqual(5, _server.Of("ann").Revision, "each change once");
        }

        [Test]
        public void TheSameRequestTwiceCountsOnce()
        {
            var a = New("a"); SetUp(a);
            var ask = new SyncRequest { Id = "one", Team = a.Open().Saved() };
            Assert.AreEqual(SyncResult.Saved, _server.Rules.Handle(null, ask, out var first).Result);
            Assert.AreEqual(SyncResult.Saved, _server.Rules.Handle(first, ask, out var second).Result);
            Assert.IsNull(second); Assert.AreEqual(1, first.Revision);
        }

        [Test]
        public void AChangeMadeWhileSendingGoesUpToo()
        {
            var a = New("a"); SetUp(a); a.OnTheWay = () => Rename(a.Open(), "Late"); a.Run();
            Assert.AreEqual("Late", a.Open().Identity.Name); Assert.AreEqual("Late", _server.Of("ann").Team.Identity.Name);
            Assert.AreEqual(SyncState.Saved, a.Sync.State);
        }

        [Test]
        public void AnotherPhonesChangeArrivesHere()
        {
            var a = New("a"); SetUp(a); a.Run(); var b = New("b"); b.Open(); b.Run();
            Rename(b.Open(), "Meteors"); b.Run();
            a.Run();
            Assert.AreEqual("Meteors", a.Open().Identity.Name); Assert.AreEqual(1, a.Replaced);
            int sent = a.Sent; a.Run(); Assert.AreEqual(sent + 1, a.Sent); Assert.AreEqual(1, a.Replaced, "nothing new, nothing replaced");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WhenBothPhonesChangedItTheOwnerPicks(bool mine)
        {
            var a = New("a"); SetUp(a); a.Run(); var b = New("b"); b.Open(); b.Run();
            Rename(b.Open(), "Theirs"); b.Run(); Rename(a.Open(), "Mine"); a.Run();
            Assert.AreEqual(SyncState.Choose, a.Sync.State); Assert.AreEqual("Theirs", a.Sync.Theirs.Identity.Name); Assert.Greater(a.Sync.TheirOvr, 40);
            Assert.AreEqual("Mine", a.Open().Identity.Name, "nothing is lost before he picks"); Assert.AreEqual("Theirs", _server.Of("ann").Team.Identity.Name);
            a.Keep(mine);
            string kept = mine ? "Mine" : "Theirs";
            Assert.AreEqual(SyncState.Saved, a.Sync.State); Assert.AreEqual(kept, a.Open().Identity.Name); Assert.AreEqual(kept, _server.Of("ann").Team.Identity.Name);
            b.Run(); Assert.AreEqual(kept, b.Open().Identity.Name);
        }

        [Test]
        public void ANewTeamDoesNotReplaceTheOneOnline()
        {
            var a = New("a"); SetUp(a, "Old Team"); a.Run();
            var b = New("b"); b.NoSignal = true; SetUp(b, "New Team"); b.Run(); b.NoSignal = false; b.Run();
            Assert.AreEqual(SyncState.Choose, b.Sync.State); Assert.AreEqual("Old Team", _server.Of("ann").Team.Identity.Name);
        }

        [Test]
        public void SigningInAsSomebodyElseBringsHisTeam()
        {
            var a = New("a"); SetUp(a, "Ann Team"); a.Run();
            var b = New("b", "bob"); SetUp(b, "Bob Team"); b.Run();
            a.SignedIn = "bob"; a.Run();
            Assert.AreEqual("Bob Team", a.Open().Identity.Name); Assert.AreEqual("Ann Team", _server.Of("ann").Team.Identity.Name);
            a.SignedIn = "ann"; a.Run(); Assert.AreEqual("Ann Team", a.Open().Identity.Name);
        }

        [Test]
        public void ThePhoneCantMakePlayersOrLevels()
        {
            var a = New("a"); SetUp(a, o: OffenseStyle.RunHeavy, d: DefenseStyle.Physical);
            var s = a.Open().Saved(); s.Players[0].Level = 40;
            var reply = _server.Rules.Handle(null, new SyncRequest { Id = "1", Team = s }, out var kept);
            Assert.AreEqual(SyncResult.Saved, reply.Result); Assert.AreEqual(1, kept.Team.Players[0].Level);
            // a player who wasn't in his first team: the whole list goes back to what his styles bring
            var catalog = TeamSession.LoadCatalog();
            var other = catalog.Players.First(p => p.Pos == catalog.Find(s.Players[3].TemplateId).Pos && !Array.Exists(s.Players, q => q.TemplateId == p.Id));
            s = a.Open().Saved(); s.Players[3].TemplateId = other.Id;
            _server.Rules.Handle(kept, new SyncRequest { Id = "2", BaseRevision = 1, Team = s }, out var after);
            Assert.IsFalse(Array.Exists(after.Team.Players, p => p.TemplateId == other.Id));
            _server.Rules.Handle(null, new SyncRequest { Id = "3", Team = s }, out after);
            Assert.IsFalse(Array.Exists(after.Team.Players, p => p.TemplateId == other.Id));
        }

        [Test]
        public void IllegalTeamsAreRefusedAndNothingChanges()
        {
            var a = New("a"); SetUp(a); a.Run(); var now = _server.Of("ann");
            void Bad(Action<FranchiseState> spoil)
            {
                var s = a.Open().Saved(); spoil(s);
                var r = _server.Rules.Handle(now, new SyncRequest { Id = Guid.NewGuid().ToString(), BaseRevision = now.Revision, Team = s }, out var store);
                Assert.AreEqual(SyncResult.Refused, r.Result); Assert.IsNotEmpty(r.Problem); Assert.IsNull(store);
            }
            Bad(s => { var t = s.Starters[3]; s.Starters[3] = s.Starters[13]; s.Starters[13] = t; });   // a safety at quarterback
            Bad(s => s.Starters[0] = s.Starters[1]);
            Bad(s => s.Starters[0] = "nobody");
            Bad(s => s.Starters = new string[3]);
            Bad(s => s.Identity.Name = new string('x', 500));
            Bad(s => s.OffenseStyle = (OffenseStyle)9);
            Bad(s => s.Setup = SetupStep.Roster);
            Bad(s => s.Season = new SeasonState { Number = 1 });
        }

        [Test]
        public void AnOlderGameIsToldToUpdateAndANewerOneWaits()
        {
            var a = New("a"); SetUp(a); a.Run(); var now = _server.Of("ann"); var team = a.Open().Saved();
            Assert.AreEqual(SyncResult.UpdateGame, _server.Rules.Handle(now, new SyncRequest { SaveVersion = FranchiseState.CurrentVersion - 1, Look = true }, out var s1).Result);
            Assert.AreEqual(SyncResult.ServerBehind, _server.Rules.Handle(now, new SyncRequest { SaveVersion = FranchiseState.CurrentVersion + 1, Id = "x", Team = team }, out var s2).Result);
            Assert.IsNull(s1); Assert.IsNull(s2);
        }

        [Test]
        public void EveryFirstTeamKeepsItsPlayersAndAWholeSeasonFitsInARequest()
        {
            foreach (OffenseStyle o in Enum.GetValues(typeof(OffenseStyle)))
                foreach (DefenseStyle d in Enum.GetValues(typeof(DefenseStyle)))
                {
                    var a = New($"{o}{d}", $"{o}{d}"); SetUp(a, o: o, d: d);
                    var t = a.Open(); Assert.IsNull(t.SetStyles(OffenseStyle.Balanced, DefenseStyle.Balanced));   // later: the players stay
                    Assert.IsNull(t.StartSeason(5)); for (SeasonGame g; (g = SeasonRules.Next(t.Season)) != null;) Assert.IsNull(t.RecordGame(1, g.Round, 21, 7));
                    a.Run();
                    Assert.AreEqual(SyncState.Saved, a.Sync.State); Assert.AreEqual(0, a.Replaced);
                    Assert.Less(a.Longest, 32 * 1024);
                }
        }
    }
}
