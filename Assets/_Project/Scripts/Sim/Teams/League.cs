namespace FootballGame.Sim.Teams
{
    public enum LogoShape { Shield, Circle, Diamond, Hexagon, Badge }

    /// <summary>Identity of an original team: names, three colors (0xRRGGBB) and how its logo and uniforms are drawn.</summary>
    public sealed class TeamStyle
    {
        public string City, Name, Abbr, Mono;   // Mono: the one or two letters on the logo
        public uint Primary, Secondary, Accent;
        public LogoShape Shape;
        public bool DarkPants;                  // home pants in the primary color instead of white
        public uint Mask = 0x9A9EA6;            // face mask color
        public int Overall;
    }

    /// <summary>The league: eight original teams (no real NFL or NCAA names, marks or color sets copied).</summary>
    public static class League
    {
        public static readonly TeamStyle[] Teams =
        {
            new TeamStyle { City = "Harbor City", Name = "Hammerheads", Abbr = "HCH", Mono = "H", Primary = 0x0E2A47, Secondary = 0x18A7B5, Accent = 0xFFFFFF, Shape = LogoShape.Shield, Mask = 0x18A7B5, Overall = 82 },
            new TeamStyle { City = "Mesa Ridge", Name = "Rattlers", Abbr = "MRR", Mono = "R", Primary = 0xC4501B, Secondary = 0x1B1B1F, Accent = 0xF3E2C2, Shape = LogoShape.Diamond, DarkPants = false, Mask = 0x1B1B1F, Overall = 79 },
            new TeamStyle { City = "Steel Valley", Name = "Forge", Abbr = "SVF", Mono = "F", Primary = 0x23262B, Secondary = 0xE0A526, Accent = 0xFFFFFF, Shape = LogoShape.Hexagon, DarkPants = true, Mask = 0xE0A526, Overall = 81 },
            new TeamStyle { City = "Capital", Name = "Vanguard", Abbr = "CAP", Mono = "V", Primary = 0xA3162B, Secondary = 0x13294B, Accent = 0xFFFFFF, Shape = LogoShape.Badge, Mask = 0x13294B, Overall = 80 },
            new TeamStyle { City = "Prairie", Name = "Storm", Abbr = "PRS", Mono = "S", Primary = 0x4B2A86, Secondary = 0xB9BEC6, Accent = 0xF2C230, Shape = LogoShape.Circle, Mask = 0xB9BEC6, Overall = 78 },
            new TeamStyle { City = "Lakeshore", Name = "Lynx", Abbr = "LKL", Mono = "L", Primary = 0x0F6E4A, Secondary = 0xE8E3D3, Accent = 0x0B0B0B, Shape = LogoShape.Shield, Mask = 0x0B0B0B, Overall = 77 },
            new TeamStyle { City = "Sun Valley", Name = "Scorpions", Abbr = "SUN", Mono = "SV", Primary = 0x6B1E2E, Secondary = 0xF0B323, Accent = 0xFFFFFF, Shape = LogoShape.Diamond, DarkPants = true, Mask = 0xF0B323, Overall = 80 },
            new TeamStyle { City = "Northern", Name = "Lights", Abbr = "NTL", Mono = "N", Primary = 0x0A1F3C, Secondary = 0x44D3E6, Accent = 0xE8F7FF, Shape = LogoShape.Hexagon, Mask = 0x44D3E6, Overall = 83 },
        };

        /// <summary>
        /// The rating a league team's players are built from. The listed overalls (77-83) tell the teams apart, but
        /// played straight they made the top team win nearly 80% of its games; arcade play wants every team to have a
        /// real chance (the plan's 42-56% round-robin band), so the spread on the field is squeezed to three steps: 77-78 play as 79, 79-81 as 80, 82-83 as 81.
        /// </summary>
        public static int PlayStrength(int overall) => 80 + (int)System.Math.Round((overall - 80) * 0.25, System.MidpointRounding.AwayFromZero);

        public static TeamInfo Build(int index, uint seed)
        {
            var s = Teams[index];
            var t = RosterFactory.Make(s.City, s.Name, s.Abbr, s.Primary, s.Secondary, PlayStrength(s.Overall), seed);
            t.Overall = s.Overall;
            t.Style = s;
            return t;
        }
    }
}
