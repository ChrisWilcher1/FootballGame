using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Contact
{
    /// <summary>
    /// Phase 2, milestone 2: where a tackler meets the runner, as smooth numbers. The reference contest cut the angle
    /// into front, side and rear, so half a step moved the odds by a dozen points, and it never asked which way the
    /// tackler himself was going. Pure math, no dice. Timing is separate and unchanged (<see cref="TackleTiming"/>).
    /// </summary>
    public static class ContactGeometry
    {
        /// <summary>Half the width (in cosine) over which one side of the runner turns into the next.</summary>
        public static double Blend = 0.6;

        static double Ease(double x, double from, double to)
        {
            double u = SimMath.Clamp((x - from) / (to - from), 0, 1);
            return u * u * (3 - 2 * u);
        }

        /// <summary>How much this is a tackle from the front, 0 to 1. approach: cosine, 1 head-on, -1 from behind.</summary>
        public static double Front(double approach) => Ease(approach, 0.4 - Blend, 0.4 + Blend);

        /// <summary>How much this is a tackle from behind, 0 to 1.</summary>
        public static double Rear(double approach) => 1 - Ease(approach, -0.3 - Blend, -0.3 + Blend);

        /// <summary>How set the tackler is, 1 (standing his ground) to 0 (running). Yards a second.</summary>
        public static double Set(double speed) => 1 - Ease(speed, 1.75, 3.25);

        /// <summary>
        /// How much of a glancing hit it is, 0 (he runs right through the man) to 1 (he is flying past). x, z: from the
        /// tackler to the runner; vx, vz: the tackler's velocity as the runner sees it. On the line he is on he would miss
        /// the middle of the runner by some distance; that only matters as far as he is moving, so a man who breaks down in
        /// front of the runner or runs along with him pays nothing, and one who over-runs him does.
        /// </summary>
        public static double Glance(double x, double z, double vx, double vz)
        {
            double d = SimMath.Hypot(x, z), v = SimMath.Hypot(vx, vz);
            if (d < 1e-6 || v < 1e-6) return 0;
            double off = x * vx + z * vz <= 0 ? d : Math.Abs(x * vz - z * vx) / v;
            return Ease(off, 0.3, 0.95) * SimMath.Clamp(v / 6, 0, 1);
        }

        public static double HelpAround = 0.85, HelpSide = 0.25;

        /// <summary>
        /// What one teammate adds, 0 to about 1: how close he is, and whether he takes away the way out (he counts in full on the
        /// far side of the runner, for a bit over half when he comes from the same side as the tackler). between: cosine of the angle
        /// from the tackler to him, seen from the runner.
        /// </summary>
        public static double Help(double distance, double between) => (1 - Ease(distance, 1.4, 2.6)) * (HelpAround - HelpSide * SimMath.Clamp(between, -1, 1));
    }
}
