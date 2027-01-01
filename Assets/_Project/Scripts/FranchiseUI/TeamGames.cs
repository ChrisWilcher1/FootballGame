using System;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>What a game is for, which decides what its result does. New ones go at the end.</summary>
    public enum TeamGameKind { Friendly, Lesson, First, Season }

    /// <summary>What a game with your team is built from, written once at kickoff.</summary>
    [Serializable]
    public sealed class TeamGameSetup
    {
        public RosterSnapshot Team;
        public string Opponent;
        public TeamGameKind Kind;
        /// <summary>Your team is the visitor.</summary>
        public bool Away;
        public int HalfSec;
        /// <summary>For a season game: which one, so its result is written down once and in the right place.</summary>
        public int Season, Round;
    }

    /// <summary>How the last game ended, for My Team to say.</summary>
    public sealed class TeamGameResult
    {
        public string Text;
        public bool Won;
        public TeamGameKind Kind;
    }

    /// <summary>
    /// Sends your team into a match and brings the result back. A season game's result goes into the team's season;
    /// nothing else on the team changes.
    /// </summary>
    public static class TeamGames
    {
        const int ShortHalf = 60;
        static TeamGameResult _result;

        /// <summary>How the game just played ended, once.</summary>
        public static TeamGameResult TakeResult() { var r = _result; _result = null; return r; }

        /// <summary>A match that only counts for fun, at home.</summary>
        public static void ArmFriendly(TeamService team, Opponent club) => Arm(new TeamGameSetup { Team = team.Snapshot(), Opponent = club.Id, HalfSec = GameSetup.HalfSec });

        /// <summary>A new owner's first match: one-minute halves at home.</summary>
        public static void ArmFirst(TeamService team) => Arm(new TeamGameSetup { Team = team.Snapshot(), Opponent = Opponents.First.Id, Kind = TeamGameKind.First, HalfSec = ShortHalf });

        /// <summary>The team's next season game.</summary>
        public static void ArmSeason(TeamService team)
        {
            var g = SeasonRules.Next(team.Season);
            bool away = g.Home != 0;
            Arm(new TeamGameSetup
            {
                Team = team.Snapshot(), Opponent = team.Season.Clubs[(away ? g.Home : g.Away) - 1], Kind = TeamGameKind.Season,
                Away = away, HalfSec = GameSetup.HalfSec, Season = team.Season.Number, Round = g.Round
            });
        }

        /// <summary>Starts a lesson with your own team on the field; the scene reloads into it.</summary>
        public static void BeginLesson(TeamService team, int lesson)
        {
            _result = null;
            GameSetup.TeamGame = JsonUtility.ToJson(new TeamGameSetup { Team = team.Snapshot(), Opponent = Opponents.First.Id, Kind = TeamGameKind.Lesson });
            Tutorial.Begin(lesson, GameSetup.Home, GameSetup.Away);
        }

        /// <summary>Makes this the next game; the scene reload then starts it.</summary>
        static void Arm(TeamGameSetup game)
        {
            _result = null;
            GameSetup.TeamGame = JsonUtility.ToJson(game);
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Resume = false;
            GameSetup.Practice = -1; GameSetup.Tutorial = -1;
            ResumeStore.Clear();   // a new game replaces the one left unfinished
        }

        /// <summary>The team's next season game was left in the middle and can be picked up.</summary>
        public static bool CanResume(TeamService team)
        {
            var saved = ResumeStore.Has ? ResumeStore.Peek() : null;
            var s = string.IsNullOrEmpty(saved?.TeamGame) ? null : Read(saved.TeamGame);
            return s != null && s.Kind == TeamGameKind.Season && s.Season == team.Season.Number && s.Round == SeasonRules.Next(team.Season)?.Round;
        }

        static TeamGameSetup Read(string text)
        {
            try { return JsonUtility.FromJson<TeamGameSetup>(text); }
            catch (ArgumentException) { return null; }
        }

        /// <summary>Null when the text is damaged or names a club this version doesn't have.</summary>
        public static TeamGame Build(string text)
        {
            try
            {
                var s = Read(text);
                var club = Opponents.Find(s?.Opponent);
                if (club == null) throw new FormatException("unknown club '" + s?.Opponent + "'");
                SnapshotToTeam.Build(s.Team);   // a damaged roster stops here, not at kickoff
                var skin = new int[2, Lineup.PerSide];
                for (int i = 0; i < Lineup.Starters; i++) skin[i / Lineup.PerSide, i % Lineup.PerSide] = s.Team.Starters[i].Skin;
                // your team has no tight end yet, so the other one leaves theirs at home
                Func<TeamInfo> yours = () => SnapshotToTeam.Build(s.Team), theirs = () => { var t = club.Build(); t.TightEnd = null; return t; };
                return new TeamGame
                {
                    Setup = text, Home = s.Away ? theirs : yours, Away = s.Away ? yours : theirs, Side = s.Away ? 1 : 0, Skin = skin,
                    Venue = s.Away ? club.Ground : Ground(s.Team.Identity), HalfSec = s.HalfSec, Counts = s.Kind == TeamGameKind.Season || s.Kind == TeamGameKind.First
                };
            }
            catch (FormatException e) { Debug.LogWarning("Team game can't be built: " + e.Message); return null; }
        }

        public static void Finish(TeamGame game, Match m)
        {
            var s = Read(game.Setup);
            int us = s.Away ? m.Score.A : m.Score.H, them = s.Away ? m.Score.H : m.Score.A;
            var c = m.Teams[1 - game.Side].Style;
            string club = c.City + " " + c.Name;
            _result = new TeamGameResult
            {
                Text = us > them ? $"You beat the {club} {us} to {them}." : us < them ? $"You lost to the {club} {them} to {us}." : $"You tied the {club} at {us}.",
                Won = us > them, Kind = s.Kind
            };
            if (s.Kind != TeamGameKind.Season && s.Kind != TeamGameKind.First) return;
            var team = TeamSession.Open();
            string problem = !team.HasTeam ? "The team can't be opened." : s.Kind == TeamGameKind.First ? team.GoToStep(SetupStep.Done) : team.RecordGame(s.Season, s.Round, us, them);
            if (problem != null) { _result.Text = problem; _result.Won = false; }
        }

        /// <summary>A new team's home ground: one small deck in its own colors, under the lights.</summary>
        public static VenueStyle Ground(TeamIdentity id) => new VenueStyle
        {
            Name = "Founders Field", Nick = "Founders Field", Capacity = 9000, Roof = RoofKind.Open, Bowl = BowlKind.Horseshoe,
            Sky = SkyKind.Dusk, Backdrop = Backdrop.Hills, Decks = 1, Seats = (uint)id.Primary, Concrete = 0x8C9097
        };
    }
}
