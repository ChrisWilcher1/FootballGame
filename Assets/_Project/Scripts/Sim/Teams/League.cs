using System;
namespace FootballGame.Sim.Teams
{
    public enum LogoShape { Shield, Circle, Diamond, Hexagon, Badge }
    /// <summary>How a team likes to move the ball (P5): it decides what its coach's picks and the CPU lean toward.</summary>
    public enum OffScheme { Balanced, AirRaid, Ground, Spread, Control }
    /// <summary>How a team likes to defend (P5).</summary>
    public enum DefScheme { Balanced, Pressure, Zone, Man }

    /// <summary>Identity of an original team: names, three colors (0xRRGGBB) and how its logo and uniforms are drawn.</summary>
    public sealed class TeamStyle
    {
        public string City, Name, Abbr, Mono;   // Mono: the one or two letters on the logo
        public uint Primary, Secondary, Accent;
        public LogoShape Shape;
        public bool DarkPants;                  // home pants in the primary color instead of white
        public uint Mask = 0x9A9EA6;            // face mask color
        public int Overall;
        /// <summary>What the team is built around, in a few words (shown with the roster).</summary>
        public string Identity = "";
        /// <summary>Rating points added to every rating of the player in each slot: its stars (+) and weak spots (-).</summary>
        public int[] OffBoost = new int[Roles.Count], DefBoost = new int[Roles.Count];
        /// <summary>Extra speed points for a true burner in that slot (stars' bumps reach speed only in part).</summary>
        public int[] OffSpeed = new int[Roles.Count], DefSpeed = new int[Roles.Count];
        /// <summary>A dual-threat quarterback: a runner's legs (most passers are pocket passers, about a 4.9 forty).</summary>
        public bool RunningQb;
        public OffScheme OffScheme;
        public DefScheme DefScheme;
    }

