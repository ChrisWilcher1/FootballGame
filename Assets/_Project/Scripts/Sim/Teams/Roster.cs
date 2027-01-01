using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;

namespace FootballGame.Sim.Teams
{
    public sealed class RosterSpot
    {
        public string Name;
        public int Number;
        public PositionGroup Group;
        public Athlete Athlete;
        /// <summary>Position overall: the ratings that win games at his position, each by its share.</summary>
        public int Overall;
    }

    /// <summary>A team for one game: identity, colors and its offensive and defensive units of seven.</summary>
    public sealed class TeamInfo
    {
        public string City, Name, Abbr;
        public uint Primary, Secondary; // 0xRRGGBB
        public int Overall;
        public TeamStyle Style;
        public RosterSpot[] Offense = new RosterSpot[Roles.Count]; // indexed by OffRole
        public RosterSpot[] Defense = new RosterSpot[Roles.Count]; // indexed by DefRole
        /// <summary>Comes in for the Z receiver in the tight end formation. Null: the team has none and never uses it.</summary>
        public RosterSpot TightEnd;
    }

    /// <summary>
    /// Builds playable rosters from position templates. Placeholder identities only: real team data and
    /// rosters come in with the team/career work.
    /// </summary>
    public static class RosterFactory
    {
        static readonly string[] First = { "Marcus", "Devin", "Tyler", "Jalen", "Chris", "Andre", "Brandon", "Isaiah", "Kyle", "Darius", "Trey", "Malik", "Cole", "Jordan", "Nate", "Elijah", "Austin", "Cam", "Derrick", "Zach" };
        static readonly string[] Last = { "Johnson", "Carter", "Brooks", "Hayes", "Mitchell", "Coleman", "Reed", "Bennett", "Foster", "Graham", "Hill", "Price", "Sanders", "Wallace", "Ward", "Bryant", "Fields", "Holmes", "Turner", "Young" };

        // Ratings realism (Dec 18, Chris): ratings split into body (speed, quickness, leaping) and skill (everything a
        // player learns). Skill moves fully with the team's strength and its stars; the body moves only part way, so a
        // good team's QB is a better passer, not a faster runner. Speed then stays inside a range for the position.
        /// <summary>The team strength the templates are written for: a team at this overall plays the template straight.</summary>
        public const double Center = 78;
        /// <summary>Share of the team's strength and of a star's bump that reaches speed, acceleration, agility and jumping.</summary>
        public const double BodyShare = 0.5, BodyStarShare = 0.3;
        /// <summary>How far body ratings stray from the template (skill ratings use the roster's noise).</summary>
        public const double BodyNoise = 4;

        static bool IsBody(Rating k) => k == Rating.SPD || k == Rating.ACL || k == Rating.AGI || k == Rating.JMP;

        /// <summary>
        /// Realistic speed range per position (see <see cref="FortyTime"/> for what each number runs the forty in):
        /// pocket passers 4.8-5.1, running quarterbacks up to about 4.45, linemen slowest, corners and receivers fastest.
        /// </summary>
        public static (double Lo, double Hi) SpeedBand(PositionGroup g, bool runningQb = false) => g switch
        {
            PositionGroup.QB => runningQb ? (74, 90) : (55, 78),
            PositionGroup.RB => (76, 96),
            PositionGroup.WR => (76, 98),
            PositionGroup.TE => (66, 86),
            PositionGroup.OL => (42, 64),
            PositionGroup.DL => (52, 80),
            PositionGroup.LB => (68, 89),
            PositionGroup.CB => (78, 97),
            PositionGroup.S => (76, 93),
            _ => (40, 80)
        };

        /// <summary>
        /// His 40-yard dash in seconds, estimated from Speed the way the career combine times it
        /// (<see cref="Career.CareerStory.FortyTime"/>): about 4.3 at 99, 4.5 at 90, 4.75 at 80, 5.0 at 70, 5.35 at 55.
        /// </summary>
        public static double FortyTime(double spd) => Math.Round(4.30 + (99 - SimMath.Clamp(spd, 35, 99)) * 0.024, 2);

