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
        /// <summary>Position overall: the average of the ratings that matter at his position.</summary>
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
    }

    /// <summary>
    /// Builds playable rosters from position templates. Placeholder identities only: real team data and
    /// rosters come in with the team/career work.
    /// </summary>
    public static class RosterFactory
    {
        static readonly string[] First = { "Marcus", "Devin", "Tyler", "Jalen", "Chris", "Andre", "Brandon", "Isaiah", "Kyle", "Darius", "Trey", "Malik", "Cole", "Jordan", "Nate", "Elijah", "Austin", "Cam", "Derrick", "Zach" };
        static readonly string[] Last = { "Johnson", "Carter", "Brooks", "Hayes", "Mitchell", "Coleman", "Reed", "Bennett", "Foster", "Graham", "Hill", "Price", "Sanders", "Wallace", "Ward", "Bryant", "Fields", "Holmes", "Turner", "Young" };

        // rating template per position group: SPD, ACL, AGI, STR, AWR, plus position skills
        static void Template(PlayerRatings r, PositionGroup g, double o, SimRandom rng, double noise = 5)
        {
            double V(double b) => SimMath.Clamp(Math.Round(b + (o - 75) + rng.Range(-noise, noise)), 35, 99);
            switch (g)
            {
                case PositionGroup.QB:
                    r.Set(Rating.SPD, V(70)).Set(Rating.ACL, V(72)).Set(Rating.AGI, V(72)).Set(Rating.STR, V(60)).Set(Rating.AWR, V(78))
                     .Set(Rating.ACC, V(80)).Set(Rating.PWR, V(82)).Set(Rating.CAR, V(70)).Set(Rating.BTK, V(55)).Set(Rating.VIS, V(70)).Set(Rating.CMP, V(76)); break;
                case PositionGroup.RB:
                    r.Set(Rating.SPD, V(88)).Set(Rating.ACL, V(88)).Set(Rating.AGI, V(87)).Set(Rating.STR, V(70)).Set(Rating.AWR, V(70))
                     .Set(Rating.CAR, V(82)).Set(Rating.BTK, V(80)).Set(Rating.VIS, V(78)).Set(Rating.CTH, V(66)).Set(Rating.RTE, V(62)).Set(Rating.PBK, V(55)); break;
                case PositionGroup.WR:
                    r.Set(Rating.SPD, V(90)).Set(Rating.ACL, V(88)).Set(Rating.AGI, V(88)).Set(Rating.STR, V(60)).Set(Rating.AWR, V(72))
                     .Set(Rating.CTH, V(82)).Set(Rating.RTE, V(80)).Set(Rating.REL, V(76)).Set(Rating.JMP, V(80)).Set(Rating.CAR, V(72)).Set(Rating.BTK, V(62)).Set(Rating.VIS, V(70)); break;
                case PositionGroup.OL:
                    r.Set(Rating.SPD, V(55)).Set(Rating.ACL, V(62)).Set(Rating.AGI, V(55)).Set(Rating.STR, V(86)).Set(Rating.AWR, V(74))
                     .Set(Rating.PBK, V(80)).Set(Rating.RBK, V(78)); break;
                case PositionGroup.DL:
                    r.Set(Rating.SPD, V(66)).Set(Rating.ACL, V(72)).Set(Rating.AGI, V(64)).Set(Rating.STR, V(86)).Set(Rating.AWR, V(70))
                     .Set(Rating.TAK, V(78)).Set(Rating.PRS, V(78)).Set(Rating.BSH, V(78)); break;
                case PositionGroup.LB:
                    r.Set(Rating.SPD, V(80)).Set(Rating.ACL, V(80)).Set(Rating.AGI, V(76)).Set(Rating.STR, V(76)).Set(Rating.AWR, V(76))
                     .Set(Rating.TAK, V(82)).Set(Rating.PRS, V(68)).Set(Rating.BSH, V(72)).Set(Rating.MCV, V(64)).Set(Rating.ZCV, V(72)).Set(Rating.CTH, V(55)); break;
                case PositionGroup.CB:
                    r.Set(Rating.SPD, V(90)).Set(Rating.ACL, V(89)).Set(Rating.AGI, V(88)).Set(Rating.STR, V(60)).Set(Rating.AWR, V(72))
                     .Set(Rating.TAK, V(66)).Set(Rating.MCV, V(80)).Set(Rating.ZCV, V(76)).Set(Rating.CTH, V(62)).Set(Rating.JMP, V(80)); break;
                case PositionGroup.S:
                    r.Set(Rating.SPD, V(86)).Set(Rating.ACL, V(85)).Set(Rating.AGI, V(82)).Set(Rating.STR, V(68)).Set(Rating.AWR, V(76))
                     .Set(Rating.TAK, V(76)).Set(Rating.MCV, V(70)).Set(Rating.ZCV, V(80)).Set(Rating.CTH, V(60)).Set(Rating.JMP, V(76)); break;
            }
        }

        static double WeightOf(PositionGroup g) => g switch
        {
            PositionGroup.OL => 1.45, PositionGroup.DL => 1.4, PositionGroup.LB => 1.15, PositionGroup.RB => 1.0,
            PositionGroup.QB => 1.03, PositionGroup.S => 0.97, _ => 0.9
        };

        static readonly PositionGroup[] OffGroups = { PositionGroup.OL, PositionGroup.OL, PositionGroup.OL, PositionGroup.QB, PositionGroup.RB, PositionGroup.WR, PositionGroup.WR };
        static readonly int[] OffNums = { 60, 66, 74, 7, 22, 11, 84 };
        static readonly PositionGroup[] DefGroups = { PositionGroup.DL, PositionGroup.DL, PositionGroup.LB, PositionGroup.LB, PositionGroup.CB, PositionGroup.CB, PositionGroup.S };
        static readonly int[] DefNums = { 93, 97, 52, 54, 24, 21, 31 };

        /// <summary>
        /// A roster. offBoost / defBoost (optional, per slot) move every rating of that player: a team's stars and
        /// weak spots. noise: how far each rating strays from the template (plus or minus).
        /// </summary>
        public static TeamInfo Make(string city, string name, string abbr, uint primary, uint secondary, double overall, uint seed,
                                    int[] offBoost = null, int[] defBoost = null, double noise = 5)
        {
            var rng = new SimRandom(seed);
            var t = new TeamInfo { City = city, Name = name, Abbr = abbr, Primary = primary, Secondary = secondary, Overall = (int)Math.Round(overall) };
            for (int i = 0; i < Roles.Count; i++)
            {
                t.Offense[i] = Spot(OffGroups[i], OffNums[i], overall + (offBoost != null ? offBoost[i] : 0), rng, noise);
                t.Defense[i] = Spot(DefGroups[i], DefNums[i], overall + (defBoost != null ? defBoost[i] : 0), rng, noise);
            }
            return t;
        }

        static RosterSpot Spot(PositionGroup g, int num, double overall, SimRandom rng, double noise = 5)
        {
            var a = new Athlete { Weight = WeightOf(g) };
            Template(a.Ratings, g, overall, rng, noise);
            string nm = First[(int)(rng.Next() * First.Length)] + " " + Last[(int)(rng.Next() * Last.Length)];
            return new RosterSpot { Name = nm, Number = num, Group = g, Athlete = a, Overall = PositionOverall(a.Ratings, g) };
        }

        /// <summary>The ratings that matter most at each position (used for his overall and his rating card).</summary>
        public static Rating[] KeyRatings(PositionGroup g) => g switch
        {
            PositionGroup.QB => new[] { Rating.ACC, Rating.PWR, Rating.AWR, Rating.CMP, Rating.SPD },
            PositionGroup.RB => new[] { Rating.SPD, Rating.ACL, Rating.AGI, Rating.BTK, Rating.CAR },
            PositionGroup.WR => new[] { Rating.SPD, Rating.CTH, Rating.RTE, Rating.AGI, Rating.JMP },
            PositionGroup.OL => new[] { Rating.STR, Rating.PBK, Rating.RBK, Rating.AWR },
            PositionGroup.DL => new[] { Rating.STR, Rating.PRS, Rating.BSH, Rating.TAK, Rating.ACL },
            PositionGroup.LB => new[] { Rating.TAK, Rating.SPD, Rating.ZCV, Rating.AWR, Rating.BSH },
            PositionGroup.CB => new[] { Rating.SPD, Rating.MCV, Rating.ZCV, Rating.AGI, Rating.CTH },
            _ => new[] { Rating.SPD, Rating.ZCV, Rating.TAK, Rating.AWR, Rating.MCV },
        };

        public static int PositionOverall(PlayerRatings r, PositionGroup g)
        {
            var k = KeyRatings(g); double s = 0;
            foreach (var x in k) s += r.Get(x) ?? 60;
            return (int)Math.Round(s / k.Length);
        }
    }
}
