using System;
using FootballGame.Franchise;
using FootballGame.Sim.Teams;

namespace FootballGame.FranchiseMatch
{
    /// <summary>A club your team can play.</summary>
    public sealed class Opponent
    {
        public string Id, Level;
        public TeamStyle Style;
        /// <summary>Its strength on the engine's own scale (a club made at 57 averages about 62 on the cards).</summary>
        internal double Strength;
        internal uint Seed;

        // at these strengths the factory's backs and receivers come out about six points above everyone else, because their
        // speed has a floor; their other ratings make up for it, so the club is even across the field as a new team is
        static readonly int[] SkillTrim = { 0, 0, 0, 0, -10, -10, -10 };

        /// <summary>The club's players: the same men every time.</summary>
        public TeamInfo Build()
        {
            var s = Style;
            var t = RosterFactory.Make(s.City, s.Name, s.Abbr, s.Primary, s.Secondary, Strength, Seed, SkillTrim);
            t.Style = s;
            return t;
        }

        double _power;
        /// <summary>Its Team Power, worked out the same way as yours.</summary>
        public double Power => _power > 0 ? _power : _power = TeamPower.Of(Overalls());

        int[] Overalls()
        {
            var t = Build(); var o = new int[Lineup.Starters];
            for (int i = 0; i < o.Length; i++) o[i] = (i < Lineup.PerSide ? t.Offense[i] : t.Defense[i - Lineup.PerSide]).Overall;
            return o;
        }
    }

    /// <summary>
    /// The three clubs of phase 1B: one a new team should beat, one like itself and one it has to grow into. A real
    /// first season replaces them (phase 2).
    /// </summary>
    public static class Opponents
    {
        public static readonly Opponent[] All =
        {
            Make("fernwick", "EASIER", "Fernwick", "Badgers", "FWB", "F", 0x2F5D3A, 0xE6D9B8, 0xFFFFFF, LogoShape.Circle, 51.5, 72),
            Make("copperbay", "EVEN", "Copper Bay", "Herons", "CBH", "H", 0x9A4A22, 0x8FD0D6, 0xFFFFFF, LogoShape.Hexagon, 57, 89),
            Make("granitepass", "TOUGHER", "Granite Pass", "Bison", "GPB", "G", 0x3A3F47, 0xE2572B, 0xFFFFFF, LogoShape.Badge, 63, 203),
        };

        public static Opponent Find(string id) => Array.Find(All, o => o.Id == id);

        static Opponent Make(string id, string level, string city, string name, string abbr, string mono, uint a, uint b, uint c, LogoShape shape, double strength, uint seed)
        {
            var o = new Opponent
            {
                Id = id, Level = level, Strength = strength, Seed = seed,
                Style = new TeamStyle { City = city, Name = name, Abbr = abbr, Mono = mono, Primary = a, Secondary = b, Accent = c, Shape = shape, Mask = b }
            };
            o.Style.Overall = (int)Math.Round(o.Power, MidpointRounding.AwayFromZero);
            return o;
        }
    }
}
