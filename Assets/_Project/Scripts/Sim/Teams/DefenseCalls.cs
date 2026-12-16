using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Teams
{
    public enum JobType { Rush, Man, Zone, Spy }
    public enum ZoneSpot { Deep3, DeepM, Half, Quarter, QuarterIn, Flat, Curl, Hook }
    /// <summary>Which side a zone is on: middle, the X receiver's side, or the side away from X.</summary>
    public enum ZoneSide { M, X, OX }

    public readonly struct Job
    {
        public readonly JobType Type;
        public readonly ZoneSpot Zone;
        public readonly ZoneSide Side;
        public readonly bool Deep, Press, Contain;
        public readonly OffRole On;
        Job(JobType t, ZoneSpot z, ZoneSide s, bool deep, bool press, bool contain, OffRole on)
        { Type = t; Zone = z; Side = s; Deep = deep; Press = press; Contain = contain; On = on; }
        public static Job Rush(bool contain = false) => new Job(JobType.Rush, ZoneSpot.Hook, ZoneSide.M, false, false, contain, OffRole.QB);
        public static Job Man(OffRole on, bool press = false) => new Job(JobType.Man, ZoneSpot.Hook, ZoneSide.M, false, press, false, on);
        public static Job ZoneAt(ZoneSpot z, ZoneSide s, bool deep = false) => new Job(JobType.Zone, z, s, deep, false, false, OffRole.QB);
        public static Job Spy() => new Job(JobType.Spy, ZoneSpot.Hook, ZoneSide.M, false, false, false, OffRole.QB);
    }

    public sealed class DefCall
    {
        public string Id, Name, Desc, Cat;
        public double DeepMul = 1;
        public bool Goal;
        public Job[] Jobs = new Job[Roles.Count]; // indexed by DefRole
        public Job this[DefRole r] => Jobs[(int)r];
    }

    /// <summary>Alignment context: where the ball and the receivers are, in the offense's frame.</summary>
    public struct AlignCtx
    {
        public double Bx, L, S, Xx, Zx; // ball x, line of scrimmage, formation flip sign, X and Z receiver x
    }

    /// <summary>The 7-on-7 defensive call sheet and its landmark/alignment math, ported from defense.js (CALLS7).</summary>
    public static class DefenseCalls
    {
        static DefCall Make(string id, string name, string desc, string cat, Job dl, Job dt2, Job olbl, Job lb, Job cbx, Job cbz, Job s, double deepMul = 1, bool goal = false)
        {
            var c = new DefCall { Id = id, Name = name, Desc = desc, Cat = cat, DeepMul = deepMul, Goal = goal };
            c.Jobs[(int)DefRole.DL] = dl; c.Jobs[(int)DefRole.DT2] = dt2; c.Jobs[(int)DefRole.OLBL] = olbl; c.Jobs[(int)DefRole.LB] = lb;
            c.Jobs[(int)DefRole.CBX] = cbx; c.Jobs[(int)DefRole.CBZ] = cbz; c.Jobs[(int)DefRole.S] = s;
            return c;
        }
        static Job R(bool c = false) => Job.Rush(c);
        static Job Zn(ZoneSpot z, ZoneSide s, bool d = false) => Job.ZoneAt(z, s, d);
        static Job M(OffRole o, bool p = false) => Job.Man(o, p);

        public static readonly DefCall[] Calls =
        {
            Make("zone", "COVER 3", "2 rush, 3 deep", "ZONE", R(), R(), Zn(ZoneSpot.Flat, ZoneSide.X), Zn(ZoneSpot.Curl, ZoneSide.OX), Zn(ZoneSpot.Deep3, ZoneSide.X, true), Zn(ZoneSpot.Deep3, ZoneSide.OX, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("cover2", "COVER 2", "Corners deep halves", "ZONE", R(), R(), Zn(ZoneSpot.Curl, ZoneSide.X), Zn(ZoneSpot.Curl, ZoneSide.OX), Zn(ZoneSpot.Half, ZoneSide.X, true), Zn(ZoneSpot.Half, ZoneSide.OX, true), Zn(ZoneSpot.Hook, ZoneSide.M)),
            Make("rush3", "COVER 3 FIRE", "3 rush, 3 deep", "ZONE", R(), R(), R(true), Zn(ZoneSpot.Hook, ZoneSide.M), Zn(ZoneSpot.Deep3, ZoneSide.X, true), Zn(ZoneSpot.Deep3, ZoneSide.OX, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("prevent", "PREVENT", "1 rush, deep shell", "SPECIAL", R(), Zn(ZoneSpot.Hook, ZoneSide.M), Zn(ZoneSpot.Curl, ZoneSide.X), Zn(ZoneSpot.Curl, ZoneSide.OX), Zn(ZoneSpot.Quarter, ZoneSide.X, true), Zn(ZoneSpot.Quarter, ZoneSide.OX, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true), deepMul: 1.3),
            Make("cover1", "COVER 1", "Man, 1 deep, 3 rush", "MAN", R(), R(), R(true), M(OffRole.RB), M(OffRole.X, true), M(OffRole.Z, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("man", "MAN SPY", "Man, 1 deep, QB spy", "MAN", R(), R(), Job.Spy(), M(OffRole.RB), M(OffRole.X), M(OffRole.Z), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("goal", "GOAL LINE", "Tight man, 3 rush", "SPECIAL", R(), R(), R(true), Zn(ZoneSpot.Hook, ZoneSide.M), M(OffRole.X, true), M(OffRole.Z, true), M(OffRole.RB), goal: true),
            Make("blitz", "ZERO BLITZ", "4 rush, no deep help", "BLITZ", R(), R(), R(true), R(), M(OffRole.X, true), M(OffRole.Z, true), M(OffRole.RB)),
            Make("firezone", "FIRE ZONE", "LB blitz, DT drops", "BLITZ", R(), Zn(ZoneSpot.Hook, ZoneSide.M), R(true), R(), Zn(ZoneSpot.Deep3, ZoneSide.X, true), Zn(ZoneSpot.Deep3, ZoneSide.OX, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("lbblitz", "MIKE BLITZ", "4 rush, Cover 1 robber", "BLITZ", R(), R(), M(OffRole.RB), R(), M(OffRole.X, true), M(OffRole.Z, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
        };

        public static DefCall ById(string id)
        {
            foreach (var c in Calls) if (c.Id == id) return c;
            return Calls[0];
        }

        static readonly Dictionary<ZoneSpot, (double dx, double dz)> LM = new Dictionary<ZoneSpot, (double, double)>
        {
            [ZoneSpot.Deep3] = (16, 15), [ZoneSpot.DeepM] = (0, 17), [ZoneSpot.Half] = (11, 16), [ZoneSpot.Quarter] = (17, 14),
            [ZoneSpot.QuarterIn] = (6, 14), [ZoneSpot.Flat] = (16, 4), [ZoneSpot.Curl] = (9, 9), [ZoneSpot.Hook] = (3, 7)
        };

        public static double SideSign(ZoneSide side, in AlignCtx c)
        {
            if (side == ZoneSide.M) return 0;
            double sx = Math.Sign(c.Xx - c.Bx); if (sx == 0) sx = 1;
            return side == ZoneSide.OX ? -sx : sx;
        }

        /// <summary>Where a zone defender drops to.</summary>
        public static (double X, double Z) Landmark(in Job job, in AlignCtx c, DefCall call, double half = 26.6)
        {
            var (dx, dz) = LM[job.Zone];
            double sg = SideSign(job.Side, c);
            double mul = job.Deep && call != null ? call.DeepMul : 1;
            double x = job.Zone == ZoneSpot.DeepM ? c.Bx * 0.4 : job.Zone == ZoneSpot.Hook && job.Side == ZoneSide.M ? c.Bx : c.Bx + sg * dx;
            return (SimMath.Clamp(x, -half + 2, half - 2), c.L + dz * mul);
        }

        /// <summary>Pre-snap spot. recX/recZ/recRB: receiver spots.</summary>
        public static (double X, double Z, bool Stance) Align(DefRole role, in Job job, in AlignCtx c, double[] recX, double[] recZ, DefCall call)
        {
            double L = c.L;
            if (job.Type == JobType.Rush)
            {
                switch (role)
                {
                    case DefRole.DL: return (c.Bx + c.S * -0.65, L + 1, true);
                    case DefRole.DT2: return (c.Bx + c.S * 0.65, L + 1, true);
                    case DefRole.OLBL: return (c.Bx - c.S * 3.2, L + 1.2, true);
                }
                return (c.Bx + (role == DefRole.LB ? c.S : 0), L + 2.6, false);
            }
            if (job.Type == JobType.Man)
            {
                int on = (int)job.On;
                double rx = recX[on], rz = recZ[on];
                // press: nose to nose a yard off, shaded a touch inside, so the jam is real contact at the snap
                double inside = Math.Sign(c.Bx - rx) * (job.Press ? 0.25 : 0.6);
                bool cb = role == DefRole.CBX || role == DefRole.CBZ;
                double depth = job.Press ? 1.0 : call != null && call.Goal ? 1.6 : cb ? 6 : job.On == OffRole.RB ? 4.5 : 3.5;
                return (rx + inside, L + depth, false);
            }
            if (job.Type == JobType.Spy) return (c.Bx, L + 5.5, false);
            var lm = Landmark(job, c, call);
            bool isCb = role == DefRole.CBX || role == DefRole.CBZ;
            if (isCb && job.Side == ZoneSide.OX) return (lm.X * 0.75 + c.Bx * 0.25, L + (job.Zone == ZoneSpot.Flat ? 5 : 8), false);
            if (isCb)
            {
                double r = role == DefRole.CBX ? c.Xx : c.Zx;
                return (r + (job.Zone == ZoneSpot.Flat ? 0 : -Math.Sign(r - c.Bx) * 1), L + (job.Zone == ZoneSpot.Flat ? 5 : 8), false);
            }
            if (job.Deep) return (lm.X * 0.8 + c.Bx * 0.2, L + Math.Min(lm.Z - L, 13), false);
            return ((lm.X + c.Bx) / 2, L + 4.5, false);
        }

        /// <summary>CPU defensive call from the situation (pickCall7).</summary>
        public static DefCall Pick(int down, double los, double firstDown, bool late, bool leading, double r)
        {
            double togo = firstDown - los;
            string Of(params string[] a) => a[Math.Min(a.Length - 1, (int)Math.Floor(r * a.Length))];
            string id;
            if (los >= 96 || (togo <= 1 && down >= 3)) id = Of("goal", "goal", "cover1", "blitz");
            else if (leading && late && togo >= 8) id = Of("prevent", "cover2", "zone");
            else if (togo >= 10 && down >= 3) id = Of("cover2", "zone", "firezone", "prevent", "rush3");
            else if (togo <= 3) id = Of("cover1", "blitz", "man", "lbblitz", "zone");
            else if (los >= 80) id = Of("cover1", "man", "cover2", "zone", "firezone");
            else id = Of("zone", "cover2", "rush3", "cover1", "man", "firezone", "lbblitz", "blitz");
            return ById(id);
        }

        /// <summary>Where a defender thinks the pass will come down; the error shrinks as the ball comes down.</summary>
        public static (double X, double Z) FlightGuess(double ex, double ez, double t, double T, double awr, double nx, double nz)
        {
            double frac = SimMath.Clamp(t / T, 0, 1), err = ((100 - awr) / 12) * (1 - frac) + 0.3;
            return (ex + nx * err, ez + nz * err);
        }
    }
}
