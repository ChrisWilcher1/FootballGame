using System;

namespace FootballGame.Franchise
{
    /// <summary>One starter as he took the field.</summary>
    [Serializable]
    public sealed class SnapshotPlayer
    {
        public string OwnedId, Name;
        public int Number, Skin;
        /// <summary>"SPD 76, CTH 54, ...": his ratings at kickoff.</summary>
        public string Ratings;
    }

    /// <summary>
    /// The team as it was at kickoff: the only thing a match ever sees of it. Complete by itself, so a game picked up
    /// later is played by the same men whatever has changed on the team since.
    /// </summary>
    [Serializable]
    public sealed class RosterSnapshot
    {
        public TeamIdentity Identity;
        public double Power;
        /// <summary>What the coach's suggested plays lean toward.</summary>
        public OffenseStyle OffenseStyle;
        public DefenseStyle DefenseStyle;
        /// <summary>The 15 starters in lineup order (<see cref="Lineup"/>).</summary>
        public SnapshotPlayer[] Starters;
    }
}