    /// <summary>The league: ten original teams (no real NFL or NCAA names, marks or color sets copied).</summary>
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
            // Dec 18 expansion (Chris): a scrambling quarterback's team and a star running back's team
            new TeamStyle { City = "Cascade", Name = "Wolves", Abbr = "CSW", Mono = "W", Primary = 0x2E3B4E, Secondary = 0x7BD13B, Accent = 0xA9B4C2, Shape = LogoShape.Badge, Mask = 0x7BD13B, Overall = 79 },
            new TeamStyle { City = "Bayou", Name = "Firebirds", Abbr = "BYF", Mono = "FB", Primary = 0xB5174F, Secondary = 0x0FA3A3, Accent = 0xFFFFFF, Shape = LogoShape.Circle, DarkPants = true, Mask = 0x0FA3A3, Overall = 80 },
        };

        /// <summary>
        /// The rating a league team's players are built from: the listed overall, played straight (Dec 14, Chris: no
        /// squeezing). The better teams are better on the field; the gap is decided by matchups, not hidden.
        /// </summary>
        public static double PlayStrength(int overall) => overall;

        static League()
        {
            // each team's identity: its stars and its weak spots (rating points on every rating of that player)
            void P(int i, string id, (OffRole r, int v)[] off, (DefRole r, int v)[] def, OffScheme os = OffScheme.Balanced, DefScheme ds = DefScheme.Balanced)
            {
                Teams[i].Identity = id; Teams[i].OffScheme = os; Teams[i].DefScheme = ds;
                foreach (var (r, v) in off) Teams[i].OffBoost[(int)r] = v;
                foreach (var (r, v) in def) Teams[i].DefBoost[(int)r] = v;
            }
            P(0, "Air raid: big-armed QB, a true No. 1 receiver", new[] { (OffRole.QB, 8), (OffRole.X, 12) }, new[] { (DefRole.CBZ, -8) }, OffScheme.AirRaid, DefScheme.Zone);
            P(1, "Ground and pound: a punishing back behind a road-grading line", new[] { (OffRole.RB, 13), (OffRole.C, 6), (OffRole.LG, 6), (OffRole.Z, -6) }, new[] { (DefRole.S, -6) }, OffScheme.Ground, DefScheme.Balanced);
            P(2, "Iron defense: the league's best front", new[] { (OffRole.QB, -6) }, new[] { (DefRole.DL, 10), (DefRole.LB, 9) }, OffScheme.Control, DefScheme.Pressure);
            P(3, "Balanced: a lockdown corner and a sure-handed receiver", new[] { (OffRole.Z, 9), (OffRole.RB, -5) }, new[] { (DefRole.CBX, 9) }, OffScheme.Balanced, DefScheme.Man);
            P(4, "Track team: the fastest receiver in the league, a running quarterback", new[] { (OffRole.X, 10), (OffRole.RB, 6), (OffRole.LG, -5) }, new[] { (DefRole.DT2, -8) }, OffScheme.Spread, DefScheme.Balanced);
            P(5, "Ball hawks: an elite secondary, a shaky offense", new[] { (OffRole.QB, -8), (OffRole.X, -5) }, new[] { (DefRole.CBX, 11), (DefRole.S, 10) }, OffScheme.Control, DefScheme.Man);
            P(6, "Pass rush: two edge terrors, thin at corner", new[] { (OffRole.Z, 4) }, new[] { (DefRole.DL, 11), (DefRole.OLBL, 8), (DefRole.CBZ, -7) }, OffScheme.Balanced, DefScheme.Pressure);
            Speed();
            P(8, "Scramble drill: the league's fastest quarterback, a thin receiving corps", new[] { (OffRole.QB, 6), (OffRole.RB, 4), (OffRole.X, -3), (OffRole.LG, -2) }, new[] { (DefRole.LB, 5) }, OffScheme.Spread, DefScheme.Pressure);
            P(9, "Feature back: the league's best running back, a game-managing quarterback", new[] { (OffRole.RB, 15), (OffRole.C, 4), (OffRole.QB, -6) }, new[] { (DefRole.CBZ, -6), (DefRole.S, -4) }, OffScheme.Ground, DefScheme.Zone);
            P(7, "Elite offense: an MVP quarterback and a deep threat", new[] { (OffRole.QB, 8), (OffRole.Z, 9), (OffRole.RB, 7) }, new[] { (DefRole.LB, -6), (DefRole.S, -4) }, OffScheme.AirRaid, DefScheme.Zone);
        }

        static void Speed()
        {
            // the league's true burners and its running quarterback (Dec 18 ratings realism pass)
            Teams[4].OffSpeed[(int)OffRole.X] = 6; Teams[4].OffSpeed[(int)OffRole.RB] = 2; Teams[4].RunningQb = true;
            Teams[7].OffSpeed[(int)OffRole.Z] = 3;
            Teams[0].OffSpeed[(int)OffRole.X] = 2;
            Teams[8].RunningQb = true; Teams[8].OffSpeed[(int)OffRole.QB] = 4;
            Teams[9].OffSpeed[(int)OffRole.RB] = 4;
            Teams[3].DefSpeed[(int)DefRole.CBX] = 3;
            Teams[5].DefSpeed[(int)DefRole.CBX] = 3; Teams[5].DefSpeed[(int)DefRole.S] = 2;
        }

        static (int Ovr, int Off, int Def)[] _grades;

        /// <summary>
        /// What the team's players actually rate: the average position overall of the whole roster, the offense and
        /// the defense. Shown on team select and the ratings page so the number on screen is the team on the field.
        /// </summary>
        public static (int Ovr, int Off, int Def) Grades(int index)
        {
            if (_grades == null)
            {
                var g = new (int, int, int)[Teams.Length];
                for (int i = 0; i < Teams.Length; i++)
                {
                    var t = Build(i, 0);
                    double o = 0, d = 0;
                    foreach (var p in t.Offense) o += p.Overall;
                    foreach (var p in t.Defense) d += p.Overall;
                    g[i] = ((int)Math.Round((o + d) / 14), (int)Math.Round(o / 7), (int)Math.Round(d / 7));
                }
                _grades = g;
            }
            return _grades[index];
        }

        public static int IndexOf(TeamStyle s) => Array.IndexOf(Teams, s);

        /// <summary>
        /// A league team. Its roster is the same every game (players keep their names, numbers and ratings), built
        /// from the team overall plus its stars and weak spots; seed is kept for callers and no longer changes it.
        /// </summary>
        public static TeamInfo Build(int index, uint seed)
        {
            var s = Teams[index];
            uint rosterSeed = 0x9E3779B9u * (uint)(index + 1) + 0x7F4A7C15u;
            var t = RosterFactory.Make(s.City, s.Name, s.Abbr, s.Primary, s.Secondary, PlayStrength(s.Overall), rosterSeed, s.OffBoost, s.DefBoost, 7, s.OffSpeed, s.DefSpeed, s.RunningQb);
            t.Overall = s.Overall;
            t.Style = s;
            return t;
        }
    }
}
