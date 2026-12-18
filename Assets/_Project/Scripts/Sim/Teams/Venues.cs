namespace FootballGame.Sim.Teams
{
    public enum RoofKind { Open, Retractable, Dome, Translucent }
    public enum BowlKind { Bowl, Horseshoe }      // horseshoe: the far end zone is open to the view beyond
    public enum SkyKind { Day, Dusk, Night, Overcast }
    public enum Backdrop { None, Skyline, Mesas, Hills, Water }

    /// <summary>
    /// One home venue: an original pro stadium (no real stadium names or marks), described by the things that
    /// make real pro venues look different from each other: roof, bowl shape, decks, surface, time of day and
    /// what you see past the stands. Plain data so career mode and the sim can name the venue too.
    /// </summary>
    public sealed class VenueStyle
    {
        public string Name, Nick;          // Nick: what the booth and the banner call it
        public int Capacity;
        public RoofKind Roof;
        public BowlKind Bowl;
        public SkyKind Sky;
        public Backdrop Backdrop;
        public int Decks = 2;              // 1 (a small lower-league ground), 2 or 3 seating decks
        public bool Turf;                  // synthetic turf instead of natural grass
        public bool Halo;                  // a center-hung video board over midfield
        public bool ShadeCanopy;           // open stadium with a cantilevered roof over the press-box sideline
        public uint Seats, Concrete;       // seat color and the structure's color
    }

    /// <summary>Each team's home stadium, in <see cref="League.Teams"/> order.</summary>
    public static class Venues
    {
        public static readonly VenueStyle[] All =
        {
            // Harbor City: waterfront, open at the north end to the harbor and the downtown skyline
            new VenueStyle { Name = "Harborfront Stadium", Nick = "the Harborfront", Capacity = 68400, Roof = RoofKind.Open, Bowl = BowlKind.Horseshoe,
                Sky = SkyKind.Night, Backdrop = Backdrop.Water, Decks = 2, Seats = 0x16707A, Concrete = 0x8A9099 },
            // Mesa Ridge: desert bowl in afternoon sun, a big shade roof over the home sideline, red mesas behind
            new VenueStyle { Name = "Red Mesa Field", Nick = "Red Mesa", Capacity = 63500, Roof = RoofKind.Open, Bowl = BowlKind.Bowl,
                Sky = SkyKind.Day, Backdrop = Backdrop.Mesas, Decks = 2, ShadeCanopy = true, Seats = 0x8E3A1A, Concrete = 0xB9A58C },
            // Steel Valley: old-school open horseshoe on the river, cold night under the lights
            new VenueStyle { Name = "The Foundry", Nick = "the Foundry", Capacity = 66000, Roof = RoofKind.Open, Bowl = BowlKind.Horseshoe,
                Sky = SkyKind.Night, Backdrop = Backdrop.Hills, Decks = 2, Seats = 0xB88A1E, Concrete = 0x6B6E73 },
            // Capital: three-deck showpiece with a retractable roof, open tonight at dusk, city skyline
            new VenueStyle { Name = "Capital Commons Stadium", Nick = "Capital Commons", Capacity = 72000, Roof = RoofKind.Retractable, Bowl = BowlKind.Bowl,
                Sky = SkyKind.Dusk, Backdrop = Backdrop.Skyline, Decks = 3, Halo = true, Seats = 0x8E1A2A, Concrete = 0x9AA0A8 },
            // Prairie: a classic fixed dome on synthetic turf
            new VenueStyle { Name = "Prairie Dome", Nick = "the Dome", Capacity = 64200, Roof = RoofKind.Dome, Bowl = BowlKind.Bowl,
                Sky = SkyKind.Night, Backdrop = Backdrop.None, Decks = 2, Turf = true, Halo = true, Seats = 0x4B2A86, Concrete = 0x7D8088 },
            // Lakeshore: colonnade bowl by the lake on a gray autumn afternoon
            new VenueStyle { Name = "Lakeshore Field", Nick = "Lakeshore Field", Capacity = 61500, Roof = RoofKind.Open, Bowl = BowlKind.Bowl,
                Sky = SkyKind.Overcast, Backdrop = Backdrop.Skyline, Decks = 2, Seats = 0x1E5C40, Concrete = 0xA49C8E },
            // Sun Valley: translucent roof that lets the daylight in, three decks, turf
            new VenueStyle { Name = "Sun Valley Pavilion", Nick = "the Pavilion", Capacity = 70000, Roof = RoofKind.Translucent, Bowl = BowlKind.Bowl,
                Sky = SkyKind.Day, Backdrop = Backdrop.None, Decks = 3, Turf = true, Halo = true, Seats = 0x6B1E2E, Concrete = 0xC8CCD2 },
            // Northern: the big modern dome, three decks and a huge halo board
            new VenueStyle { Name = "Aurora Dome", Nick = "the Aurora Dome", Capacity = 73500, Roof = RoofKind.Dome, Bowl = BowlKind.Bowl,
                Sky = SkyKind.Night, Backdrop = Backdrop.None, Decks = 3, Turf = true, Halo = true, Seats = 0x0E2A4C, Concrete = 0x5E6672 },
            // Cascade: open bowl in the evergreen hills on a gray, wet afternoon, natural grass, loud and close
            new VenueStyle { Name = "Timberline Field", Nick = "Timberline", Capacity = 66800, Roof = RoofKind.Open, Bowl = BowlKind.Bowl,
                Sky = SkyKind.Overcast, Backdrop = Backdrop.Hills, Decks = 2, ShadeCanopy = true, Seats = 0x2E3B4E, Concrete = 0x8E959E },
            // Bayou: open horseshoe on the river under a humid night sky, turf
            new VenueStyle { Name = "Riverbend Stadium", Nick = "the Riverbend", Capacity = 69200, Roof = RoofKind.Open, Bowl = BowlKind.Horseshoe,
                Sky = SkyKind.Night, Backdrop = Backdrop.Skyline, Decks = 3, Turf = true, Halo = true, Seats = 0x8A1240, Concrete = 0x9A9187 },
        };

        public static VenueStyle ForTeam(int teamIndex) => All[((teamIndex % All.Length) + All.Length) % All.Length];
    }
}
