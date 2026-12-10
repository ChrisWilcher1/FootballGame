using System;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    public sealed partial class Match
    {
        bool _looseIsPass;      // the loose ball is an incomplete pass (dead when it lands), not a fumble
        double _intMult = 1;

        /// <summary>Lets the ball go (releasePass): leads the receiver over four iterations, then misses by the passer's error.</summary>
        void ReleasePass()
        {
            var pt = PThrow; PThrow = null;
            var r = pt.To;
            Thrown = true;
            QB.B.Carrying = false;
            if (r == null)
            {
                double side = QB.B.X >= 0 ? 1 : -1;
                double ex = side * (Field.HalfWidth + 4), ez = Math.Max(Los + 2, QB.B.Z + 6);
                double dd = SimMath.Hypot(ex - QB.B.X, ez - QB.B.Z), T0 = dd / Attr.ThrowVelocity(QB.A, AttributeModel.ThrowType.Lob, Ctx(QB)) + 0.1;
                Ball.Holder = null;
                Ball.Fl = new Flight { Sx = QB.B.X, Sz = QB.B.Z, Sy = 2.1, Ex = ex, Ez = ez, Ix = ex, Iz = ez, T = T0, H = ContactMath.ArcHeight(T0), T0 = PlayT, Type = AttributeModel.ThrowType.Lob, Away = true };
                Emit(EvKind.Toast, "THROWN AWAY");
                return;
            }
            double sx = QB.B.X, sz = QB.B.Z;
            double spd = Attr.ThrowVelocity(QB.A, pt.Type, Ctx(QB));
            double px = r.B.X, pz = r.B.Z, TT = 0.5;
            for (int k = 0; k < 4; k++) { double d0 = SimMath.Hypot(px - sx, pz - sz); TT = d0 / spd + 0.1; px = r.B.X + r.B.Vx * TT; pz = r.B.Z + r.B.Vz * TT; }
            double d = SimMath.Hypot(px - sx, pz - sz);
            double pres = 0;
            foreach (var q in Def) if (q.Job.Type == JobType.Rush && q.Eng == null && !q.B.Down && Dist(q, QB) < 2.3) { pres = 1; break; }
            double run = QB.B.Speed / 6;
            double px0 = px, pz0 = pz;
            double err = Attr.ThrowError(QB.A, d, pt.Type, pres, run * 6, Ctx(QB));
            px += Rng.Range(-1, 1) * err * 0.7;
            pz += Rng.Range(-1, 1) * err * 0.7;
            double lx = 0, lz = 0;
            if (pt.HasAim) { lx = pt.AimX; lz = pt.AimZ; px += lx; pz += lz; }
            else if (pt.HasLead)
            {
                double lm = SimMath.Hypot(pt.LeadX, pt.LeadZ); if (lm < 1e-6) lm = 1;
                lx = pt.LeadX / lm * 2.2; lz = pt.LeadZ / lm * 2.2; px += lx; pz += lz;
            }
            px = SimMath.Clamp(px, -Field.HalfWidth - 2, Field.HalfWidth + 2);
            Ball.Holder = null;
            Ball.Fl = new Flight { Sx = sx, Sz = sz, Sy = 2.1, Ex = px, Ez = pz, Ix = px0 + lx, Iz = pz0 + lz, T = TT, t = 0, H = ContactMath.ArcHeight(TT), Tgt = r, T0 = PlayT, Type = pt.Type };
            Target = r;
            if (OffHuman) _ctrl[Poss] = r;
            if (AutoSwitchOnThrow) AutoSwitchToSpot(px, pz);
            StatThrow(QB, r);
            Emit(EvKind.Throw, d > 20 ? "DEEP SHOT" : "", sx, sz);
        }

        void BallTick(double dt)
        {
            var h = Ball.Holder;
            if (h != null) { Ball.X = h.B.X; Ball.Z = h.B.Z; Ball.Y = 1.1; return; }
            var f = Ball.Fl;
            if (f != null)
            {
                f.t += dt;
                double u = Math.Min(1, f.t / f.T);
                Ball.X = SimMath.Lerp(f.Sx, f.Ex, u);
                Ball.Z = SimMath.Lerp(f.Sz, f.Ez, u);
                Ball.Y = SimMath.Lerp(f.Sy, 1.4, u) + 4 * f.H * u * (1 - u);
                Ball.RotX = -Math.Atan2(4 * f.H * (1 - 2 * u) / f.T, SimMath.Hypot(f.Ex - f.Sx, f.Ez - f.Sz) / f.T + 0.01) * 0.85;
                Ball.RotY = Math.Atan2(f.Ex - f.Sx, f.Ez - f.Sz + 0.001);
                Ball.Spin += dt * 16; Ball.RotZ = Ball.Spin;
                // a kickoff or a field goal tumbles end over end (a punt spirals like a pass)
                if (f.Kick && Kick != KickKind.Punt) { Ball.RotX = -f.t * 11; Ball.RotZ = 0; }
                if (u >= 1) { if (f.Kick || f.Snap) ResolveKickFlight(f); else ResolveFlight(f); }
                return;
            }
            if (Ball.Loose)
            {
                Ball.LooseT += dt;
                Ball.Vy -= ContactMath.GravityYd * dt;
                Ball.X += Ball.Vx * dt; Ball.Y += Ball.Vy * dt; Ball.Z += Ball.Vz * dt;
                if (Ball.Y < 0.12)
                {
                    Ball.Y = 0.12; Ball.Vy = Math.Abs(Ball.Vy) * 0.45;
                    double bounce = Ball.Vy > 0.5 ? 1 : 0;
                    Ball.Vx = Ball.Vx * 0.6 + Rng.Range(-1.5, 1.5) * bounce;
                    Ball.Vz = Ball.Vz * 0.6 + Rng.Range(-1.5, 1.5) * bounce;
                    if (Ball.Vy < 0.4) Ball.Vy = 0;
                }
                Ball.RotX += dt * (4 + SimMath.Hypot(Ball.Vx, Ball.Vz) * 3); Ball.RotZ += dt * 3;
                if (_looseIsPass) { if (Ball.LooseT > 0.55) EndPlay(End.Incomplete, Ball.X, Ball.Z); return; }
                if (Kick == KickKind.Punt && !_fielded)
                {
                    // a punt nobody fielded: into the end zone is a touchback, over the sideline it's dead there
                    if (Ball.Z >= 100) { Emit(EvKind.Toast, "TOUCHBACK", Ball.X, 100); EndPlay(End.DefDowned, Ball.X, 100); return; }
                    if (Math.Abs(Ball.X) > Field.HalfWidth) { EndPlay(End.DefDowned, Ball.X, Ball.Z); return; }
                }
                if (Kick == KickKind.Kickoff && !_fielded && Ball.Z <= 0) { Emit(EvKind.Toast, "TOUCHBACK", Ball.X, 0); EndPlay(End.Touchback, Ball.X, Ball.Z); return; }
                FumbleRecovery();
            }
        }

        /// <summary>The ball comes down (resolveFlight): catch, drop, break-up or interception.</summary>
        void ResolveFlight(Flight f)
        {
            Ball.Fl = null;
            if (f.Away) { LoosePass("INCOMPLETE"); return; }
            double px = f.Ex, pz = f.Ez;
            Player rec = null; double rd = 1.75;
            foreach (var role in Roles.Eligible)
            {
                var e = Off[(int)role];
                if (e.B.Down) continue;
                double k = Dist(e, px, pz);
                if (k < rd) { rd = k; rec = e; }
            }
            Player dfd = null; double dd = 1.45;
            foreach (var q in Def) { if (q.B.Down) continue; double k = Dist(q, px, pz); if (k < dd) { dd = k; dfd = q; } }

            // the human defender's swat / pick
            var ud = DefHuman ? _ctrl[1 - Poss] : null;
            if (ud != null && PlayT - _swatTs[1 - Poss] < 0.8 && !ud.B.Down && Dist(ud, px, pz) < 2.1)
            {
                _swatTs[1 - Poss] = -99;
                if (Rng.Next() < 0.38 + (Eff(ud, Rating.CTH) - 55) / 220) { Interception(ud); return; }
                StatPassDefended("SWATTED!", rec, ud);
                LoosePass("SWATTED!"); return;
            }
            if (rec != null)
            {
                var mode = AttributeModel.CatchMode.Normal;
                bool bulletClose = f.Type == AttributeModel.ThrowType.Bullet && rd < 0.6;
                bool contested = dfd != null && Dist(dfd, px, pz) < rd + 0.4;
                double pc = Attr.CatchChance(rec.A, mode, bulletClose, contested ? dfd.A : null, Ctx(rec));
                if (contested)
                {
                    double r = Rng.Next();
                    double pInt = Attr.InterceptionChance(dfd.A, mode, _intMult, Ctx(dfd));
                    double edge = pc - Attr.CatchChance(rec.A, mode, bulletClose, null, Ctx(rec)) + SimMath.Clamp((Dist(dfd, px, pz) - Dist(rec, px, pz)) * 0.05, -0.06, 0.06);
                    if (r < pInt - edge * 0.3) { Interception(dfd); return; }
                    if (r < pInt + 0.47 - (Eff(rec, Rating.CTH) - 72) / 180 - edge) { StatPassDefended("BROKEN UP", rec, dfd); LoosePass("BROKEN UP"); return; }
                }
                else if (Rng.Next() > pc) { StatPassDefended("DROPPED!", rec, null); LoosePass("DROPPED!"); return; }
                if (!ArcadeRules.CatchInBounds(rec.B.X, rec.B.Z, Field.HalfWidth)) { LoosePass("OUT OF BOUNDS"); return; }
                if (Field.HalfWidth - Math.Abs(rec.B.X) < 0.9) Emit(EvKind.Toast, "TOE TAP!");
                Ball.Holder = rec; rec.B.Carrying = true; _possT = PlayT;
                AutoSwitch(rec);
                rec.SetAct(Act.Catch, 0.25);
                if (OffHuman) _ctrl[Poss] = rec;
                StatCatch(rec, dfd ?? NearestTo(Def, rec));
                Emit(EvKind.Catch, contested ? "CONTESTED CATCH!" : "CAUGHT", rec.B.X, rec.B.Z);
                return;
            }
            if (dfd != null && Rng.Next() < 0.45 * _intMult) { Interception(dfd); return; }
            LoosePass("INCOMPLETE");
        }

        void LoosePass(string txt)
        {
            Ball.Loose = true; _looseIsPass = true; Ball.LooseT = 0;
            Ball.Vx = Rng.Range(-2, 2); Ball.Vy = 2.5; Ball.Vz = Rng.Range(-1, 3);
            Emit(EvKind.Big, txt, Ball.X, Ball.Z);
        }

        void Interception(Player d)
        {
            Ball.Holder = d; d.B.Carrying = true; _possT = PlayT;
            _turnover = PossEnd.Int;
            StatInterception(d);
            d.SetAct(Act.Catch, 0.25);
            if (DefHuman) _ctrl[1 - Poss] = d;
            if (OffHuman) _ctrl[Poss] = NearestTo(Off, d);
            Emit(EvKind.Turnover, "PICKED OFF!", d.B.X, d.B.Z);
        }

        Player NearestTo(Player[] team, Player t)
        {
            Player best = null; double bd = 1e9;
            foreach (var e in team) { if (e.B.Down) continue; double k = Dist(e, t); if (k < bd) { bd = k; best = e; } }
            return best ?? team[0];
        }

        void StartFumble(Player car, string txt)
        {
            Ball.Holder = null; car.B.Carrying = false;
            Ball.Loose = true; _looseIsPass = false; Ball.LooseT = 0;
            Ball.X = car.B.X; Ball.Z = car.B.Z; Ball.Y = 1.0;
            Ball.Vx = car.B.Vx * 0.5 + Rng.Range(-2.5, 2.5); Ball.Vy = 3; Ball.Vz = car.B.Vz * 0.5 + Rng.Range(-2.5, 2.5);
            Emit(EvKind.Turnover, txt, car.B.X, car.B.Z);
        }

        /// <summary>A loose ball: the first man on his feet to reach it once it is low enough picks it up.</summary>
        void FumbleRecovery()
        {
            if (Ball.LooseT < 0.35 || Ball.Y > 1.2) return;
            Player best = null; double bd = Ball.LooseT > 3 ? 99 : 1.2;
            foreach (var p in All) { if (p.B.Down) continue; double k = Dist(p, Ball.X, Ball.Z); if (k < bd) { bd = k; best = p; } }
            if (best == null) return;
            Ball.Loose = false;
            Ball.Holder = best; best.B.Carrying = true; _possT = PlayT;
            if (!best.Offense && Kick == KickKind.Punt)
            {
                // the return team picks up a punt that bounced, or its own fumble: still a return, not a turnover
                Emit(EvKind.Toast, _fielded ? "RECOVERED!" : "SCOOPED UP", best.B.X, best.B.Z);
                _fielded = true; _turnover = PossEnd.Punt; Returner = best;
                if (DefHuman) _ctrl[1 - Poss] = best;
                if (OffHuman) _ctrl[Poss] = NearestTo(Off, best);
                return;
            }
            if (!best.Offense)
            {
                _turnover = PossEnd.FumLost;
                if (DefHuman) _ctrl[1 - Poss] = best;
                if (OffHuman) _ctrl[Poss] = NearestTo(Off, best);
                Emit(EvKind.Turnover, Kick == KickKind.Kickoff ? "KICKING TEAM RECOVERS!" : Kick == KickKind.Punt ? "RECOVERED!" : "DEFENSE RECOVERS!", best.B.X, best.B.Z);
            }
            else
            {
                if (Kick == KickKind.Punt && !_fielded)
                {
                    // the punting team downs a punt nobody fielded: the receiving team's ball right there
                    Emit(EvKind.Toast, "DOWNED", best.B.X, best.B.Z);
                    EndPlay(End.Tackled, best.B.X, best.B.Z);
                    return;
                }
                if (OffHuman) _ctrl[Poss] = best;
                if (Kick == KickKind.Punt) { _turnover = PossEnd.None; Emit(EvKind.Turnover, "RECOVERED!", best.B.X, best.B.Z); }
                else Emit(EvKind.Toast, Kick != KickKind.None ? "RECOVERED!" : "OFFENSE RECOVERS", best.B.X, best.B.Z);
            }
        }
    }
}