        // rating template per position group: SPD, ACL, AGI, STR, AWR, plus position skills
        static void Template(PlayerRatings r, PositionGroup g, double team, double star, double spdExtra, bool runningQb, SimRandom rng, double noise)
        {
            var band = SpeedBand(g, runningQb);
            // one roll per rating, in the same order as before, so every player keeps his name
            PlayerRatings S(Rating k, double b)
            {
                double roll = rng.Next();
                double v;
                if (IsBody(k))
                {
                    v = b + (team - Center) * BodyShare + star * BodyStarShare + (k == Rating.SPD ? spdExtra : 0) + (roll * 2 - 1) * BodyNoise;
                    v = Math.Round(v);
                    if (k == Rating.SPD) v = SimMath.Clamp(v, band.Lo, band.Hi);
                }
                else v = Math.Round(b + (team - Center) + star + (roll * 2 - 1) * noise);
                return r.Set(k, SimMath.Clamp(v, 35, 99));
            }
            switch (g)
            {
                case PositionGroup.QB:
                    if (runningQb)
                    {
                        // dual threat: a runner's legs, a slightly less polished arm
                        S(Rating.SPD, 85); S(Rating.ACL, 85); S(Rating.AGI, 84); S(Rating.STR, 64); S(Rating.AWR, 78);
                        S(Rating.ACC, 79); S(Rating.PWR, 82); S(Rating.CAR, 76); S(Rating.BTK, 66); S(Rating.VIS, 78); S(Rating.CMP, 76);
                    }
                    else
                    {
                        S(Rating.SPD, 67); S(Rating.ACL, 70); S(Rating.AGI, 70); S(Rating.STR, 60); S(Rating.AWR, 80);
                        S(Rating.ACC, 82); S(Rating.PWR, 83); S(Rating.CAR, 68); S(Rating.BTK, 52); S(Rating.VIS, 68); S(Rating.CMP, 78);
                    }
                    break;
                case PositionGroup.RB:
                    S(Rating.SPD, 88); S(Rating.ACL, 89); S(Rating.AGI, 87); S(Rating.STR, 72); S(Rating.AWR, 72);
                    S(Rating.CAR, 84); S(Rating.BTK, 80); S(Rating.VIS, 78); S(Rating.CTH, 68); S(Rating.RTE, 62); S(Rating.PBK, 55); break;
                case PositionGroup.WR:
                    S(Rating.SPD, 89); S(Rating.ACL, 88); S(Rating.AGI, 87); S(Rating.STR, 60); S(Rating.AWR, 74);
                    S(Rating.CTH, 84); S(Rating.RTE, 82); S(Rating.REL, 78); S(Rating.JMP, 80); S(Rating.CAR, 72); S(Rating.BTK, 60); S(Rating.VIS, 70); break;
                case PositionGroup.TE:
                    S(Rating.SPD, 77); S(Rating.ACL, 77); S(Rating.AGI, 73); S(Rating.STR, 78); S(Rating.AWR, 75);
                    S(Rating.CTH, 79); S(Rating.RTE, 72); S(Rating.REL, 72); S(Rating.JMP, 74); S(Rating.CAR, 74); S(Rating.BTK, 74); S(Rating.VIS, 66);
                    S(Rating.PBK, 66); S(Rating.RBK, 74); break;
                case PositionGroup.OL:
                    S(Rating.SPD, 54); S(Rating.ACL, 62); S(Rating.AGI, 55); S(Rating.STR, 88); S(Rating.AWR, 76);
                    S(Rating.PBK, 82); S(Rating.RBK, 80); break;
                case PositionGroup.DL:
                    S(Rating.SPD, 68); S(Rating.ACL, 74); S(Rating.AGI, 66); S(Rating.STR, 88); S(Rating.AWR, 72);
                    S(Rating.TAK, 80); S(Rating.PRS, 80); S(Rating.BSH, 80); break;
                case PositionGroup.LB:
                    S(Rating.SPD, 80); S(Rating.ACL, 81); S(Rating.AGI, 76); S(Rating.STR, 78); S(Rating.AWR, 78);
                    S(Rating.TAK, 84); S(Rating.PRS, 70); S(Rating.BSH, 74); S(Rating.MCV, 66); S(Rating.ZCV, 74); S(Rating.CTH, 55); break;
                case PositionGroup.CB:
                    S(Rating.SPD, 90); S(Rating.ACL, 89); S(Rating.AGI, 88); S(Rating.STR, 60); S(Rating.AWR, 74);
                    S(Rating.TAK, 68); S(Rating.MCV, 82); S(Rating.ZCV, 78); S(Rating.CTH, 60); S(Rating.JMP, 80); break;
                case PositionGroup.S:
                    S(Rating.SPD, 86); S(Rating.ACL, 85); S(Rating.AGI, 82); S(Rating.STR, 70); S(Rating.AWR, 78);
                    S(Rating.TAK, 78); S(Rating.MCV, 72); S(Rating.ZCV, 82); S(Rating.CTH, 58); S(Rating.JMP, 76); break;
            }
        }

