using System;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    public sealed partial class Match
    {
        void DefenseAI(Player d, double dt)
        {
            var b = d.B;
            if (b.Down) { b.Vx *= 0.85; b.Vz *= 0.85; return; }
            if (d.Lunge) return;
            b.Pedal = false;
            if (Kick != KickKind.None) { ReturnAI(d, dt); return; }
            var car = Ball.Holder;
            double top = b.Caps.Top;

            if (car == d) { CarrierAI(d, dt); return; }
            if (d.Eng != null)
            {
                if (d.BlockOn != null) { BlockAI(d, dt); return; }
                // being blocked: work toward the ball
                var refP = car ?? QB;
                Move.MoveToward(b, refP.B.X, refP.B.Z, 0.9, dt, 4);
                b.Face = Math.Atan2(d.Eng.B.X - b.X, d.Eng.B.Z - b.Z);
                return;
            }
            if (Returning) { Escort(d, car, dt); return; }
            if (Ball.Loose && !_looseIsPass) { Move.MoveToward(b, Ball.X, Ball.Z, top * 1.05, dt, 9); return; }

            var job = d.Job;
            bool rushing = job.Type == JobType.Rush;
            double react = Attr.React(d.A, Ctx(d));

            // the ball in the air: break on where he thinks it's coming down
            var fl = Ball.Fl;
            if (fl != null && !fl.Away && !rushing && PlayT - fl.T0 > react)
            {
                var g = DefenseCalls.FlightGuess(fl.Ex, fl.Ez, fl.t, fl.T, Eff(d, Rating.AWR), d.NoiseX, d.NoiseZ);
                if (Dist(d, g.X, g.Z) < Attr.ZoneRange(d.A, Ctx(d)) + 4)
                {
                    Move.MoveToward(b, g.X, g.Z, top * (PlayT - fl.T0 > react + 0.25 ? 1.04 : 1), dt, 9);
                    return;
                }
            }

            // QB on the run behind the line: underneath zone defenders read pass-to-run and come up;
            // man defenders stay on their man and deep zones stay deep until he crosses the line
            bool readRun = car == QB && !Scramble && !Thrown && !Handed && job.Type == JobType.Zone && !job.Deep
                           && _qbRunT > react * 0.8 + SimMath.Lerp(0.55, 0.15, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1))
                           && Dist(d, car) < 16;
            // a ball carrier other than the passer in the pocket: pursue, once he has read it
            if (car != null && car.Offense && (car != QB || Scramble || rushing || job.Type == JobType.Spy || readRun))
            {
                double since = Handed || Thrown ? PlayT - _possT : 0;
                if (car == QB || since > react)
                {
                    PursueCarrier(d, car, dt, rushing && car == QB && !Scramble);
                    return;
                }
            }

            // play action: underneath defenders step up to the run fake, deep ones freeze a beat; better
            // readers (Awareness) recover sooner
            if (Play.PlayAction && car == QB && !Thrown && !rushing)
            {
                double aw = SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1);
                double bite = Match.PaMeshStart + SimMath.Lerp(0.75, 0.3, aw);
                bool under = job.Type == JobType.Spy || (job.Type == JobType.Zone && !job.Deep) || (job.Type == JobType.Man && job.On == OffRole.RB);
                if (PlayT < bite)
                {
                    if (under) { Move.MoveToward(b, SimMath.Lerp(b.X, Bx, 0.4), Los + 1.2, top * 0.75, dt); return; }
                    if (job.Deep && PlayT < Match.PaMeshStart + SimMath.Lerp(0.35, 0.1, aw)) { Move.MoveToward(b, b.X, b.Z, 0, dt); return; }
                }
            }

            switch (job.Type)
            {
                case JobType.Man: CoverMan(d, dt); break;
                case JobType.Zone: CoverZone(d, job, dt); break;
                case JobType.Spy: Move.MoveToward(b, QB.B.X, Math.Max(Los + 4.5, QB.B.Z + 5), top * 0.9, dt); break;
                default: Move.MoveToward(b, QB.B.X, QB.B.Z, top, dt); break;
            }
        }

        double _possT; // when the current carrier got the ball (catch / handoff)
        double _qbRunT; // how long the passer has been on the move behind the line

        /// <summary>Pursuit angle: the intercept point at his own speed; a contain rusher keeps outside leverage on the passer.</summary>
        void PursueCarrier(Player d, Player car, double dt, bool passRush)
        {
            var b = d.B;
            double sp = b.Caps.Top;
            double tx, tz;
            if (passRush)
            {
                double k = Dist(d, car);
                tx = car.B.X; tz = car.B.Z;
                if (d.Job.Contain && k > 2.5) tx += Math.Sign(b.X - car.B.X) * 1.2;
            }
            else
            {
                // take a deeper angle than the straight intercept: plan for him to be a step faster than he is now,
                // and a defender already downfield never turns back toward the line (no over-pursuit, no cutback lane)
                double cs = SimMath.Hypot(car.B.Vx, car.B.Vz);
                double k = cs > 0.5 ? 1.15 : 1;
                var ip = ContactMath.InterceptPoint(car.B.X, car.B.Z, car.B.Vx * k, car.B.Vz * k, b.X, b.Z, sp, 2);
                tx = ip.X; tz = ip.Z;
                double ahead = car.Offense ? b.Z - car.B.Z : car.B.Z - b.Z;     // + = the defender is between him and the goal
                if (ahead > 1.5 && Dist(d, car) > 3)
                {
                    tz = car.Offense ? Math.Max(tz, car.B.Z + 1.2) : Math.Min(tz, car.B.Z - 1.2);
                    // squeeze toward his line rather than chase across the field
                    tx = SimMath.Lerp(tx, car.B.X, 0.35);
                }
            }
            Move.MoveToward(b, tx, tz, sp, dt, 9);
            if (!IsHuman(d) && Dist(d, car) < WrapReach && d.TackleCd <= 0 && car.Imm <= 0) StartLunge(d, car, false);
        }

        /// <summary>Man coverage (jobTarget "man"): inside leverage, a cushion, anticipation from Awareness, a reaction lag on the break.</summary>
        void CoverMan(Player d, double dt)
        {
            var b = d.B;
            var w = Off[(int)d.Job.On];
            if (w.Route.Count == 0 || w.BlockOn != null) { CoverZone(d, Job.ZoneAt(ZoneSpot.Hook, ZoneSide.M), dt); return; }
            double rct = Math.Max(0.08, Attr.React(d.A, Ctx(d)));
            d.SeenVx += (w.B.Vx - d.SeenVx) * Math.Min(1, dt / rct);
            d.SeenVz += (w.B.Vz - d.SeenVz) * Math.Min(1, dt / rct);
            double lev = d.Job.Press ? 0 : 0.55 * (Math.Sign(Bx - w.B.X) == 0 ? 1 : Math.Sign(Bx - w.B.X));
            double mcv = Eff(d, Rating.MCV);
            double gap = SimMath.Clamp(((Eff(w, Rating.RTE) * 0.6 + Eff(w, Rating.AGI) * 0.4) - mcv) / 26, -0.4, 1.5);
            double ant = rct * SimMath.Lerp(0.3, 0.8, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1));
            double mx = w.B.X + lev + d.SeenVx * ant - d.SeenVx * 0.12 * (1 + gap);
            double mz = w.B.Z + d.SeenVz * ant + (d.Job.Press ? 0.7 : 1.0) - d.SeenVz * 0.1 - gap;
            double cx = mx - w.B.X, cz = mz - w.B.Z, cm = SimMath.Hypot(cx, cz);
            if (cm < 0.95)
            {
                double ux = cm > 0.01 ? cx / cm : (Math.Sign(lev) == 0 ? 1 : Math.Sign(lev)), uz = cm > 0.01 ? cz / cm : 0;
                mx = w.B.X + ux * 0.95; mz = w.B.Z + uz * 0.95;
            }
            double sp = b.Caps.Top * (0.96 + (mcv - 60) / 500);
            Steer(d, mx, mz, sp, dt);
        }

        /// <summary>Zone: drop to the landmark, then guard the receiver who comes into it (over the top if deep).</summary>
        void CoverZone(Player d, Job job, double dt)
        {
            var b = d.B;
            var ctx = new AlignCtx { Bx = Bx, L = Los, S = Flip, Xx = O(OffRole.X).B.X, Zx = O(OffRole.Z).B.X };
            var lm = DefenseCalls.Landmark(job, ctx, Call);
            double RR = job.Deep ? 13 : 9;
            Player best = null; double bk = 1e9;
            foreach (var role in Roles.Eligible)
            {
                var w = Off[(int)role];
                if (w.Route.Count == 0 || w.BlockOn != null || w.B.Z < Los - (job.Deep ? 0.5 : 4)) continue;
                double dd = SimMath.Hypot(w.B.X - lm.X, (w.B.Z - lm.Z) * (job.Deep ? 0.6 : 1));
                if (dd > RR) continue;
                double sc = job.Deep ? -w.B.Z : dd;
                if (sc < bk) { bk = sc; best = w; }
            }
            double react = Attr.ZoneReact(d.A, Ctx(d));
            double tx = lm.X, tz = lm.Z;
            if (best != null && PlayT > react)
            {
                if (job.Deep) { tx = best.B.X; tz = Math.Max(lm.Z - 3, best.B.Z + 2.5); }
                else
                {
                    tx = best.B.X * 0.75 + lm.X * 0.25; tz = best.B.Z + 1.0;
                    double ox = tx - lm.X, oz = tz - lm.Z, om = SimMath.Hypot(ox, oz);
                    if (om > RR) { tx = lm.X + ox / om * RR; tz = lm.Z + oz / om * RR; }
                }
            }
            Steer(d, tx, tz, b.Caps.Top * 0.97, dt);
        }

        /// <summary>Coverage steering: a defender facing the QB backpedals until he has to open his hips.</summary>
        void Steer(Player d, double tx, double tz, double sp, double dt)
        {
            var b = d.B;
            double dx = tx - b.X, dz = tz - b.Z, m = SimMath.Hypot(dx, dz);
            double vx = 0, vz = 0;
            if (m > 0.05) { double s = Math.Min(sp, m * 4); vx = dx / m * s; vz = dz / m * s; }
            b.Pedal = Ball.Fl == null && Ball.Holder == QB;
            Move.Drive(b, vx, vz, dt, 7, QB.B.X, QB.B.Z);
        }
    }
}
