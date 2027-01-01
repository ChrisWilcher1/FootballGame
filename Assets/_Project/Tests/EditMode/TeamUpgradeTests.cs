using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.FranchiseUI;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using Position = FootballGame.Franchise.Position;

namespace FootballGame.Tests
{
    /// <summary>
    /// Coins, XP and upgrades (My Team step 6): the right price, never past a ceiling, never without a Skill Point or Coins,
    /// never twice from one tap, and online matches that pay only when the server agrees.
    /// </summary>
    public class TeamUpgradeTests
    {
        sealed class Server
        {
            public readonly Dictionary<string, string> Accounts = new Dictionary<string, string>(), Sides = new Dictionary<string, string>();
            public readonly AccountRules Rules = new AccountRules(TeamSession.LoadCatalog(), new SimRatingBook(), new ClubBook());
            public long Now = 1_800_000_000;
            public AccountRecord Of(string who) => Accounts.TryGetValue(who, out var r) ? JsonUtility.FromJson<AccountRecord>(r) : null;
            MatchSide Side(string match, string who) => Sides.TryGetValue(match + "/" + who, out var s) ? JsonUtility.FromJson<MatchSide>(s) : null;

            public void Change(string who, Action<AccountRecord> how) { var r = Of(who); how(r); r.Revision++; Accounts[who] = JsonUtility.ToJson(r); }

            public string Answer(string who, string json)
            {
                var ask = JsonUtility.FromJson<SyncRequest>(json); SyncReply reply; AccountRecord store;
                if (ask.IsMatch)
                {
                    reply = Rules.HandleMatch(Of(who), ask, who, Side(ask.Match.Id, who), Side(ask.Match.Id, ask.Match.Opponent), Now, out store, out var side);
                    if (side != null) Sides[ask.Match.Id + "/" + who] = JsonUtility.ToJson(side);
                }
                else reply = Rules.Handle(Of(who), ask, out store);
                if (store != null) Accounts[who] = JsonUtility.ToJson(store);
                return JsonUtility.ToJson(reply);
            }
        }

        sealed class Phone : ITeamServer, ISyncNotesStore, IMatchListStore
        {
            readonly Server _server; readonly string _file, _who; string _notes, _matches;
            public bool NoSignal, LoseAnswer; public TeamSync Sync; public readonly List<MatchPay> Paid = new List<MatchPay>(); public int Replaced;
            public Phone(Server server, string file, string who) { _server = server; _file = file; _who = who; Restart(); }
            public void Restart() { Sync = new TeamSync(Open, this, this, this); Sync.Decided += Paid.Add; Sync.Replaced += () => Replaced++; }
            public TeamService Open() { var t = new TeamService(TeamSession.LoadCatalog(), new SimRatingBook(), new TeamStore(_file), new ClubBook()); t.Open(); return t; }
            public Task<string> Account() => NoSignal ? throw new ServerUnreachable("no signal") : Task.FromResult(_who);
            public Task<SyncReply> Send(SyncRequest r)
            {
                if (NoSignal) throw new ServerUnreachable("no signal");
                string answer = _server.Answer(_who, JsonUtility.ToJson(r));
                if (LoseAnswer) { LoseAnswer = false; throw new ServerUnreachable("the answer got lost"); }
                return Task.FromResult(JsonUtility.FromJson<SyncReply>(answer));
            }
            SyncNotes ISyncNotesStore.Load() => _notes == null ? new SyncNotes() : JsonUtility.FromJson<SyncNotes>(_notes);
            public void Save(SyncNotes n) => _notes = JsonUtility.ToJson(n);
            MatchList IMatchListStore.Load() => _matches == null ? new MatchList() : JsonUtility.FromJson<MatchList>(_matches);
            public void Save(MatchList l) => _matches = JsonUtility.ToJson(l);

            static T Done<T>(Task<T> t) { Assert.IsTrue(t.IsCompleted); return t.GetAwaiter().GetResult(); }
            static void Done(Task t) { Assert.IsTrue(t.IsCompleted); t.GetAwaiter().GetResult(); }
            public void Run() => Done(Sync.Run());
            public string Buy(params Purchase[] list) => Done(Sync.Buy(list));
            public void Report(MatchNote n) => Done(Sync.Report(n));
            public MatchNote Note(string id, string them, string theirRoster) => new MatchNote { Id = id, Account = _who, Opponent = them, TheirRoster = theirRoster };
            public string Code => AccountRules.RosterCode(Open().Snapshot());
        }

        string _dir; Server _server;
        [SetUp] public void Clean() { _dir = Path.Combine(Application.temporaryCachePath, "team_upgrade_test"); if (Directory.Exists(_dir)) Directory.Delete(_dir, true); Directory.CreateDirectory(_dir); _server = new Server(); }
        [TearDown] public void Tidy() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        /// <summary>A phone with a team that is saved online.</summary>
        Phone Owner(string who, string file = null) { var p = new Phone(_server, Path.Combine(_dir, (file ?? who) + ".json"), who); var t = p.Open(); if (file == null) Assert.IsNull(t.GoToStep(SetupStep.Done)); p.Run(); Assert.AreEqual(SyncState.Saved, p.Sync.State, p.Sync.Problem); return p; }
        void Give(Phone p, string who, int coins, int level) { _server.Change(who, r => { r.Team.Coins = coins; foreach (var x in r.Team.Players) x.Level = level; }); p.Run(); }
        static Purchase One(PlayerInfo p, string rating, int times = 1, bool free = false) => new Purchase { OwnedId = p.Id, Rating = rating, From = p.Ratings[rating], Times = times, Free = free };
        static PlayerInfo At(TeamService t, Position job) => t.Players().First(p => p.Job == job && p.Spot >= 0);

        // ------------------------------------------------------------------ the rules by themselves

