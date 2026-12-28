using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;

namespace FootballGame.Sim.Movement
{
    /// <summary>
    /// Moves bodies each tick: steering toward a wanted velocity inside each body's limits, turbo,
    /// backpedal until the hips open, collisions, and integration. Ported from the reference engine's
    /// movement.js (drive, separate, integrate) and physics.js (steer, collide).
    /// </summary>
    public sealed class MovementSystem
    {
        public AttributeModel Attr { get; }
        public TurboTuning Turbo { get; }

        /// <summary>Share of momentum teammates trade when they brush past each other (opponents trade all of it).</summary>
        public double TeammateMomentum = 0.15;

        public MovementSystem(AttributeModel attr, TurboTuning turbo = null)
        {
            Attr = attr;
            Turbo = turbo ?? new TurboTuning();
        }

        /// <summary>Reads movement limits from the body's ratings and condition.</summary>
        public void RefreshCaps(Body e)
        {
            var a = e.Athlete;
            e.Caps = new BodyCaps
            {
                Top = Attr.TopSpeed(a),
                Accel = Attr.Accel(a),
                Decel = Attr.Decel(a),
                TurnLow = Attr.TurnRate(a, 0),
                CutKeep = Attr.CutKeep(a, Math.PI / 2),
                Pedal = Attr.BackpedalShare(a),
                Lateral = Attr.LateralShare(a),
                HipTime = SimMath.Lerp(0.34, 0.12, SimMath.Clamp((Attr.Eff(a, Rating.AGI) - 50) / 49, 0, 1))
            };
        }

        // ---- Dec 18: legs tire on a long run (Chris: "he keeps running at the same speed throughout the field").
        // Expert panel pick: per play only (no game-long fatigue, which slows an arcade game down): after
        // FatigueStart yards with the ball the carrier's top speed eases down, up to FatigueMax lost by FatigueStart + FatigueSpan,
        // less with high Stamina (STA 99 loses about 60% as much as STA 50). Off unless the match turns it on.
        public bool FatigueOn;
        public double FatigueStart = 25, FatigueSpan = 30, FatigueMax = 0.09;

        /// <summary>Top-speed multiplier from the yards he has run this play (1 = fresh).</summary>
        public double Fatigue(Body e)
        {
            // the ball carrier's yards with the ball only: tiring the coverage men (who drop and turn all play) made
            // every long run longer
            if (!FatigueOn || !e.Carrying || e.CarryDist <= FatigueStart) return 1;
            double u = SimMath.Clamp((e.CarryDist - FatigueStart) / FatigueSpan, 0, 1);
            double sta = SimMath.Clamp((Attr.Eff(e.Athlete, Rating.STA) - 50) / 49, 0, 1);
            return 1 - FatigueMax * u * SimMath.Lerp(1.15, 0.7, sta);
        }

        internal double TurboTop(Body e) => e.TurboOn ? 1 + TurboMath.Boost(Attr.Eff(e.Athlete, Rating.SPD), Turbo) : 1;
        private double TurboAccel(Body e) => (e.TurboOn ? 1 + Turbo.Accel : 1) * (e.Breakaway ? BreakawayAccel : 1);
        /// <summary>Extra acceleration for a carrier in the open with everyone behind him (the reference engine's 1.3).</summary>
        public double BreakawayAccel = 1.3;

