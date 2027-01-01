using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>
    /// How new players come to a team, and what copies are worth (design specification, section 3). Players are never sold
    /// for paid money. The odds here are the ones the screen shows and the ones the server rolls.
    /// </summary>
    public static class PackRules
    {
        // ------------------------------------------------------------------ packs

        public const int PackPlayers = 2, PackCoins = 750, OpensAtLevel = 2, DaysForAPack = 2, Shown = 3;
        /// <summary>For each player in a pack, in percent: Common, Uncommon, Rare, Elite.</summary>
        public static readonly int[] Odds = { 70, 23, 6, 1 };

        /// <param name="roll">A number from 0 up to, not including, the one asked for.</param>
        public static Rarity RollRarity(Func<int, int> roll, Rarity least = Rarity.Common)
        {
            int x = roll(100), r = 0;
            while (x >= Odds[r]) x -= Odds[r++];
            return (Rarity)Math.Max(r, (int)least);
        }

        /// <summary>
        /// Kinds of player whose specialty does nothing in a match yet. Nobody gets one by luck; whoever wants one for
        /// the book can trade for him.
        /// </summary>
        public static bool InPacks(PlayerTemplate t) => !(t.Pos == Position.CB && t.Archetype == "Zone") && !((t.Pos == Position.OLB || t.Pos == Position.MLB) && t.Archetype == "Coverage");

        // ------------------------------------------------------------------ Fragments

        /// <summary>What a copy, or letting a player go, gives.</summary>
        public static int CopyValue(Rarity r) => r switch { Rarity.Common => 10, Rarity.Uncommon => 30, Rarity.Rare => 90, _ => 270 };
        /// <summary>A choice of three players of this rarity. Commons have none.</summary>
        public static int ChoicePrice(Rarity r) => r switch { Rarity.Uncommon => 40, Rarity.Rare => 120, Rarity.Elite => 360, _ => throw new ArgumentOutOfRangeException(nameof(r)) };
        public static int NamedPrice(Rarity r) => r switch { Rarity.Common => 15, Rarity.Uncommon => 60, Rarity.Rare => 180, _ => 540 };
        public const int PointFragments = 60, MostBoughtPoints = 3;

        // ------------------------------------------------------------------ the daily offer

        public static int OfferCoins(Rarity r) => r switch { Rarity.Common => 400, Rarity.Uncommon => 1000, _ => 3000 };

        /// <summary>Today's player for this owner: the day's list is the same for everybody, and the first one he doesn't have is offered. Never an Elite.</summary>
        public static PlayerTemplate OfferOn(Catalog catalog, int day, Func<string, bool> has)
        {
            uint h = (uint)day * 2654435761u ^ 0x9E3779B9u;
            int Next(int n) { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (int)(h % (uint)n); }
            for (int i = 0; i < 200; i++)
            {
                int x = Next(10); var r = x < 5 ? Rarity.Common : x < 8 ? Rarity.Uncommon : Rarity.Rare;
                var pool = PoolOf(catalog, r); var t = pool[Next(pool.Count)];
                if (!has(t.Id)) return t;
            }
            return null;
        }

        public static List<PlayerTemplate> PoolOf(Catalog catalog, Rarity r)
        {
            var l = new List<PlayerTemplate>();
            foreach (var t in catalog.Players) if (t.Tier == r && InPacks(t)) l.Add(t);
            return l;
        }

        // ------------------------------------------------------------------ the book and the places on a team

        static readonly (int Players, int Coins)[] Book = { (25, 250), (35, 500), (50, 1000), (70, 2000), (100, 4000) };
        /// <summary>The next reward of the collection book for somebody who has had this many; null after the last.</summary>
        public static (int Players, int Coins)? NextBook(int had) => had < Book.Length ? Book[had] : ((int, int)?)null;

        public const int MostPlayers = 40, LevelsBehind = 2;

        static readonly (string Name, int Most, Position[] Jobs)[] Places =
        {
            ("quarterbacks", 3, new[] { Position.QB }), ("running backs", 5, new[] { Position.RB }), ("receivers", 6, new[] { Position.WR }),
            ("offensive linemen", 7, new[] { Position.C, Position.G }), ("defensive tackles", 5, new[] { Position.DT }), ("linebackers", 5, new[] { Position.OLB, Position.MLB }),
            ("cornerbacks", 5, new[] { Position.CB }), ("safeties", 3, new[] { Position.S }), ("tight ends", 4, new[] { Position.TE })
        };
        /// <summary>The most players a team can have of this kind, and what they are called.</summary>
        public static (string Name, int Most, Position[] Jobs) PlaceOf(Position p) => Array.Find(Places, x => Array.IndexOf(x.Jobs, p) >= 0);
    }

    /// <summary>What the owner has found and what waits for him. The server keeps it.</summary>
    [Serializable]
    public sealed class CollectionState
    {
        /// <summary>Everybody who was ever on the team (template ids), besides the ones on it now.</summary>
        public string[] Seen = new string[0];
        /// <summary>Rewards of the book he has had.</summary>
        public int BookPaid;
        /// <summary>Packs opened: the first one, the ones from daily goals, and the picks from weekly goals.</summary>
        public int First, Recruits, Picks;
        /// <summary>The last day he bought a pack or the daily offer.</summary>
        public int BuyDay;
        /// <summary>Three players he still has to choose from, and everybody who waits for a place on the team (template ids).</summary>
        public string[] Choice = new string[0], Waiting = new string[0];
        /// <summary>Numbers given to new players so far, so that none is used twice.</summary>
        public int Numbered;

        public CollectionState Copy() { var c = (CollectionState)MemberwiseClone(); c.Seen = (string[])Seen.Clone(); c.Choice = (string[])Choice.Clone(); c.Waiting = (string[])Waiting.Clone(); return c; }
        public bool Same(CollectionState o) => BookPaid == o.BookPaid && First == o.First && Recruits == o.Recruits && Picks == o.Picks && BuyDay == o.BuyDay && Numbered == o.Numbered
            && string.Join(",", Seen) == string.Join(",", o.Seen) && string.Join(",", Choice) == string.Join(",", o.Choice) && string.Join(",", Waiting) == string.Join(",", o.Waiting);
        public bool Whole => Seen != null && Choice != null && Waiting != null && BookPaid >= 0 && First >= 0 && Recruits >= 0 && Picks >= 0 && Numbered >= 0;
    }
}