        [Test]
        public void PricesAndLevelsAreTheApprovedOnes()
        {
            int total = 0, n = 0;
            for (int v = 62; v < 98; v += 2, n++) total += UpgradeRules.PriceAt(v);
            Assert.AreEqual(18, n); Assert.AreEqual(1125, total, "62 to 98, as in the specification");
            Assert.AreEqual(new[] { 15, 25, 35, 60, 80, 110, 250, 800 }, new[] { 69, 70, 79, 80, 89, 94, 95, 98 }.Select(UpgradeRules.PriceAt).ToArray());
            Assert.AreEqual(new[] { 290, 290, 460, 360, 700, 1200, 2300, 6000 }, new[] { 1, 20, 21, 33, 53, 64, 76, 77 }.Select(UpgradeRules.XpForNext).ToArray());
            var p = new OwnedPlayer();
            Assert.AreEqual(0, UpgradeRules.AddXp(p, 289)); Assert.AreEqual(2, UpgradeRules.AddXp(p, 291)); Assert.AreEqual(3, p.Level); Assert.AreEqual(0, p.Xp); Assert.AreEqual(2, UpgradeRules.PointsLeft(p));
        }

        [Test]
        public void NobodyStartsAboveHisCeilingAndSpeedHasAPositionLimit()
        {
            foreach (var t in TeamSession.LoadCatalog().Players)
            {
                Assert.AreEqual(2, UpgradeRules.SpecialtiesOf(t).Distinct().Count(), t.Name);
                foreach (var s in UpgradeRules.SpecialtiesOf(t)) Assert.IsTrue(UpgradeRules.HasJob(t.Pos, s), $"{t.Name}: {s} does something");
                foreach (var k in t.Start.Keys) Assert.That(UpgradeRules.Ceiling(t, k), Is.InRange(t.Start[k], 99), t.Name + " " + k);
                if (t.Pos == Position.G) { Assert.AreEqual(64, UpgradeRules.Ceiling(t, "SPD")); Assert.AreEqual(69, UpgradeRules.Ceiling(t, "AGI")); }
            }
            var deep = TeamSession.LoadCatalog().Players.First(t => t.Archetype == "Deep Threat" && t.Tier == Rarity.Uncommon);
            Assert.AreEqual(98, UpgradeRules.Ceiling(deep, "SPD")); Assert.AreEqual(99, UpgradeRules.Ceiling(deep, "ACL")); Assert.AreEqual(91, UpgradeRules.Ceiling(deep, "CTH"));
        }

        [Test]
        public void TheSplitRatingsStartAsTheOnesThatStoodInForThem()
        {
            var book = new SimRatingBook();
            foreach (var t in TeamSession.LoadCatalog().Players)
            {
                Assert.AreEqual(book.Overall(t.Base, t.Pos), book.Overall(t.Start, t.Pos), t.Name);
                foreach (var k in book.KeyRatings(t.Pos)) Assert.IsTrue(t.Start.ContainsKey(k), $"{t.Name} shows {k}");
            }
            // and the same match comes out of both
            var team = new Phone(_server, Path.Combine(_dir, "x.json"), "x").Open(); var now = team.Snapshot(); var before = team.Snapshot();
            var men = team.Players();
            for (int i = 0; i < before.Starters.Length; i++) before.Starters[i].Ratings = string.Join(", ", men[i].Template.Base.Select(r => r.Key + " " + r.Value));
            ulong Play(RosterSnapshot s)
            {
                var m = new Match(SnapshotToTeam.Build(s), Opponents.All[3].Build(), 77, Difficulty.Pro, -1);
                while (m.Phase != Phase.Final && m.TickNo < 200000) m.Tick(default, default, 1.0 / 60);
                Assert.AreEqual(Phase.Final, m.Phase);
                return m.StateHash();
            }
            Assert.AreEqual(Play(before), Play(now));
        }

        // ------------------------------------------------------------------ buying

        [Test]
        public void AnUpgradeTakesOnePointAndTheRightCoinsAndAddsTwo()
        {
            var a = Owner("ann"); Assert.AreEqual(1000, a.Open().Coins); Give(a, "ann", 1000, 4);
            var t = a.Open(); var qb = At(t, Position.QB); int was = qb.Ratings["DAC"];
            var see = t.Preview(One(qb, "DAC", 2));
            Assert.IsTrue(see.Allowed, see.Problem); Assert.AreEqual(UpgradeRules.PriceAt(was) + UpgradeRules.PriceAt(was + 2), see.Coins); Assert.AreEqual(2, see.Points); Assert.Greater(see.PowerAfter, see.PowerBefore);
            Assert.AreEqual(was, At(a.Open(), Position.QB).Ratings["DAC"], "looking changes nothing");
            a.Replaced = 0; Assert.IsNull(a.Buy(One(qb, "DAC", 2)));
            t = a.Open(); var now = At(t, Position.QB);
            Assert.AreEqual(was + 4, now.Ratings["DAC"]); Assert.AreEqual(qb.Ratings["SAC"], now.Ratings["SAC"]); Assert.AreEqual(1, now.Points); Assert.AreEqual(1000 - see.Coins, t.Coins);
            Assert.AreEqual(see.PowerAfter, t.Power, 1e-9, "what was shown is what happened"); Assert.AreEqual(t.After(see, qb.Id).Overall, now.Overall);
            Assert.IsTrue(AccountRules.Same(t.Saved(), _server.Of("ann").Team));
            a.Run(); Assert.AreEqual(SyncState.Saved, a.Sync.State); Assert.AreEqual(0, a.Replaced, "the screen isn't pulled away");
            StringAssert.Contains("DAC " + (was + 4), t.Snapshot().Starters[now.Spot].Ratings, "the match gets it");
        }

