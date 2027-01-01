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
    /// <summary>A pretend server with the real rules, and phones that talk to it, for the tests of what only the server decides.</summary>
    public abstract class TeamServerBench
    {
        protected sealed class Server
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
                else reply = Rules.Handle(Of(who), ask, out store, Now);
                if (store != null) Accounts[who] = JsonUtility.ToJson(store);
                return JsonUtility.ToJson(reply);
            }
        }

        protected sealed class Phone : ITeamServer, ISyncNotesStore, IMatchListStore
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
            public Newcomer[] Came;
            public string Collect(Collect what, string who = "") { Came = null; return Done(Sync.Collect(new CollectAsk { What = what, Who = who }, c => Came = c)); }
            public void Report(MatchNote n) => Done(Sync.Report(n));
            public MatchNote Note(string id, string them, string theirRoster) => new MatchNote { Id = id, Account = _who, Opponent = them, TheirRoster = theirRoster };
            public string Code => AccountRules.RosterCode(Open().Snapshot());
        }

        protected string _dir; protected Server _server;
        [SetUp] public void Clean() { _dir = Path.Combine(Application.temporaryCachePath, GetType().Name); if (Directory.Exists(_dir)) Directory.Delete(_dir, true); Directory.CreateDirectory(_dir); _server = new Server(); }
        [TearDown] public void Tidy() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        /// <summary>A phone with a team that is saved online.</summary>
        protected Phone Owner(string who, string file = null) { var p = new Phone(_server, Path.Combine(_dir, (file ?? who) + ".json"), who); var t = p.Open(); if (file == null) Assert.IsNull(t.GoToStep(SetupStep.Done)); p.Run(); Assert.AreEqual(SyncState.Saved, p.Sync.State, p.Sync.Problem); return p; }
        protected void Give(Phone p, string who, int coins, int level) { _server.Change(who, r => { r.Team.Coins = coins; foreach (var x in r.Team.Players) x.Level = level; }); p.Run(); }
        protected static Purchase One(PlayerInfo p, string rating, int times = 1, bool free = false) => new Purchase { OwnedId = p.Id, Rating = rating, From = p.Ratings[rating], Times = times, Free = free };
        protected static PlayerInfo At(TeamService t, Position job) => t.Players().First(p => p.Job == job && p.Spot >= 0);
    }
}
