using System;
using FootballGame.Franchise;
using FootballGame.Sim.Teams;

namespace FootballGame.FranchiseMatch
{
    /// <summary>A club your team can play.</summary>
    public sealed class Opponent
    {
        public string Id;
        /// <summary>How it likes to play, in a sentence.</summary>
        public string About;
        public TeamStyle Style;
        public VenueStyle Ground;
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
        /// <summary>Its Team OVR, worked out the same way as yours.</summary>
        public double Power => _power > 0 ? _power : _power = TeamPower.Of(Overalls());

        int[] Overalls()
        {
            var t = Build(); var o = new int[Lineup.Starters];
            for (int i = 0; i < o.Length; i++) o[i] = (i < Lineup.PerSide ? t.Offense[i] : t.Defense[i - Lineup.PerSide]).Overall;
            return o;
        }
    }

    /// <summary>
    /// The seven clubs of the first season, in the order your team meets them: from one a new team should beat to one it
    /// has to grow into. Any of them can also be played in a friendly. Their badges have two letters: yours has one, so it
    /// never looks like theirs whatever you call your team.
    /// </summary>
    public static class Opponents
    {
        public static readonly Opponent[] All =
        {
            Make("millbrook", "Millbrook", "Otters", "MBO", "MO", 0x1F6F78, 0xF2E3C6, LogoShape.Circle, 49.9, 24, OffScheme.Control, DefScheme.Balanced,
                "Short passes and long drives.", "Millbrook Field", 6500, BowlKind.Horseshoe, SkyKind.Day, Backdrop.Hills),
            Make("fernwick", "Fernwick", "Badgers", "FWB", "FB", 0x2F5D3A, 0xE6D9B8, LogoShape.Circle, 50.9, 72, OffScheme.Ground, DefScheme.Balanced,
                "They run the ball and run it again.", "Badger Park", 7200, BowlKind.Bowl, SkyKind.Overcast, Backdrop.Hills),
            Make("stonebridge", "Stonebridge", "Mules", "STM", "SM", 0x5A1F2E, 0xB9BEC6, LogoShape.Badge, 53.9, 35, OffScheme.Balanced, DefScheme.Man,
                "Man coverage all afternoon.", "Quarry Road Stadium", 8400, BowlKind.Horseshoe, SkyKind.Dusk, Backdrop.Hills),
            Make("drycreek", "Dry Creek", "Jackals", "DCJ", "DC", 0x7A4B1E, 0xF0B24A, LogoShape.Diamond, 56.4, 167, OffScheme.AirRaid, DefScheme.Balanced,
                "They throw it deep and often.", "Red Bluff Field", 7800, BowlKind.Bowl, SkyKind.Day, Backdrop.Mesas),
            Make("copperbay", "Copper Bay", "Herons", "CBH", "CB", 0x9A4A22, 0x8FD0D6, LogoShape.Hexagon, 56.4, 89, OffScheme.Spread, DefScheme.Zone,
                "Spread out, with zone coverage behind it.", "Bayside Field", 9100, BowlKind.Horseshoe, SkyKind.Night, Backdrop.Water),
            Make("portalder", "Port Alder", "Lanterns", "PAL", "PA", 0x3D2466, 0xF4C94B, LogoShape.Shield, 59.5, 174, OffScheme.Balanced, DefScheme.Pressure,
                "They blitz from everywhere.", "Lantern Point Stadium", 10400, BowlKind.Bowl, SkyKind.Night, Backdrop.Water),
            Make("granitepass", "Granite Pass", "Bison", "GPB", "GP", 0x3A3F47, 0xE2572B, LogoShape.Badge, 61.5, 203, OffScheme.Ground, DefScheme.Pressure,
                "The best team in the league, on the ground and up front.", "Summit Field", 11800, BowlKind.Bowl, SkyKind.Overcast, Backdrop.Hills),
        };

        /// <summary>The club in a new owner's first match, played with one-minute halves.</summary>
        public static Opponent First => Find("fernwick");

        public static Opponent Find(string id) => Array.Find(All, o => o.Id == id);

        static Opponent Make(string id, string city, string name, string abbr, string mono, uint a, uint b, LogoShape shape, double strength, uint seed,
            OffScheme off, DefScheme def, string about, string ground, int seats, BowlKind bowl, SkyKind sky, Backdrop back)
        {
            var o = new Opponent
            {
                Id = id, About = about, Strength = strength, Seed = seed,
                Style = new TeamStyle { City = city, Name = name, Abbr = abbr, Mono = mono, Primary = a, Secondary = b, Accent = 0xFFFFFF, Shape = shape, Mask = b, OffScheme = off, DefScheme = def },
                Ground = new VenueStyle { Name = ground, Nick = ground, Capacity = seats, Roof = RoofKind.Open, Bowl = bowl, Sky = sky, Backdrop = back, Decks = 1, Seats = a, Concrete = 0x8C9097 }
            };
            o.Style.Overall = (int)Math.Round(o.Power, MidpointRounding.AwayFromZero);
            return o;
        }
    }

    /// <summary>Tells the season's rules about the clubs.</summary>
    public sealed class ClubBook : IClubBook
    {
        public string[] FirstSeason => Array.ConvertAll(Opponents.All, o => o.Id);
        public double? Power(string club) => Opponents.Find(club)?.Power;
    }
}