        [Test]
        public void NothingGoesPastACeilingOrWithoutPointsOrCoins()
        {
            var a = Owner("ann"); var qb = At(a.Open(), Position.QB);
            StringAssert.Contains("Skill Points", a.Buy(One(qb, "DAC")), "level 1 has none");
            Give(a, "ann", 14, 50); StringAssert.Contains("Coins", a.Buy(One(qb, "DAC")));
            Give(a, "ann", 100000, 60); qb = At(a.Open(), Position.QB);
            int top = UpgradeRules.Ceiling(qb.Template, "SPD"), steps = (top - qb.Ratings["SPD"] + 1) / 2;
            StringAssert.Contains("higher than " + top, a.Buy(One(qb, "SPD", steps + 1))); Assert.AreEqual(100000, a.Open().Coins, "all or nothing");
            Assert.IsNull(a.Buy(One(qb, "SPD", steps))); qb = At(a.Open(), Position.QB);
            Assert.AreEqual(top, qb.Ratings["SPD"]); Assert.IsNotNull(a.Buy(One(qb, "SPD")));
            Assert.IsNotNull(a.Buy(One(qb, "AWR")), "a rating that does nothing isn't for sale"); Assert.IsNotNull(a.Buy(new Purchase { OwnedId = qb.Id, Rating = "XYZ" })); Assert.IsNotNull(a.Buy(new Purchase { OwnedId = "nobody", Rating = "SPD" }));
            Assert.IsNotNull(a.Buy(One(qb, "PWR", -3))); Assert.IsNotNull(a.Buy());
        }

        [Test]
        public void TheFreeUpgradeWorksOnce()
        {
            var a = Owner("ann"); var t = a.Open(); Assert.AreEqual(1, t.FreeUpgrades); var qb = At(t, Position.QB); var wr = At(t, Position.WR);
            Assert.IsNull(a.Buy(One(qb, "PWR", free: true)));
            t = a.Open(); Assert.AreEqual(0, t.FreeUpgrades); Assert.AreEqual(1000, t.Coins); Assert.AreEqual(qb.Ratings["PWR"] + 2, At(t, Position.QB).Ratings["PWR"]); Assert.AreEqual(0, At(t, Position.QB).Points);
            Assert.IsNotNull(a.Buy(One(wr, "CTH", free: true)));
        }

        [Test]
        public void OneTapNeverCountsTwice()
        {
            var a = Owner("ann"); Give(a, "ann", 1000, 5); var qb = At(a.Open(), Position.QB);
            string twice = JsonUtility.ToJson(new SyncRequest { Id = "same", Buy = new[] { One(qb, "DAC") } });
            _server.Answer("ann", twice); _server.Answer("ann", twice);
            var r = _server.Of("ann"); Assert.AreEqual(1000 - UpgradeRules.PriceAt(qb.Ratings["DAC"]), r.Team.Coins);
            StringAssert.Contains("changed", a.Buy(One(qb, "DAC")), "a second tap on the old screen");
            Assert.AreEqual(qb.Ratings["DAC"] + 2, At(a.Open(), Position.QB).Ratings["DAC"], "and the screen catches up");
            Assert.AreEqual(r.Team.Coins, _server.Of("ann").Team.Coins);
        }

        [Test]
        public void AConnectionLostInTheMiddleNeitherPaysTwiceNorLosesTheUpgrade()
        {
            var a = Owner("ann"); Give(a, "ann", 1000, 5); var qb = At(a.Open(), Position.QB);
            a.NoSignal = true; StringAssert.Contains("No connection", a.Buy(One(qb, "DAC"))); a.NoSignal = false;
            Assert.AreEqual(1000, _server.Of("ann").Team.Coins, "it never arrived");
            a.LoseAnswer = true; StringAssert.Contains("No connection", a.Buy(One(qb, "DAC")));   // it arrived, and the answer didn't
            Assert.AreEqual(1000, a.Open().Coins);
            var id = a.Open().Identity.Copy(); id.Name = "Comets"; Assert.IsNull(a.Open().SetIdentity(id));   // he goes on with something else meanwhile
            a.Restart(); a.Run();
            Assert.AreEqual(SyncState.Saved, a.Sync.State); Assert.AreEqual(qb.Ratings["DAC"] + 2, At(a.Open(), Position.QB).Ratings["DAC"]); Assert.AreEqual(1000 - UpgradeRules.PriceAt(qb.Ratings["DAC"]), a.Open().Coins);
            Assert.AreEqual("Comets", _server.Of("ann").Team.Identity.Name); Assert.AreEqual("Comets", a.Open().Identity.Name);
        }

        [Test]
        public void AnUpgradeOnOnePhoneIsNoConflictOnTheOther()
        {
            var a = Owner("ann"); Give(a, "ann", 1000, 5); var b = Owner("ann", "second");
            var qb = At(a.Open(), Position.QB); Assert.IsNull(a.Buy(One(qb, "DAC")));
            var id = b.Open().Identity.Copy(); id.Name = "Comets"; Assert.IsNull(b.Open().SetIdentity(id)); b.Run();
            Assert.AreEqual(SyncState.Saved, b.Sync.State, "he isn't asked which team"); Assert.AreEqual(qb.Ratings["DAC"] + 2, At(b.Open(), Position.QB).Ratings["DAC"]);
            a.Run(); Assert.AreEqual("Comets", a.Open().Identity.Name);
        }