        /// <summary>
        /// Stamina (Dec 28). It gets its own dice, made from who he is, so every player keeps the name and the ratings he had.
        /// It strays far (12 points each way) because it should tell two backs apart: one for the long run, one for the short one.
        /// </summary>
        static double StaminaOf(PlayerRatings r, PositionGroup g, string name, int num, double team, double star, bool runningQb, double noise)
        {
            double b = g switch
            {
                PositionGroup.QB => runningQb ? 80 : 70, PositionGroup.RB => 80, PositionGroup.WR => 81, PositionGroup.TE => 74,
                PositionGroup.OL => 66, PositionGroup.DL => 68, PositionGroup.LB => 77, PositionGroup.CB => 82, PositionGroup.S => 80, _ => 66
            };
            uint h = 2166136261;
            unchecked { foreach (char c in name) h = (h ^ c) * 16777619; h = (h ^ (uint)num) * 16777619; h = (h ^ (uint)(r.Get(Rating.AWR) ?? 0)) * 16777619; h = (h ^ (uint)(r.Get(Rating.STR) ?? 0)) * 16777619; }
            double roll = new SimRandom(h).Next() * 2 - 1;
            return SimMath.Clamp(Math.Round(b + (team - Center) * BodyShare + star * BodyStarShare + roll * noise * 2.4), 45, 99);
        }

        static double WeightOf(PositionGroup g) => g switch
        {
            PositionGroup.OL => 1.45, PositionGroup.DL => 1.4, PositionGroup.LB => 1.15, PositionGroup.TE => 1.18, PositionGroup.RB => 1.0,
            PositionGroup.QB => 1.03, PositionGroup.S => 0.97, _ => 0.9
        };

        static readonly PositionGroup[] OffGroups = { PositionGroup.OL, PositionGroup.OL, PositionGroup.OL, PositionGroup.QB, PositionGroup.RB, PositionGroup.WR, PositionGroup.WR };
        static readonly int[] OffNums = { 60, 66, 74, 7, 22, 11, 84 };
        static readonly PositionGroup[] DefGroups = { PositionGroup.DL, PositionGroup.DL, PositionGroup.LB, PositionGroup.LB, PositionGroup.CB, PositionGroup.CB, PositionGroup.S };
        static readonly int[] DefNums = { 93, 97, 52, 54, 24, 21, 31 };

