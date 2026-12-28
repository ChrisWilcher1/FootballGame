using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Contact
{
    /// <summary>
    /// Phase 2 blocking: who wins a block and how fast, from ratings, position, angle and momentum. Pure math (no dice,
    /// no state): <see cref="Matches.Match"/> rolls once per block and keeps the running total.
    /// A block is a race: the blocked man's "win" climbs from 0 to 1 and he is free at 1. A better, stronger or
    /// better placed blocker makes it climb slower, but it always climbs, so nobody is locked up for good.
    /// </summary>
    public static class BlockMath
    {
        /// <summary>Seconds an even matchup holds on a pass and on a run, and how many rating points halve (or double) it.</summary>
        public static double PassHold = 1.6, RunHold = 2.6, PassHalf = 15, RunHalf = 21;
        /// <summary>Yards a second an even matchup is moved off the ball on a run, and driven back at the passer on a pass.</summary>
        public static double RunDrive = 1.3, PassDrive = -1.0;
        /// <summary>The worst luck on a pass block, as a share of the par time: he is beaten off the snap.</summary>
        public static double QuickWin = 0.3;
        public const double MinHold = 0.3, MaxHold = 5;
        /// <summary>A blocker has to be on the ball's side of his man to block him: the least cosine between the two directions.</summary>
        public const double EngageCos = 0.1;
        /// <summary>How close two men stand in a block, and how close a blocker must get to start one (yards).</summary>
        public const double Gap = 0.85, Reach = 1.25;

        /// <summary>Rating points the blocked man has over his blocker: skill three quarters, strength a quarter.</summary>
        public static double Edge(double shed, double block, double manStr, double blkStr) => 0.75 * (shed - block) + 0.25 * (manStr - blkStr);

        /// <summary>Seconds he is held with the blocker well placed. roll 0..1 is the luck of this one block.</summary>
        public static double Hold(double edge, bool run, double roll) =>
            SimMath.Clamp((run ? RunHold : PassHold) * Math.Pow(2, -edge / (run ? RunHalf : PassHalf)) * SimMath.Lerp(run ? 0.6 : QuickWin, 1.45, SimMath.Clamp(roll, 0, 1)), MinHold, MaxHold);

        /// <summary>
        /// How much of the block is lost at contact. inside: cosine between the ball and the blocker as the man sees them
        /// (1 = square in his way). momentum: his closing speed times weight, less the blocker's (yards a second).
        /// </summary>
        public static double StartWin(double inside, double momentum) =>
            SimMath.Clamp(0.4 * SimMath.Clamp((0.85 - inside) / 0.75, 0, 1) + 0.05 * SimMath.Clamp(momentum, -2, 5), 0, 0.6);

        /// <summary>How fast he gets loose by position: 1 with the blocker in his way, 2.5 level with him, 5 once he is past.</summary>
        public static double PositionRate(double inside) =>
            inside >= 0.7 ? 1 : inside >= 0 ? SimMath.Lerp(2.5, 1, inside / 0.7) : SimMath.Lerp(2.5, 5, Math.Min(1, -inside / 0.5));

        /// <summary>Yards a second the blocker moves his man (minus = he is driven back). It turns against him as the man wins.</summary>
        public static double Drive(double edge, double weightEdge, bool run, double win)
        {
            double g = (run ? RunDrive : PassDrive) - edge * (run ? 0.035 : 0.025) + weightEdge * 1.2;
            return SimMath.Clamp(g - (run ? 0.9 : 0.6) * SimMath.Clamp(win, 0, 1), -1.8, 1.7);
        }

        /// <summary>Yards a second he works sideways around the blocker, and the blocker slides to stay in front of him.</summary>
        public static double Work(double agi, double edge) => SimMath.Clamp(1.1 + (agi - 70) / 60 + edge / 60, 0.5, 2.2);
        public static double Mirror(double agi, double edge) => SimMath.Clamp(1.75 + (agi - 60) / 70 - edge / 60, 0.8, 2.8);

        /// <summary>Odds of a shed at an even matchup, timed right and toward the ball.</summary>
        public static double ShedBase = 0.38;
        /// <summary>The best moment to shed: from when the hands are on him until the blocker has settled (seconds into the block).</summary>
        public const double ShedFrom = 0.12, ShedUntil = 0.6;

        /// <summary>
        /// Odds that a flick gets a human off his block. age: seconds since the block began. toward: yards the ball is to the
        /// side he flicked (minus = the other side). tries: how many he has already had on this block.
        /// </summary>
        public static double ShedOdds(double edge, double age, double toward, int tries)
        {
            double time = age < ShedFrom ? 0.3 : age <= ShedUntil ? 1 : SimMath.Lerp(1, 0.5, Math.Min(1, (age - ShedUntil) / 0.6));
            double side = toward > -0.5 ? 1 : 0.6;
            return SimMath.Clamp((ShedBase + edge / 80) * time * side * (tries > 0 ? 0.35 : 1), 0.04, 0.7);
        }

        /// <summary>Share of his normal tackle odds a man still on a block has when the runner goes right by him.</summary>
        public static double ArmShare(double win) => SimMath.Lerp(0.12, 0.45, SimMath.Clamp(win, 0, 1));
    }
}