        [Test]
        public void ThePhoneCantMakeCoinsOrRatings()
        {
            var a = Owner("ann"); var s = a.Open().Saved();
            s.Coins = 999999; s.Xp = 99999; s.FreeUpgrades = 9; s.Players[0].Extra = 50; s.Players[0].Ups = new[] { new RatingUp { Rating = "SPD", Times = 9, Added = 18 } }; s.Identity.Name = "Cheats";
            _server.Answer("ann", JsonUtility.ToJson(new SyncRequest { Id = "1", Replace = true, Team = s }));
            var r = _server.Of("ann").Team; Assert.AreEqual("Cheats", r.Identity.Name); Assert.AreEqual(1000, r.Coins); Assert.AreEqual(0, r.Xp); Assert.AreEqual(1, r.FreeUpgrades); Assert.AreEqual(0, r.Players[0].Ups.Length);
            _server.Answer("new", JsonUtility.ToJson(new SyncRequest { Id = "1", Team = s })); Assert.AreEqual(1000, _server.Of("new").Team.Coins); Assert.AreEqual(0, _server.Of("new").Team.Players[0].Ups.Length);
        }

        [Test]
        public void SuggestedUpgradesCanAllBeBoughtAndHelp()
        {
            var a = Owner("ann"); Assert.IsEmpty(a.Open().Suggest(), "nothing without Skill Points");
            foreach (var (coins, level) in new[] { (60, 3), (1000, 6), (60000, 70) })
            {
                Give(a, "ann", coins, level); var t = a.Open(); var list = t.Suggest(); Assert.IsNotEmpty(list);
                var see = t.Preview(list.ConvertAll(s => s.Buy).ToArray());
                Assert.IsTrue(see.Allowed, see.Problem); Assert.AreEqual(list.Sum(s => s.Coins), see.Coins); Assert.LessOrEqual(see.Coins, coins); Assert.Greater(see.PowerAfter, see.PowerBefore);
                foreach (var s in list) Assert.AreEqual(s.To, t.After(see, s.Player.Id).Ratings[s.Buy.Rating]);
                Assert.IsNull(a.Buy(list.ConvertAll(s => s.Buy).ToArray())); Assert.AreEqual(see.PowerAfter, a.Open().Power, 1e-9);
            }
        }

        [Test]
        public void ASaveFromBeforeCoinsKeepsItsTeamAndStartsWithTheSameAsEverybody()
        {
            string file = Path.Combine(_dir, "old.json"); var p = new Phone(_server, file, "old"); var t = p.Open(); Assert.IsNull(t.GoToStep(SetupStep.Done)); Assert.IsNull(t.StartSeason(4));
            string now = File.ReadAllText(file);
            var old = JsonUtility.FromJson<Before>(now); old.Version = 2; string text = JsonUtility.ToJson(old); StringAssert.DoesNotContain("Coins", text); StringAssert.DoesNotContain("Ups", text);
            File.WriteAllText(file, text);
            var back = p.Open(); Assert.AreEqual(LoadResult.Ok, back.Opened); Assert.AreEqual(1000, back.Coins); Assert.AreEqual(1, back.FreeUpgrades); Assert.AreEqual(1, back.Season.Number); Assert.AreEqual(t.Power, back.Power);
            Assert.AreEqual(text, File.ReadAllText(file + ".v2"), "the old file stays");
            // the server's record from before is read the same way
            p.Run(); var r = _server.Of("old"); r.Team.Version = 2; r.Team.Coins = 0; r.Team.FreeUpgrades = 0; r.Chosen = 0; _server.Accounts["old"] = JsonUtility.ToJson(r);
            Assert.IsNull(p.Buy(One(At(p.Open(), Position.QB), "DAC", free: true))); Assert.AreEqual(1000, _server.Of("old").Team.Coins);
        }
        [Serializable] sealed class Before { public int Version, Revision; public TeamIdentity Identity; public Man[] Players; public string[] Starters; public OffenseStyle OffenseStyle; public DefenseStyle DefenseStyle; public SetupStep Setup; public SeasonState Season; }
        [Serializable] sealed class Man { public string OwnedId, TemplateId; public int Level; }

        // ------------------------------------------------------------------ online matches

        static MatchNote End(MatchNote n, MatchEnd how, int us, int them, int? result = null)
        { return new MatchNote { Id = n.Id, Account = n.Account, Opponent = n.Opponent, TheirRoster = n.TheirRoster, Over = true, How = how, Us = us, Them = them, Result = result ?? Math.Sign(us - them), Game = "f00d" }; }

        (Phone a, Phone b, MatchNote na, MatchNote nb) Kickoff(string id = "m1", Phone a = null, Phone b = null)
        {
            a = a ?? Owner("ann"); b = b ?? Owner("bob");
            var na = a.Note(id, "bob", b.Code); var nb = b.Note(id, "ann", a.Code);
            a.Report(na); b.Report(nb); Assert.AreEqual(1, a.Sync.Undecided.Length);
            return (a, b, na, nb);
        }

        [Test]
        public void AMatchPaysOnceWhenBothPhonesAgree()
        {
            var (a, b, na, nb) = Kickoff();
            a.Report(End(na, MatchEnd.Played, 21, 14)); Assert.IsEmpty(a.Paid, "one phone's word isn't enough"); Assert.AreEqual(1000, a.Open().Coins);
            b.Report(End(nb, MatchEnd.Played, 14, 21)); a.Run();
            var w = a.Paid.Single(); var l = b.Paid.Single();
            Assert.AreEqual((MatchState.Counted, 1, 100, 100), (w.State, w.Result, w.Coins, w.Xp)); Assert.AreEqual((MatchState.Counted, -1, 0, 60), (l.State, l.Result, l.Coins, l.Xp));
            var t = a.Open(); Assert.AreEqual(1100, t.Coins); Assert.AreEqual(100, t.TeamXp); Assert.AreEqual(1, t.Wins); Assert.AreEqual(1, b.Open().Matches);
            foreach (var p in t.Players()) Assert.AreEqual(p.Spot >= 0 ? 100 : 0, p.Owned.Xp, "starters only");
            for (int i = 0; i < 3; i++) { a.Report(End(na, MatchEnd.Played, 21, 14)); a.Restart(); a.Run(); }
            Assert.AreEqual(1100, _server.Of("ann").Team.Coins); Assert.AreEqual(1100, a.Open().Coins);
            Assert.AreEqual(SyncState.Saved, a.Sync.State); Assert.AreEqual(0, a.Replaced);
        }

