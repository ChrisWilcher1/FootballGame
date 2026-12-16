using System;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The player's account as the title screen sees it, filled in by the Online code (Unity Authentication):
    /// a one-line status for the ACCOUNT button and the screen it opens. Null when that code isn't in the build.
    /// </summary>
    public static class Accounts
    {
        public static Func<string> Status;
        /// <summary>Open the account screen on this object; the action runs when it closes.</summary>
        public static Action<GameObject, Action> Open;
    }
}