        /// <summary>
        /// One step toward the wanted velocity (wx, wz). faceX/faceZ: the point a backpedaling defender keeps
        /// facing (normally the QB); ignored unless body.Pedal is set.
        /// </summary>
        public void Drive(Body e, double vx, double vz, double dt, double acc = 7, double faceX = 0, double faceZ = 0)
        {
            bool contact = e.InContact || e.Down;
            e.FreeStep = !contact;
            if (contact)
            {
                acc *= e.AccelScale;
                double bl = Math.Min(1, dt * acc);
                double cs = SimMath.Hypot(e.Vx, e.Vz), ns = SimMath.Hypot(vx, vz);
                if (cs > 3.5 && ns > 0.1)
                {
                    double agi = Attr.Eff(e.Athlete, Rating.AGI);
                    bl = Steering.CutBlend((e.Vx * vx + e.Vz * vz) / (cs * ns), cs, agi, bl);
                }
                e.Vx += (vx - e.Vx) * bl;
                e.Vz += (vz - e.Vz) * bl;
                return;
            }

            ref readonly var c = ref e.Caps;
            double tk = e.TurboOn ? TurboTop(e) : 1;
            if (tk > 1) { vx *= tk; vz *= tk; }
            double ws = SimMath.Hypot(vx, vz);

            // backpedal / shuffle: a coverage defender facing the QB is slower moving backward or sideways until he opens his hips
            if (e.Pedal && !e.HipsOpen && ws > 0.3)
            {
                double fa = DetMath.Atan2(faceX - e.X, faceZ - e.Z);
                double cs = DetMath.Cos(SimMath.WrapAngle(DetMath.Atan2(vx, vz) - fa));
                e.FaceAt = fa;
                double lim = cs < -0.34 ? c.Pedal : cs < 0.34 ? c.Lateral : 1;
                if (lim < 1 && ws > c.Top * lim * 1.04)
                {
                    e.HipTimer += dt;
                    if (e.HipTimer >= c.HipTime) { e.HipsOpen = true; e.FaceAt = null; }
                    else { double k = c.Top * lim / ws; vx *= k; vz *= k; ws = c.Top * lim; }
                }
                else if (lim < 1) e.HipTimer = 0;
            }
            else e.FaceAt = null;

            double s = SimMath.Hypot(e.Vx, e.Vz);
            double fat = Fatigue(e);
            if (fat < 1) { vx *= fat; vz *= fat; ws *= fat; }
            double top = Math.Max(c.Top * (e.Carrying ? Attr.Config.CarryMult : 1) * fat, ws);
            double fAcc = e.TurboOn || e.Breakaway ? TurboAccel(e) : 1;
            var cap = new MoveCaps
            {
                Top = top * (tk > 1 ? tk : 1),
                Accel = c.Accel * fAcc,
                Decel = c.Decel,
                Turn = c.TurnLow * (1 - Attr.Config.TurnTopLoss * Math.Min(1, s / c.Top)),
                CutKeep = c.CutKeep
            };
            var n = Steering.Steer(e.Vx, e.Vz, vx, vz, cap, dt);
            e.Vx = n.Vx;
            e.Vz = n.Vz;
            e.Cut = n.Cut;
        }

        /// <summary>Runs toward a point at up to speed sp, easing in over the last quarter yard.</summary>
        public void MoveToward(Body e, double tx, double tz, double sp, double dt, double acc = 7)
        {
            double dx = tx - e.X, dz = tz - e.Z, m = SimMath.Hypot(dx, dz);
            double vx = 0, vz = 0;
            if (m > 0.05) { double s = Math.Min(sp, m * 4); vx = dx / m * s; vz = dz / m * s; }
            Drive(e, vx, vz, dt, acc);
        }

        /// <summary>
        /// Turbo for one body this tick. wants: the player (or the CPU) is asking for turbo. human players can
        /// restart from an almost empty bar; the CPU needs a minimum to start a burst.
        /// </summary>
        public void UpdateTurbo(Body e, bool wants, bool human, double dt)
        {
            bool moving = e.Speed > 1;
            double need = e.TurboGassed ? Turbo.GassedRestart : human ? 0.02 : Turbo.MinStart;
            bool on = wants && moving && !e.Down && (e.TurboOn || e.TurboEnergy > need);
            bool sprinting = !e.Down && e.Speed > e.Caps.Top * Turbo.SprintShare;
            e.TurboEnergy = TurboMath.Tick(e.TurboEnergy, on, sprinting, dt, Turbo, on ? TurboMath.Lasts(Attr.Eff(e.Athlete, Rating.STA), Turbo) : 1);
            if (e.TurboEnergy <= 0) { on = false; e.TurboGassed = true; }
            else if (e.TurboGassed && e.TurboEnergy >= Turbo.GassedRestart) e.TurboGassed = false;
            e.TurboOn = on;
            e.TurboRun = on ? e.TurboRun + dt : 0;
        }