        [Test]
        public void EnoughXpBringsALevelAndASkillPoint()
        {
            Phone a = null, b = null;
            for (int i = 0; i < 3; i++) { MatchNote na, nb; (a, b, na, nb) = Kickoff("m" + i, a, b); b.Report(End(nb, MatchEnd.Played, 0, 7)); a.Report(End(na, MatchEnd.Played, 7, 0)); }
            Assert.AreEqual(14, a.Paid[2].LevelUps.Length); Assert.AreEqual(2, a.Open().TeamLevel); Assert.AreEqual((1, 2), (a.Paid[2].TeamLevelBefore, a.Paid[2].TeamLevel));
            var qb = At(a.Open(), Position.QB); Assert.AreEqual(2, qb.Owned.Level); Assert.AreEqual(1, qb.Points); Assert.IsNull(a.Buy(One(qb, "DAC")));
        }

        [Test]
        public void DifferentStoriesOrTeamsPayNobody()
        {
            var (a, b, na, nb) = Kickoff();
            a.Report(End(na, MatchEnd.Played, 21, 14)); b.Report(End(nb, MatchEnd.Played, 21, 14)); a.Run();
            Assert.AreEqual(MatchState.NoGame, a.Paid.Single().State); Assert.AreEqual(MatchState.NoGame, b.Paid.Single().State); Assert.AreEqual(1000, a.Open().Coins);
            // a phone that shows a better team than the server knows
            var n2 = a.Note("m2", "bob", "0123456789abcdef"); var n3 = b.Note("m2", "ann", a.Code); a.Report(n2); b.Report(n3);
            a.Report(End(n2, MatchEnd.Played, 7, 0)); b.Report(End(n3, MatchEnd.Played, 0, 7)); a.Run();
            Assert.AreEqual(MatchState.NoGame, a.Paid[1].State); Assert.AreEqual(1000, a.Open().Coins);
        }

        [Test]
        public void LeavingLosesWithoutXpAndTheOtherIsPaid()
        {
            var (a, b, na, nb) = Kickoff();
            b.Report(End(nb, MatchEnd.Left, 7, 0, -1)); Assert.AreEqual((-1, 0, 0), (b.Paid[0].Result, b.Paid[0].Coins, b.Paid[0].Xp)); Assert.AreEqual(1, b.Open().Matches);
            a.Report(End(na, MatchEnd.LostLine, 0, 7, 0)); Assert.AreEqual((1, 100, 100), (a.Paid[0].Result, a.Paid[0].Coins, a.Paid[0].Xp), "his phone saw only a dead line");
        }

        [Test]
        public void AGameClosedInTheMiddleIsALossTheNextTimeItOpens()
        {
            var (a, b, na, nb) = Kickoff();
            a.Report(End(na, MatchEnd.LostLine, 0, 7, 0)); Assert.IsEmpty(a.Paid);
            _server.Now += AccountRules.WaitForThem - 1; a.Run(); Assert.IsEmpty(a.Paid, "the other phone still has time");
            _server.Now += 1; a.Run(); Assert.AreEqual((1, 100), (a.Paid[0].Result, a.Paid[0].Coins), "the one who stayed is believed");
            b.Sync.CloseLeftMatches("m1"); Assert.IsFalse(b.Sync.Undecided[0].Over, "not while it is being played");
            b.Restart(); b.Sync.CloseLeftMatches(); b.Run(); Assert.AreEqual(-1, b.Paid[0].Result); Assert.AreEqual(0, b.Paid[0].Xp);
        }

        [Test]
        public void AConnectionBothLostDoesntCount()
        {
            var (a, b, na, nb) = Kickoff(); a.Report(End(na, MatchEnd.LostLine, 3, 7, 0)); b.Report(End(nb, MatchEnd.LostLine, 7, 3, 0)); a.Run();
            Assert.AreEqual(MatchState.NoGame, a.Paid[0].State); Assert.AreEqual(MatchState.NoGame, b.Paid[0].State); Assert.AreEqual(0, a.Open().Matches);
        }

        [Test]
        public void WithoutASignalAMatchIsReportedLater()
        {
            var (a, b, na, nb) = Kickoff(); b.Report(End(nb, MatchEnd.Played, 14, 21));
            a.NoSignal = true; a.Report(End(na, MatchEnd.Played, 21, 14)); Assert.AreEqual(1, a.Sync.Undecided.Length);
            a.NoSignal = false; a.Restart(); a.LoseAnswer = true; a.Run(); a.Run(); a.Run();
            Assert.AreEqual(1100, a.Open().Coins); Assert.AreEqual(0, a.Sync.Undecided.Length);
        }

        [Test]
        public void TheDailyLimitsHold()
        {
            var a = Owner("ann"); var others = Enumerable.Range(0, 4).Select(i => Owner("p" + i)).ToArray(); int n = 0;
            void Win(int i)
            {
                string who = "p" + i, id = "d" + n++; var na = a.Note(id, who, others[i].Code); var nb = others[i].Note(id, "ann", a.Code);
                a.Report(na); others[i].Report(nb); others[i].Report(End(nb, MatchEnd.Played, 0, 7)); a.Report(End(na, MatchEnd.Played, 7, 0));
            }
            for (int k = 0; k < 4; k++) Win(0);
            Assert.AreEqual(1300, a.Open().Coins, "three against the same one"); Assert.AreEqual(0, a.Paid[3].Xp); StringAssert.Contains("same opponent", a.Paid[3].Why); Assert.AreEqual(4, a.Open().Wins);
            for (int i = 1; i < 4; i++) for (int k = 0; k < 3; k++) Win(i);
            Assert.AreEqual(2000, a.Open().Coins, "ten wins a day pay"); Assert.AreEqual(1200, a.Open().TeamXp, "XP goes on");
            _server.Now += 86400; Win(0); Assert.AreEqual(2100, a.Open().Coins);
        }

