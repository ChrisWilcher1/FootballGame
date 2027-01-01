using System;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// Where a pass a person throws comes down. A tap or a hold goes to the spot the receiver is running to. Sliding the
    /// thumb moves that spot, but only as far as the receiver can get to in time (Chris, Dec 27: a swipe up threw it way
    /// ahead of him). A lob buys him time by hanging longer, a bullet hardly does, so a lob leads much farther.
    /// </summary>
    public sealed partial class Match
    {
        public struct PassSpot
        {
            public double X, Z, T;      // where and after how long it comes down, before the passer's error
            public double OffX, OffZ;   // how far that is from the spot he was running to
        }

        /// <summary>How much longer than its normal flight a placed ball may hang so the receiver can get under it.</summary>
        public double BulletHang = 1.0, LobHang = 1.3;
        /// <summary>Seconds a receiver may be late to a placed ball's spot (below 0: he must have that much to spare).</summary>
        public double LeadReach = -0.03;

        /// <summary>Yards inside the sideline that a person's throw is meant to come down.</summary>
        const double InBounds = 0.6;

        /// <summary>The spot he is running to: leads the receiver over four iterations.</summary>
        static PassSpot AutoSpot(double sx, double sz, double rx, double rz, double vx, double vz, double spd, bool hand)
        {
            double px = rx, pz = rz, TT = 0.5;
            for (int k = 0; k < 4; k++) { double d0 = SimMath.Hypot(px - sx, pz - sz); TT = d0 / spd + 0.1; px = rx + vx * TT; pz = rz + vz * TT; }
            // Dec 17: near the goal line the lead ran him on through the back of the end zone and the ball sailed into
            // the stands. His route stops at the back line, so the lead does too.
            double back = 100 + Field.EndZoneDepth;
            if (pz > back - 1.5) { pz = back - 1.5; TT = SimMath.Hypot(px - sx, pz - sz) / spd + 0.1; }
            // a man running to the sideline stops at it: a person's throw used to lead him out of bounds
            double side = Field.HalfWidth - InBounds;
            if (hand && Math.Abs(px) > side) { px = Math.Sign(px) * side; TT = SimMath.Hypot(px - sx, pz - sz) / spd + 0.1; }
            return new PassSpot { X = px, Z = pz, T = TT };
        }

        /// <summary>The auto spot moved the way he slid his thumb, as far as the receiver can get to with the ball in the air.</summary>
        PassSpot PlacedSpot(Body r, double rx, double rz, double sx, double sz, double spd, AttributeModel.ThrowType type, double aimX, double aimZ)
        {
            var auto = AutoSpot(sx, sz, rx, rz, r.Vx, r.Vz, spd, true);
            double lo = 0, hi = 1; var best = auto;
            for (int i = 0; i < 7; i++)   // the whole way first, then narrow it down
            {
                double k = i == 0 ? 1 : (lo + hi) / 2;
                if (Reaches(r, rx, rz, sx, sz, spd, type, auto, aimX * k, aimZ * k, out var s)) { best = s; lo = k; if (i == 0) break; }
                else hi = k;
            }
            return best;
        }

        bool Reaches(Body r, double rx, double rz, double sx, double sz, double spd, AttributeModel.ThrowType type, in PassSpot auto, double ox, double oz, out PassSpot s)
        {
            double side = Field.HalfWidth - InBounds, back = Math.Max(auto.Z, 100 + Field.EndZoneDepth - 0.8);   // a slide never puts it out of bounds
            double x = SimMath.Clamp(auto.X + ox, -side, side), z = Math.Min(auto.Z + oz, back);
            double fly = SimMath.Hypot(x - sx, z - sz) / spd + 0.1, most = fly * (type == AttributeModel.ThrowType.Bullet ? BulletHang : LobHang);
            double run = RunTime(r, rx, rz, x, z, most + LeadReach);
            s = new PassSpot { X = x, Z = z, T = SimMath.Clamp(run, fly, most), OffX = x - auto.X, OffZ = z - auto.Z };
            return run <= most + LeadReach;
        }

        /// <summary>Yards from a receiver at which a defender is in his way (for the ring's guess of where he will be).</summary>
        public double HeldUp = 0.8;
        Body _runner, _ahead;   // stand-ins who run somewhere to see how long it takes; never on the field

        static Body StandIn(Body r, ref Body g)
        {
            g ??= new Body();
            g.Athlete = r.Athlete; g.Caps = r.Caps; g.X = r.X; g.Z = r.Z; g.Vx = r.Vx; g.Vz = r.Vz; g.Face = r.Face; g.TurboEnergy = r.TurboEnergy; g.TurboGassed = r.TurboGassed;
            g.TurboOn = false; g.Down = false; g.Carrying = false; g.InContact = false; g.Breakaway = false; g.Pedal = false;
            return g;
        }

        /// <summary>The receiver as he will be this many seconds from now, going on with his route: a man in the middle of a cut is
        /// headed somewhere else by the time the ball leaves the passer's hand.</summary>
        Body Ahead(Player r, double wait)
        {
            const double dt = 1.0 / 60;
            var g = StandIn(r.B, ref _ahead);
            // with a defender leaning on him he isn't getting any faster before the ball is out
            double most = 99; foreach (var d in Def) if (!d.B.Down && Dist(d, r) < HeldUp) { most = r.B.Speed; break; }
            int leg = r.Ri, n = r.Route.Count; double brk = r.BrkT, keep = r.BrkK;
            for (int i = (int)Math.Round(wait / dt); i > 0; i--)
            {
                double sp = Math.Min(g.Caps.Top, most);
                if (brk > 0) { brk -= dt; sp *= SimMath.Lerp(1, keep, Math.Max(0, brk) / 0.3); }
                if (leg < n)
                {
                    double x = r.Route[leg].X + (leg == r.Ri ? r.Wobble : 0), z = r.Route[leg].Z;
                    Move.MoveToward(g, x, z, sp, dt, 9);
                    if (SimMath.Hypot(x - g.X, z - g.Z) < 0.7 && ++leg < n)
                    {
                        double da = Math.Abs(SimMath.WrapAngle(DetMath.Atan2(r.Route[leg].X - r.Route[leg - 1].X, r.Route[leg].Z - r.Route[leg - 1].Z) - DetMath.Atan2(g.Vx, g.Vz)));
                        if (da > 0.6) { brk = 0.3; keep = 1 - (1 - Attr.BreakKeep(r.A, Ctx(r))) * Math.Min(1, da / (Math.PI / 2)); }
                    }
                }
                else if (r.End == RouteEnd.Sit) Move.MoveToward(g, g.X, g.Z, 0, dt, 6);
                g.X += g.Vx * dt; g.Z += g.Vz * dt;
            }
            return g;
        }

        /// <summary>Seconds this receiver needs to get to a spot at a sprint, turning and speeding up as he would (limit: give up).</summary>
        double RunTime(Body r, double rx, double rz, double x, double z, double limit)
        {
            const double dt = 1.0 / 60;
            var g = StandIn(r, ref _runner);
            g.X = rx; g.Z = rz; g.TurboOn = r.TurboEnergy > 0.3 && !r.TurboGassed;
            double t = 0;
            while (SimMath.Hypot(x - g.X, z - g.Z) > 0.4)
            {
                if (t > limit) return 99;
                Move.MoveToward(g, x, z, g.Caps.Top, dt, 10);
                g.X += g.Vx * dt; g.Z += g.Vz * dt; t += dt;
            }
            return t;
        }

        /// <summary>
        /// Where a throw to this receiver would come down if the thumb let go now, for the ring on the grass. It is the same
        /// working-out the throw uses, without the passer's error.
        /// </summary>
        public PassSpot PredictPass(Player r, bool bullet, double aimX, double aimZ, double power = 0)
        {
            var type = HumanThrowType(r, bullet);
            var g = Ahead(r, Windup(Passer));
            double wait = Windup(Passer), rx = g.X, rz = g.Z, sx = Passer.B.X + Passer.B.Vx * wait, sz = Passer.B.Z + Passer.B.Vz * wait;
            double spd = Attr.ThrowVelocity(Passer.A, type, Ctx(Passer)) * HandSpeed(bullet ? power : -1);
            LimitAim(ref aimX, ref aimZ);
            return aimX == 0 && aimZ == 0 ? AutoSpot(sx, sz, rx, rz, g.Vx, g.Vz, spd, true) : PlacedSpot(g, rx, rz, sx, sz, spd, type, aimX, aimZ);
        }

        /// <summary>
        /// How open that spot is: the yards the nearest defender would still be from it as the ball comes down, if he broke for it
        /// now (below 0: he is there early). A defender on the ball's way counts too if it is thrown on a line. For the color of
        /// the aiming ring only; the throw and the CPU don't use it.
        /// </summary>
        public double SpotRoom(PassSpot at, bool bullet)
        {
            const double turn = 0.3;   // he goes on the way he is moving for this long before he breaks
            double wait = Windup(Passer), T = at.T + wait, room = 99, sx = Passer.B.X, sz = Passer.B.Z, lx = at.X - sx, lz = at.Z - sz, l2 = Math.Max(1, lx * lx + lz * lz);
            foreach (var d in Def)
            {
                var b = d.B; if (b.Down || d.Eng != null) continue;
                double x = b.X + b.Vx * turn, z = b.Z + b.Vz * turn, top = b.Caps.Top;
                room = Math.Min(room, SimMath.Hypot(at.X - x, at.Z - z) - top * Math.Max(0, T - turn));
                if (!bullet) continue;
                double u = ((x - sx) * lx + (z - sz) * lz) / l2;
                if (u > 0.2 && u < 1) room = Math.Min(room, SimMath.Hypot(sx + lx * u - x, sz + lz * u - z) - top * Math.Max(0, T * u - turn));
            }
            return room;
        }

        static double Windup(Player qb) => qb.A.HasTrait(Traits.QuickRelease) ? 0.11 : 0.17;

        /// <summary>Dec 17 (Chris): tap = lofted pass (touch, a deep ball over the top past 18 yards; a very short one still
        /// goes on a line), hold = bullet.</summary>
        AttributeModel.ThrowType HumanThrowType(Player r, bool bullet)
        {
            double rd = Dist(r, Passer);
            return bullet || rd < 8 ? AttributeModel.ThrowType.Bullet : rd < 18 ? AttributeModel.ThrowType.Touch : AttributeModel.ThrowType.Lob;
        }

        static void LimitAim(ref double x, ref double z)
        {
            double m = SimMath.Hypot(x, z);
            if (m <= 0.25) { x = z = 0; return; }
            double k = Math.Min(1, MaxAim / m); x *= k; z *= k;
        }

        /// <summary>
        /// A person's receiver with the ball on its way to him runs to it by himself. The thumb that was moving the passer is
        /// usually still pushing, and it used to steer the receiver off the ball. On a ball that leads him he times his run to
        /// catch it at full speed; on one he has to wait for or come back to, he settles under it.
        /// </summary>
        void RunToBall(Player e, double top, double dt)
        {
            var b = e.B; var f = Ball.Fl;
            double x = SimMath.Clamp(f.Ex, -Field.HalfWidth + 0.35, Field.HalfWidth - 0.35), dx = x - b.X, dz = f.Ez - b.Z, m = SimMath.Hypot(dx, dz);
            if (f.InStride && m > 0.05)
            {
                double s = Math.Min(top, m / Math.Max(dt, f.T - f.t) / Move.TurboTop(b));
                Move.Drive(b, dx / m * s, dz / m * s, dt, 10);
            }
            else Move.MoveToward(b, x, f.Ez, top, dt, 10);
        }

        /// <summary>A placed ball he can only get to at a sprint: he turns it on by himself, and only for as long as he needs it.</summary>
        bool SprintsToBall(Player p)
        {
            var f = Ball.Fl;
            return f != null && f.Placed && Target == p && Dist(p, f.Ex, f.Ez) > p.B.Caps.Top * Math.Max(0, f.T - f.t);
        }

        /// <summary>Catch chance lost to catching it at a run, alone and with a defender on him: a plain lob he runs under (Run), and
        /// a ball slid out ahead of him (Lead), which is a bad idea when that is where the defender is.</summary>
        public double RunCatch = 0.02, RunTraffic = 0.04, LeadCatch = 0.06, LeadTraffic = 0.2;
        /// <summary>The share of his speed he keeps as he gathers in a ball caught at a run (all of it with the IN STRIDE button).</summary>
        public double LeadGather = 0.5;

        // What a person's lob and bullet are each good for. A lob is soft: he runs under it and keeps going, and it can lead
        // him a long way. A bullet gets there before the defender, but he stops for it, and past BulletFar yards it sails.
        // (Before, a bullet was the better throw at every distance.) The CPU's passes are as they were.
        /// <summary>A lob's miss against the passer's normal one.</summary>
        public double LobTouch = 0.75;
        /// <summary>Yards from which a bullet starts to sail, and how much more it misses for each yard past that.</summary>
        public double BulletFar = 24, BulletSail = 0;   // 0.2 until the ratings came in (Dec 28): a poor ball now costs the catch itself (PassMath.CatchCost)

        // Dec 28 (Chris picked it): the longer he holds before letting go, the harder the bullet. Harder beats a defender to the
        // spot; the receiver has less time to get his hands around it.
        /// <summary>Speed of a person's bullet against the normal one: let go at once, and held all the way.</summary>
        public double BulletFirm = 1, BulletHard = 1.25;
        /// <summary>Catch chance an open man loses on the hardest bullet (sure hands lose less).</summary>
        public double BulletHands = 0.1;

        /// <summary>The share of a defender's chance to pick it that the hardest bullet takes away: it goes through his hands too.</summary>
        public double BulletStings = 0.3;

        /// <summary>power: 0..1 for a held throw, below 0 for a tapped one.</summary>
        double HandSpeed(double power) => power < 0 ? 1 : SimMath.Lerp(BulletFirm, BulletHard, power);

        double HardToHold(Player r, Flight f) => f.Power <= 0 ? 0 : f.Power * f.Power * BulletHands * SimMath.Lerp(1.3, 0.6, SimMath.Clamp((Eff(r, Rating.CTH) - 60) / 39, 0, 1));

        double HandError(AttributeModel.ThrowType type, double dist) =>
            type == AttributeModel.ThrowType.Bullet ? 1 + Math.Max(0, dist - BulletFar) * BulletSail : LobTouch;

        /// <summary>The share of a placed ball's flight after which a defender has seen it isn't going where the receiver was
        /// headed (Awareness 50 and 99).</summary>
        public double PlacedReadSlow = 0.7, PlacedReadSharp = 0.4;

        /// <summary>How much of the slide a defender still hasn't noticed, 1 at the throw down to 0: he breaks on the route, then on the ball.</summary>
        double Unread(Player d, Flight f)
        {
            if (!f.Placed) return 0;
            // only when it moved away from him: a ball slid his way he sees coming
            double ax = f.Ix - f.OffX, az = f.Iz - f.OffZ;
            if (Dist(d, f.Ix, f.Iz) <= Dist(d, ax, az)) return 0;
            double all = SimMath.Lerp(PlacedReadSlow, PlacedReadSharp, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1));
            return SimMath.Clamp(1 - f.t / f.T / all, 0, 1);
        }
    }
}