        /// <summary>Fills the turbo bar and clears per-play movement state (at the snap).</summary>
        public void ResetForSnap(Body e)
        {
            e.TurboEnergy = 1;
            e.TurboOn = false;
            e.TurboGassed = false;
            e.TurboRun = 0;
            e.Breakaway = false;
            e.HipsOpen = false;
            e.HipTimer = 0;
            e.FaceAt = null;
            e.Distance = 0;
            e.CarryDist = 0;
        }

        /// <summary>Pushes overlapping bodies apart and trades momentum between them.</summary>
        public void Separate(IReadOnlyList<Body> bodies)
        {
            for (int i = 0; i < bodies.Count; i++)
            {
                var a = bodies[i];
                if (a.Down) continue;
                for (int j = i + 1; j < bodies.Count; j++)
                {
                    var b = bodies[j];
                    if (b.Down) continue;
                    var r = Steering.Collide(ToCollision(a), ToCollision(b));
                    if (!r.HasValue) continue;
                    var c = r.Value;
                    if (a.Low != b.Low)
                    {
                        // the man still up gives way to the one on the turf
                        if (a.Low) { b.X += c.Bx * 2; b.Z += c.Bz * 2; b.Vx += c.Bvx; b.Vz += c.Bvz; }
                        else { a.X += c.Ax * 2; a.Z += c.Az * 2; a.Vx += c.Avx; a.Vz += c.Avz; }
                        continue;
                    }
                    if (a.Team == b.Team)
                    {
                        c.Avx *= TeammateMomentum; c.Avz *= TeammateMomentum;
                        c.Bvx *= TeammateMomentum; c.Bvz *= TeammateMomentum;
                    }
                    a.X += c.Ax; a.Z += c.Az; b.X += c.Bx; b.Z += c.Bz;
                    a.Vx += c.Avx; a.Vz += c.Avz; b.Vx += c.Bvx; b.Vz += c.Bvz;
                }
            }
        }

        private CollisionBody ToCollision(Body e) => new CollisionBody
        {
            X = e.X, Z = e.Z, Vx = e.Vx, Vz = e.Vz,
            Weight = e.Athlete.Weight,
            Strength = Attr.Eff(e.Athlete, Rating.STR),
            Face = e.Face
        };

        /// <summary>Moves every body by its velocity, keeps it on the playing surface, and turns it to face where it runs.</summary>
        public void Integrate(IReadOnlyList<Body> bodies, double dt)
        {
            for (int i = 0; i < bodies.Count; i++)
            {
                var e = bodies[i];
                e.X += e.Vx * dt;
                e.Z += e.Vz * dt;
                e.X = SimMath.Clamp(e.X, -Field.HalfWidth - Field.SidelineRunoff, Field.HalfWidth + Field.SidelineRunoff);
                e.Z = SimMath.Clamp(e.Z, Field.MinZ, Field.MaxZ);
                double sp = e.Speed;
                e.Distance += sp * dt;
                if (e.Carrying) e.CarryDist += sp * dt;
                e.Gait += (Math.Min(1, sp / 4.2) - e.Gait) * Math.Min(1, dt * 8);
                if (e.Down) e.Gait = 0;
                if (e.FaceAt.HasValue && !e.Down) e.Face = SimMath.AngleLerp(e.Face, e.FaceAt.Value, dt * 9);
                else if (sp > 0.45 && !e.Down) e.Face = SimMath.AngleLerp(e.Face, DetMath.Atan2(e.Vx, e.Vz), dt * 9);
            }
        }
    }
}