        [Test]
        public void MadeUpMatchesAreRefused()
        {
            var a = Owner("ann"); var b = Owner("bob");
            SyncReply Ask(MatchNote n) => JsonUtility.FromJson<SyncReply>(_server.Answer("ann", JsonUtility.ToJson(new SyncRequest { Id = "q", IsMatch = true, Match = n })));
            Assert.AreEqual(SyncResult.Refused, Ask(a.Note("m/../x", "bob", "1")).Result); Assert.AreEqual(SyncResult.Refused, Ask(a.Note("m", "ann", "1")).Result);
            var alone = End(a.Note("solo", "bob", b.Code), MatchEnd.Played, 50, 0); Assert.AreEqual(MatchState.Waiting, Ask(alone).Match.State);
            _server.Now += AccountRules.WaitForThem + 1; Assert.AreEqual(MatchState.Waiting, Ask(alone).Match.State, "the other player never began it");
            _server.Now += AccountRules.GiveUp; Assert.AreEqual(MatchState.NoGame, Ask(alone).Match.State); Assert.AreEqual(1000, _server.Of("ann").Team.Coins);
        }

        // ------------------------------------------------------------------ goals, mastery and milestones

        static string Sheet(Action<int[][]> fill) { var l = Enumerable.Range(0, Lineup.Starters).Select(_ => new int[StatSheet.Stats]).ToArray(); fill(l); return StatSheet.Write(l); }
        static MatchNote With(MatchNote n, string mine, string theirs) { n.Sheet = mine; n.TheirSheet = theirs; return n; }

        [Test]
        public void AStatSheetComesBackAsItWasAndNonsenseIsNoSheet()
        {
            string s = Sheet(l => { l[3][0] = 12; l[3][1] = 140; l[4][4] = -3; l[13][(int)Stat.Scrambles] = 1; });
            var back = StatSheet.Read(s); Assert.AreEqual(12, back[3][0]); Assert.AreEqual(140, back[3][1]); Assert.AreEqual(-3, back[4][4]); Assert.AreEqual(1, back[13][StatSheet.Stats - 1]); Assert.AreEqual(s, StatSheet.Write(back));
            foreach (var bad in new[] { null, "", "1;2", new string(';', 13) + "x", new string(';', 13) + "99999", new string(';', 13) + new string(',', StatSheet.Stats), new string(';', 14) }) Assert.IsNull(StatSheet.Read(bad), bad);
        }

        [Test]
        public void GoalsPayOnceAndStartAgainTheNextDay()
        {
            _server.Now = 20_000L * 86400 + 3600; int day = 20_000; var goals = GoalRules.ForDay(day);
            // does all three of today's goals in one match, whatever they are; the other team does nothing
            string all = Sheet(l => { for (int k = 0; k < StatSheet.Stats; k++) l[3][k] = k == (int)Stat.Thrown ? 0 : 160; }), none = Sheet(l => { });
            Phone a = null, b = null; MatchNote na, nb;
            (a, b, na, nb) = Kickoff("g0", a, b); a.Report(With(End(na, MatchEnd.Played, 35, 0), all, none)); b.Report(With(End(nb, MatchEnd.Played, 0, 35), none, all)); a.Run();
            int done = goals.Count(g => g.Text != "Finish 3 matches");
            Assert.AreEqual(done * GoalRules.DayCoins, a.Paid[0].ExtraCoins); Assert.AreEqual(1000 + 100 + done * 40, a.Open().Coins); Assert.AreEqual(done, a.Paid[0].Extras.Length);
            Assert.AreEqual(0, b.Paid[0].ExtraCoins, "the other team's sheet is its own");
            (a, b, na, nb) = Kickoff("g1", a, b); a.Report(With(End(na, MatchEnd.Played, 35, 0), all, none)); b.Report(With(End(nb, MatchEnd.Played, 0, 35), none, all)); a.Run();
            Assert.AreEqual(0, a.Paid[1].ExtraCoins, "a goal pays once");
            var g1 = a.Open().GoalsOn(day); for (int i = 0; i < 3; i++) Assert.LessOrEqual(g1.Today[i], goals[i].Need);
            Assert.AreEqual(new int[3], a.Open().GoalsOn(day + 1).Today, "tomorrow starts from nothing"); Assert.AreEqual(g1.ThisWeek, a.Open().GoalsOn(day + 1).ThisWeek);
        }

        [Test]
        public void TheWeekCountsFromTeamLevelThreeAndEveryGoalCanBeReached()
        {
            string all = Sheet(l => { for (int k = 0; k < StatSheet.Stats; k++) l[3][k] = k == (int)Stat.Thrown ? 0 : 400; }), none = Sheet(l => { });
            var a = Owner("ann"); var b = Owner("bob"); int n = 0;
            void Win() { MatchNote na, nb; (a, b, na, nb) = Kickoff("w" + n++, a, b); a.Report(With(End(na, MatchEnd.Played, 35, 0), all, none)); b.Report(With(End(nb, MatchEnd.Played, 0, 35), none, all)); a.Run(); }
            _server.Now = (7L * 2900 - 3) * 86400;   // a Monday
            Win(); Assert.AreEqual(0, a.Open().GoalsOn(GoalRules.DayOf(_server.Now)).ThisWeek.Sum(), "not before Team Level 3");
            _server.Change("ann", r => r.Team.Xp = 2 * UpgradeRules.XpPerTeamLevel);
            int fragments = 0, paid = 0, week = GoalRules.WeekOf(GoalRules.DayOf(_server.Now));
            for (int d = 0; d < 7; d++) { for (int k = d == 0 ? 1 : 0; k < 3; k++) { Win(); var p = a.Paid.Last(); paid += p.Extras.Count(x => x.Brings == GoalRules.WeekCoins + " Coins"); fragments += p.Extras.Count(x => x.What.StartsWith("Every goal")); } _server.Now += 86400; if (d < 6) Assert.AreEqual(week, GoalRules.WeekOf(GoalRules.DayOf(_server.Now))); }
            Assert.AreEqual(4, paid); Assert.AreEqual(1, fragments); Assert.AreEqual(1, a.Open().GoalsOn(GoalRules.DayOf(_server.Now - 86400)).Weeks); Assert.AreEqual(7, a.Open().GoalsOn(GoalRules.DayOf(_server.Now)).Days);
            Assert.AreEqual(week + 1, GoalRules.WeekOf(GoalRules.DayOf(_server.Now)));
            for (int d = 0; d < 60; d++) { Assert.AreEqual(3, GoalRules.ForDay(d).Length); Assert.AreEqual(4, GoalRules.ForWeek(d).Length); }
        }

