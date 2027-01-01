using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>
    /// What raising a player costs and how far he can go. The prices, the XP for each level and the ceilings are the
    /// approved ones (design specification, section 4; Coins for +2, Skill Points from levels). Nothing here adds overall:
    /// an upgrade moves one rating, and the engine's formula works the overall out again.
    /// </summary>
    public static class UpgradeRules
    {
        /// <summary>What one upgrade adds.</summary>
        public const int Step = 2;
        public const int StartCoins = 1000;
        public const int XpPerTeamLevel = 215;

        // ------------------------------------------------------------------ prices and levels

        static readonly (int UpTo, int Coins)[] Prices = { (69, 15), (74, 25), (79, 35), (84, 60), (89, 80), (94, 110), (97, 250), (98, 800) };
        static readonly (int UpTo, int Xp)[] Levels = { (20, 290), (32, 460), (44, 360), (53, 700), (64, 1200), (76, 2300), (int.MaxValue, 6000) };

        /// <summary>Coins for the next +2 on a rating that is at <paramref name="now"/>.</summary>
        public static int PriceAt(int now)
        {
            foreach (var p in Prices) if (now <= p.UpTo) return p.Coins;
            throw new ArgumentOutOfRangeException(nameof(now));
        }

        /// <summary>XP from this level to the next one.</summary>
        public static int XpForNext(int level) { foreach (var l in Levels) if (level <= l.UpTo) return l.Xp; return Levels[Levels.Length - 1].Xp; }

        /// <summary>Gives a player XP; each level he reaches brings a Skill Point. Returns the levels he went up.</summary>
        public static int AddXp(OwnedPlayer p, int xp)
        {
            int was = p.Level;
            p.Xp += xp;
            while (p.Xp >= XpForNext(p.Level)) { p.Xp -= XpForNext(p.Level); p.Level++; }
            return p.Level - was;
        }

        /// <summary>Skill Points he has left: one for each level after the first and any given on top, less those spent.</summary>
        public static int PointsLeft(OwnedPlayer p) => p.Level - 1 + p.Extra - Spent(p);

        static int Spent(OwnedPlayer p) { int n = 0; foreach (var u in p.Ups) n += u.Times; return n; }

        public static int TeamLevel(FranchiseState s) => 1 + s.Xp / XpPerTeamLevel;

        // ------------------------------------------------------------------ ratings

        /// <summary>
        /// The ratings that were one until Dec 29. Each starts at the value that stood in for it, so a player plays as
        /// before until one of them is raised.
        /// </summary>
        static readonly Dictionary<Position, (string New, string From)[]> Split = new Dictionary<Position, (string, string)[]>
        {
            [Position.QB] = new[] { ("SAC", "ACC"), ("MAC", "ACC"), ("DAC", "ACC"), ("TOR", "AGI") },
            [Position.WR] = new[] { ("CIT", "CTH") },
            [Position.TE] = new[] { ("CIT", "CTH") },
        };

        /// <summary>A player's ratings before any upgrade, as his card shows them.</summary>
        public static Dictionary<string, int> StartOf(Position pos, IReadOnlyDictionary<string, int> written)
        {
            var r = new Dictionary<string, int>();
            foreach (var kv in written) r[kv.Key] = kv.Value;
            if (!Split.TryGetValue(pos, out var parts)) return r;
            foreach (var (name, from) in parts) if (!r.ContainsKey(name) && written.TryGetValue(from, out int v)) r[name] = v;
            r.Remove("ACC");   // the three that replace it are on the card now
            return r;
        }

        /// <summary>His ratings as they are now.</summary>
        public static IReadOnlyDictionary<string, int> RatingsOf(PlayerTemplate t, OwnedPlayer p)
        {
            if (p.Ups.Length == 0) return t.Start;
            var r = new Dictionary<string, int>(t.Start);
            foreach (var u in p.Ups) r[u.Rating] = Math.Min(Ceiling(t, u.Rating), r[u.Rating] + u.Added);
            return r;
        }

        // ------------------------------------------------------------------ ceilings

        /// <summary>The two ratings each kind of player can take all the way, whatever his rarity.</summary>
        static readonly Dictionary<string, string[]> Specialties = new Dictionary<string, string[]>
        {
            ["QB Pocket Passer"] = new[] { "DAC", "PWR" }, ["QB Dual Threat"] = new[] { "SPD", "TOR" }, ["QB Field General"] = new[] { "MAC", "CMP" },
            ["RB Elusive"] = new[] { "SPD", "AGI" }, ["RB Power"] = new[] { "BTK", "STR" }, ["RB Receiving"] = new[] { "CTH", "ACL" },
            ["WR Deep Threat"] = new[] { "SPD", "ACL" }, ["WR Route Technician"] = new[] { "AGI", "REL" }, ["WR Possession"] = new[] { "CTH", "CIT" },
            ["OL Pass Protector"] = new[] { "PBK", "STR" }, ["OL Run Blocker"] = new[] { "RBK", "STR" }, ["OL Balanced"] = new[] { "PBK", "RBK" },
            ["DT Speed Rusher"] = new[] { "PRS", "ACL" }, ["DT Power Rusher"] = new[] { "PRS", "STR" }, ["DT Run Stopper"] = new[] { "BSH", "STR" },
            ["LB Coverage"] = new[] { "MCV", "ZCV" }, ["LB Pass Rush"] = new[] { "PRS", "ACL" }, ["LB Run Stopper"] = new[] { "TAK", "BSH" },
            ["CB Man"] = new[] { "MCV", "SPD" }, ["CB Zone"] = new[] { "ZCV", "AWR" }, ["CB Press"] = new[] { "STR", "MCV" },
            ["S Ball Hawk"] = new[] { "ZCV", "SPD" }, ["S Coverage"] = new[] { "MCV", "AGI" }, ["S Physical"] = new[] { "TAK", "STR" },
            ["TE Receiving"] = new[] { "CTH", "RTE" }, ["TE Vertical"] = new[] { "SPD", "ACL" }, ["TE Blocking"] = new[] { "RBK", "STR" },
        };

        static string GroupOf(Position p) => p == Position.C || p == Position.G ? "OL" : p == Position.OLB || p == Position.MLB ? "LB" : p.ToString();

        /// <summary>His two specialty ratings; null for a kind of player nobody has heard of.</summary>
        public static string[] SpecialtiesOf(PlayerTemplate t) => Specialties.TryGetValue(GroupOf(t.Pos) + " " + t.Archetype, out var s) ? s : null;

        public static bool IsSpecialty(PlayerTemplate t, string rating) => Array.IndexOf(SpecialtiesOf(t), rating) >= 0;

        static int SpeedLimit(PlayerTemplate t) => t.Pos switch
        {
            Position.WR => 98, Position.CB => 97, Position.RB => 96, Position.S => 93, Position.OLB => 89, Position.MLB => 89, Position.TE => 90,
            Position.DT => 80, Position.QB => t.Archetype == "Dual Threat" ? 90 : 78, _ => 64
        };

        /// <summary>The highest this rating of his can get. Where he starts is always allowed.</summary>
        public static int Ceiling(PlayerTemplate t, string rating)
        {
            int c = IsSpecialty(t, rating) ? 99 : t.Tier switch { Rarity.Common => 88, Rarity.Uncommon => 91, Rarity.Rare => 95, _ => 99 };
            if (rating == "SPD") c = Math.Min(c, SpeedLimit(t));
            else if (rating == "ACL" || rating == "AGI") c = Math.Min(c, SpeedLimit(t) + 5);
            return Math.Max(c, t.Start[rating]);
        }

        // ------------------------------------------------------------------ what is worth raising

        /// <summary>
        /// Ratings that change next to nothing in a match today (ratings specification, Dec 29). Nobody is sold one:
        /// they can be raised once the match gives them a job.
        /// </summary>
        public static bool HasJob(Position pos, string rating)
        {
            // a tight end is never pressed, and nobody asks him to hold up a rusher
            if (pos == Position.TE) return !(rating == "AWR" || rating == "REL" || rating == "PBK" || rating == "JMP" || rating == "VIS");
            switch (rating)
            {
                case "RTE": case "JMP": case "VIS": return false;
                case "AWR": return pos != Position.QB && pos != Position.C && pos != Position.G;
                case "CTH": return !Lineup.IsDefense(pos);
                default: return true;
            }
        }
    }
}
