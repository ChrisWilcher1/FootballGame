using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>A job on the field. New ones go at the end, so saves and the catalog keep their meaning.</summary>
    public enum Position { QB, RB, WR, C, G, DT, OLB, MLB, CB, S }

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

        public string Name => First + " " + Last;
    }

    /// <summary>The player catalog file.</summary>
    [Serializable]
    public sealed class CatalogFile
    {
        public int Version;
        public PlayerTemplate[] Players;
        /// <summary>The first team: 14 starters in lineup order (<see cref="Lineup"/>), then the reserves.</summary>
        public string[] Starters, Reserves;
    }
}
