using System;

namespace FootballGame.Sim.Core
{
    /// <summary>
    /// Small math helpers shared by the simulation. Everything is double precision so results
    /// match the JavaScript reference engine number for number. Units: yards, seconds, radians.
    /// Coordinates: x runs across the field (sideline to sideline), z runs down the field.
    /// </summary>
    public static class SimMath
    {
        public const double Pi = Math.PI;

        public static double Clamp(double v, double a, double b) => Math.Max(a, Math.Min(b, v));

        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        public static double Hypot(double x, double z) => Math.Sqrt(x * x + z * z);

        /// <summary>Wraps an angle into (-pi, pi].</summary>
        public static double WrapAngle(double a)
        {
            while (a > Pi) a -= 2 * Pi;
            while (a < -Pi) a += 2 * Pi;
            return a;
        }

        /// <summary>Heading of a velocity, measured from +z toward +x (same convention as the reference engine).</summary>
        public static double Heading(double x, double z) => DetMath.Atan2(x, z);

        /// <summary>Turns angle a toward b by a blend factor, taking the short way around.</summary>
        public static double AngleLerp(double a, double b, double t)
        {
            const double Tau = 2 * Pi;
            double d = ((b - a + Pi) % Tau + Tau) % Tau - Pi;
            return a + d * Math.Min(1, t);
        }

        /// <summary>
        /// Maps a rating onto a range: r0 maps to v0 and r1 to v1 on a straight line. With clampEnds the
        /// line is extended at most a quarter of its length past either end.
        /// </summary>
        public static double Lin(double r, in LinRange k, bool clampEnds = true)
        {
            double t = (r - k.R0) / (k.R1 - k.R0);
            if (clampEnds) t = Clamp(t, -0.25, 1.25);
            return k.V0 + (k.V1 - k.V0) * t;
        }
    }

    /// <summary>A rating-to-value line: rating R0 gives V0, rating R1 gives V1.</summary>
    [Serializable]
    public struct LinRange
    {
        public double R0, V0, R1, V1;
        public LinRange(double r0, double v0, double r1, double v1) { R0 = r0; V0 = v0; R1 = r1; V1 = v1; }
    }
}
