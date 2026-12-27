using System;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>What a game with your team is built from, written once at kickoff.</summary>
    [Serializable]
    public sealed class TeamGameSetup
    {
        public RosterSnapshot Team;
        public string Opponent;
    }

    /// <summary>Sends your team into a match and brings the result back. Nothing on the team changes in between.</summary>
    public static class TeamGames
    {
        static (string Text, bool Won)? _result;

        /// <summary>The words for My Team after a game, once.</summary>
        public static (string Text, bool Won)? TakeResult() { var r = _result; _result = null; return r; }

        /// <summary>Makes your team against this club the next game; the scene reload then starts it.</summary>
        public static void Arm(TeamService team, Opponent opponent)
        {
            _result = null;
            GameSetup.TeamGame = JsonUtility.ToJson(new TeamGameSetup { Team = team.Snapshot(), Opponent = opponent.Id });
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Resume = false;
            GameSetup.Practice = -1; GameSetup.Tutorial = -1;
            ResumeStore.Clear();   // a new game replaces the one left unfinished
        }

        /// <summary>Null when the text is damaged or names a club this version doesn't have.</summary>
        public static TeamGame Build(string text)
        {
            try
            {
                var s = JsonUtility.FromJson<TeamGameSetup>(text);
                var club = Opponents.Find(s?.Opponent);
                if (club == null) throw new FormatException("unknown club '" + s?.Opponent + "'");
                SnapshotToTeam.Build(s.Team);   // a damaged roster stops here, not at kickoff
                var skin = new int[2, Lineup.PerSide];
                for (int i = 0; i < Lineup.Starters; i++) skin[i / Lineup.PerSide, i % Lineup.PerSide] = s.Team.Starters[i].Skin;
                return new TeamGame { Setup = text, Home = () => SnapshotToTeam.Build(s.Team), Away = club.Build, Venue = Ground(s.Team.Identity), Skin = skin };
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException) { Debug.LogWarning("Team game can't be built: " + e.Message); return null; }
        }

        public static void Finish(TeamGame game, Match m)
        {
            int us = m.Score.H, them = m.Score.A;
            var s = m.Teams[1].Style;
            string club = s.City + " " + s.Name;
            _result = (us > them ? $"You beat the {club} {us} to {them}." : us < them ? $"You lost to the {club} {them} to {us}." : $"You tied the {club} at {us}.", us > them);
        }

        /// <summary>A new team's home ground: one small deck in its own colors, under the lights.</summary>
        static VenueStyle Ground(TeamIdentity id) => new VenueStyle
        {
            Name = "Founders Field", Nick = "Founders Field", Capacity = 9000, Roof = RoofKind.Open, Bowl = BowlKind.Horseshoe,
            Sky = SkyKind.Dusk, Backdrop = Backdrop.Hills, Decks = 1, Seats = (uint)id.Primary, Concrete = 0x8C9097
        };
    }
}