        /// <summary>
        /// A roster. offBoost / defBoost (optional, per slot) move every rating of that player: a team's stars and
        /// weak spots (skill ratings fully, speed and quickness only in part). noise: how far each skill rating strays from the
        /// template (plus or minus). offSpeed / defSpeed: extra speed points for a true burner. runningQb: a dual-threat passer.
        /// </summary>
        public static TeamInfo Make(string city, string name, string abbr, uint primary, uint secondary, double overall, uint seed,
                                    int[] offBoost = null, int[] defBoost = null, double noise = 5,
                                    int[] offSpeed = null, int[] defSpeed = null, bool runningQb = false)
        {
            var rng = new SimRandom(seed);
            var t = new TeamInfo { City = city, Name = name, Abbr = abbr, Primary = primary, Secondary = secondary, Overall = (int)Math.Round(overall) };
            for (int i = 0; i < Roles.Count; i++)
            {
                t.Offense[i] = Spot(OffGroups[i], OffNums[i], overall, offBoost != null ? offBoost[i] : 0, offSpeed != null ? offSpeed[i] : 0, runningQb, rng, noise);
                t.Defense[i] = Spot(DefGroups[i], DefNums[i], overall, defBoost != null ? defBoost[i] : 0, defSpeed != null ? defSpeed[i] : 0, false, rng, noise);
            }
            // the tight end has his own dice, so everybody else keeps the name and the ratings he had
            t.TightEnd = Spot(PositionGroup.TE, 88, overall, 0, 0, false, new SimRandom(seed * 2654435761u ^ 0x7E7E7E7Eu), noise);
            return t;
        }

        static RosterSpot Spot(PositionGroup g, int num, double team, double star, double spdExtra, bool runningQb, SimRandom rng, double noise = 5)
        {
            var a = new Athlete { Weight = WeightOf(g) };
            Template(a.Ratings, g, team, star, spdExtra, runningQb && g == PositionGroup.QB, rng, noise);
            // Dec 28: corners and safeties carry Block Shedding too (it decides a SHED), the value the engine stood in for them before
            if ((g == PositionGroup.CB || g == PositionGroup.S) && a.Ratings.Get(Rating.STR) is double str) a.Ratings.Set(Rating.BSH, str - 15);
            string nm = First[(int)(rng.Next() * First.Length)] + " " + Last[(int)(rng.Next() * Last.Length)];
            a.Ratings.Set(Rating.STA, StaminaOf(a.Ratings, g, nm, num, team, star, runningQb && g == PositionGroup.QB, noise));
            return new RosterSpot { Name = nm, Number = num, Group = g, Athlete = a, Overall = PositionOverall(a.Ratings, g) };
        }

        // ------------------------------------------------------------------ overall
        // Dec 29: an overall counts what wins games at the position. Each weight is that rating's share of the points a game
        // it was worth in 41,500 computer games with random ratings (rules 34), so a point of overall is worth about the same
        // however it was bought. A rating without a measurable effect has no weight until it gets a job: awareness for passers
        // and linemen, routes and high catches for receivers, catching for defenders. The safety's coverage is the exception:
        // it keeps a small share. Play never reads an overall. Measure again after every change in play:
        // project files, footballgame/ratings/refit_dec29.

        /// <summary>What counts at a position, in percent. Level moves the total so that an average man rates the same at every position.</summary>
        sealed class Formula
        {
            public readonly Rating[] Ratings, Keys; public readonly int[] Weights; public readonly int Level;
            public Formula(int level, params (Rating R, int W)[] parts)
            {
                Level = level;
                Ratings = Array.ConvertAll(parts, p => p.R); Weights = Array.ConvertAll(parts, p => p.W);
                var keys = new System.Collections.Generic.List<Rating>();
                foreach (var p in parts) { var k = CarriedAs(p.R); if (!keys.Contains(k)) keys.Add(k); }
                Keys = keys.ToArray();
            }
        }

        /// <summary>The rating on the card that stands for one that was split off and that nobody carries yet.</summary>
        static Rating CarriedAs(Rating r) => r switch
        {
            Rating.SAC => Rating.ACC, Rating.MAC => Rating.ACC, Rating.DAC => Rating.ACC, Rating.TOR => Rating.AGI, Rating.CIT => Rating.CTH, _ => r
        };

