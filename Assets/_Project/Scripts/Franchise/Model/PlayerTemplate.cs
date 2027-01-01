using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>A job on the field. New ones go at the end, so saves and the catalog keep their meaning.</summary>
    public enum Position { QB, RB, WR, C, G, DT, OLB, MLB, CB, S, TE }

    public enum Rarity { Common, Uncommon, Rare, Elite }

    /// <summary>
    /// A fictional player as the game ships him, the same for everyone. What an owner's own copy has become is an
    /// <see cref="OwnedPlayer"/>. Field names are the catalog's (Resources/Franchise/players.json).
    /// </summary>
    [Serializable]
    public sealed class PlayerTemplate
    {
        public string Id, First, Last;
        public string Position;
        /// <summary>Other jobs on the same side he is trained for, separated by commas.</summary>
        public string AlsoPlays;
        public string Archetype, Rarity;
        public int Number, HeightIn, WeightLb;
        /// <summary>Skin tone, 0 to 6 (the game's own seven tones).</summary>
        public int Skin;
        /// <summary>"SPD 76, CTH 54, ...": every rating his position carries, by the match engine's own rating names.</summary>
        public string Ratings;

        [NonSerialized] public Position Pos;
        [NonSerialized] public Position[] Also;
        [NonSerialized] public Rarity Tier;
        [NonSerialized] public Dictionary<string, int> Base;
        /// <summary>The same as his card shows them before any upgrade (<see cref="UpgradeRules.StartOf"/>).</summary>
        [NonSerialized] public Dictionary<string, int> Start;

        public string Name => First + " " + Last;
    }

    /// <summary>The player catalog file.</summary>
    [Serializable]
    public sealed class CatalogFile
    {
        public int Version;
        public PlayerTemplate[] Players;
        /// <summary>The players a new team starts with: one list for every offense style and one for every defense style.</summary>
        public FirstPlayers[] Offense, Defense;
    }

    /// <summary>One side of a new team: seven starters in lineup order (<see cref="Lineup"/>), then three reserves.</summary>
    [Serializable]
    public sealed class FirstPlayers
    {
        public const int ReservesPerSide = Lineup.Reserves / 2;
        /// <summary>The <see cref="OffenseStyle"/> or <see cref="DefenseStyle"/> they suit.</summary>
        public string Style;
        public string[] Starters, Reserves;
        /// <summary>The offense's tight end.</summary>
        public string TightEnd;
    }
}