        [Test]
        public void MasteryComesFromTheJobAndItsTiersPay()
        {
            var a = Owner("ann"); var b = Owner("bob"); int n = 0;
            string good = Sheet(l => { l[3][(int)Stat.Completions] = 10; l[3][(int)Stat.PassYards] = 100; l[3][(int)Stat.Tackles] = 9; l[7][(int)Stat.Sacks] = 9; }), none = Sheet(l => { });
            void Win(string mine, string told) { MatchNote na, nb; _server.Now += 86400; (a, b, na, nb) = Kickoff("t" + n++, a, b); a.Report(With(End(na, MatchEnd.Played, 7, 0), mine, none)); b.Report(With(End(nb, MatchEnd.Played, 0, 7), none, told)); a.Run(); }
            Win(good, good); var qb = a.Open().Players()[3]; var dt = a.Open().Players()[7];
            Assert.AreEqual(115, qb.Owned.Mastery, "60 for completions, 40 for yards, 15 for playing; a passer's tackles are nothing"); Assert.AreEqual(MasteryRules.MostAMatch, dt.Owned.Mastery, "the most a match can bring"); Assert.AreEqual(0, a.Open().Players().First(p => p.Spot < 0).Owned.Mastery);
            _server.Change("ann", r => { r.Team.Players.First(p => p.OwnedId == qb.Id).Mastery = 2950; r.Team.Players.First(p => p.OwnedId == dt.Id).Mastery = 900; }); a.Run();
            int points = qb.Points, coins = a.Open().Coins; Win(good, good);
            var pay = a.Paid.Last(); Assert.AreEqual(points + 1, a.Open().Find(qb.Id).Points, "Silver brings a Skill Point");
            StringAssert.Contains("Bronze", string.Join("|", pay.Extras.Select(x => x.What))); StringAssert.Contains("Silver", string.Join("|", pay.Extras.Select(x => x.What))); Assert.AreEqual(coins + 100 + pay.ExtraCoins, a.Open().Coins); Assert.GreaterOrEqual(pay.ExtraCoins, 100);
            // two phones that tell different stories: the match counts, its sheets don't
            int before = a.Open().Find(qb.Id).Owned.Mastery; Win(good, none); Assert.AreEqual(100, a.Paid.Last().Coins); Assert.IsEmpty(a.Paid.Last().Mastery); Assert.AreEqual(0, a.Paid.Last().ExtraCoins); Assert.AreEqual(before, a.Open().Find(qb.Id).Owned.Mastery);
            Assert.IsNull(a.Open().Check(a.Open().Saved())); Assert.AreEqual(SyncState.Saved, a.Sync.State);
        }

        [Test]
        public void MilestonesPayOnceAndAreNotMissed()
        {
            var (a, b, na, nb) = Kickoff(); _server.Change("ann", r => r.Team.Matches = 24);
            a.Report(End(na, MatchEnd.Played, 7, 0)); b.Report(End(nb, MatchEnd.Played, 0, 7)); a.Run();
            Assert.AreEqual(2, a.Paid[0].Extras.Length, "10 and 25"); Assert.AreEqual(2, a.Open().MilestonesHad); var qb = At(a.Open(), Position.QB); Assert.AreEqual(3, qb.Owned.Level); Assert.AreEqual(600 - 580, qb.Owned.Xp);
            Assert.AreEqual(100, a.Open().TeamXp, "the team's own XP is for matches");
        }

        // ------------------------------------------------------------------ two phones with their own teams

        sealed class Line : IMatchLink
        {
            readonly LoopbackLink _l; public int Largest;
            public Line(LoopbackLink l) { _l = l; }
            public string Error => null; public bool Closed => false;
            public void Send(byte[] p) { Largest = Math.Max(Largest, p.Length); _l.Send(p); }
            public bool TryReceive(out byte[] p) => _l.TryReceive(out p);
            public void Dispose() { }
        }

        static (LanMatch host, LanMatch guest, LoopbackLink wire, Line line) Connect(byte[] home, byte[] away)
        {
            MatchSetup.ReadTeam = RosterWire.Read;
            var (la, lb) = LoopbackLink.Pair(3);
            var host = LanMatch.Pending(true, new MatchSetup { Seed = 11, HomeSeed = 12, AwaySeed = 13, Difficulty = Difficulty.Pro }, ""); var guest = LanMatch.Pending(false, default, "");
            host.MyOwnTeam = home; guest.MyOwnTeam = away; host.MyAccount = "ann"; guest.MyAccount = "ben";
            var line = new Line(la); host.Attach(line); guest.Attach(new Line(lb));
            for (int i = 0; i < 400 && (host.Now == LanMatch.State.Handshake || guest.Now == LanMatch.State.Handshake); i++) { host.Poll(); guest.Poll(); la.Advance(); }
            return (host, guest, la, line);
        }