        static readonly Formula Qb = new Formula(-2, (Rating.DAC, 48), (Rating.MAC, 9), (Rating.SAC, 3), (Rating.PWR, 13), (Rating.TOR, 12), (Rating.CMP, 10), (Rating.SPD, 5));
        static readonly Formula Rb = new Formula(-3, (Rating.SPD, 43), (Rating.ACL, 16), (Rating.BTK, 14), (Rating.AGI, 11), (Rating.STR, 6), (Rating.STA, 6), (Rating.CAR, 4));
        static readonly Formula Wr = new Formula(2, (Rating.CIT, 16), (Rating.CTH, 10), (Rating.SPD, 22), (Rating.BTK, 20), (Rating.ACL, 11), (Rating.AGI, 7), (Rating.STA, 7), (Rating.REL, 7));
        // Jan 2027: from 920,000 of his own plays, each weighed by how often computers call it (rules 37). Routes count for him,
        // because on the bootleg he turns in front of his man
        static readonly Formula Te = new Formula(2, (Rating.SPD, 20), (Rating.BTK, 20), (Rating.CTH, 16), (Rating.STR, 10), (Rating.ACL, 9), (Rating.CIT, 6), (Rating.RTE, 6), (Rating.CAR, 5), (Rating.RBK, 5), (Rating.AGI, 3));
        static readonly Formula Ol = new Formula(-1, (Rating.PBK, 52), (Rating.RBK, 26), (Rating.STR, 22));
        static readonly Formula Dl = new Formula(2, (Rating.PRS, 29), (Rating.ACL, 20), (Rating.STR, 19), (Rating.SPD, 16), (Rating.BSH, 10), (Rating.AWR, 6));
        static readonly Formula Lb = new Formula(0, (Rating.SPD, 30), (Rating.ACL, 15), (Rating.AWR, 13), (Rating.MCV, 9), (Rating.PRS, 7), (Rating.AGI, 7), (Rating.BSH, 6), (Rating.ZCV, 5), (Rating.TAK, 4), (Rating.STA, 4));
        static readonly Formula Cb = new Formula(0, (Rating.SPD, 23), (Rating.STR, 19), (Rating.TAK, 16), (Rating.AGI, 11), (Rating.AWR, 11), (Rating.ACL, 10), (Rating.MCV, 5), (Rating.STA, 5));
        static readonly Formula Sf = new Formula(-8, (Rating.SPD, 44), (Rating.AGI, 14), (Rating.TAK, 14), (Rating.ACL, 11), (Rating.AWR, 8), (Rating.MCV, 5), (Rating.ZCV, 4));

        static Formula FormulaOf(PositionGroup g) => g switch
        {
            PositionGroup.QB => Qb, PositionGroup.RB => Rb, PositionGroup.WR => Wr, PositionGroup.TE => Te, PositionGroup.OL => Ol,
            PositionGroup.DL => Dl, PositionGroup.LB => Lb, PositionGroup.CB => Cb, _ => Sf
        };

        /// <summary>The ratings that make his overall at a position, the ones that count most first. Don't change the array.</summary>
        public static Rating[] KeyRatings(PositionGroup g) => FormulaOf(g).Keys;

        /// <summary>Each rating's share of the overall in percent, with the split-off ratings by themselves.</summary>
        public static (Rating Rating, int Percent)[] OverallWeights(PositionGroup g)
        {
            var f = FormulaOf(g); var w = new (Rating, int)[f.Ratings.Length];
            for (int i = 0; i < w.Length; i++) w[i] = (f.Ratings[i], f.Weights[i]);
            return w;
        }

        public static int PositionOverall(PlayerRatings r, PositionGroup g)
        {
            var f = FormulaOf(g); double s = 0;
            for (int i = 0; i < f.Ratings.Length; i++) s += f.Weights[i] * (r.Get(f.Ratings[i]) ?? r.Get(CarriedAs(f.Ratings[i])) ?? 60);
            return (int)SimMath.Clamp(Math.Round(s / 100 + f.Level), 35, 99);
        }
    }
}
