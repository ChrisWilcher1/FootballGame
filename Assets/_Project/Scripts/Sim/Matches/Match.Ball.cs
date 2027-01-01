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

        /// <summary>Coverage telemetry for tuning: how much space targeted receivers had (yards to the nearest defender).</summary>
        public sealed class SepStats
        {
            public int Throws, Arrivals, OpenAtThrow, OpenAtArrival, WideOpen;
            public double SumThrow, SumArrival;
            public override string ToString() =>
                $"separation at throw {(Throws > 0 ? SumThrow / Throws : 0):0.00} yd ({(Throws > 0 ? OpenAtThrow * 100.0 / Throws : 0):0}% with 2+ yd), " +
                $"at the catch {(Arrivals > 0 ? SumArrival / Arrivals : 0):0.00} yd ({(Arrivals > 0 ? OpenAtArrival * 100.0 / Arrivals : 0):0}% with 2+ yd, {(Arrivals > 0 ? WideOpen * 100.0 / Arrivals : 0):0}% with 4+)";
        }
        public readonly SepStats Sep = new SepStats();

        double NearestDefender(double x, double z, Player skip = null)
        {
            double best = 99;
            foreach (var q in Def) { if (q.B.Down || q == skip) continue; double k = SimMath.Hypot(q.B.X - x, q.B.Z - z); if (k < best) best = k; }
            return best;
        }
        double _intMult = 1;

        /// <summary>A pass a receiver could get a hand on, for tests and tuning (it changes nothing).</summary>
        public struct CatchTry { public double Air, Miss, Reach, Pressure, Cost; public bool Contested; }
        public Action<CatchTry> OnCatchTry;

        /// <summary>How much the rush bothers a throw now: the one rusher who bothers him most, so nobody counts twice.</summary>
        double ThrowPressure(Player qb)
        {
            double pres = 0;
            foreach (var q in Def) if (q.Job.Type == JobType.Rush && !q.B.Down) pres = Math.Max(pres, PassMath.Pressure(Dist(q, qb), q.Eng == null, q.BlkWin));
            return pres;
        }

        /// <summary>Lets the ball go (releasePass): leads the receiver over four iterations, then misses by the passer's error.</summary>
        void ReleasePass()
        {
            var pt = PThrow; PThrow = null;
            var r = pt.To;
            WorkThrow();
            Thrown = true;
            Passer.B.Carrying = false;
            if (r == null)
            {
                double side = Passer.B.X >= 0 ? 1 : -1;
                double ex = side * (Field.HalfWidth + 4), ez = Math.Max(Los + 2, Passer.B.Z + 6);
                double dd = SimMath.Hypot(ex - Passer.B.X, ez - Passer.B.Z), T0 = dd / Attr.ThrowVelocity(Passer.A, AttributeModel.ThrowType.Lob, Ctx(Passer)) + 0.1;
                Ball.Holder = null;
                Ball.Fl = new Flight { Sx = Passer.B.X, Sz = Passer.B.Z, Sy = 2.1, Ex = ex, Ez = ez, Ix = ex, Iz = ez, T = T0, H = ContactMath.ArcHeight(T0), T0 = PlayT, Type = AttributeModel.ThrowType.Lob, Away = true };
                Emit(EvKind.Toast, "THROWN AWAY");
                return;
            }
            double sx = Passer.B.X, sz = Passer.B.Z;
            double s0 = NearestDefender(r.B.X, r.B.Z);
            Sep.Throws++; Sep.SumThrow += Math.Min(s0, 10); if (s0 >= 2) Sep.OpenAtThrow++;
            double spd = Attr.ThrowVelocity(Passer.A, pt.Type, Ctx(Passer)) * (pt.ByHand ? HandSpeed(pt.Power) : 1);
            var spot = pt.HasAim ? PlacedSpot(r.B, r.B.X, r.B.Z, sx, sz, spd, pt.Type, pt.AimX, pt.AimZ) : AutoSpot(sx, sz, r.B.X, r.B.Z, r.B.Vx, r.B.Vz, spd, pt.ByHand);
            double px = spot.X, pz = spot.Z, TT = spot.T, back = 100 + Field.EndZoneDepth;
            double d = SimMath.Hypot(px - sx, pz - sz);
            double pres = ThrowPressure(Passer);
            // how hard he is running for him: going by yards a second, the faster passer threw worse on the move
            double run = Passer.B.Speed / Math.Max(1, Passer.B.Caps.Top) * PassMath.OnTheMove(Eff(Passer, Rating.TOR));
            double px0 = px, pz0 = pz;
            double err = Attr.ThrowError(Passer.A, d, pt.Type, pres, run * 6, Ctx(Passer));
            if (pt.ByHand) err *= HandError(pt.Type, d);
            px += Rng.Range(-1, 1) * err * 0.7;
            pz += Rng.Range(-1, 1) * err * 0.7;
            px = SimMath.Clamp(px, -Field.HalfWidth - 2, Field.HalfWidth + 2);
            pz = Math.Min(pz, back + 1.5);   // a miss can land just past the end line, not in the seats
            Ball.Holder = null;
            Ball.Fl = new Flight { Sx = sx, Sz = sz, Sy = 2.1, Ex = px, Ez = pz, Ix = px0, Iz = pz0, T = TT, t = 0, H = ContactMath.ArcHeight(TT), Tgt = r, T0 = PlayT, Type = pt.Type, Wind = pt.Wound, Pressure = pres,
                ByHand = pt.ByHand, Placed = pt.HasAim, OffX = spot.OffX, OffZ = spot.OffZ, Power = pt.ByHand ? Math.Max(0, pt.Power) : 0,
                InStride = pt.HasAim ? spot.OffX * r.B.Vx + spot.OffZ * r.B.Vz > 0 : pt.ByHand && pt.Type != AttributeModel.ThrowType.Bullet };
            Target = r;
            if (OffHuman) _ctrl[Poss] = r;
            if (AutoSwitchOnThrow) AutoSwitchToSpot(px, pz);
            StatThrow(Passer, r);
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
                Ball.RotX = -DetMath.Atan2(4 * f.H * (1 - 2 * u) / f.T, SimMath.Hypot(f.Ex - f.Sx, f.Ez - f.Sz) / f.T + 0.01) * 0.85;
                Ball.RotY = DetMath.Atan2(f.Ex - f.Sx, f.Ez - f.Sz + 0.001);
                Ball.Spin += dt * 16; Ball.RotZ = Ball.Spin;
                // a kickoff or a field goal tumbles end over end (a punt spirals like a pass)
                if (f.Kick && Kick != KickKind.Punt) { Ball.RotX = -f.t * 11; Ball.RotZ = 0; }
                if (u < 1 && TipTick(f)) return;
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
                // Dec 20: a blocked kick that rolls out the back of the kicking team's end zone: a safety
                if (_blocked && Ball.Z < -Field.EndZoneDepth) { EndPlay(End.Safety, Ball.X, Ball.Z); return; }
                if (Kick == KickKind.Punt && !_fielded)
                {
                    // a punt nobody fielded: into the end zone is a touchback, over the sideline it's dead there
                    if (Ball.Z >= 100) { Emit(EvKind.Toast, "TOUCHBACK", Ball.X, 100); EndPlay(End.DefDowned, Ball.X, 100); return; }
                    if (Math.Abs(Ball.X) > Field.HalfWidth) { EndPlay(End.DefDowned, Ball.X, Ball.Z); return; }
                }
                if (Kick == KickKind.Kickoff && !_fielded && Ball.Z <= 0) { Emit(EvKind.Toast, "TOUCHBACK", Ball.X, 0); EndPlay(End.Touchback, Ball.X, Ball.Z); return; }
                if (Math.Abs(Ball.X) > Field.HalfWidth || Ball.Z > 100 + Field.EndZoneDepth || Ball.Z < -Field.EndZoneDepth) { LooseOut(); return; }
                FumbleRecovery();
            }
        }

        bool _fumOff = true;    // who lost the loose ball, and where
        double _fumZ;

        /// <summary>
        /// A loose ball over the sideline or out of an end zone is dead: the team that lost it keeps it where it went out,
        /// but not past the spot of the fumble. Out through the end zone it was attacking, it's a touchback for the other
        /// side; out of its own, a safety. (Before, both teams chased it out toward the benches.)
        /// </summary>
        void LooseOut()
        {
            double x = SimMath.Clamp(Ball.X, -Field.HalfWidth, Field.HalfWidth), z = Ball.Z;
            if (Kick == KickKind.Kickoff && !_fielded || Kick == KickKind.FieldGoal || _blocked && !_fielded)
            {
                if (_blocked && z <= 0) EndPlay(End.Safety, x, z); else EndPlay(End.OutOfBounds, x, z);
                return;
            }
            if (_fumOff)
            {
                if (z >= 100) { _turnover = PossEnd.FumLost; EndPlay(End.DefDowned, x, 100); }
                else if (z <= 0 && Kick == KickKind.None) EndPlay(End.Safety, x, z);
                else EndPlay(End.OutOfBounds, x, Math.Min(z, _fumZ));
            }
            else EndPlay(End.DefDowned, x, Math.Max(z, _fumZ));
        }

        /// <summary>The ball comes down (resolveFlight): catch, drop, break-up or interception.</summary>
        void ResolveFlight(Flight f)
        {
            Ball.Fl = null;
            if (f.Away) { LoosePass("INCOMPLETE"); return; }
            double px = f.Ex, pz = f.Ez;
            if (f.Tgt != null)
            {
                double s1 = NearestDefender(f.Tgt.B.X, f.Tgt.B.Z);
                Sep.Arrivals++; Sep.SumArrival += Math.Min(s1, 10); if (s1 >= 2) Sep.OpenAtArrival++; if (s1 >= 4) Sep.WideOpen++;
            }
            // the human receiver's catch choice (pressed while the ball was in the air)
            int cm = 0;
            var tgt = f.Tgt;
            if (tgt != null && IsHuman(tgt) && PlayT - _catchTs[tgt.TeamIdx & 1] < 1.2) cm = _catchModes[tgt.TeamIdx & 1];
            Player rec = null; double rd = 1.75;
            foreach (var role in Roles.Eligible)
            {
                var e = Off[(int)role];
                if (e.B.Down) continue;
                double k = Dist(e, px, pz) - (e == tgt && cm == 1 ? 0.4 : 0);   // a high-point leap reaches a little farther
                if (k < rd) { rd = k; rec = e; }
            }

            // the human defender plays the ball: SWAT knocks it down (safe), PICK goes for the interception (miss and
            // he's on the ground and out of the play)
            var ud = DefHuman ? _ctrl[1 - Poss] : null;
            Player skip = null;
            if (ud != null && !ud.B.Down)
            {
                int us = 1 - Poss;
                bool pick = PlayT - _pickTs[us] < 0.8, swat = !pick && PlayT - _swatTs[us] < 0.8;
                double reach = Dist(ud, px, pz);
                if ((pick && reach < 2.3) || (swat && reach < 2.1))
                {
                    _swatTs[us] = -99; _pickTs[us] = -99;
                    double r = Rng.Next();
                    if (pick)
                    {
                        double pi = 0.42 + (Eff(ud, Rating.CTH) - 55) / 160 + (Eff(ud, Rating.JMP) - 70) / 400 - (rec != null && rd < 0.7 ? 0.1 : 0) - Math.Max(0, reach - 1.2) * 0.12;
                        if (r < SimMath.Clamp(pi, 0.12, 0.8)) { Interception(ud); return; }
                        ud.B.Down = true; ud.Stun = 0.6; skip = ud;
                        Emit(EvKind.Toast, "WENT FOR THE PICK!", ud.B.X, ud.B.Z);
                    }
                    else
                    {
                        if (r < 0.06 + Math.Max(0, Eff(ud, Rating.CTH) - 55) / 500) { Interception(ud); return; }
                        if (r < 0.88 + (Eff(ud, Rating.MCV) - 70) / 300 - Math.Max(0, reach - 1.4) * 0.15)
                        {
                            StatPassDefended("SWATTED!", rec, ud);
                            LoosePass("SWATTED!", ud); return;
                        }
                        skip = ud;   // got a finger on nothing: the catch is played as if he weren't there
                    }
                }
            }
            Player dfd = null; double dd = 1.45;
            foreach (var q in Def) { if (q.B.Down || q == skip) continue; double k = Dist(q, px, pz); if (k < dd) { dd = k; dfd = q; } }

            if (rec != null)
            {
                bool human = rec == tgt && cm > 0;
                var mode = human && cm == 1 ? AttributeModel.CatchMode.High : human && cm == 2 ? AttributeModel.CatchMode.Possession : AttributeModel.CatchMode.Normal;
                bool bulletClose = f.Type == AttributeModel.ThrowType.Bullet && rd < 0.6;
                bool contested = dfd != null && Dist(dfd, px, pz) < rd + 0.4;
                double pc = Attr.CatchChance(rec.A, mode, bulletClose, contested ? dfd.A : null, Ctx(rec));
                // catching in stride: a little riskier, a lot riskier with a defender on him
                double racPen = human && cm == 3 ? 0.04 + (contested ? 0.08 : 0) : 0;
                bool led = f.InStride && rec == tgt;
                if (led) racPen = Math.Max(racPen, f.Placed ? LeadCatch + (contested ? LeadTraffic : 0) : RunCatch + (contested ? RunTraffic : 0));
                pc -= racPen;
                if (rec == tgt && !contested) pc -= HardToHold(rec, f);
                double miss = SimMath.Hypot(f.Ex - f.Ix, f.Ez - f.Iz), stretch = Dist(rec, px, pz), cost = PassMath.CatchCost(miss, stretch, Eff(rec, Rating.CTH), contested);
                OnCatchTry?.Invoke(new CatchTry { Air = SimMath.Hypot(f.Ex - f.Sx, f.Ez - f.Sz), Miss = miss, Reach = stretch, Pressure = f.Pressure, Cost = cost, Contested = contested });
                pc -= cost;
                if (contested)
                {
                    double r = Rng.Next();
                    double pInt = Attr.InterceptionChance(dfd.A, mode, _intMult, Ctx(dfd)) * (1 - BulletStings * f.Power);
                    double edge = pc - Attr.CatchChance(rec.A, mode, bulletClose, null, Ctx(rec)) + SimMath.Clamp((Dist(dfd, px, pz) - Dist(rec, px, pz)) * 0.05, -0.06, 0.06) - racPen;
                    if (human && cm == 2) edge += 0.05;   // secures it through the contact
                    if (r < pInt - edge * 0.3) { Interception(dfd); return; }
                    if (r < pInt + 0.47 + DeepContest * SimMath.Clamp((f.Ez - f.Sz - 14) / 10, 0, 1) - (Eff(rec, Rating.CIT) - 72) / 180 - edge) { StatPassDefended("BROKEN UP", rec, dfd); LoosePass("BROKEN UP", dfd); return; }
                }
                else if (Rng.Next() > pc) { StatPassDefended("DROPPED!", rec, null); LoosePass("DROPPED!"); return; }
                if (!ArcadeRules.CatchInBounds(rec.B.X, rec.B.Z, Field.HalfWidth)) { LoosePass("OUT OF BOUNDS"); return; }
                if (Field.HalfWidth - Math.Abs(rec.B.X) < 0.9) Emit(EvKind.Toast, "TOE TAP!");
                TakeBall(rec);
                if (AutoSwitchOnThrow) AutoSwitch(rec);   // Dec 20: off by default, he keeps his man through the catch
                if (human && cm == 2) { rec.SetAct(Act.Catch, 0.45); rec.B.Vx *= 0.35; rec.B.Vz *= 0.35; }      // tucks it away, gives up the momentum
                else if (human && cm == 3) { rec.SetAct(Act.Catch, 0.1); rec.Imm = Math.Max(rec.Imm, 0.2); }   // never breaks stride
                else { rec.SetAct(Act.Catch, 0.25); if (led) { rec.B.Vx *= LeadGather; rec.B.Vz *= LeadGather; } }
                if (OffHuman) _ctrl[Poss] = rec;
                StatCatch(rec, dfd ?? NearestTo(Def, rec));
                if (contested) WorkContested(rec);
                string how = human && cm == 1 && contested ? "HIGH-POINTED!" : contested ? "CONTESTED CATCH!" : human && cm == 3 ? "IN STRIDE!" : "CAUGHT";
                Emit(EvKind.Catch, how, rec.B.X, rec.B.Z);
                return;
            }
            if (dfd != null && Rng.Next() < 0.45 * _intMult) { Interception(dfd); return; }
            LoosePass("INCOMPLETE");
        }

        /// <summary>He has the ball now: whatever he was doing to get it (a dive, a lunge, a block) is over.</summary>
        void TakeBall(Player p)
        {
            p.Lunge = false; p.Diving = false; p.LayOut = false;
            if (p.Eng != null) Release(p.Eng.BlockOn == p ? p : p.Eng);
            p.Eng = null; p.BlockOn = null; p.B.InContact = false;
            Ball.Holder = p; p.B.Carrying = true; _possT = PlayT;
        }

        /// <summary>by: the defender whose hand knocked it away, so it comes off that hand and not straight down.</summary>
        void LoosePass(string txt, Player by = null)
        {
            Ball.Loose = true; _looseIsPass = true; Ball.LooseT = 0;
            Ball.Vx = Rng.Range(-2, 2); Ball.Vy = 2.5; Ball.Vz = Rng.Range(-1, 3);
            if (by != null)
            {
                double dx = Ball.X - by.B.X, dz = Ball.Z - by.B.Z, k = Math.Max(0.2, SimMath.Hypot(dx, dz));
                Ball.Vx += dx / k * 8; Ball.Vz += dz / k * 8; Ball.Vy = 1.5;
            }
            Emit(EvKind.Big, txt, Ball.X, Ball.Z);
        }

        void Interception(Player d)
        {
            TakeBall(d);
            _turnover = PossEnd.Int;
            StatInterception(d);
            d.SetAct(Act.Catch, 0.25);
            // Dec 17: the human keeps the man he had (he can SWITCH to the ball); only a man with nobody gets the picker
            if (DefHuman && _ctrl[1 - Poss] == null) _ctrl[1 - Poss] = d;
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
            _fumOff = car.Offense; _fumZ = car.B.Z;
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
            TakeBall(best);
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
                if (DefHuman && _ctrl[1 - Poss] == null) _ctrl[1 - Poss] = best;   // he keeps his own man (SWITCH takes the ball)
                if (OffHuman) _ctrl[Poss] = NearestTo(Off, best);
                Emit(EvKind.Turnover, Kick == KickKind.Kickoff ? "KICKING TEAM RECOVERS!" : Kick == KickKind.Punt ? "RECOVERED!" : "DEFENSE RECOVERS!", best.B.X, best.B.Z);
            }
            else
            {
                if (Kick == KickKind.Punt && !_fielded)
                {
                    // Dec 20: the punting team falls on its own blocked punt in its end zone: a safety
                    if (_blocked && best.B.Z < 0) { EndPlay(End.Safety, best.B.X, best.B.Z); return; }
                    // the punting team downs a punt nobody fielded: the receiving team's ball right there
                    Emit(EvKind.Toast, _blocked ? "RECOVERED" : "DOWNED", best.B.X, best.B.Z);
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
