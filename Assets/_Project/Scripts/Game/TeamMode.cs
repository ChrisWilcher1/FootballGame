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

    /// <summary>One game with the owner's team, which is always the home side. The match only plays it.</summary>
    public sealed class TeamGame
    {
        /// <summary>The text it was built from: the same text builds the same game (rematch, replays, a game picked back up).</summary>
        public string Setup;
        public Func<TeamInfo> Home, Away;
        public VenueStyle Venue;
        /// <summary>Skin tone by unit (0 offense) and slot for the home side.</summary>
        public int[,] Skin;
    }
}
