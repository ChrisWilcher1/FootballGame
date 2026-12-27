using System;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The team-building mode as the title screen sees it, filled in by FootballGame.FranchiseUI (this assembly can't see
    /// that one). Null when that code isn't in the build; the title screen then has no MY TEAM button.
    /// </summary>
    public static class TeamMode
    {
        /// <summary>Open My Team on this object; the action runs when it closes.</summary>
        public static Action<GameObject, Action> Open;
        /// <summary>A short line about the team for the main menu ("Team Power 62.1"), or null before there is one.</summary>
        public static Func<string> Status;
    }
}
