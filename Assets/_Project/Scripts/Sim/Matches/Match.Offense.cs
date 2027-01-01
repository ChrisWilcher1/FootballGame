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
            if (ExchangeAI(e, dt)) return;

            if (car == e)
            {
                if (e == Passer && Play.Type == PlayType.Pass && !Scramble && !Thrown) { QbAI(e, dt); return; }
                if (e == Passer && Play.Type == PlayType.Run && !Handed) { MeshStep(e, dt); return; }
                // Dec 20: a fake run: the designed path first (around the edge while the rush goes for the kicker)
                if (Play.Fake != FakeKind.None && Play.Type == PlayType.Run && PlayT < (Play.Pitch ? 1.4 : 1.0) && e.Ri < e.Route.Count) { FollowRoute(e, dt, top); return; }
                if (FollowDesign(e, dt)) return;
                CarrierAI(e, dt);
                return;
            }
            if (Returning) { Pursue(e, car, dt); return; }
            if (Ball.Loose && !_looseIsPass) { Move.MoveToward(b, Ball.X, Ball.Z, top * 1.02, dt, 9); return; }
            if (Ball.Fl != null && Target == e) { Move.MoveToward(b, SimMath.Clamp(Ball.Fl.Ex, -Field.HalfWidth + 0.35, Field.HalfWidth - 0.35), Ball.Fl.Ez, top, dt, 10); return; }

            if (e.BlockOn != null || e.Eng != null) { BlockAI(e, dt); return; }
            bool lineman = e.Slot <= (int)OffRole.RG;
            if (lineman) { IdleBlocker(e, dt); return; }
            if (e == QB && Handed && Play.QbLeads) { IdleBlocker(e, dt); return; }
            if (e == QB)
            {
                // after the throw or handoff: carry out the fake, then drift toward the ball
                if (Play.Chain != null && PlayT < 2.2) Move.MoveToward(b, b.X, Los - 2.4, b.Caps.Top * 0.7, dt);   // up out of the way of the next exchange
                else if ((Handed || Play.TrickPass) && PlayT < 1.4) Move.MoveToward(b, b.X - Flip * 2, Los - 5, 4, dt);
                else Move.MoveToward(b, b.X, b.Z, 0, dt);
                return;
            }
            if (car != null && car != Passer && !(Play.TrickPass && Exchanging)) { Escort(e, car, dt); return; }
            if (Play.Type == PlayType.Run && e == O(OffRole.RB) && !Handed) { FollowRoute(e, dt, top * 0.85); return; }
            // Dec 17 IQ pass 2: blitz pickup. Against four or more rushers the back reads it (Awareness) and stays in;
            // PlanBlocks gives him the man nobody else has, and with none to take he runs his route.
            if (IqPass && Play.Fake == FakeKind.FieldGoal && e == O(OffRole.RB) && Play.Type == PlayType.Pass && !Thrown && Ball.Holder == Passer && PlayT < 1.6 && RbStays(e))
            {
                // the kicker on the fake: he sets up in front of the holder and is the short throw, nobody's blocker
                Move.MoveToward(b, SimMath.Lerp(b.X, Passer.B.X, 0.3), Math.Max(Passer.B.Z + 1.5, b.Z - 0.5), 2.5, dt);
                return;
            }
            FollowRoute(e, dt, top);
        }

        /// <summary>Dec 17 IQ pass switch (scramble drill, finding holes, safety rotation, seam carry).</summary>
        public bool IqPass = true;

        int _rbRead;   // 0 = not read yet this play, 1 = stays in to block, 2 = runs his route

        int Rushers() { int n = 0; foreach (var d in Def) if (d.Job.Type == JobType.Rush) n++; return n; }

        /// <summary>How much of what the back would have missed he sees when the line has read the blitz.</summary>
        public double ToldRb = 0.6;

        bool RbStays(Player rb)
        {
            if (_rbRead == 0)
            {
                double see = SimMath.Lerp(0.4, 0.9, SimMath.Clamp((Eff(rb, Rating.AWR) - 50) / 49, 0, 1));
                foreach (var d in Def) if (d.BlitzRead && d.Job.Blitz) { see = SimMath.Lerp(see, 1, ToldRb); break; }   // the center pointed him out before the snap
                _rbRead = Rushers() >= 4 && Rng.Next() < see ? 1 : 2;
            }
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
                        double a1 = DetMath.Atan2(b.Vx, b.Vz), a2 = DetMath.Atan2(q.X - p.X, q.Z - p.Z);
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
            if (IqPass && e != Passer && Ball.Holder == Passer && !Thrown && Play.Type == PlayType.Pass && (Scramble || _qbRunT > ScrambleRead(e)))
            {
                double deep = b.Z - Los;
                if (deep < 14)
                {
                    double side = Math.Sign(Passer.B.X - b.X); if (side == 0) side = 1;
                    double tx = SimMath.Clamp(SimMath.Lerp(b.X, Passer.B.X, 0.6) + side * 2, -Field.HalfWidth + 1.5, Field.HalfWidth - 1.5);
                    double tz = Math.Max(Los + 4, Math.Min(b.Z, Los + 10));
                    Move.MoveToward(b, tx, tz, sp * 0.9, dt, 8);
                    return;
                }
                if (e.End == RouteEnd.Sit || e.Ri >= e.Route.Count)
                {
                    Move.MoveToward(b, SimMath.Clamp(b.X + Math.Sign(Passer.B.X - b.X) * 3, -Field.HalfWidth + 1.5, Field.HalfWidth - 1.5), Math.Min(b.Z + 8, 100 + Field.EndZoneDepth - 1.5), sp, dt, 8);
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
                        b.Face = SimMath.AngleLerp(b.Face, DetMath.Atan2(Passer.B.X - b.X, Passer.B.Z - b.Z), dt * 6);
                        return;
                    }
                }
                Move.MoveToward(b, b.X, b.Z, 0, dt, 6);
                b.Face = SimMath.AngleLerp(b.Face, DetMath.Atan2(Passer.B.X - b.X, Passer.B.Z - b.Z), dt * 6);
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

        static readonly HashSet<string> Quick = new HashSet<string> { "slant", "curl", "mesh", "screen", "smash7", "fades", "stick", "snag", "spacing", "testick" };
        static readonly HashSet<string> Deep = new HashSet<string> { "verts", "post", "flood7", "wheel", "dagger", "seams", "teseam" };

        /// <summary>What a yard downfield is worth to the passer against a yard of separation, what a throw of 18+ yards costs, how
        /// open a man must be before he settles for him (he used to throw to the first one he looked at), and how much he minds a
        /// defender in the lane.</summary>
        public double GainWorth = 0.07, LongRisk = 0.85, OpenEnough = 2.6, LaneRisk = 4;

        /// <summary>Receivers past the one he is on that a hurried passer still gets to. He used to see all of them at once with
        /// a rusher on him, which made a good pass rush help the offense.</summary>
        public double HotReads = 1;

        /// <summary>How much of a slow reader's extra time (see DifficultyTuning.Pace) also goes into starting to look.</summary>
        public double SlowStart = 0.3;

        /// <summary>QB DRAW: how deep he drops and when he goes. From a full drop (7.2 yards, 0.95 s) the rush had him behind the
        /// line on more than half of them.</summary>
        public double DrawDrop = 5, DrawAt = 0.25;

        void QbAI(Player e, double dt)
        {
            var b = e.B;
            double t = PlayT;
            double dropX = Play.PlayAction ? Bx - Flip * 6.5 : b.X, dropZ = Play.PlayAction ? Los - 6.2 : Play.Screen ? Los - 8.5 : Play.Id == "qbdraw" ? Los - DrawDrop : Los - 7.2;
            // Dec 20: a fake: the punter or holder stays at his depth and rolls a few steps to the play side
            if (Play.Fake != FakeKind.None) { dropX = Bx + Flip * 3.5; dropZ = Math.Min(b.Z, Los - 5); }
            // feel the rush before it arrives: tackles reach about 4 yards, so pressure builds from 5
            Player pr = null; double prD = 5.0;
            foreach (var d in Def) { if (d.B.Down || d.Eng != null) continue; double k = Dist(d, e); if (k < prD) { prD = k; pr = d; } }
            double pres = pr != null ? SimMath.Clamp((5.0 - prD) / 2.8, 0, 1) : 0;
            // a designed QB run, or a scrambler who has decided to take off: he runs for the best lane
            if (Play.Id == "qbdraw" && t >= DrawAt && PThrow == null && !_qbTuck) { _qbTuck = true; Emit(EvKind.Info, "QB DRAW"); }
            if (_qbTuck) { QbTakeOff(e, dt); return; }
            if (_passT0 >= 0 && t < _passT0 + 0.5) TrickDrop(e, dt);
            else if (Play.PlayAction && t < PaMeshEnd) PlayActionFake(e, dt);
            else if (t < 1.05 || (Play.PlayAction && t < 1.45)) Move.MoveToward(b, dropX, dropZ, (Play.PlayAction ? 5.4 : 4.8) * Rules.ArcadeRules.SpeedScale, dt);
            else if (PocketStep(e, pr, pres, dt)) { }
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
                if (Playbook.NeedsTe(Play) && _readOrder.Remove(O(OffRole.Z))) _readOrder.Insert(0, O(OffRole.Z));
                _readOrder.Remove(e);
                _readT0 = Play.Screen ? 0.55 : Play.PlayAction ? 1.65 : Quick.Contains(Play.Id) ? 1.0 : Deep.Contains(Play.Id) ? 1.55 : 1.3;
                double pace = Level(e).Pace;
                if (pace > 1 && !Play.Screen) _readT0 *= 1 + (pace - 1) * SlowStart;
                if (_passT0 >= 0) { _readT0 = _passT0 + TrickRead; _readOrder.Sort((p, q) => q.B.Z.CompareTo(p.B.Z)); }
                _readStep = SimMath.Lerp(0.7, 0.38, (iq - 50) / 49) * pace;
                if (IqPass && !Play.Screen && _passT0 < 0)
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
            if (Play.Screen && t < 2.4 && !O(OffRole.RB).B.Down && !ScreenDead(e))
            {
                // the play is for the back: wait for the wall as long as the rush allows
                if (WallSet() || pres > 0.55 || t > 1.7) Fire(O(OffRole.RB));
                return;
            }
            int idx = Math.Min(_readOrder.Count - 1, (int)Math.Floor((t - _readT0) / _readStep));
            bool late = t > _readT0 + _readStep * _readOrder.Count + 0.6;
            double need = (Play.Fake != FakeKind.None ? 0 : OpenEnough) + (iq > 80 ? 1.25 : iq > 65 ? 1.45 : 1.65) - (Quick.Contains(Play.Id) ? 0.4 : 0) - pres * 0.5 - Math.Max(0, t - 2.6) * 0.45;
            Player best = null; double bestSc = need;
            Player any = null; double anySc = -99;
            double togo = FirstDown - Los; bool te = Playbook.NeedsTe(Play);
            for (int i = 0; i < _readOrder.Count; i++)
            {
                var w = _readOrder[i];
                if (w.B.Down) continue;
                var W = Window(e, w);
                double gainZ = W.Z - Los;
                double sc = _misjudge[(int)w.ORole] + W.Sep + Math.Min(W.Lane, 3) * 0.3 - (W.Lane < 1.1 ? (1.1 - W.Lane) * (Play.Fake != FakeKind.None ? 1.6 : LaneRisk) : 0) + SimMath.Clamp(gainZ, -3, 25) * (Play.Fake != FakeKind.None ? 0.03 : GainWorth);
                if (te && w.ORole == OffRole.Z) sc += TeLook;
                bool goalToGo = FirstDown >= 100;
                bool inEz = W.Z >= 100.3 && W.Z <= 109.2;
                if (Conv != ConvType.None)
                {
                    // a try is one snap: a catch short of the goal line is worth nothing unless he's running free
                    if (W.Z < 100) sc -= 0.9 * (1 - pres) * SimMath.Clamp(1 - (W.Sep - 2.5) / 3, 0, 1);
                }
                else if (Down >= 3 && gainZ < togo - 0.5) sc -= 0.6 * (1 - pres);
                if (W.Z > 109.6) sc -= 1.2;                       // past the end line: no catch
                if (W.Dist > 18 && !(goalToGo && inEz)) sc -= LongRisk; // long balls are risky, but not into a short end zone
                else if (W.Dist > 18) sc -= 0.25;
                if (sc > anySc) { anySc = sc; any = w; }
                if (i > idx + (pres < 0.5 ? 0 : HotReads) && !late) continue;
                if (!late && pres < 0.5 && w != O(OffRole.RB) && w.Route.Count > 1 && w.Ri < w.Route.Count - 1) continue;
                if (i < idx && !late && pres < 0.5) sc -= 0.55;
                if (sc > bestSc) { bestSc = sc; best = w; }
            }
            // nobody open, or only a throw he would force under the rush: legs first if he has them and there is room
            if ((best == null || bestSc < need + RunOver(pres)) && WantsToRun(e, t)) { _qbTuck = true; return; }
            if (best != null) Fire(best);
            else if (pres > 0.6 && t > 1.6)
            {
                // heat: take the best look if it's close to open, otherwise throw it away rather than eat the sack
                if (any != null && anySc > need - 0.7) Fire(any);
                else if (Rng.Next() < SimMath.Clamp((iq - 45) / 50, 0.2, 0.9)) ThrowAway();
            }
            else if (any != null && t > 4.2) Fire(any);
        }

        /// <summary>How much more open the tight end looks to the computer's passer on his own plays: they are drawn for him.</summary>
        public double TeLook = 1.2;

        /// <summary>How long the man who gets the ball on a trick pass looks before he can throw it.</summary>
        public double TrickRead = 0.45;

        /// <summary>He has just been given the ball to throw it: a few more steps the way he was going, still looking like a
        /// runner, then he pulls up. The quarterback on a flea flicker sets his feet.</summary>
        void TrickDrop(Player e, double dt)
        {
            var b = e.B;
            if (e == QB && PlayT < _passT0 + 0.3) { Move.MoveToward(b, b.X, Los - 7.5, 4.8 * Rules.ArcadeRules.SpeedScale, dt); return; }
            if (e == QB || PlayT > _passT0 + 0.5) { Move.MoveToward(b, b.X, b.Z, 0, dt); return; }
            Move.MoveToward(b, Bx + PlaySide * 8, Los - 6, b.Caps.Top * 0.7, dt, 8);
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
            b.Face = DetMath.Atan2(rb.B.X - b.X, rb.B.Z - b.Z);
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
            var type = Dist(r, Passer) < 15 ? AttributeModel.ThrowType.Bullet : AttributeModel.ThrowType.Lob;
            PThrow = new PendingThrow { To = r, Type = type, Delay = Passer.A.HasTrait(Traits.QuickRelease) ? 0.11 : 0.17 };
            Passer.SetAct(Act.Throw, 0.42);
        }

        /// <summary>Throws the ball out of bounds past the nearest sideline, short of the line to gain.</summary>
        /// <summary>Human throw-away: only from the pocket, before the throw.</summary>
        void HumanThrowAway()
        {
            if (Ball.Holder == Passer && !Scramble && !Thrown && PThrow == null && Play.Type == PlayType.Pass && Passer.B.Z <= Los + 0.3) ThrowAway();
        }

        void ThrowAway()
        {
            PThrow = new PendingThrow { To = null, Type = AttributeModel.ThrowType.Lob, Delay = 0.15 };
            Passer.SetAct(Act.Throw, 0.42);
        }

        /// <summary>Human throw. Tap = lofted (by distance), hold = bullet; a slide of the thumb on the button places either one.
        /// (The left stick, which moves the passer, used to push a tapped pass 2.2 yards its way.)</summary>
        void ThrowTo(Player r)
        {
            if (!(Ball.Holder == Passer && !Scramble && !Thrown && PThrow == null && Play.Type == PlayType.Pass && Passer.B.Z <= Los + 0.3)) return;
            if (r.Route.Count == 0 || r == Passer) return;
            double ax = _in.AimX, az = _in.AimZ;
            LimitAim(ref ax, ref az);
            PThrow = new PendingThrow { To = r, Type = HumanThrowType(r, _in.PassBullet), Delay = Windup(Passer), HasAim = ax != 0 || az != 0, AimX = ax, AimZ = az, ByHand = true, Power = _in.PassBullet ? SimMath.Clamp(_in.BulletPower / 100.0, 0, 1) : -1 };
            Passer.SetAct(Act.Throw, 0.42);
        }

        struct ThrowWindow { public double Sep, Lane, Dist, X, Z; }

        /// <summary>How open a receiver is for a throw now: separation at the catch point and how clear the lane is.</summary>
        ThrowWindow Window(Player qb, Player w)
        {
            double sx = qb.B.X, sz = qb.B.Z, spd = Attr.ThrowVelocity(qb.A, AttributeModel.ThrowType.Touch, Ctx(qb));
            double px = w.B.X, pz = w.B.Z;
            for (int k = 0; k < 4; k++) { double d0 = SimMath.Hypot(px - sx, pz - sz), TT = d0 / spd + 0.1; px = w.B.X + w.B.Vx * TT; pz = w.B.Z + w.B.Vz * TT; }
            double sep = 99, lane = 99, ahead = Level(qb).Foresee * SimMath.Hypot(px - sx, pz - sz) / spd;
            double lx = px - sx, lz = pz - sz, ll = lx * lx + lz * lz;
            foreach (var d in Def)
            {
                if (d.B.Down) continue;
                sep = Math.Min(sep, SimMath.Hypot(d.B.X + d.B.Vx * ahead - px, d.B.Z + d.B.Vz * ahead - pz));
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
            if ((Play.Form == "tight" || Play.Form == "te") && !Play.Pitch)   // under center, off the back's path; from the gun and the pistol he is already on it
            {
                // to arm's length of where the back is about to be, no closer (he mustn't stand in the hole)
                double px = rb.X + rb.Vx * 0.2, pz = rb.Z + rb.Vz * 0.2, dx = b.X - px, dz = b.Z - pz, m = SimMath.Hypot(dx, dz);
                if (m > MeshReach) { tx = px + dx / m * MeshReach; tz = Math.Min(pz + dz / m * MeshReach, Los - 1.5); }
            }
            Move.MoveToward(b, tx, tz, 3.0 * Rules.ArcadeRules.SpeedScale, dt, 9);
            b.Face = SimMath.AngleLerp(b.Face, DetMath.Atan2(rb.X - b.X, rb.Z - b.Z), Math.Min(1, dt * 10));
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
            if (best != null && best != Ctrl) { Ctrl = best; DropPress(); LatchStick(); Emit(EvKind.Info, "SWITCH"); }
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
            if (best != null && best != Ctrl) { Ctrl = best; DropPress(); LatchStick(); Emit(EvKind.Info, "SWITCH"); }
        }

        // ================================================================ ball carrier

        /// <summary>How much a man on a block counts when the runner looks for room: he can still reach out.</summary>
        const double BlockedManWeight = 0.35;
        /// <summary>How strongly the back keeps to the called hole until he reaches the line (the room he sees counts for more).</summary>
        public double HolePull = 0.4;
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
            // behind the line on a called run he presses the hole it is blocked for, unless it is shut
            bool press = Play != null && Play.Type == PlayType.Run && Handed && e == Runner && Kick == KickKind.None && b.Z < Los;
            double hole = press ? DetMath.Atan2(RunHole().X - b.X, Los + 1.5 - b.Z) : 0;
            foreach (double h in Headings)
            {
                double hx = DetMath.Sin(h), hz = DetMath.Cos(h) * dir;
                double sc = DetMath.Cos(h) * 1.0;
                if (press) sc += HolePull * DetMath.Cos(h - hole);
                foreach (var o in opp)
                {
                    if (o.B.Down) continue;
                    double rx = o.B.X - b.X, rz = o.B.Z - b.Z, d = SimMath.Hypot(rx, rz);
                    if (d > 12) continue;
                    double along = (rx * hx + rz * hz);
                    if (along < -1) continue;
                    double side = Math.Abs(rx * hz - rz * hx);
                    sc -= DetMath.Exp(-side / 1.6) * (6 / (d + 1.5)) * SimMath.Lerp(0.7, 1.15, SimMath.Clamp(vis, 0, 1)) * (o.Eng != null ? BlockedManWeight : 1);
                }
                double nx = b.X + hx * 4;
                if (Math.Abs(nx) > Field.HalfWidth - 1) sc -= 2.5 * (Math.Abs(nx) - Field.HalfWidth + 1);
                if (sc > bestSc) { bestSc = sc; bh = h; }
            }
            double top = b.Caps.Top * (e.IsAct(Act.Spin) ? 0.82 : 1) * (e.IsAct(Act.Stumble) ? 0.8 : 1);
            double vx = DetMath.Sin(bh) * top, vz = DetMath.Cos(bh) * top * dir;
            if (e.IsAct(Act.Juke))
            {
                double u = 1 - e.ActT / e.ActDur, f = DetMath.Sin(Math.PI * u) * 4.6 * ArcadeRules.SpeedScale * e.ActDir;
                vx += DetMath.Cos(b.Face) * f; vz -= DetMath.Sin(b.Face) * f;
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
                        if (Rng.Next() < SimMath.Clamp((agi - 55) / 90, 0.08, 0.45) * Level(e).Moves)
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
            if (car.SlideT > SlideSeen && !car.SlideLate) { PullOff(e, car, dt); return; }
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
            TryBlock(e, tgt, car.B.X, car.B.Z);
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
    }
}
