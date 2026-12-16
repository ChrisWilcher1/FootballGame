using System;
using System.Collections.Generic;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// What the presentation directors actually played in a live match (a wrap tackle, a swim move, a stiff arm, a
    /// touchdown dance, a player's voice line...), with where it happened. Used by the in-game capture test to prove
    /// each animation really triggers in gameplay and to photograph it. Costs nothing when nobody listens.
    /// </summary>
    public static class GameplayLog
    {
        public static event Action<string, Vector3> OnEvent;
        /// <summary>A second point for the event when it helps the capture camera (presnap: the center, so the camera can stand outside the line).</summary>
        public static Vector3 Aux;
        /// <summary>Who the event is about (followed by the capture camera), and a second man (the stance: the center).</summary>
        public static Transform Follow, Follow2;
        public static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();

        public static void Note(string kind, Transform follow, Transform follow2 = null)
        {
            Follow = follow; Follow2 = follow2;
            Note(kind, follow != null ? follow.position : Vector3.zero);
            Follow = null; Follow2 = null;
        }

        public static void Note(string kind, Vector3 where)
        {
            Counts.TryGetValue(kind, out int n);
            Counts[kind] = n + 1;
            OnEvent?.Invoke(kind, where);
        }

        public static void Clear() => Counts.Clear();
    }
}
