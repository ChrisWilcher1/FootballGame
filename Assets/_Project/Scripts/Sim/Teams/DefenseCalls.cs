using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Teams
{
    public enum JobType { Rush, Man, Zone, Spy }
    public enum ZoneSpot { Deep3, DeepM, Half, Quarter, QuarterIn, Flat, Curl, Hook }
    /// <summary>Which side a zone is on: middle, the X receiver's side, or the side away from X.</summary>
    public enum ZoneSide { M, X, OX }
    /// <summary>
    /// Dec 18 (Chris: "all three blitzes go right in the middle"): the path a rusher takes. Straight goes at the passer
    /// (the old rush). Gap hits the line between the guard and the edge (A gap when the side is the middle). Edge
    /// aligns outside everybody and comes around the corner, then bends to the passer.
    /// </summary>
    public enum RushLane { Straight, Gap, Edge }

    public readonly struct Job
    {
        public readonly JobType Type;
        public readonly ZoneSpot Zone;
        public readonly ZoneSide Side;
        public readonly bool Deep, Press, Contain;
        public readonly OffRole On;
        /// <summary>Rushers only: the lane (Side says which side of the ball) and whether he waits a beat first.</summary>
        public readonly RushLane Lane;
        public readonly bool Delay;
        Job(JobType t, ZoneSpot z, ZoneSide s, bool deep, bool press, bool contain, OffRole on, RushLane lane = RushLane.Straight, bool delay = false)
        { Type = t; Zone = z; Side = s; Deep = deep; Press = press; Contain = contain; On = on; Lane = lane; Delay = delay; }
        public static Job Rush(bool contain = false) => new Job(JobType.Rush, ZoneSpot.Hook, ZoneSide.M, false, false, contain, OffRole.QB);
        /// <summary>A rusher with a lane: Edge always keeps contain (he's the outside man on that side).</summary>
        public static Job Blitzer(RushLane lane, ZoneSide side, bool delay = false) =>
            new Job(JobType.Rush, ZoneSpot.Hook, side, false, false, lane == RushLane.Edge, OffRole.QB, lane, delay);
        public bool Blitz => Type == JobType.Rush && (Lane != RushLane.Straight || Delay);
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
        /// <summary>Dec 20 special teams calls: which kick it is for (None for a normal call) and what the unit does.</summary>
        public FakeKind Kick;
        public StMode St;
        /// <summary>Not in the book (the field goal unit's plain rush when the defense calls nothing for it).</summary>
        public bool Hidden;
        public Job this[DefRole r] => Jobs[(int)r];
    }

    /// <summary>
    /// Dec 20: what a special teams unit does against a punt or field goal. Return sets up the return (or, on a
    /// field goal, a plain rush); Block sends everybody after the kick; Safe keeps men home for the fake.
    /// </summary>
    public enum StMode { Return, Block, Safe }

    /// <summary>Alignment context: where the ball and the receivers are, in the offense's frame.</summary>
    public struct AlignCtx
    {
        public double Bx, L, S, Xx, Zx; // ball x, line of scrimmage, formation flip sign, X and Z receiver x
        public bool Te; // Z is a tight end next to the guard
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
        static Job E(ZoneSide side, bool delay = false) => Job.Blitzer(RushLane.Edge, side, delay);
        static Job G(ZoneSide side, bool delay = false) => Job.Blitzer(RushLane.Gap, side, delay);

        public static readonly DefCall[] Calls =
        {
            Make("zone", "COVER 3", "2 rush, 3 deep", "ZONE", R(), R(), Zn(ZoneSpot.Flat, ZoneSide.X), Zn(ZoneSpot.Curl, ZoneSide.OX), Zn(ZoneSpot.Deep3, ZoneSide.X, true), Zn(ZoneSpot.Deep3, ZoneSide.OX, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("cover2", "COVER 2", "Corners deep halves", "ZONE", R(), R(), Zn(ZoneSpot.Curl, ZoneSide.X), Zn(ZoneSpot.Curl, ZoneSide.OX), Zn(ZoneSpot.Half, ZoneSide.X, true), Zn(ZoneSpot.Half, ZoneSide.OX, true), Zn(ZoneSpot.Hook, ZoneSide.M)),
            Make("rush3", "COVER 3 FIRE", "3 rush, 3 deep", "ZONE", R(), R(), R(true), Zn(ZoneSpot.Hook, ZoneSide.M), Zn(ZoneSpot.Deep3, ZoneSide.X, true), Zn(ZoneSpot.Deep3, ZoneSide.OX, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("prevent", "PREVENT", "1 rush, deep shell", "SPECIAL", R(), Zn(ZoneSpot.Hook, ZoneSide.M), Zn(ZoneSpot.Curl, ZoneSide.X), Zn(ZoneSpot.Curl, ZoneSide.OX), Zn(ZoneSpot.Quarter, ZoneSide.X, true), Zn(ZoneSpot.Quarter, ZoneSide.OX, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true), deepMul: 1.3),
            Make("cover1", "COVER 1", "Man, 1 deep, 3 rush", "MAN", R(), R(), R(true), M(OffRole.RB), M(OffRole.X, true), M(OffRole.Z, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("man", "MAN SPY", "Man, 1 deep, QB spy", "MAN", R(), R(), Job.Spy(), M(OffRole.RB), M(OffRole.X), M(OffRole.Z), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("goal", "GOAL LINE", "Tight man, 3 rush", "SPECIAL", R(), R(), R(true), Zn(ZoneSpot.Hook, ZoneSide.M), M(OffRole.X, true), M(OffRole.Z, true), M(OffRole.RB), goal: true),
            // Dec 18 (Chris: "it looks like they're all trying to blitz right in the middle ... the plays need to be a
            // little more creative"): the blitzes come from different places now. Two off the edges, one overloads a
            // side, one sends a corner, one walks the safety down, and the Mike waits for a tackle to loop wide and comes late.
            Make("blitz", "ZERO BLITZ", "Edge + B gap, all man, no help", "BLITZ", R(), R(), E(ZoneSide.OX), G(ZoneSide.X), M(OffRole.X, true), M(OffRole.Z, true), M(OffRole.RB)),
            Make("firezone", "OUTSIDE FIRE", "Both backers off the edges, DT drops", "BLITZ", R(), Zn(ZoneSpot.Hook, ZoneSide.M), E(ZoneSide.OX), E(ZoneSide.X), Zn(ZoneSpot.Deep3, ZoneSide.X, true), Zn(ZoneSpot.Deep3, ZoneSide.OX, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
            Make("overload", "OVERLOAD FIRE", "Two backers flood one side, Cover 2", "BLITZ", R(), R(), E(ZoneSide.X), G(ZoneSide.X), Zn(ZoneSpot.Half, ZoneSide.X, true), Zn(ZoneSpot.Half, ZoneSide.OX, true), Zn(ZoneSpot.Hook, ZoneSide.M)),
            Make("cbfire", "CORNER FIRE", "Corner off the edge, safety rotates", "BLITZ", R(), R(), Zn(ZoneSpot.Flat, ZoneSide.OX), Zn(ZoneSpot.Hook, ZoneSide.M), Zn(ZoneSpot.Half, ZoneSide.X, true), E(ZoneSide.OX), Zn(ZoneSpot.Half, ZoneSide.OX, true)),
            Make("sfire", "SAFETY FIRE", "Safety walks down, both edges, all man", "BLITZ", R(), R(), E(ZoneSide.OX), M(OffRole.RB), M(OffRole.X, true), M(OffRole.Z, true), E(ZoneSide.X)),
            Make("lbblitz", "MIKE DELAY", "DT loops wide, Mike shoots the gap late", "BLITZ", R(), E(ZoneSide.X), M(OffRole.RB), G(ZoneSide.X, true), M(OffRole.X, true), M(OffRole.Z, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)),
        };

        /// <summary>
        /// Dec 20 (Chris: "punt return, punt block, punt safe man, field goal block, field goal safe zone"): the
        /// special teams calls, offered on 4th down. Before the snap they set the kick unit (see Match.Kick); on a
        /// fake the jobs below are what each man plays once the ball is snapped.
        /// </summary>
        public static readonly DefCall[] SpecialTeams =
        {
            St(Make("puntret", "PUNT RETURN", "Jam the gunners, set up the return wall", "SPECIAL TEAMS", R(), R(), R(true), R(), M(OffRole.X, true), M(OffRole.Z, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)), FakeKind.Punt, StMode.Return),
            St(Make("puntblock", "PUNT BLOCK", "Everybody after the punter, no return", "SPECIAL TEAMS", R(), R(), R(true), R(), R(true), R(true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)), FakeKind.Punt, StMode.Block),
            St(Make("puntsafe", "PUNT SAFE", "Man on the gunners and up-back, watch the fake", "SPECIAL TEAMS", R(), Zn(ZoneSpot.Hook, ZoneSide.X), M(OffRole.RB), Zn(ZoneSpot.Curl, ZoneSide.OX), M(OffRole.X, true), M(OffRole.Z, true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)), FakeKind.Punt, StMode.Safe),
            St(Make("fgblock", "FG BLOCK", "Six rush, both edges crash", "SPECIAL TEAMS", R(), R(), R(), R(), R(true), R(true), Job.Spy()), FakeKind.FieldGoal, StMode.Block),
            St(Make("fgsafe", "FG SAFE", "Three rush, zone behind it for the fake", "SPECIAL TEAMS", R(), R(), Zn(ZoneSpot.Hook, ZoneSide.X), R(), Zn(ZoneSpot.Flat, ZoneSide.X), Zn(ZoneSpot.Flat, ZoneSide.OX), Zn(ZoneSpot.DeepM, ZoneSide.M, true)), FakeKind.FieldGoal, StMode.Safe),
            Hide(St(Make("fgrush", "FG RUSH", "Push the middle", "SPECIAL TEAMS", R(), R(), R(), R(), R(true), R(true), Zn(ZoneSpot.DeepM, ZoneSide.M, true)), FakeKind.FieldGoal, StMode.Return)),
        };

        static DefCall St(DefCall c, FakeKind k, StMode m) { c.Kick = k; c.St = m; return c; }
        static DefCall Hide(DefCall c) { c.Hidden = true; return c; }

        /// <summary>
        /// The unit that takes the field against this kick: the call itself when it's for this kick, the same idea
        /// for the other kick (block for block, safe for safe), and the plain unit (return / rush) for a normal call,
        /// so a fake never shows the defense something different from the real kick.
        /// </summary>
        public static DefCall ForKick(DefCall c, FakeKind kick)
        {
            var mode = c != null && c.Kick != FakeKind.None ? c.St : StMode.Return;
            if (c != null && c.Kick == kick) return c;
            foreach (var s in SpecialTeams) if (s.Kick == kick && s.St == mode) return s;
            return SpecialTeams[0];
        }

        public static DefCall ById(string id)
        {
            foreach (var c in Calls) if (c.Id == id) return c;
            foreach (var c in SpecialTeams) if (c.Id == id) return c;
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

        /// <summary>Dec 18 blitz lanes: an edge rusher's lane is this far outside the ball, a gap rusher's this far.</summary>
        public const double EdgeW = 3.6, GapW = 2.1, AGap = 0.6;

        /// <summary>The x of a rusher's lane at the snap (the ball's x for a plain rush).</summary>
        public static double LaneX(in Job job, in AlignCtx c)
        {
            if (job.Type != JobType.Rush || job.Lane == RushLane.Straight) return c.Bx;
            double sg = SideSign(job.Side, c);
            if (sg == 0) return c.Bx + (job.Lane == RushLane.Gap ? AGap * (c.S == 0 ? 1 : c.S) : 0);
            return c.Bx + sg * (job.Lane == RushLane.Edge ? EdgeW : GapW);
        }

        /// <summary>The point a blitzer runs to before he turns on the passer: a gap just behind the line, or the
        /// edge at the passer's depth (the corner he bends around).</summary>
        public static (double X, double Z) RushPoint(in Job job, double laneX, double los, double qbZ)
        {
            if (job.Lane == RushLane.Edge) return (laneX, Math.Min(los - 1.2, qbZ + 2.4));
            return (laneX, los - 0.5);
        }

        /// <summary>Where a zone defender drops to.</summary>
        public static (double X, double Z) Landmark(in Job job, in AlignCtx c, DefCall call, double half = 26.6)
        {
            var (dx, dz) = LM[job.Zone];
            double sg = SideSign(job.Side, c);
            if (c.Te && job.Deep && job.Side == ZoneSide.OX) dx *= TeDeepIn;
            double mul = job.Deep && call != null ? call.DeepMul : 1;
            double x = job.Zone == ZoneSpot.DeepM ? c.Bx * 0.4 : job.Zone == ZoneSpot.Hook && job.Side == ZoneSide.M ? c.Bx : c.Bx + sg * dx;
            return (SimMath.Clamp(x, -half + 2, half - 2), c.L + dz * mul);
        }

        // Jan 2027, the answer to the tight end: nobody is split out on his side, so the corner there comes in to stand just outside
        // him, where he can meet a run or carry him on a route, and a safety who has the deep middle walks down toward that side.
        /// <summary>Against a tight end: how far outside him and how deep the corner on his side stands, in man and in zone.</summary>
        public static double TeManOut = 3, TeManDepth = 3.5, TeZoneOut = 3.5, TeZoneDepth = 6;
        /// <summary>Against a tight end: how much of its usual way out the deep zone on his side keeps. Nobody is out there.</summary>
        public static double TeDeepIn = 0.6;
        /// <summary>Against a tight end the backers stand closer to the ball: this share of their usual distance.</summary>
        public static double TeTight = 0.65;
        /// <summary>Against a tight end: how far toward him and how deep the middle safety stands.</summary>
        public static double TeSafetyOut = 2.5, TeSafetyDepth = 11;

        /// <summary>What a man does against a tight end: nobody presses him, the line is too crowded for it.</summary>
        public static Job AgainstTe(in Job job) => job.Type == JobType.Man && job.On == OffRole.Z ? Job.Man(OffRole.Z) : job;

        /// <summary>Pre-snap spot. recX/recZ/recRB: receiver spots.</summary>
        public static (double X, double Z, bool Stance) Align(DefRole role, in Job job, in AlignCtx c, double[] recX, double[] recZ, DefCall call)
        {
            double L = c.L;
            if (job.Type == JobType.Rush && job.Blitz)
            {
                // Dec 18 blitz alignments: the edge man sets up outside everybody, the gap man over his gap; a corner
                // or safety shows his blitz late (corner walked in, safety rolled down), the delayed Mike stays home
                double lx = LaneX(job, c), sg = Math.Sign(lx - c.Bx);
                bool front = role == DefRole.DL || role == DefRole.DT2 || role == DefRole.OLBL;
                if (role == DefRole.CBX || role == DefRole.CBZ) return (lx + sg * 4.0, L + 3.0, false);
                if (role == DefRole.S) return (lx + sg * 0.5, L + 5.0, false);
                if (job.Delay) return (c.Bx, L + 4.2, false);
                if (job.Lane == RushLane.Edge) return (lx + sg * 0.7, L + (front ? 1.2 : 1.6), front);
                return (lx, L + (front ? 1.1 : 2.0), front);
            }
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
            if (c.Te && (role == DefRole.CBZ || role == DefRole.S) && !job.Blitz)
            {
                double te = Math.Sign(c.Zx - c.Bx);
                if (job.Type == JobType.Man && job.On == OffRole.Z) return (c.Zx + te * TeManOut, L + TeManDepth, false);
                if (role == DefRole.CBZ && job.Type == JobType.Zone) return (c.Zx + te * TeZoneOut, L + TeZoneDepth + (job.Zone == ZoneSpot.Half ? 3 : 0), false);
                if (role == DefRole.S && job.Type == JobType.Zone && job.Zone == ZoneSpot.DeepM) return (c.Bx + te * TeSafetyOut, L + TeSafetyDepth, false);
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
            if (c.Te && !job.Deep && (role == DefRole.OLBL || role == DefRole.LB)) return (c.Bx + (lm.X - c.Bx) / 2 * TeTight, L + 4.5, false);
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
