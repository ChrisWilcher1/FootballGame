using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// Online matches between two owners' teams. Each phone sends its roster as it is at kickoff, both build the same two
    /// teams from them, and both tell the server when the match starts and how it ended. The server works out on its own
    /// what each team really is, so a changed phone gains nothing.
    /// </summary>
    public static class TeamOnline
    {
        /// <summary>The match just played, for My Team to say what it brought.</summary>
        public sealed class Played
        {
            public MatchNote Note;
            public TeamIdentity Them;
            /// <summary>What the server said, or null while it waits.</summary>
            public MatchPay Pay;
        }

        /// <summary>Everyone with a team on this build who wants to play now.</summary>
        public static string QuickKey => "team-" + OnlineSession.BuildId().ToString("x8");

        static List<Played> _played = new List<Played>();
        /// <summary>The matches played over the last connection, once.</summary>
        public static List<Played> TakePlayed() { var l = _played; _played = new List<Played>(); return l; }
        static void Decided(MatchPay pay) { foreach (var p in _played) if (p.Note.Id == pay.Id) p.Pay = pay; }

        // ------------------------------------------------------------------ finding somebody and playing

        /// <summary>Starts looking for the next owner who wants a match.</summary>
        public static LanMatch Look(TeamService team, string account)
        {
            LanMatch.BuildId = OnlineSession.BuildId();
            var setup = new MatchSetup
            {
                Seed = Roll(), HomeSeed = Roll(), AwaySeed = Roll(), Difficulty = Difficulty.Pro   // the same game for everybody
            };
            var lan = OnlineSession.InternetMeet(QuickKey, setup);
            Bring(lan, team, account);
            return lan;
        }

        /// <summary>Puts the team on the line, before the two phones are connected.</summary>
        public static void Bring(LanMatch lan, TeamService team, string account) { lan.MyOwnTeam = RosterWire.Write(team.Snapshot()); lan.MyAccount = account; }

        static uint Roll() => (uint)Guid.NewGuid().GetHashCode();

        /// <summary>The two phones are connected: everything the match needs, and the server is told that it begins.</summary>
        public static void Start(LanMatch lan, string account)
        {
            _played.Clear();
            if (TeamSession.Sync != null) { TeamSession.Sync.Decided -= Decided; TeamSession.Sync.Decided += Decided; }
            OnlineSession.Start(lan, true);
            var setup = lan.Peer.Session.Log.Setup;
            RosterSnapshot home = RosterWire.HomeOf(setup), away = RosterWire.AwayOf(setup);
            MatchNote note = null; LockstepPeer playing = null;
            void Begin(LockstepPeer peer)
            {
                playing = peer;
                var s = peer.Session.Log.Setup; bool atHome = peer.Side == 0;
                note = new MatchNote
                {
                    Id = RosterWire.MatchId(s, atHome ? account : lan.TheirAccount, atHome ? lan.TheirAccount : account), Account = account, Opponent = lan.TheirAccount,
                    TheirRoster = AccountRules.RosterCode(atHome ? away : home)
                };
                TeamSession.Report(note);
            }
            OnlineSession.Own = new OwnTeamsGame
            {
                Venue = TeamGames.Ground(home.Identity), Skin = new[] { Skins(home), Skins(away) },
                Again = Begin,
                Ended = (how, result, us, them, game) =>
                {
                    note = new MatchNote
                    {
                        Id = note.Id, Account = note.Account, Opponent = note.Opponent, TheirRoster = note.TheirRoster,
                        Over = true, How = (MatchEnd)(int)how, Result = result, Us = us, Them = them, Game = game,
                        Sheet = RosterWire.Sheet(playing.Match, playing.Side), TheirSheet = RosterWire.Sheet(playing.Match, 1 - playing.Side)
                    };
                    _played.Add(new Played { Note = note, Them = (lan.Peer.Side == 0 ? away : home).Identity });
                    TeamSession.Report(note);
                }
            };
            Begin(lan.Peer);
            GameSetup.TeamGame = null;
            GameSetup.Online = true; GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Resume = false;
            GameSetup.Practice = -1; GameSetup.Tutorial = -1;
        }

        static int[,] Skins(RosterSnapshot s)
        {
            var skin = new int[2, Lineup.PerSide];
            for (int i = 0; i < Lineup.Starters; i++) skin[i / Lineup.PerSide, i % Lineup.PerSide] = s.Starters[i].Skin;
            return skin;
        }
    }
}
