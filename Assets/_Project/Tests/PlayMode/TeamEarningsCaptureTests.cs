using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.FranchiseUI;
using FootballGame.Game;
using FootballGame.Sim.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FootballGame.Tests
{
    /// <summary>
    /// Coins, XP and upgrades through the real buttons, with a pretend server and a pretend opponent: the free upgrade, an
    /// online match between two owners' teams, its rewards, and spending them. Pictures in Logs/team_earnings.
    /// </summary>
    public class TeamEarningsCaptureTests : TeamCapture
    {
        protected override string Dir => "Logs/team_earnings";

        sealed class Pretend : ITeamServer
        {
            readonly AccountRules _rules = new AccountRules(TeamSession.LoadCatalog(), new SimRatingBook(), new ClubBook());
            readonly Dictionary<string, MatchSide> _sides = new Dictionary<string, MatchSide>();
            public AccountRecord Record; public bool Down;
            MatchSide Side(string match, string who) => _sides.TryGetValue(match + "/" + who, out var s) ? s : null;
            public Task<string> Account() => Down ? throw new ServerUnreachable("no signal") : Task.FromResult("me");
            public Task<SyncReply> Send(SyncRequest ask)
            {
                SyncReply reply; AccountRecord store;
                if (ask.IsMatch)
                {
                    reply = _rules.HandleMatch(Record, ask, "me", Side(ask.Match.Id, "me"), Side(ask.Match.Id, ask.Match.Opponent), 1_800_000_000, out store, out var side);
                    if (side != null) _sides[ask.Match.Id + "/me"] = side;
                }
                else reply = _rules.Handle(Record, ask, out store, 1_800_000_000);
                if (store != null) Record = JsonUtility.FromJson<AccountRecord>(JsonUtility.ToJson(store));
                return Task.FromResult(JsonUtility.FromJson<SyncReply>(JsonUtility.ToJson(reply)));
            }
            /// <summary>The next pack has one Elite and one Rare player, so that the film shows them.</summary>
            public void Lucky() { int q = 0; var r = new System.Random(5); _rules.Roll = n => n == 100 ? (q++ % 2 == 0 ? 99 : 95) : r.Next(n); }
            /// <summary>The other phone's report arrives, and it says the same.</summary>
            public void TheyReport(MatchNote n)
            {
                var m = Side(n.Id, "me");
                _sides[n.Id + "/them"] = new MatchSide { Player = "them", Opponent = "me", Roster = n.TheirRoster, TheirRoster = m.Roster, Began = m.Began, Ended = m.Ended, Over = true, How = n.How, Result = -n.Result, Us = n.Them, Them = n.Us, Game = n.Game, Sheet = n.TheirSheet, TheirSheet = n.Sheet };
            }
        }

        sealed class Line : IMatchLink
        {
            readonly LoopbackLink _l; public bool Gone;
            public Line(LoopbackLink l) { _l = l; }
            public string Error => Gone ? LanMatch.LeftError : null; public bool Closed => Gone;
            public void Send(byte[] p) => _l.Send(p); public bool TryReceive(out byte[] p) => _l.TryReceive(out p);
            public void Dispose() { }
        }

        Func<string, MatchSetup, LanMatch> _meet; LanMatch _mine;
        [SetUp] public void Stranger() { _meet = OnlineSession.InternetMeet; OnlineSession.InternetMeet = (place, setup) => _mine = LanMatch.Pending(true, setup, "LOOKING FOR YOUR OPPONENT"); }
        [TearDown] public void NoServer() { OnlineSession.End(); MyTeamScreen.NowOverride = null; OnlineSession.InternetMeet = _meet; TeamSession.ServerOverride = null; }

        [UnityTest, Timeout(900000)]
        public IEnumerator AMatchPaysAndThePlayersGrow()
        {
            foreach (var d in Devices) { yield return Title(d, true); yield return Tour(); }
        }

        IEnumerator Tour()
        {
            var server = new Pretend(); TeamSession.ServerOverride = server; MyTeamScreen.NowOverride = 1_800_000_000;
            Press("MyTeam"); yield return Portraits(); Shot("01_team");
            Assert.IsTrue(Screen.SavedOnline); Assert.AreEqual(1000, Screen.Team.Coins);

            // the free upgrade
            Press("Btn UPGRADE"); yield return Wait(0.9f); Shot("02_free");
            string rating = Screen.Rating; int before = Screen.Chosen.Ratings[rating];
            Press("Btn UPGRADE"); yield return Until(() => !Screen.Buying); yield return Wait(0.3f); Shot("03_free_done"); yield return Until(() => !Screen.Moving);
            Assert.AreEqual(before + 2, Screen.Chosen.Ratings[rating]); Assert.AreEqual(1000, Screen.Team.Coins); Assert.IsFalse(Screen.FreeOne);
            Press("Btn BACK"); yield return Wait(0.9f);

            // an opponent is found, and both phones play the same two teams
            Press("Btn PLAY A MATCH"); yield return Wait(0.9f); Shot("04_play");
            _mine = null; Press("Btn FIND A MATCH"); yield return Until(() => _mine != null); yield return Wait(0.9f); Shot("05_looking");
            var them = Screen.Team.Snapshot(); them.Identity = them.Identity.Copy(); them.Identity.City = "Charleston"; them.Identity.Name = "Herons"; them.Identity.Primary = 0x4A1F7A; them.Identity.Secondary = 0xC7CCD4;
            var guest = LanMatch.Pending(false, default, ""); guest.MyOwnTeam = RosterWire.Write(them); guest.MyAccount = "them"; LanMatch.BuildId = OnlineSession.BuildId();
            var (la, lb) = LoopbackLink.Pair(1); var line = new Line(la); _mine.Attach(line); guest.Attach(new Line(lb));
            var old = Runner; float t0 = Time.realtimeSinceStartup; bool shown = false; float ready = 0f;
            while (Runner == null || Runner == old || OnlineSession.Peer == null)
            {
                guest.Poll(); la.Advance(); Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 60f, "the match starts");
                if (ready == 0f && guest.Now == LanMatch.State.Ready) ready = Time.realtimeSinceStartup;
                if (!shown && ready > 0f && Time.realtimeSinceStartup - ready > 1.8f) { shown = true; Shot("06_versus"); }
            }
            Assert.IsTrue(shown, "the two teams are shown");
            while (Game == null) yield return null;
            Assert.AreSame(OnlineSession.Peer.Match, Game); Assert.AreEqual("Herons", Game.Teams[1].Style.Name);
            float from = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - from < 6f) { guest.Peer.Local(default); guest.Peer.Pump(4); guest.Peer.Match.Events.Clear(); la.Advance(); Rig(); yield return null; }
            Shot("07_match"); Assert.Greater(Game.TickNo, 60, "both phones are playing"); Assert.AreEqual(-1, OnlineSession.Peer.DesyncTick);

            // it ends 21 to 14, and the server waits for the other phone's word
            yield return Whistle(21, 14); Shot("08_final");
            yield return Reload(() => Call(Runner, "Leave", "team"));
            yield return Portraits(); Shot("09_waiting"); Assert.AreEqual(1000, Screen.Team.Coins);
            server.TheyReport(Screen.JustPlayed[0].Note); TeamSession.SaveOnline();
            yield return Until(() => Screen.Team.Coins == 1100); yield return Wait(0.3f); Shot("10_paid");
            Assert.AreEqual(100, Screen.Team.Players().First(p => p.Spot >= 0).Owned.Xp); Assert.AreEqual(1, Screen.Team.Wins);
            Assert.GreaterOrEqual(Screen.Team.Players()[0].Owned.Mastery, MasteryRules.ForPlaying, "both phones sent the same stats");
            Press("Btn PLAY AGAIN"); yield return Wait(0.9f); Press("Btn SEE GOALS"); yield return Wait(0.9f); Shot("10b_goals"); Assert.AreEqual(1, Screen.Team.GoalsOn(GoalRules.DayOf(Screen.Now)).Today[0], "one match of today's three");
            Press("Btn BACK"); yield return Wait(0.9f); Press("Btn BACK"); yield return Wait(0.9f);

            // many matches later
            foreach (var p in server.Record.Team.Players) { p.Level = 6; p.Mastery = 3400; }
            server.Record.Team.Xp = 1900; server.Record.Team.Matches = 19; server.Record.Team.Milestones = 1; server.Record.Team.Goals.ThisWeek = new[] { 7, 3, 412, 8 }; server.Record.Team.Goals.Today = new[] { 2, 150, 11 };
            server.Record.Revision++; server.Record.Chosen = server.Record.Revision; TeamSession.SaveOnline(); yield return Until(() => Screen.Points > 20); yield return Portraits();
            Press("Btn DETAILS"); yield return Wait(0.9f); Shot("10c_details"); Press("Btn MASTERY"); yield return Wait(0.9f); Shot("10d_mastery"); Press("Btn BACK"); yield return Wait(0.9f); Press("Btn BACK"); yield return Wait(0.9f);
            Screen.ShowGoals(); yield return Wait(0.9f); Shot("10e_goals_week"); Press("Btn BACK"); yield return Wait(0.9f); Press("Btn BACK"); yield return Wait(0.9f);
            Press("Btn UPGRADE"); yield return Wait(0.9f); Press("Btn MORE"); yield return Wait(0.3f); Shot("11_two_at_once");
            Press("Btn UPGRADE"); yield return Until(() => !Screen.Buying); yield return Wait(0.3f); Shot("12_upgraded"); yield return Until(() => !Screen.Moving); Assert.Less(Screen.Team.Coins, 1100);
            Press("Btn BACK"); yield return Wait(0.9f); Press("Btn PLAY A MATCH"); yield return Wait(0.9f); Press("Btn UPGRADE"); yield return Wait(0.9f); Shot("13_suggested");
            double ovr = Screen.Team.Power; Press("Btn UPGRADE ALL"); yield return Until(() => !Screen.Buying); yield return Wait(0.3f); Shot("14_suggested_done"); Assert.Greater(Screen.Team.Power, ovr);

            // new players: the first pack, a week's Scout Pick, the book, and somebody who goes
            server.Record.Team.Coins = 3000; server.Record.Team.Fragments = 200; server.Record.Team.Goals.Weeks = 1; server.Record.Revision++; server.Record.Chosen = server.Record.Revision;
            TeamSession.SaveOnline(); yield return Until(() => Screen.Team.Coins == 3000 && !Screen.Moving);   // the team that came opens on its cards
            Press("Btn PLAY A MATCH"); yield return Wait(0.9f); Shot("14b_play_packs"); Press("Btn SEE PLAYERS"); yield return Portraits(); yield return Wait(0.9f); Shot("14c_new_players");
            Assert.AreEqual(1, Screen.Team.FirstPacks); int had = Screen.Team.Players().Count;
            server.Lucky(); Press("Btn OPEN");   // the pack on the left, not the Scout Pick
            yield return Until(() => !Screen.Buying); Assert.IsTrue(Screen.Moving, "the pack opens");
            for (int i = 0; i < 14 && Screen.Moving; i++) { Shot("14d_opening_" + i.ToString("00")); yield return Wait(0.3f); }
            yield return Until(() => !Screen.Moving); yield return Portraits(); yield return Wait(0.3f); Shot("14d_pack"); Assert.AreEqual("Elite", Screen.Team.Template(Screen.Came[0].TemplateId).Rarity); Assert.AreEqual(0, Screen.Team.FirstPacks); Assert.AreEqual(2, Screen.Came.Length);
            Assert.AreEqual(had + Screen.Came.Count(c => c.Fragments == 0 && !c.Waits), Screen.Team.Players().Count);
            Press("Btn MORE PLAYERS"); yield return Wait(0.9f); Press("Btn OPEN"); yield return Until(() => !Screen.Buying); yield return Wait(1.9f); Shot("14e_choosing"); Assert.IsTrue(Screen.Moving); Press("Btn SKIP"); Assert.IsFalse(Screen.Moving, "a tap shows them all"); yield return Portraits(); yield return Wait(0.3f); Shot("14e_choice"); Assert.AreEqual(3, Screen.Team.Choice.Length);
            Screen.Mark(Screen.Team.Choice[0]); yield return Wait(0.3f); Shot("14f_marked"); Screen.KeepPicked(); yield return Until(() => !Screen.Buying && !Screen.Moving); yield return Portraits(); yield return Wait(0.3f); Shot("14f_kept"); Assert.AreEqual(0, Screen.Team.Choice.Length);
            Press("Btn MORE PLAYERS"); yield return Wait(0.9f); Press("Btn TRADE"); yield return Wait(0.9f); Shot("14g_trade"); Press("Btn OPEN BOOK"); yield return Wait(0.9f); Press("Btn LINE"); yield return Portraits(); yield return Until(() => !Screen.Moving); yield return Wait(0.3f); Shot("14h_book");
            Screen.ShowCards(false, true); yield return Portraits(); yield return Wait(0.9f); Shot("14i_reserves"); had = Screen.Team.Players().Count;
            Press("Btn DETAILS"); yield return Wait(0.9f); Press("Btn RELEASE"); yield return Wait(0.9f); Shot("14j_release");
            Press("Btn RELEASE HIM"); yield return Until(() => !Screen.Buying); yield return Wait(0.9f); Shot("14k_released"); StringAssert.Contains("was released", Screen.Note); Assert.LessOrEqual(Screen.Team.Players().Count, had);
            Press("Btn PLAY A MATCH"); yield return Wait(0.9f); Press("Btn UPGRADE"); yield return Wait(0.9f);

            // no signal: nothing is taken, and the page says so
            int coins = Screen.Team.Coins; server.Down = true; Press("Btn BACK"); yield return Wait(0.9f);
            Press("Btn FIND A MATCH"); yield return Wait(1.5f); Shot("15_no_signal"); Assert.AreEqual(coins, Screen.Team.Coins); Assert.AreEqual("No connection. Online matches need the internet.", Screen.Note);
            TeamSession.ServerOverride = null;
        }

        IEnumerator Until(Func<bool> done) { float t0 = Time.realtimeSinceStartup; while (!done()) { Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 20f, "it happens"); } }
    }
}
