using System;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The team-building mode as the title screen and the match see it, filled in by FootballGame.FranchiseUI (this
    /// assembly can't see that one). Null when that code isn't in the build; the title screen then has no MY TEAM button.
    /// </summary>
    public static class TeamMode
    {
        /// <summary>Open My Team on this object; the action runs when it closes.</summary>
        public static Action<GameObject, Action> Open;
        /// <summary>A short line about the team for the main menu ("Team Power 62.1"), or null before there is one.</summary>
        public static Func<string> Status;
        /// <summary>The game described by <see cref="GameSetup.TeamGame"/>, or null when it can't be built.</summary>
        public static Func<string, TeamGame> Build;
        /// <summary>The final whistle of a team game.</summary>
        public static Action<TeamGame, Match> Finished;
        /// <summary>The title screen opens My Team by itself (the way back from a team game).</summary>
        public static bool Reopen;
    }

    /// <summary>One game with the owner's team, on either side. The match only plays it.</summary>
    public sealed class TeamGame
    {
        /// <summary>The text it was built from: the same text builds the same game (rematch, replays, a game picked back up).</summary>
        public string Setup;
        public Func<TeamInfo> Home, Away;
        public VenueStyle Venue;
        /// <summary>The owner's side: 0 at home, 1 away.</summary>
        public int Side;
        /// <summary>Skin tone by unit (0 offense) and slot for the owner's players.</summary>
        public int[,] Skin;
        /// <summary>Seconds in a half; 0 leaves the owner's usual setting.</summary>
        public int HalfSec;
        /// <summary>The result is written down (a season game), so the final screen offers no rematch.</summary>
        public bool Counts;
    }
}
