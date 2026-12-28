using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Movement
{
    /// <summary>A body's movement limits at this moment (from its ratings and condition).</summary>
    public struct MoveCaps
    {
        public double Top;      // top speed, yards/sec
        public double Accel;    // yards/sec^2
        public double Decel;    // yards/sec^2 (braking is stronger than accelerating)
        public double Turn;     // radians/sec at the current speed
        public double CutKeep;  // share of speed kept through a 90 degree cut
    }

    /// <summary>Result of one steering step.</summary>
    public struct SteerResult
    {
        public double Vx, Vz;
        public double Cut;      // 0 = no plant, up to 2 = a full reversal
    }

    /// <summary>Velocity changes from one collision between two bodies.</summary>
    public struct CollisionResult
    {
        public double Ax, Az, Bx, Bz;       // position corrections
        public double Avx, Avz, Bvx, Bvz;   // velocity changes
    }

    /// <summary>What the collision step needs to know about one body.</summary>
    public struct CollisionBody
    {
        public double X, Z, Vx, Vz;
        public double Weight;    // 1 = average
        public double Strength;  // STR rating
        public double? Face;     // facing angle, if known
    }

    /// <summary>
    /// Movement physics, ported from the reference engine. Pure math: no randomness, no state.
    /// No teleports and no instant reversals: at speed a hard cut forces a plant step first.
    /// </summary>
    public static class Steering
    {
        /// <summary>Real cuts start past this turn (radians, about 35 degrees). Weaves below it just bend.</summary>
        public const double Plant = 0.6;

        /// <summary>
        /// One movement step toward a wanted velocity, inside the body's limits.
        /// From near standstill a player can set his feet in any direction. At speed, heading turns at most
        /// caps.Turn * dt per step; a sharper cut makes him brake first. Acceleration tapers near top speed.
        /// </summary>
        public static SteerResult Steer(double vx, double vz, double wx, double wz, in MoveCaps cap, double dt)
        {
            double s = SimMath.Hypot(vx, vz), ws = Math.Min(SimMath.Hypot(wx, wz), cap.Top);
            if (ws < 0.05)
            {
                double ns0 = Math.Max(0, s - cap.Decel * dt);
                return s > 0 ? new SteerResult { Vx = vx * ns0 / s, Vz = vz * ns0 / s } : new SteerResult();
            }
            double wh = DetMath.Atan2(wx, wz);
            if (s < 0.9)
            {
                double ns1 = Math.Min(ws, s + cap.Accel * dt);
                return new SteerResult { Vx = DetMath.Sin(wh) * ns1, Vz = DetMath.Cos(wh) * ns1 };
            }
            double h = DetMath.Atan2(vx, vz), d = SimMath.WrapAngle(wh - h), maxT = cap.Turn * dt;
            double target = ws, cut = 0;
            if (Math.Abs(d) > maxT && Math.Abs(d) > Plant)
            {
                cut = Math.Min(2, (Math.Abs(d) - Plant * 0.6) / (Math.PI / 2 - Plant * 0.6));
                target = Math.Min(ws, Math.Max(0, s * (1 - (1 - cap.CutKeep) * cut)));
            }
            double nh = h + SimMath.Clamp(d, -maxT, maxT);
            double ns = target > s ? Math.Min(target, s + cap.Accel * dt * (1 - 0.35 * s / cap.Top)) : Math.Max(target, s - cap.Decel * dt);
            return new SteerResult { Vx = DetMath.Sin(nh) * ns, Vz = DetMath.Cos(nh) * ns, Cut = cut };
        }

        /// <summary>How sharply a body in contact can change direction this step (0-1 blend). Agile players plant faster.</summary>
        public static double CutBlend(double cosTurn, double speed, double agi, double baseBlend)
        {
            if (speed < 3.5 || cosTurn > 0.5) return baseBlend;
            double sharp = (0.5 - cosTurn) / 1.5;
            return baseBlend * SimMath.Clamp(1 - sharp * (1.1 - (agi - 50) / 100), 0.25, 1);
        }

        /// <summary>
        /// Two bodies overlapping: push apart gently (never more than maxCorr yards a step) and trade momentum along
        /// the line between them. Facing the contact braces (more effective mass); being hit from the side or behind
        /// takes it away. Returns null when they don't overlap.
        /// </summary>
        public static CollisionResult? Collide(in CollisionBody a, in CollisionBody b, double minD = 0.75, double maxCorr = 0.035, double restitution = 0.1)
        {
            double dx = b.X - a.X, dz = b.Z - a.Z, m = SimMath.Hypot(dx, dz);
            if (m >= minD || m <= 1e-6) return null;
            double nx = dx / m, nz = dz / m, over = minD - m, corr = Math.Min(over / 2, maxCorr);
            double ma = Mass(a, nx, nz), mb = Mass(b, -nx, -nz);
            double rv = (b.Vx - a.Vx) * nx + (b.Vz - a.Vz) * nz;
            double ja = 0, jb = 0;
            if (rv < 0)
            {
                double j = -(1 + restitution) * rv / (1 / ma + 1 / mb);
                ja = j / ma;
                jb = j / mb;
            }
            return new CollisionResult
            {
                Ax = -nx * corr, Az = -nz * corr, Bx = nx * corr, Bz = nz * corr,
                Avx = -nx * ja, Avz = -nz * ja, Bvx = nx * jb, Bvz = nz * jb
            };
        }

        private static double Mass(in CollisionBody p, double sx, double sz)
        {
            double f = p.Face.HasValue ? DetMath.Cos(SimMath.WrapAngle(DetMath.Atan2(sx, sz) - p.Face.Value)) : 0;
            double brace = f > 0.5 ? 1.2 : f < -0.3 ? 0.75 : 0.9;
            double wt = p.Weight != 0 ? p.Weight : 1, str = p.Strength != 0 ? p.Strength : 70;
            return wt * brace * (0.85 + str / 466);
        }
    }

    /// <summary>Turbo energy and boost (arcade feel). The bar is full at the snap, drains with use, refills at rest.</summary>
    [Serializable]
    public sealed class TurboTuning
    {
        public double DrainSec = 3.0, RefillSec = 5.0, Speed = 0.12, Accel = 0.20, RatingSwing = 0.03, MinStart = 0.15;

        // Dec 21 (Chris: "it seemed like the turbo was good the whole way through a sprint down the sideline"). The bar did
        // empty after about 28 yards, but holding the button kept restarting it at 2% (on a third of the time), and the
        // TURBO tag stayed lit the whole way. Now an empty bar leaves him GASSED: no turbo until it refills to
        // GassedRestart, and it refills only SprintRefill as fast while he is still running flat out (you catch your
        // breath when you ease up, not mid-sprint). A full-field sprint: one burst to about the 30, a short kick late.
        public double GassedRestart = 0.3, SprintRefill = 0.35, SprintShare = 0.75;

        // Dec 28 (Chris: "the turbo needs to last longer for someone with better stamina"): how long a full bar lasts against
        // DrainSec, for a man with 50, with 72 (what everybody counted as before) and with 99 Stamina.
        public double StaminaLow = 0.8, StaminaHigh = 1.6;
    }

    public static class TurboMath
    {
        public static double Tick(double tb, bool on, double dt, TurboTuning t) => Tick(tb, on, false, dt, t);

        /// <summary>One tick of the bar. sprinting: still running near top speed (refills at SprintRefill of the rate).</summary>
        public static double Tick(double tb, bool on, bool sprinting, double dt, TurboTuning t, double lasts = 1) =>
            on ? Math.Max(0, tb - dt / (t.DrainSec * lasts)) : Math.Min(1, tb + dt / t.RefillSec * (sprinting ? t.SprintRefill : 1));

        /// <summary>How long his turbo lasts against the usual: longer with better Stamina.</summary>
        public static double Lasts(double sta, TurboTuning t) => sta >= 72
            ? SimMath.Lerp(1, t.StaminaHigh, SimMath.Clamp((sta - 72) / 27, 0, 1))
            : SimMath.Lerp(t.StaminaLow, 1, SimMath.Clamp((sta - 50) / 22, 0, 1));

        /// <summary>Top-speed boost: 12%, moved up to +/-3% by speed rating (SPD 55 gives 9%, 95 gives 15%).</summary>
        public static double Boost(double spd, TurboTuning t) => t.Speed + t.RatingSwing * SimMath.Clamp((spd - 75) / 20, -1, 1);
    }
}
