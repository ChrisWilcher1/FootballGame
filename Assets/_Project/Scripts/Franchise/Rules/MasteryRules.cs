using System;

namespace FootballGame.Franchise
{
    /// <summary>
    /// A player masters his job by doing it (design specification, section 5). An average match is worth about 100 points at
    /// every position; the numbers were set again on January 1, 2027 from 210 computer games by a starting team.
    /// The tight end is only out there for his own plays, so each thing he does counts for more.
    /// </summary>
    public static class MasteryRules
    {
        public const int ForPlaying = 15, MostAMatch = 200;

        public static readonly string[] Names = { "Bronze", "Silver", "Gold", "Platinum", "Master" };
        static readonly int[] At = { 1000, 3000, 7500, 15000, 30000 };

        /// <summary>Tiers reached: 0 none, 5 all.</summary>
        public static int TierOf(int points) { int t = 0; while (t < At.Length && points >= At[t]) t++; return t; }
        /// <summary>Points this tier needs (1 to 5).</summary>
        public static int PointsFor(int tier) => At[tier - 1];

        /// <summary>What a tier brings: Coins for the team, Skill Points for the player, or Fragments.</summary>
        public static (int Coins, int SkillPoints, int Fragments) Reward(int tier) =>
            tier == 1 ? (100, 0, 0) : tier == 3 ? (0, 0, 25) : (0, 1, 0);

        public static string RewardText(int tier) { var r = Reward(tier); return r.Coins > 0 ? r.Coins + " Coins" : r.Fragments > 0 ? r.Fragments + " Fragments" : "1 Skill Point"; }

        /// <summary>What one match at this position is worth.</summary>
        public static int PointsOf(Position job, int[] line)
        {
            int N(Stat s) => line[(int)s];
            double p;
            switch (job)
            {
                case Position.QB: p = 6 * N(Stat.Completions) + 0.4 * Math.Max(0, N(Stat.PassYards)) + 40 * N(Stat.PassTds) + 15 * N(Stat.Scrambles) - 10 * N(Stat.Thrown); break;
                case Position.RB: p = 1.5 * Math.Max(0, N(Stat.RushYards) + N(Stat.CatchYards)) + 8 * N(Stat.Catches) + 40 * (N(Stat.RushTds) + N(Stat.CatchTds)) + 10 * (N(Stat.Broken) + N(Stat.Moves)) + 5 * (N(Stat.PassHeld) + N(Stat.RunHeld)); break;
                case Position.WR: p = Math.Max(0, N(Stat.RushYards) + N(Stat.CatchYards)) + 15 * N(Stat.Catches) + 40 * (N(Stat.RushTds) + N(Stat.CatchTds)) + 15 * N(Stat.Contested) + 5 * N(Stat.RunHeld); break;
                case Position.TE: p = 2.5 * Math.Max(0, N(Stat.RushYards) + N(Stat.CatchYards)) + 30 * N(Stat.Catches) + 40 * (N(Stat.RushTds) + N(Stat.CatchTds)) + 15 * N(Stat.Contested) + 30 * N(Stat.RunHeld) + 40 * N(Stat.Opened); break;
                case Position.C: case Position.G: p = 6 * N(Stat.PassHeld) + 7 * N(Stat.RunHeld) + 15 * N(Stat.Opened); break;
                case Position.DT: p = 40 * N(Stat.Tackles) + 120 * N(Stat.Sacks) + 18 * N(Stat.Pressures) + 40 * N(Stat.Stuffs); break;
                case Position.OLB: case Position.MLB: p = 20 * N(Stat.Tackles) + 80 * N(Stat.Sacks) + 20 * N(Stat.ForLoss) + 30 * N(Stat.Breakups) + 60 * N(Stat.Picks) + 10 * N(Stat.Pressures); break;
                case Position.CB: p = 15 * N(Stat.Tackles) + 30 * N(Stat.Breakups) + 80 * N(Stat.Picks); break;
                default: p = 28 * N(Stat.Tackles) + 30 * N(Stat.Breakups) + 90 * N(Stat.Picks) + 10 * N(Stat.Pressures); break;
            }
            return Math.Min(MostAMatch, ForPlaying + Math.Max(0, (int)Math.Round(p, MidpointRounding.AwayFromZero)));
        }

        /// <summary>What earns points at this position, in words.</summary>
        public static string Earns(Position job) => job switch
        {
            Position.QB => "Completions, passing yards, touchdowns and scrambles. An interception costs points.",
            Position.RB => "Yards, catches, touchdowns, tackles he beats and blocks he holds.",
            Position.WR => "Catches, yards, touchdowns, catches in traffic and blocks he holds.",
            Position.TE => "Catches, yards, touchdowns, run blocks he holds and runs he opens.",
            Position.C => "Pass and run blocks he holds, and runs he opens.",
            Position.G => "Pass and run blocks he holds, and runs he opens.",
            Position.DT => "Pressures, sacks, tackles and runs he stuffs.",
            Position.OLB => "Tackles, sacks, pressures, breakups and interceptions.",
            Position.MLB => "Tackles, sacks, pressures, breakups and interceptions.",
            _ => "Tackles, breakups and interceptions."
        };
    }
}
