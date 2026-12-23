using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    public sealed partial class Match
    {
        // CPU quarterback read state for the play
        readonly List<Player> _readOrder = new List<Player>(3);
        double _readT0, _readStep;
        bool _readInit;

        void OffenseAI(Player e, double dt)
        {
            var b = e.B;
            if (b.Down) { b.Vx *= 0.85; b.Vz *= 0.85; return; }
            if (e.Lunge || e.WrapBy != null || e.Wrapping != null || e.SlideT >= 0) return;
            if (Kick != KickKind.None) { ReturnAI(e, dt); return; }
            double top = b.Caps.Top;
            var car = Ball.Holder;

            if (car == e)
            {
                if (e == QB && Play.Type == PlayType.Pass && !Scramble && !Thrown) { QbAI(e, dt); return; }
                if (e == QB && Play.Type == PlayType.Run && !Handed) { MeshStep(e, dt); return; }
                // Dec 20: a fake run: the designed path first (around the edge while the rush goes for the kicker)
                if (Play.Fake != FakeKind.None && Play.Type == PlayType.Run && PlayT < (Play.Pitch ? 1.4 : 1.0) && e.Ri < e.Route.Count) { FollowRoute(e, dt, top); return; }
                CarrierAI(e, dt);
                return;
            }
            if (Returning) { Pursue(e, car, dt); return; }
            if (Ball.Loose && !_looseIsPass) { Move.MoveToward(b, Ball.X, Ball.Z, top * 1.02, dt, 9); return; }
            if (Ball.Fl != null && Target == e) { Move.MoveToward(b, SimMath.Clamp(Ball.Fl.Ex, -Field.HalfWidth + 0.35, Field.HalfWidth - 0.35), Ball.Fl.Ez, top, dt, 10); return; }

            if (e.BlockOn != null || e.Eng != null) { BlockAI(e, dt); return; }
            bool lineman = e.Slot <= (int)OffRole.RG;
            if (lineman) { PickUpRusher(e, dt); return; }
            if (e == QB)
            {
                // after the throw or handoff: carry out the fake, then drift toward the ball
                if (Handed && PlayT < 1.4) Move.MoveToward(b, b.X - Flip * 2, Los - 5, 4, dt);
                else Move.MoveToward(b, b.X, b.Z, 0, dt);
                return;
            }
            if (car != null && car != QB) { Escort(e, car, dt); return; }
            if (Play.Type == PlayType.Run && e == O(OffRole.RB) && !Handed) { FollowRoute(e, dt, top * 0.85); return; }
            // Dec 17 IQ pass 2: blitz pickup. Against four or more rushers the back reads it (Awareness) and stays in
            // to pick up the free man instead of running his route.
            if (IqPass && e == O(OffRole.RB) && Play.Type == PlayType.Pass && !Play.Screen && !Thrown && Ball.Holder == QB && PlayT < 1.6 && RbStays(e))
            { PickUpRusher(e, dt); return; }
            FollowRoute(e, dt, top);
        }

        /// <summary>Dec 17 IQ pass switch (scramble drill, finding holes, safety rotation, seam carry).</summary>
        public bool IqPass = true;

        int _rbRead;   // 0 = not read yet this play, 1 = stays in to block, 2 = runs his route

        int Rushers() { int n = 0; foreach (var d in Def) if (d.Job.Type == JobType.Rush) n++; return n; }

        bool RbStays(Player rb)
        {
            if (_rbRead == 0)
                _rbRead = Rushers() >= 4 && Rng.Next() < SimMath.Lerp(0.4, 0.9, SimMath.Clamp((Eff(rb, Rating.AWR) - 50) / 49, 0, 1)) ? 1 : 2;
            return _rbRead == 1;
        }

        /// <summary>How long the passer has to be on the move before this receiver plays the scramble drill.</summary>
        double ScrambleRead(Player e) => SimMath.Lerp(0.9, 0.35, SimMath.Clamp((Eff(e, Rating.AWR) - 50) / 49, 0, 1));

        /// <summary>Route running: stems, breaks (a sharp break costs speed unless he's a good route runner), then sit or keep going.</summary>
        void FollowRoute(Player e, double dt, double sp)
        {
            var b = e.B;
            if (JamRelease(e, dt)) return;
            if (e.BrkT > 0) { e.BrkT -= dt; sp *= SimMath.Lerp(1, e.BrkK, Math.Max(0, e.BrkT) / 0.3); }
            if (e.Ri < e.Route.Count)
            {
                var p = e.Route[e.Ri];
                double ox = e.Wobble;
                Move.MoveToward(b, p.X + ox, p.Z, sp, dt, 9);
                if (SimMath.Hypot(p.X + ox - b.X, p.Z - b.Z) < 0.7)
                {
                    e.Ri++;
                    if (e.Ri < e.Route.Count)
                    {
                        var q = e.Route[e.Ri];
                        double a1 = Math.Atan2(b.Vx, b.Vz), a2 = Math.Atan2(q.X - p.X, q.Z - p.Z);
                        double da = Math.Abs(a2 - a1);
                        if (da > Math.PI) da = 2 * Math.PI - da;
                        if (da > 0.6)
                        {
                            e.BreakN++; e.BreakDa = da;
                            e.BrkT = 0.3;
                            e.BrkK = 1 - (1 - Attr.BreakKeep(e.A, Ctx(e))) * Math.Min(1, da / (Math.PI / 2));
                        }
                        e.Wobble = Rng.Range(-1, 1) * Attr.RoutePrecision(e.A, Ctx(e)) * 0.5;
                    }
                }
                return;
            }
            // Dec 17 IQ pass. Scramble drill: once the passer is on the move, a receiver whose route is done works
            // with him (Awareness decides how soon): short men slide toward his side and back toward the line
            // along it, deep men keep running deep. Sit routes settle in the hole: away from the nearest defender.
            if (IqPass && e != QB && Ball.Holder == QB && !Thrown && Play.Type == PlayType.Pass && (Scramble || _qbRunT > ScrambleRead(e)))
            {
                double deep = b.Z - Los;
                if (deep < 14)
                {
                    double side = Math.Sign(QB.B.X - b.X); if (side == 0) side = 1;
                    double tx = SimMath.Clamp(SimMath.Lerp(b.X, QB.B.X, 0.6) + side * 2, -Field.HalfWidth + 1.5, Field.HalfWidth - 1.5);
                    double tz = Math.Max(Los + 4, Math.Min(b.Z, Los + 10));
                    Move.MoveToward(b, tx, tz, sp * 0.9, dt, 8);
                    return;
                }
                if (e.End == RouteEnd.Sit || e.Ri >= e.Route.Count)
                {
                    Move.MoveToward(b, SimMath.Clamp(b.X + Math.Sign(QB.B.X - b.X) * 3, -Field.HalfWidth + 1.5, Field.HalfWidth - 1.5), Math.Min(b.Z + 8, 100 + Field.EndZoneDepth - 1.5), sp, dt, 8);
                    return;
                }
            }
            if (e.End == RouteEnd.Sit)
            {
                if (IqPass && PThrow == null && !Thrown)
                {
                    // find the hole: drift up to a couple of yards away from a defender who sits on him (Awareness)
                    Player nd = null; double nk = 3.2;
                    foreach (var d in Def) { if (d.B.Down || d.Job.Type == JobType.Rush) continue; double k = Dist(d, e); if (k < nk) { nk = k; nd = d; } }
                    if (nd != null)
                    {
                        double aw = SimMath.Clamp((Eff(e, Rating.AWR) - 50) / 49, 0, 1);
                        double hx = b.X + Math.Sign(b.X - nd.B.X) * SimMath.Lerp(0.6, 2.2, aw);
                        Move.MoveToward(b, SimMath.Clamp(hx, -Field.HalfWidth + 1, Field.HalfWidth - 1), b.Z, sp * 0.3, dt, 6);
                        b.Face = SimMath.AngleLerp(b.Face, Math.Atan2(QB.B.X - b.X, QB.B.Z - b.Z), dt * 6);
                        return;
                    }
                }
                Move.MoveToward(b, b.X, b.Z, 0, dt, 6);
                b.Face = SimMath.AngleLerp(b.Face, Math.Atan2(QB.B.X - b.X, QB.B.Z - b.Z), dt * 6);
                return;
            }
            int n = e.Route.Count;
            if (n > 0)
            {
                double ax = n > 1 ? e.Route[n - 2].X : b.X - b.Vx, az = n > 1 ? e.Route[n - 2].Z : b.Z - b.Vz;
                double dx = e.Route[n - 1].X - ax, dz = e.Route[n - 1].Z - az, m = SimMath.Hypot(dx, dz);
                if (m < 1e-6) m = 1;
                double tx = SimMath.Clamp(b.X + dx / m * 5, -Field.HalfWidth + 1, Field.HalfWidth - 1);
                Move.MoveToward(b, tx, b.Z + dz / m * 5, sp, dt, 9);
            }
            else Move.MoveToward(b, b.X, b.Z, 0, dt);
        }

        // ================================================================ quarterback

        static readonly HashSet<string> Quick = new HashSet<string> { "slant", "curl", "mesh", "screen", "smash7", "fades", "stick", "snag", "spacing" };
        static readonly HashSet<string> Deep = new HashSet<string> { "verts", "post", "flood7", "wheel", "dagger", "seams" };

        void QbAI(Player e, double dt)
        {
            var b = e.B;
            double t = PlayT;
            double dropX = Play.PlayAction ? Bx - Flip * 6.5 : b.X, dropZ = Play.PlayAction ? Los - 6.2 : Play.Screen ? Los - 8.5 : Los - 7.2;
            // Dec 20: a fake: the punter or holder stays at his depth and rolls a few steps to the play side
            if (Play.Fake != FakeKind.None) { dropX = Bx + Flip * 3.5; dropZ = Math.Min(b.Z, Los - 5); }
            // feel the rush before it arrives: tackles reach about 4 yards, so pressure builds from 5
            Player pr = null; double prD = 5.0;
            foreach (var d in Def) { if (d.B.Down || d.Eng != null) continue; double k = Dist(d, e); if (k < prD) { prD = k; pr = d; } }
            double pres = pr != null ? SimMath.Clamp((5.0 - prD) / 2.8, 0, 1) : 0;
            // a designed QB run, or a scrambler who has decided to take off: he runs for the best lane
            if (Play.Id == "qbdraw" && t >= 0.95 && PThrow == null && !_qbTuck) { _qbTuck = true; Emit(EvKind.Info, "QB DRAW"); }
            if (_qbTuck) { QbTakeOff(e, dt); return; }
            if (Play.PlayAction && t < PaMeshEnd) PlayActionFake(e, dt);
            else if (t < 1.05 || (Play.PlayAction && t < 1.45)) Move.MoveToward(b, dropX, dropZ, (Play.PlayAction ? 5.4 : 4.8) * Rules.ArcadeRules.SpeedScale, dt);
            else if (pr != null && prD < 3.8) Move.MoveToward(b, b.X + (b.X > pr.B.X ? 3 : -3), Math.Min(Los - 1.5, b.Z + 0.5), 4.2 * Rules.ArcadeRules.SpeedScale, dt);
            else Move.MoveToward(b, b.X, b.Z, 0, dt);

            if (PThrow != null) return;
            // a human receiver called for it: the passer gets it to him once he's set (career, skill positions)
            if (_callFor != null && t >= 0.9 && !(Play.PlayAction && t < 1.45))
            {
                var c = _callFor; _callFor = null;
                if (!c.B.Down) { Fire(c); return; }
            }
            double iq = Eff(e, Rating.AWR);
            if (!_readInit)
            {
                _readInit = true;
                _readOrder.Clear();
                _readOrder.Add(O(OffRole.X)); _readOrder.Add(O(OffRole.Z));
                bool deepPlay = Deep.Contains(Play.Id);
                double Depth(Player r) => r.Route.Count > 0 ? r.Route[r.Route.Count - 1].Z - r.B.Z : 0;
                _readOrder.Sort((p, q) => deepPlay ? Depth(q).CompareTo(Depth(p)) : Depth(p).CompareTo(Depth(q)));
                if (O(OffRole.RB).Route.Count > 0) _readOrder.Add(O(OffRole.RB));
                _readT0 = Play.Screen ? 0.55 : Play.PlayAction ? 1.65 : Quick.Contains(Play.Id) ? 1.0 : Deep.Contains(Play.Id) ? 1.55 : 1.3;
                _readStep = SimMath.Lerp(0.7, 0.38, (iq - 50) / 49);
                if (IqPass && !Play.Screen)
                {
                    // Dec 17 IQ pass 2, the pre-snap read (a smart passer gets it right more often): a blitz with no
                    // deep help means get it out early to the short man, or take the shot over the top if a man is
                    // already behind it; a soft shell (two or more deep) means work the short and middle routes first
                    int deepN = 0; foreach (var d in Def) if (d.Job.Deep) deepN++;
                    bool right = Rng.Next() > SimMath.Lerp(0.45, 0.1, SimMath.Clamp((iq - 50) / 49, 0, 1));
                    if (right && Rushers() >= 4) { _readT0 = Math.Max(0.75, _readT0 - 0.4); if (deepN == 0 && O(OffRole.RB).Route.Count > 0) { _readOrder.Remove(O(OffRole.RB)); _readOrder.Insert(0, O(OffRole.RB)); } }
                    else if (right && deepN >= 2 && deepPlay) _readOrder.Reverse();
                }
            }
            if (t < _readT0 || _readOrder.Count == 0) return;
            if (Play.Screen && t > 1.55 && !O(OffRole.RB).B.Down) { Fire(O(OffRole.RB)); return; }
            int idx = Math.Min(_readOrder.Count - 1, (int)Math.Floor((t - _readT0) / _readStep));
            bool late = t > _readT0 + _readStep * _readOrder.Count + 0.6;
            double need = (iq > 80 ? 1.25 : iq > 65 ? 1.45 : 1.65) - (Quick.Contains(Play.Id) ? 0.4 : 0) - pres * 0.5 - Math.Max(0, t - 2.6) * 0.45;
            Player best = null; double bestSc = need;
            Player any = null; double anySc = -99;
            double togo = FirstDown - Los;
            for (int i = 0; i < _readOrder.Count; i++)
            {
                var w = _readOrder[i];
                if (w.B.Down) continue;
                var W = Window(e, w);
                double gainZ = W.Z - Los;
                double sc = W.Sep + Math.Min(W.Lane, 3) * 0.3 - (W.Lane < 1.1 ? (1.1 - W.Lane) * 1.6 : 0) + SimMath.Clamp(gainZ, -3, 25) * 0.03;
                bool goalToGo = FirstDown >= 100;
                bool inEz = W.Z >= 100.3 && W.Z <= 109.2;
                if (Conv != ConvType.None)
                {
                    // a try is one snap: a catch short of the goal line is worth nothing unless he's running free
                    if (W.Z < 100) sc -= 0.9 * (1 - pres) * SimMath.Clamp(1 - (W.Sep - 2.5) / 3, 0, 1);
                }
                else if (Down >= 3 && gainZ < togo - 0.5) sc -= 0.6 * (1 - pres);
                if (W.Z > 109.6) sc -= 1.2;                       // past the end line: no catch
                if (W.Dist > 18 && !(goalToGo && inEz)) sc -= 0.85; // long balls are risky, but not into a short end zone
                else if (W.Dist > 18) sc -= 0.25;
                if (sc > anySc) { anySc = sc; any = w; }
                if (i > idx && !late && pres < 0.5) continue;
                if (!late && pres < 0.5 && w != O(OffRole.RB) && w.Route.Count > 1 && w.Ri < w.Route.Count - 1) continue;
                if (i < idx && !late && pres < 0.5) sc -= 0.55;
                if (sc > bestSc) { bestSc = sc; best = w; }
            }
            if (best == null && !_tuckRolled && WantsToRun(e, t, pres)) { _qbTuck = true; return; }
            if (best != null) Fire(best);
            else if (pres > 0.6 && t > 1.6)
            {
                // heat: take the best look if it's close to open, otherwise throw it away rather than eat the sack
                if (any != null && anySc > need - 0.7) Fire(any);
                else if (Rng.Next() < SimMath.Clamp((iq - 45) / 50, 0.2, 0.9)) ThrowAway();
            }
            else if (any != null && t > 4.2) Fire(any);
        }

        // ================================================================ scrambling (Dec 18)

        bool _qbTuck, _tuckRolled;

        /// <summary>
        /// A CPU passer with legs takes off when nobody is open and the pocket is closing (or he has held it a long
        /// time) and there is room in front of him. The faster he is, the more often: never for a pocket passer
        /// (speed 68 and below), about half the time at 78, nearly always at 88+. One decision a play.
        /// </summary>
        bool WantsToRun(Player qb, double t, double pres)
        {
            double k = SimMath.Clamp((Eff(qb, Rating.SPD) - 68) / 20, 0, 1);
            if (k <= 0) return false;
            if (!((pres > 0.45 && t > 1.4) || t > 2.6)) return false;
            if (BestLane(qb, out _) < 2.6) return false;
            _tuckRolled = true;
            return Rng.Next() < 0.15 + 0.7 * k;
        }

        /// <summary>Room in front of the passer: the most space any of five lanes has from the nearest free defender.</summary>
        double BestLane(Player qb, out double laneX)
        {
            double best = -1; laneX = qb.B.X;
            for (int i = -2; i <= 2; i++)
            {
                double x = SimMath.Clamp(qb.B.X + i * 2.5, -Field.HalfWidth + 1, Field.HalfWidth - 1), z = Los + 1.5;
                double m = 99;
                foreach (var d in Def) { if (d.B.Down || d.Eng != null) continue; m = Math.Min(m, SimMath.Hypot(d.B.X - x, d.B.Z - z)); }
                m -= Math.Abs(i) * 0.25;   // straight ahead is quicker
                if (m > best) { best = m; laneX = x; }
            }
            return best;
        }

        /// <summary>Runs for the best lane past the line; once he crosses it he is a ball carrier (SCRAMBLE).</summary>
        void QbTakeOff(Player qb, double dt)
        {
            BestLane(qb, out double lx);
            Move.MoveToward(qb.B, lx, Los + 4, qb.B.Caps.Top, dt, 9);
        }

        // ================================================================ play action
        public const double PaMeshStart = 0.3, PaMeshEnd = 0.8;

        /// <summary>
        /// The play-action fake: the passer opens to the back, rides the ball out into his belly, pulls it back
        /// and only then boots out. The back runs through the mesh selling the run; the defense reads it (see DefenseAI).
        /// </summary>
        void PlayActionFake(Player qb, double dt)
        {
            var b = qb.B;
            var rb = O(OffRole.RB);
            // meet the back on his left side of the mesh point
            double mx = Bx - 0.55, mz = Los - 3.4;
            Move.MoveToward(b, mx, mz, 4.2, dt);
            b.Face = Math.Atan2(rb.B.X - b.X, rb.B.Z - b.Z);
            if (PlayT >= PaMeshStart && !qb.IsAct(Act.Fake) && !_paFaked)
            {
                _paFaked = true;
                qb.SetAct(Act.Fake, PaMeshEnd - PaMeshStart);
                rb.SetAct(Act.Fake, PaMeshEnd - PaMeshStart + 0.1);
                Emit(EvKind.Info, "PLAY ACTION");
            }
        }
        bool _paFaked;

        void Fire(Player r)
        {
            var type = Dist(r, QB) < 15 ? AttributeModel.ThrowType.Bullet : AttributeModel.ThrowType.Lob;
            PThrow = new PendingThrow { To = r, Type = type, Delay = QB.A.HasTrait(Traits.QuickRelease) ? 0.11 : 0.17 };
            QB.SetAct(Act.Throw, 0.42);
        }

        /// <summary>Throws the ball out of bounds past the nearest sideline, short of the line to gain.</summary>
        /// <summary>Human throw-away: only from the pocket, before the throw.</summary>
        void HumanThrowAway()
        {
            if (Ball.Holder == QB && !Scramble && !Thrown && PThrow == null && Play.Type == PlayType.Pass && QB.B.Z <= Los + 0.3) ThrowAway();
        }

        void ThrowAway()
        {
            PThrow = new PendingThrow { To = null, Type = AttributeModel.ThrowType.Lob, Delay = 0.15 };
            QB.SetAct(Act.Throw, 0.42);
        }

        /// <summary>Human throw. Tap = lofted (by distance), hold = bullet; the stick leads the receiver.</summary>
        void ThrowTo(Player r)
        {
            if (!(Ball.Holder == QB && !Scramble && !Thrown && PThrow == null && Play.Type == PlayType.Pass && QB.B.Z <= Los + 0.3)) return;
            if (r.Route.Count == 0) return;
            // Dec 17 (Chris): tap = lofted pass (touch, a deep ball over the top past 18 yards; a very short one still
            // goes on a line), hold = bullet. Before, a tap was a bullet short and a touch pass long, a hold a lob.
            double rd = Dist(r, QB);
            var type = _in.PassBullet || rd < 8 ? AttributeModel.ThrowType.Bullet : rd < 18 ? AttributeModel.ThrowType.Touch : AttributeModel.ThrowType.Lob;
            var pt = new PendingThrow { To = r, Type = type, Delay = QB.A.HasTrait(Traits.QuickRelease) ? 0.11 : 0.17 };
            double am = SimMath.Hypot(_in.AimX, _in.AimZ);
            if (am > 0.25)
            {
                double k = Math.Min(1, MaxAim / am);
                pt.HasAim = true; pt.AimX = _in.AimX * k; pt.AimZ = _in.AimZ * k;
            }
            else
            {
                double m = SimMath.Hypot(_in.MoveX, _in.MoveZ);
                if (m > 0.3) { pt.HasLead = true; pt.LeadX = _in.MoveX; pt.LeadZ = _in.MoveZ; }
            }
            PThrow = pt;
            QB.SetAct(Act.Throw, 0.42);
        }

        struct ThrowWindow { public double Sep, Lane, Dist, X, Z; }

        /// <summary>How open a receiver is for a throw now: separation at the catch point and how clear the lane is.</summary>
        ThrowWindow Window(Player qb, Player w)
        {
            double sx = qb.B.X, sz = qb.B.Z, spd = Attr.ThrowVelocity(qb.A, AttributeModel.ThrowType.Touch, Ctx(qb));
            double px = w.B.X, pz = w.B.Z;
            for (int k = 0; k < 4; k++) { double d0 = SimMath.Hypot(px - sx, pz - sz), TT = d0 / spd + 0.1; px = w.B.X + w.B.Vx * TT; pz = w.B.Z + w.B.Vz * TT; }
            double sep = 99, lane = 99;
            double lx = px - sx, lz = pz - sz, ll = lx * lx + lz * lz;
            foreach (var d in Def)
            {
                if (d.B.Down) continue;
                sep = Math.Min(sep, SimMath.Hypot(d.B.X - px, d.B.Z - pz));
                double u = ll > 0 ? SimMath.Clamp(((d.B.X - sx) * lx + (d.B.Z - sz) * lz) / ll, 0, 1) : 0;
                if (u > 0.15 && u < 0.92) lane = Math.Min(lane, SimMath.Hypot(sx + lx * u - d.B.X, sz + lz * u - d.B.Z));
            }
            return new ThrowWindow { Sep = Math.Min(sep, 6), Lane = lane, Dist = Math.Sqrt(ll), X = px, Z = pz };
        }

        /// <summary>
        /// The quarterback on a run: he steps to the back's path so the ball is put in his arms. He used to stand still,
        /// and on POWER and COUNTER the ball crossed almost three yards of air. On a pitch or a draw he holds his spot.
        /// </summary>
        const double MeshReach = 1.3;
        void MeshStep(Player qb, double dt)
        {
            var b = qb.B; var rb = O(OffRole.RB).B;
            double tx = b.X, tz = b.Z;
            if (Play.Form == "tight" && !Play.Pitch)   // under center, off the back's path; from the gun and the pistol he is already on it
            {
                // to arm's length of where the back is about to be, no closer (he mustn't stand in the hole)
                double px = rb.X + rb.Vx * 0.2, pz = rb.Z + rb.Vz * 0.2, dx = b.X - px, dz = b.Z - pz, m = SimMath.Hypot(dx, dz);
                if (m > MeshReach) { tx = px + dx / m * MeshReach; tz = Math.Min(pz + dz / m * MeshReach, Los - 1.5); }
            }
            Move.MoveToward(b, tx, tz, 3.0 * Rules.ArcadeRules.SpeedScale, dt, 9);
            b.Face = SimMath.AngleLerp(b.Face, Math.Atan2(rb.X - b.X, rb.Z - b.Z), Math.Min(1, dt * 10));
        }

        void Handoff(Player rb)
        {
            Ball.Holder = rb; QB.B.Carrying = false; rb.B.Carrying = true; Handed = true; _possT = PlayT;
            StatRush(rb);
            if (OffHuman) _ctrl[Poss] = rb;
            AutoSwitch(rb);
        }

        /// <summary>On defense, when the ball changes hands and your man is far from it, hand you the best-placed defender.</summary>
        void AutoSwitch(Player car) { if (DefHuman) InSide(1 - Poss, () => AutoSwitchCore(car)); }
        void AutoSwitchCore(Player car)
        {
            if (Ctrl == null || Ctrl.Offense) return;
            if (Dist(Ctrl, car) < 9 && !Ctrl.B.Down && Ctrl.Eng == null) return;
            Player best = null; double bk = 1e9;
            foreach (var d in Def)
            {
                if (d.B.Down) continue;
                double k = Dist(d, car) + (d.Eng != null ? 6 : 0) + (d.B.Z < car.B.Z - 1 ? 4 : 0);
                if (k < bk) { bk = k; best = d; }
            }
            if (best != null && best != Ctrl) { Ctrl = best; _pressT = -99; LatchStick(); Emit(EvKind.Info, "SWITCH"); }
        }

        /// <summary>On a throw against the human defense: take the defender best placed to play the catch point.</summary>
        void AutoSwitchToSpot(double x, double z) { if (DefHuman) InSide(1 - Poss, () => AutoSwitchToSpotCore(x, z)); }
        void AutoSwitchToSpotCore(double x, double z)
        {
            if (Ctrl == null || Ctrl.Offense) return;
            if (Dist(Ctrl, x, z) < 6 && !Ctrl.B.Down && Ctrl.Eng == null) return;
            Player best = null; double bk = 1e9;
            foreach (var d in Def)
            {
                if (d.B.Down) continue;
                double k = Dist(d, x, z) + (d.Eng != null ? 6 : 0);
                if (k < bk) { bk = k; best = d; }
            }
            if (best != null && best != Ctrl) { Ctrl = best; _pressT = -99; LatchStick(); Emit(EvKind.Info, "SWITCH"); }
        }

        // ================================================================ ball carrier

        static readonly double[] Headings = { 0, -0.35, 0.35, -0.7, 0.7, -1.05, 1.05, -1.4, 1.4 };

        /// <summary>CPU ball carrier: picks the heading with the most room, upfield first; jukes a man in front of him.</summary>
        void CarrierAI(Player e, double dt)
        {
            var b = e.B;
            if (e.DiveT >= 0) return;
            if (_ezCpuKneel && ReturnerInEndZone) { Move.MoveToward(b, b.X, b.Z, 0, dt); return; }   // a deep kickoff: he takes a knee
            if (e == QB && CpuSlide(e)) return;
            if (CpuDive(e)) return;
            double dir = e.Offense ? 1 : -1;
            var opp = e.Offense ? Def : Off;
            double bestSc = -1e9, bh = 0;
            double vis = Attr.ScanWeight(e.A, Ctx(e));
            foreach (double h in Headings)
            {
                double hx = Math.Sin(h), hz = Math.Cos(h) * dir;
                double sc = Math.Cos(h) * 1.0;
                foreach (var o in opp)
                {
                    if (o.B.Down || o.Eng != null) continue;
                    double rx = o.B.X - b.X, rz = o.B.Z - b.Z, d = SimMath.Hypot(rx, rz);
                    if (d > 12) continue;
                    double along = (rx * hx + rz * hz);
                    if (along < -1) continue;
                    double side = Math.Abs(rx * hz - rz * hx);
                    sc -= Math.Exp(-side / 1.6) * (6 / (d + 1.5)) * SimMath.Lerp(0.7, 1.15, SimMath.Clamp(vis, 0, 1));
                }
                double nx = b.X + hx * 4;
                if (Math.Abs(nx) > Field.HalfWidth - 1) sc -= 2.5 * (Math.Abs(nx) - Field.HalfWidth + 1);
                if (sc > bestSc) { bestSc = sc; bh = h; }
            }
            double top = b.Caps.Top * (e.IsAct(Act.Spin) ? 0.82 : 1) * (e.IsAct(Act.Stumble) ? 0.8 : 1);
            double vx = Math.Sin(bh) * top, vz = Math.Cos(bh) * top * dir;
            if (e.IsAct(Act.Juke))
            {
                double u = 1 - e.ActT / e.ActDur, f = Math.Sin(Math.PI * u) * 4.6 * ArcadeRules.SpeedScale * e.ActDir;
                vx += Math.Cos(b.Face) * f; vz -= Math.Sin(b.Face) * f;
            }
            Move.Drive(b, vx, vz, dt, 9);
            // a defender squared up in front: juke or spin, more often for an agile back
            if (e.MoveCd <= 0)
            {
                foreach (var o in opp)
                {
                    if (o.B.Down || o.Eng != null) continue;
                    double d = Dist(o, e);
                    double front = ((o.B.Z - b.Z) * dir);
                    if (d < 2.4 && front > 0.5)
                    {
                        double agi = Eff(e, Rating.AGI);
                        if (Rng.Next() < SimMath.Clamp((agi - 55) / 90, 0.08, 0.45))
                        {
                            bool juke = Rng.Next() < 0.7;
                            // a strong runner meets a man from the side with a stiff arm instead of spinning
                            if (!juke && Eff(e, Rating.STR) >= 70 && Math.Abs(o.B.X - b.X) > 0.6) DoStiffArm(e);
                            else DoCarrierMove(e, juke, o.B.X > b.X ? -1 : 1);
                        }
                        else e.MoveCd = 0.6;
                        break;
                    }
                }
            }
        }

        /// <summary>A teammate of the ball carrier looks for someone to block between the carrier and the chasers.</summary>
        void Escort(Player e, Player car, double dt)
        {
            var b = e.B;
            var opp = car.Offense ? Def : Off;
            Player tgt = null; double best = 9;
            foreach (var o in opp)
            {
                if (o.B.Down || o.Eng != null) continue;
                double dc = Dist(o, car);
                if (dc > 10) continue;
                double k = Dist(o, e) + dc * 0.5;
                if (k < best) { best = k; tgt = o; }
            }
            if (tgt == null) { Move.MoveToward(b, car.B.X + (b.X > car.B.X ? 3 : -3), car.B.Z + (car.Offense ? 4 : -4), b.Caps.Top * 0.9, dt); return; }
            double mx = tgt.B.X + (car.B.X - tgt.B.X) * 0.25, mz = tgt.B.Z + (car.B.Z - tgt.B.Z) * 0.25;
            Move.MoveToward(b, mx, mz, b.Caps.Top, dt, 8);
            if (Dist(e, tgt) < 1.15 && tgt.Shed <= 0) Engage(e, tgt, SimMath.Clamp(0.7 + Attr.RunDrive(e.A, tgt.A, Ctx(e)) * 0.25, 0.3, 1.4));
        }

        /// <summary>Chase a ball carrier (offense after a turnover, or anyone in pursuit): aim at the intercept point.</summary>
        void Pursue(Player e, Player car, double dt)
        {
            var b = e.B;
            double sp = b.Caps.Top;
            var ip = Contact.ContactMath.InterceptPoint(car.B.X, car.B.Z, car.B.Vx, car.B.Vz, b.X, b.Z, sp, 2);
            Move.MoveToward(b, ip.X, ip.Z, sp, dt, 9);
            if (Dist(e, car) < 1.8 && e.TackleCd <= 0 && !e.Lunge && car.Imm <= 0) StartLunge(e, car, false);
        }

        // ================================================================ blocking

        void BlockAI(Player e, double dt)
        {
            var b = e.B;
            var t = e.Eng ?? e.BlockOn;
            if (t == null || t.B.Down || (e.Eng == null && t.Eng != null && t.Eng != e) || t.Shed > 0) { e.BlockOn = null; e.Eng = null; b.InContact = false; return; }
            // pass protection: a lineman doesn't follow a man who drops into coverage
            if (e.Eng != t && !t.Offense && t.Job.Type != JobType.Rush && Play.Type == PlayType.Pass && !Thrown && e.Slot <= (int)OffRole.RG) { e.BlockOn = null; return; }
            var refP = Ball.Holder ?? QB;
            double ux = refP.B.X - t.B.X, uz = refP.B.Z - t.B.Z, um = SimMath.Hypot(ux, uz);
            if (um < 1e-6) { ux = 0; uz = -1; um = 1; }
            ux /= um; uz /= um;
            if (e.Eng == t)
            {
                // stay between the man and the ball, giving ground slowly
                Move.MoveToward(b, t.B.X + ux * 0.85, t.B.Z + uz * 0.85, 2.2, dt, 5);
                b.Face = Math.Atan2(t.B.X - b.X, t.B.Z - b.Z);
                return;
            }
            Move.MoveToward(b, t.B.X + ux * 0.9, t.B.Z + uz * 0.9, b.Caps.Top, dt, 8);
            if (Dist(e, t) < 1.3)
            {
                bool run = Play.Type == PlayType.Run || Handed;
                double hold = run ? SimMath.Clamp(1.4 + Attr.RunDrive(e.A, t.A, Ctx(e)) * 0.6, 0.5, 3)
                                  : Attr.PassHold(e.A, t.A, Rng.Next(), Ctx(e));
                Engage(e, t, hold);
            }
        }

        /// <summary>A lineman whose man is gone picks up the nearest free rusher heading for the passer.</summary>
        void PickUpRusher(Player e, double dt)
        {
            var b = e.B;
            Player best = null; double bk = 4.5;
            foreach (var d in Def)
            {
                if (d.B.Down || d.Eng != null || d.Shed > 0 || d.Job.Type != JobType.Rush) continue;
                double k = Dist(d, e);
                if (k < bk) { bk = k; best = d; }
            }
            if (best != null) { e.BlockOn = best; BlockAI(e, dt); return; }
            Move.MoveToward(b, SimMath.Lerp(b.X, QB.B.X, 0.3), Math.Max(QB.B.Z + 1.5, b.Z - 0.5), 2.5, dt);
        }

        void Engage(Player blocker, Player man, double hold)
        {
            blocker.Eng = man; man.Eng = blocker;
            blocker.BlockOn = man;
            man.EngT = hold;
            blocker.B.InContact = true; man.B.InContact = true;
            blocker.SetAct(Act.Block, 99);
        }

        void Release(Player man)
        {
            var bl = man.Eng;
            man.Eng = null; man.B.InContact = false; man.Shed = 0.8;
            if (bl != null)
            {
                bl.Eng = null; bl.BlockOn = null; bl.B.InContact = false;
                if (bl.Act == Act.Block) bl.SetAct(Act.None, 0);
            }
        }

        /// <summary>Engaged pairs: the man being blocked works toward the ball until his block time runs out.</summary>
        void Engagements(double dt)
        {
            foreach (var p in All)
            {
                if (p.Eng == null || p.Eng.BlockOn != p) continue; // p is the man being blocked
                var bl = p.Eng;
                double rate = p.Offense ? 1 : 1;
                if (IsHuman(p) && SimMath.Hypot(_inp[p.TeamIdx & 1].MoveX, _inp[p.TeamIdx & 1].MoveZ) > 0.5) rate = 1.5; // fighting the block
                if (!p.Offense && p.Job.Type == JobType.Rush && !Handed && !Thrown && Play.Type == PlayType.Pass && Rng.Next() < dt / 2.6 * Attr.RushWin(p.A, bl.A, false, Ctx(p)))
                {
                    p.EngT = 0; // won with a move
                    if (OffHuman) Emit(EvKind.Toast, "BEAT HIS MAN");
                }
                // the passer gets outside him: a rusher stops fighting the block and peels off to chase (contain)
                if (!p.Offense && p.Job.Type == JobType.Rush && Ball.Holder == QB && !Thrown && !Handed && _qbRunT > 0.3 && Math.Abs(QB.B.X - p.B.X) > 2.5) rate += 2.0;
                p.EngT -= dt * rate;
                if (p.EngT <= 0 || bl.B.Down || p.B.Down) Release(p);
            }
        }
    }
}
