using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    public sealed partial class Match
    {
        static double Clampx(double x) => SimMath.Clamp(x, -22, 22);

        void Place(Player p, double x, double z, double face)
        {
            var b = p.B;
            b.X = x; b.Z = z; b.Vx = 0; b.Vz = 0; b.Face = face; b.Down = false; b.Low = false; b.InContact = false; b.Carrying = false;
            b.Pedal = false; b.FaceAt = null; b.Gait = 0;
            Move.RefreshCaps(b);
            Move.ResetForSnap(b);
            p.Route.Clear(); p.Ri = 0; p.End = RouteEnd.Continue; p.BrkT = 0; p.BrkK = 1; p.Wobble = 0; p.JamT = 0; p.SpeedMul = 1;
            p.BlockOn = null; p.Eng = null; p.BlkWin = 0; p.BlkHold = 1; p.Shed = 0; p.BeatenBy = null; p.BeatenAt = -99; p.Beat = null; p.BeatAt = -99;
            p.Stun = 0; p.TackleCd = 0; p.Lunge = false; p.Diving = false; p.LayOut = false; p.Imm = 0; p.MoveCd = 0; p.MovesWon = 0;
            p.WrapBy = null; p.Wrapping = null; p.WrapT = 0; p.WrapDur = 0; p.WrapBreaks = false; p.WrapBehind = false; p.WrapMashed = false; p.WrapStrip = false;
            p.StripT = 0; p.SlideT = -1; p.SlideLate = false; p.DiveT = -1; p.JamBy = null; p.JamKind = 0; p.JamSide = 0; p.JamDur = 0;
            p.SeenVx = 0; p.SeenVz = 0; p.FlightId = -1;
            p.BreakN = 0; p.BreakDa = 0; p.SeenBreakN = 0; p.BeatT = 0; p.BeatAntT = 0; p.BeatVx = 0; p.BeatVz = 0; p.ZoneTgt = null; p.ZoneSwT = -99; p.BiteRolled = false; p.TipT0 = -1; p.SawT0 = -1; p.BiteT = -1; p.LaneDone = false; p.LaneX = 0; p.Walked = false; p.Role = RunRole.Chase;
            p.Act = Act.None; p.ActT = 0;
        }

        /// <summary>Lines both teams up for the called play (setForm7 in the reference game).</summary>
        /// <summary>The quarterback back in his slot after a kick return (a corner stood in for him there).</summary>
        void RestoreQb()
        {
            var q = Off[(int)OffRole.QB]; var spot = Teams[Poss].Offense[(int)OffRole.QB];
            if (q.Spot != spot) { q.Spot = spot; q.B.Athlete = spot.Athlete; }
        }

        /// <summary>The tight end in for the Z receiver, or the receiver back in. A team without a tight end keeps its receiver.</summary>
        void SendZ(bool tightEnd)
        {
            var z = Off[(int)OffRole.Z]; var t = Teams[Poss]; var spot = tightEnd && t.TightEnd != null ? t.TightEnd : t.Offense[(int)OffRole.Z];
            if (z.Spot != spot) { z.Spot = spot; z.B.Athlete = spot.Athlete; }
        }

        /// <summary>The Z man is lined up next to the guard: on a run he blocks the front like a lineman.</summary>
        bool OnTheLine(Player e) => e.ORole == OffRole.Z && Play != null && Playbook.NeedsTe(Play);

        void SetupPlay(OffPlay pl, DefCall call)
        {
            Play = pl; Call = call;
            // after a kickoff return the corner leaves and the quarterback comes back in
            RestoreQb();
            SendZ(Playbook.NeedsTe(pl));
            Kick = KickKind.None; _ret = false; _kicked = false; _held = false; Kicker = null; Returner = null;
            _callFor = null;
            _rbRead = 0;
            _readInit = false; _qbTuck = false; ResetPocket();   // the passer's reads are per play (they were only ever set up on the first pass play)
            StatsReset();
            _blockRng = new SimRandom(Rng.State ^ 0x9E3779B9u);
            _tipRng = new SimRandom(Rng.State ^ 0x5BD1E995u);
            ResetMisjudge();
            ResetExchange();
            PlayT = 0; _planT = 0; _qbRunT = 0; _paFaked = false; _pitchDur = 0; Thrown = false; Handed = false; Scramble = false; PThrow = null; Target = null;
            Flip = Rng.Next() < 0.5 ? -1 : 1;
            if (_humanFlip != 0) Flip = _humanFlip;   // a human's call lines up the way its card is drawn (FLIP mirrors it)
            else if (pl.Fake != FakeKind.None) Flip = 1;   // a fake lines up exactly like the real kick
            _humanFlip = 0;
            _blockBy = null; _blocked = false;
            // ball on the hash nearest the last spot (field center on the first play of a drive)
            Bx = SimMath.Clamp(Bx, -Field.HashHalf, Field.HashHalf);
            if (Down == 1 && Conv == ConvType.None) Bx = 0;
            double L = Los, bx = Bx, s = Flip;
            var fm = Playbook.Form(pl.Form);
            double pXx = Clampx(bx + s * fm.Xx), pXz = L + fm.Xz, pZx = Clampx(bx + s * fm.Zx), pZz = L + fm.Zz, pRx = Clampx(bx + s * fm.RBx), pRz = L + fm.RBz;

            if (pl.Fake != FakeKind.None)
            {
                // Dec 20: a fake punt or field goal: the kick unit's spots, then it plays like any run or pass
                PlaceKickOffense(pl.Fake == FakeKind.Punt ? KickKind.Punt : KickKind.FieldGoal, s);
                pXx = O(OffRole.X).B.X; pXz = O(OffRole.X).B.Z; pZx = O(OffRole.Z).B.X; pZz = O(OffRole.Z).B.Z; pRx = O(OffRole.RB).B.X; pRz = O(OffRole.RB).B.Z;
            }
            else
            {
                Place(O(OffRole.C), bx, L - 0.9, 0);
                Place(O(OffRole.LG), bx + s * 1.15, L - 0.9, 0);
                Place(O(OffRole.RG), bx - s * 1.15, L - 0.9, 0);
                Place(QB, bx, L + fm.QB, 0);
                Place(O(OffRole.RB), pRx, pRz, 0);
                Place(O(OffRole.X), pXx, pXz, 0);
                Place(O(OffRole.Z), pZx, pZz, 0);
                foreach (var p in new[] { O(OffRole.C), O(OffRole.LG), O(OffRole.RG) }) p.SetAct(Act.Stance, 99);
                if (fm.Te) O(OffRole.Z).SetAct(Act.Stance, 99);
            }

            var ctx = new AlignCtx { Bx = bx, L = L, S = s, Xx = pXx, Zx = pZx, Te = fm.Te };
            var recX = new double[Roles.Count]; var recZ = new double[Roles.Count];
            recX[(int)OffRole.X] = pXx; recZ[(int)OffRole.X] = pXz;
            recX[(int)OffRole.Z] = pZx; recZ[(int)OffRole.Z] = pZz;
            recX[(int)OffRole.RB] = pRx; recZ[(int)OffRole.RB] = pRz;
            if (pl.Fake != FakeKind.None) Call = call = DefenseCalls.ForKick(call, pl.Fake);
            AlignDefense(call, ctx, recX, recZ);

            if (pl.Type == PlayType.Pass)
            {
                SetRoute(O(OffRole.X), pl.X, pXx, pXz, bx, s, false); O(OffRole.X).End = pl.EndX;
                SetRoute(O(OffRole.Z), pl.Z, pZx, pZz, bx, s, false); O(OffRole.Z).End = pl.EndZ;
                if (pl.RB != null) SetRoute(O(OffRole.RB), pl.RB, pRx, pRz, bx, s, !fm.RbWide);
                O(OffRole.RB).End = pl.EndRB;
                if (pl.PlayAction) { O(OffRole.RB).Route.Insert(0, (bx + 0.3, L - 3.2)); O(OffRole.RB).Route.Insert(1, (bx + 0.6, L - 0.6)); }   // through the mesh and into the line, selling the run
            }
            else
            {
                // run: the back follows his path, everybody else blocks for it
                double sd = s * pl.Side;
                foreach (var leg in pl.RunPath) O(OffRole.RB).Route.Add((bx + sd * leg.In, L + leg.Fwd));
            }

            SetFront(); ReadBlitz();
            PlanBlocks();   // who has whom, from the play, its direction and the front

            // wobble and release per receiver
            foreach (var r in new[] { O(OffRole.X), O(OffRole.Z), O(OffRole.RB) })
                r.Wobble = Rng.Range(-1, 1) * Attr.RoutePrecision(r.A, Ctx(r)) * 0.5;
            // press coverage jams the release
            for (int i = 0; i < Roles.Count; i++)
            {
                var d = Def[i];
                if (d.Job.Type == JobType.Man && d.Job.Press && pl.Type == PlayType.Pass)
                {
                    SetupJam(Off[(int)d.Job.On], d);
                }
            }

            Ball.Reset(bx, L);
            Ball.Holder = null;
            Ball.X = bx; Ball.Z = L; Ball.Y = 0.25;

            // who the human controls
            _ctrl[0] = _ctrl[1] = null; _latchOn[0] = _latchOn[1] = false;
            if (OffHuman) _ctrl[Poss] = OffStartRole >= 0 && Poss == Human && OffStartRole < Off.Length ? Off[OffStartRole] : QB;
            if (DefHuman) _ctrl[1 - Poss] = D(DefStartRole >= 0 && 1 - Poss == Human ? (DefRole)DefStartRole : DefRole.LB);
            if (DefHuman && pl.Fake == FakeKind.Punt) _ctrl[1 - Poss] = D(DefRole.S);   // as on a real punt: you're back to field it
            // a human on defense gets a beat longer to read the formation, pick his man and check out of the call (audibles).
            // Dec 18: 2.3-3.0 s was too short to find and tap a defender (Chris: "an issue selecting players sometimes").
            _aiSnapT = DefHuman && !OffHuman ? Rng.Range(3.3, 4.1) : Rng.Range(1.4, 2.4);
            SetPhase(Phase.PreSnap);
            Emit(EvKind.Info, pl.Name + " vs " + call.Name);
        }

        /// <summary>
        /// Dec 18: the human defense takes a defender (role index) or, with -1, steps to the next one, between ticks.
        /// The coach cam holds the game offline, so its taps can't wait for a tick; they go on the tape like an audible.
        /// </summary>
        public void HumanPick(int role)
        {
            if (Phase != Phase.PreSnap || !DefHuman || Kick != KickKind.None) return;
            int ks = 1 - Poss;
            InSide(ks, () => { if (role < 0) SwitchDefender(true); else SelectDefender(role); });
        }

        /// <summary>The defense may still check out of its call: before the snap, with a human on defense (Dec 20: on a
        /// punt or field goal too, between the special teams units; not on a kickoff).</summary>
        public bool CanAudible => Phase == Phase.PreSnap && Kick != KickKind.Kickoff && DefHuman && Play != null;

        /// <summary>What the offense shows before the snap: the real kick, or the kick a fake lines up as.</summary>
        public KickKind LooksLike => Kick != KickKind.None ? Kick : Play == null || Phase != Phase.PreSnap ? KickKind.None
            : Play.Fake == FakeKind.Punt ? KickKind.Punt : Play.Fake == FakeKind.FieldGoal ? KickKind.FieldGoal : KickKind.None;

        /// <summary>Dec 20: the offense may check out of its play: before the snap of a normal play (not a kick or a fake),
        /// with a human on offense.</summary>
        public bool CanOffAudible => Phase == Phase.PreSnap && Kick == KickKind.None && OffHuman && Play != null && Play.Fake == FakeKind.None && Drill == null;

        /// <summary>
        /// Dec 20 (Chris: "the ability to audible on offense"): the offense checks into another play at the line.
        /// Everybody lines up again for it (the defense re-aligns to the new formation with the same call); the human
        /// defender keeps his man.
        /// </summary>
        public void OffAudible(string playId)
        {
            if (!CanOffAudible || string.IsNullOrEmpty(playId) || !Playbook.Has(playId) || Playbook.IsFake(playId)) return;
            var pl = Playbook.ById(playId);
            var keep = _ctrl[1 - Poss];
            var call = Call;
            _humanFlip = Playbook.IsFlipped(playId) ? -1 : 1;
            LastOffCall = playId; _lastCallPoss = Poss; _offPick = playId;
            SetupPlay(pl, call);
            if (keep != null && DefHuman) _ctrl[1 - Poss] = keep;
            Emit(EvKind.Info, "OFF AUDIBLE " + pl.Name);
        }

        /// <summary>
        /// Dec 17: the defense's audible. The new call replaces the old one before the snap: every defender re-aligns to
        /// it (press corners re-set their jam), the human keeps the man he had.
        /// </summary>
        public void Audible(string callId)
        {
            if (!CanAudible) return;
            var call = DefenseCalls.ById(callId);
            if (call == null || call == Call) return;
            if (Kick == KickKind.Punt || Kick == KickKind.FieldGoal)
            {
                // Dec 20: on a punt or field goal the audible is between the special teams units (return, block, safe)
                call = DefenseCalls.ForKick(call, Kick == KickKind.Punt ? FakeKind.Punt : FakeKind.FieldGoal);
                if (call == Call) return;
                Call = call; _defPick = call.Id;
                var keepK = _ctrl[1 - Poss];
                PlaceKickDefense(Kick, call, 1);
                if (Kick == KickKind.Punt) Returner = D(DefRole.S);
                _ctrl[1 - Poss] = keepK;
                Emit(EvKind.Info, "AUDIBLE " + call.Name);
                return;
            }
            if (Play.Fake != FakeKind.None) { call = DefenseCalls.ForKick(call, Play.Fake); if (call == Call) return; }
            Call = call; _defPick = call.Id;
            foreach (var w in Off) { w.JamBy = null; w.JamKind = 0; w.JamSide = 0; w.JamDur = 0; w.JamT = 0; }
            var recX = new double[Roles.Count]; var recZ = new double[Roles.Count];
            foreach (var r in Roles.Eligible) { recX[(int)r] = O(r).B.X; recZ[(int)r] = O(r).B.Z; }
            var ctx = new AlignCtx { Bx = Bx, L = Los, S = Flip, Xx = O(OffRole.X).B.X, Zx = O(OffRole.Z).B.X, Te = Playbook.NeedsTe(Play) };
            AlignDefense(call, ctx, recX, recZ);
            ReadBlitz();
            PlanBlocks();
            if (Play.Type == PlayType.Pass)
                for (int i = 0; i < Roles.Count; i++)
                {
                    var d = Def[i];
                    if (d.Job.Type == JobType.Man && d.Job.Press) SetupJam(Off[(int)d.Job.On], d);
                }
            Emit(EvKind.Info, "AUDIBLE " + call.Name);
        }

        /// <summary>
        /// Every defender to his spot for the call. Against a fake punt or field goal the unit stands where it would
        /// for the real kick (Dec 20); the call's jobs are what each man plays after the snap.
        /// </summary>
        void AlignDefense(DefCall call, in AlignCtx ctx, double[] recX, double[] recZ)
        {
            var fake = Play != null ? Play.Fake : FakeKind.None;
            if (fake != FakeKind.None) PlaceKickDefense(fake == FakeKind.Punt ? KickKind.Punt : KickKind.FieldGoal, call, ctx.S);
            for (int i = 0; i < Roles.Count; i++)
            {
                var d = Def[i];
                var job = ctx.Te ? DefenseCalls.AgainstTe(call.Jobs[i]) : call.Jobs[i];
                if (fake == FakeKind.None)
                {
                    var al = DefenseCalls.Align((DefRole)i, job, ctx, recX, recZ, call);
                    Place(d, al.X, al.Z, Math.PI);
                    if (al.Stance) d.SetAct(Act.Stance, 99);
                }
                d.Job = job;
                d.LaneX = DefenseCalls.LaneX(job, ctx);
            }
        }

        /// <summary>Route legs are (inward, forward) offsets from the receiver; RB backfield legs are (outward on the play side, forward).</summary>
        void SetRoute(Player r, Leg[] legs, double px, double pz, double bx, double s, bool backfield)
        {
            r.Route.Clear(); r.Ri = 0;
            if (legs == null) return;
            double inw = Math.Abs(px - bx) < 0.5 ? s : Math.Sign(bx - px);
            foreach (var l in legs)
            {
                double x = backfield ? px + s * l.In : px + inw * l.In;
                // near the goal, routes flatten out inside the end zone instead of running off the back of it
                r.Route.Add((SimMath.Clamp(x, -Field.HalfWidth + 0.6, Field.HalfWidth - 0.6), Math.Min(pz + l.Fwd, 108.3)));
            }
        }

        void TickPreSnap(double dt)
        {
            if (ClockRunning && !Ot.Active && Conv == ConvType.None && !ConvPending && Clock > 0) Clock = Math.Max(0, Clock - dt);   // Dec 19 (Chris): no clock on a conversion try
            // the kicking team on a kickoff is the defense in the match frame
            int ks = 1 - Poss, os = Poss;
            if (Kick == KickKind.Kickoff)
            {
                if (!DefHuman) { if (PhaseT > 1.6) Snap(); }
                else if (_inp[ks].KickGo) { InSide(ks, TakeHumanKick); Snap(); }
                else if (_inp[ks].Snap || PhaseT > SnapLimit) Snap();
                return;
            }
            if (DefHuman && _inp[ks].Switch) InSide(ks, () => SwitchDefender(true));
            if (DefHuman && _inp[ks].Select > 0) InSide(ks, () => SelectDefender(_inp[ks].Select - 1));
            WalkDefenders(ks, dt);
            if (OffHuman)
            {
                if (Kick != KickKind.None && _inp[os].KickGo) { InSide(os, TakeHumanKick); Snap(); }
                else if (Versus && PhaseT < SetTime) _snapEarly |= _inp[os].Snap;
                else if (_inp[os].Snap || _snapEarly || PhaseT > SnapLimit) Snap();
            }
            else if (PhaseT > _aiSnapT) Snap();
        }

        /// <summary>Dec 27: how fast a defender walks before the snap (yards a second: a jog), how close to the line of
        /// scrimmage he may stand (where the down linemen line up), and how close to a teammate.</summary>
        public const double WalkSpeed = 4.5, WalkLine = 1.0, WalkGap = 0.95;
        readonly System.Collections.Generic.List<Body> _walk = new System.Collections.Generic.List<Body>(1);

        /// <summary>A defender may be walked before the snap: a normal play, not a kick or a fake (which must look the same).</summary>
        public bool CanWalk => Phase == Phase.PreSnap && DefHuman && LooksLike == KickKind.None && Play != null;

        /// <summary>
        /// Dec 27 (Chris: "should you be able to move the players before the snap of defense? Just not past the yard
        /// line"): the stick walks the controlled defender anywhere on his side of the ball. He keeps his job in the call
        /// and plays it from where he is left. An audible lines everybody up again.
        /// </summary>
        void WalkDefenders(int side, double dt)
        {
            if (!CanWalk) return;
            var me = _ctrl[side];
            double ix = _inp[side].MoveX, iz = _inp[side].MoveZ, m = SimMath.Hypot(ix, iz);
            bool push = me != null && !me.Offense && IsHuman(me) && m >= 0.15;
            // the push that walked the last man doesn't walk the one just taken
            int prev = _cx; _cx = side;
            if (StickLatched(ix, iz, m)) push = false;
            _cx = prev;
            for (int i = 0; i < Def.Length; i++)
            {
                var d = Def[i]; var b = d.B;
                bool go = push && d == me;
                if (!go && (!d.Walked || b.Speed < 0.01)) continue;
                if (go && !d.Walked) { d.Walked = true; if (d.Act == Act.Stance) d.SetAct(Act.None, 0); }
                double s = go ? WalkSpeed * Math.Min(1, m) / m : 0;
                double x0 = b.X;
                // straight to the push: at a jog he shuffles, he doesn't swing around a turn the way a runner does
                double k = Math.Min(1, dt * 9);
                b.Vx += (ix * s - b.Vx) * k; b.Vz += (iz * s - b.Vz) * k;
                b.FaceAt = Math.PI;   // eyes on the offense
                _walk.Clear(); _walk.Add(b); Move.Integrate(_walk, dt);
                foreach (var o in Def)
                {
                    if (o == d) continue;
                    double dx = b.X - o.B.X, dz = b.Z - o.B.Z, r = SimMath.Hypot(dx, dz);
                    if (r >= WalkGap) continue;
                    if (r < 0.01) { dx = 1; dz = 0; r = 1; }
                    b.X = o.B.X + dx / r * WalkGap; b.Z = o.B.Z + dz / r * WalkGap;
                }
                b.X = SimMath.Clamp(b.X, -Field.HalfWidth + 0.5, Field.HalfWidth - 0.5);
                if (b.Z < Los + WalkLine) { b.Z = Los + WalkLine; if (b.Vz < 0) b.Vz = 0; }
                if (b.Z > 109) { b.Z = 109; if (b.Vz > 0) b.Vz = 0; }
                if (d.Job.Blitz) d.LaneX += b.X - x0;   // he comes from where he was put
            }
        }

        /// <summary>At the snap: the blockers read the front as it stands, and a corner who left his receiver can't jam him.</summary>
        void SettleWalk()
        {
            _latchOn[0] = _latchOn[1] = false;
            bool any = false;
            foreach (var d in Def) if (d.Walked) { any = true; d.B.FaceAt = null; }
            if (!any) return;
            foreach (var w in Off)
                if (w.JamBy != null && w.JamBy.Walked && Dist(w, w.JamBy) > JamReach) { w.JamBy = null; w.JamKind = 0; w.JamT = 0; w.JamDur = 0; }
            PlanBlocks();
        }

        /// <summary>A walked press corner further than this from his receiver at the snap has no hands on him (yards).</summary>
        public const double JamReach = 1.6;

        void Snap()
        {
            SettleWalk();
            SetPhase(Phase.Live);
            _snapEarly = false;
            PlayT = 0;
            ClearPresses();
            foreach (var p in All) if (p.Act == Act.Stance) p.SetAct(Act.None, 0);
            if (Kick != KickKind.None) { KickSnap(); return; }
            // press coverage: hands on at the snap (the receiver's release and the corner's punch run their course)
            foreach (var w in Off) if (w.JamBy != null) { w.SetAct(Act.Jam, w.JamDur, w.JamKind); w.JamBy.SetAct(Act.Jam, w.JamDur + (w.JamKind == 1 ? 0.2 : 0), w.JamKind); }
            Ball.Holder = QB;
            QB.B.Carrying = true;
            if (Play.Fake != FakeKind.None)
            {
                // Dec 20: the fake is on. The holder gets up; a direct snap goes straight to the up-back.
                if (QB.Act == Act.Hold) QB.SetAct(Act.None, 0);
                Emit(EvKind.Big, "IT'S A FAKE!", QB.B.X, QB.B.Z);
                if (Play.DirectSnap) Handoff(O(OffRole.RB));
            }
            if (!Ot.Active) ClockRunning = true;
            // the CPU's read of each defender's reaction lag
            foreach (var d in Def) { d.NoiseX = Rng.Range(-1, 1); d.NoiseZ = Rng.Range(-1, 1); }
            Emit(EvKind.Snap, "HIKE");
        }
    }
}