        [Test]
        public void TwoOwnersPlayTheSameMatchWithTheirOwnTeams()
        {
            var ann = Owner("ann"); var ben = Owner("ben");
            var t = ben.Open(); var id = t.Identity.Copy(); id.Name = "Night Owls"; Assert.IsNull(t.SetIdentity(id));
            var (host, guest, wire, line) = Connect(RosterWire.Write(ann.Open().Snapshot()), RosterWire.Write(ben.Open().Snapshot()));
            Assert.AreEqual(LanMatch.State.Ready, host.Now, host.Status); Assert.AreEqual(LanMatch.State.Ready, guest.Now, guest.Status);
            Assert.That(line.Largest, Is.LessThanOrEqualTo(900), "the relay takes no larger packet");
            Assert.AreEqual("ben", host.TheirAccount); Assert.AreEqual("ann", guest.TheirAccount);
            var a = host.Peer; var b = guest.Peer;
            foreach (var p in new[] { a, b })
            {
                Assert.AreEqual(ann.Code, AccountRules.RosterCode(RosterWire.HomeOf(p.Session.Log.Setup))); Assert.AreEqual(ben.Code, AccountRules.RosterCode(RosterWire.AwayOf(p.Session.Log.Setup)));
                Assert.AreEqual("Owls", p.Match.Teams[1].Style.Name);
                Assert.AreEqual(ann.Open().Snapshot().Starters[0].Name, p.Match.Teams[0].Offense[0].Name);
            }
            for (int i = 0; i < 60 * 60 * 40 && (a.Match.Phase != Phase.Final || b.Match.Phase != Phase.Final); i++)
            {
                foreach (var p in new[] { a, b })
                {
                    var m = p.Match; bool off = p.Side == m.Poss;
                    if (off && m.NeedConvChoice) p.Call(CmdKind.Conv, "1"); else if (off && m.NeedOffenseCall) p.Call(CmdKind.Offense, Playbook.Plays[m.TickNo % Playbook.Plays.Length].Id);
                    if (!off && m.NeedDefenseCall) p.Call(CmdKind.Defense, DefenseCalls.Calls[m.TickNo % DefenseCalls.Calls.Length].Id);
                    p.Local(new MatchInput { Auto = true, Snap = m.Phase == Phase.PreSnap && (m.Kick == KickKind.Kickoff ? !off : off) && m.PhaseT > 1.2 });
                    p.Pump(1); m.Events.Clear();
                }
                wire.Advance();
            }
            Assert.AreEqual(Phase.Final, a.Match.Phase); Assert.AreEqual(Phase.Final, b.Match.Phase); Assert.AreEqual(-1, a.DesyncTick); Assert.AreEqual(a.Session.Log.EndHash, b.Session.Log.EndHash); Assert.AreNotEqual(0ul, a.Session.Log.EndHash);
            for (int side = 0; side < 2; side++)
            {
                string sheet = RosterWire.Sheet(a.Match, side); Assert.AreEqual(sheet, RosterWire.Sheet(b.Match, side), "both phones write the same sheet"); Assert.Less(sheet.Length, StatSheet.Longest);
                var l = StatSheet.Read(sheet); Assert.AreEqual(a.Match.Teams[side].Offense.Sum(x => a.Match.Stats.For(x).Comp), StatSheet.Total(l, Stat.Completions)); Assert.AreEqual(a.Match.Teams[side].Defense.Sum(x => a.Match.Stats.WorkOf(x).Pressures), StatSheet.Total(l, Stat.Pressures));
                TestContext.WriteLine($"{sheet.Length} characters; mastery " + string.Join(" ", l.Select((x, i) => Lineup.NameOf(i) + " " + MasteryRules.PointsOf(Lineup.PositionAt(i), x))));
            }

            // the log plays again by itself, and a rematch is another match between the same teams
            var log = MatchLog.FromBytes(a.Session.Log.ToBytes());
            Assert.IsTrue(log.Setup.OwnTeams); Assert.AreEqual(a.Session.Log.EndHash, MatchSession.Replay(log).match.StateHash());
            var next = LockstepPeer.NextSetup(log.Setup);
            Assert.IsTrue(next.OwnTeams); Assert.AreNotEqual(RosterWire.MatchId(log.Setup, "ann", "ben"), RosterWire.MatchId(next, "ann", "ben"));
            Assert.AreEqual(RosterWire.MatchId(a.Session.Log.Setup, "ann", "ben"), RosterWire.MatchId(b.Session.Log.Setup, "ann", "ben"));
        }

        [Test]
        public void ATeamThatCannotBeIsTurnedAway()
        {
            var good = Owner("ann").Open().Snapshot();
            (LanMatch.State, LanMatch.State) With(Action<RosterSnapshot> spoil)
            {
                var bad = Owner("ben").Open().Snapshot(); spoil(bad);
                var (h, g, _, _) = Connect(RosterWire.Write(good), RosterWire.Write(bad)); return (h.Now, g.Now);
            }
            Assert.AreEqual(LanMatch.State.Failed, With(s => s.Starters[2].Ratings = s.Starters[2].Ratings.Replace("SPD ", "SPD 1")).Item1, "a speed over 99");
            Assert.AreEqual(LanMatch.State.Failed, With(s => s.Starters = s.Starters.Take(13).ToArray()).Item1);
            Assert.AreEqual(LanMatch.State.Failed, With(s => s.Identity.Name = "").Item1);
            var (host, guest, _, _) = Connect(RosterWire.Write(good), null);
            Assert.AreEqual(LanMatch.State.Failed, host.Now); Assert.AreEqual(LanMatch.State.Failed, guest.Now, "a League team against an owner's");
        }
    }
}
