using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    public sealed partial class Match
    {
        /// <summary>Tackle reach for a pressed TACKLE: a wrap inside 1.8 yards, a dive out to 4.</summary>
        public const double TackleReach = 4.0, WrapReach = 1.8;
        /// <summary>How hard the pursuit assist bends a human defender's run toward the carrier (0 off, 1 full).</summary>
        public double AssistStrength = 0.4;
        /// <summary>Wrap-up reach for the human's pressed TACKLE (control help High 2.9, Medium 2.6, Low 2.0).</summary>
        double _pitchT0, _pitchDur;
        /// <summary>A pitch is in the air (from the man with the ball to PitchTo): 0..1 progress, or -1.</summary>
        public double PitchU => _pitchDur > 0 && (!Handed || Exchanging) ? SimMath.Clamp((PlayT - _pitchT0) / _pitchDur, 0, 1) : -1;
        public double HumanWrapReach = 2.6;   // the player's wrap-up range (the lunge homes in from here)
        /// <summary>How long an early juke/spin/stiff-arm press waits to fire once it becomes legal (seconds).</summary>
        public double InputBuffer = 0.15;
        /// <summary>
        /// On a throw (and the catch), hand the human defender the man nearest the ball. Dec 20 (Chris): off at every
        /// assist level. He was a DL chasing the QB; the throw handed him a corner, which ran the QB's way with the
        /// stick. You keep the man you chose; SWITCH still takes the one nearest the ball.
        /// </summary>
        public bool AutoSwitchOnThrow = false;
        /// <summary>Dec 17: top speed of a passer who runs with it (scrambles), as a share of his own top speed.</summary>
        public double QbRunScale = 0.9;
        /// <summary>Farthest a pass can be moved off the auto spot (yards).</summary>
        public const double MaxAim = 5.0;

        // per side (see InSide): buffered carrier move (1 juke, 2 spin, 3 stiff arm), hit stick, when TACKLE / swat
        // was last pressed, and the last switch for re-tap cycling
        readonly double[] _bufTs = { -99, -99 }, _bufDirs = new double[2], _pressTs = { -99, -99 }, _swatTs = { -99, -99 }, _swLs = { -99, -99 };
        // receiver catch choice (1 high-point, 2 possession, 3 run after catch) and the defender's PICK, per side, with when they were pressed
        readonly double[] _catchTs = { -99, -99 }, _pickTs = { -99, -99 };
        readonly int[] _catchModes = new int[2];
        readonly int[] _bufMoves = new int[2];
        readonly bool[] _hitSticks = new bool[2];
        // Dec 23: each side's tackle attempt, for its timing. _pressTs above still says when TACKLE was last pressed (it
        // queues the lunge, so the button stays responsive); this one is timed from the first press of a burst
        readonly Contact.TacklePress[] _attempts = new Contact.TacklePress[2];
        readonly Player[][] _swLists = new Player[2][];
        double _bufT { get => _bufTs[CxSide]; set => _bufTs[CxSide] = value; }
        double _bufDir { get => _bufDirs[CxSide]; set => _bufDirs[CxSide] = value; }
        int _bufMove { get => _bufMoves[CxSide]; set => _bufMoves[CxSide] = value; }
        bool _hitStick { get => _hitSticks[CxSide]; set => _hitSticks[CxSide] = value; }
        double _pressT { get => _pressTs[CxSide]; set => _pressTs[CxSide] = value; }
        double _swatT { get => _swatTs[CxSide]; set => _swatTs[CxSide] = value; }
        double _swL { get => _swLs[CxSide]; set => _swLs[CxSide] = value; }
        Player[] _swList { get => _swLists[CxSide]; set => _swLists[CxSide] = value; }

        /// <summary>
        /// Presses belong to the play they were made on. They are stamped with PlayT, which starts over every snap: an old
        /// one looked like it was still to come, so a TACKLE, PICK, STRIP or catch choice from late in one play went off
        /// by itself on the next.
        /// </summary>
        void ClearPresses()
        {
            for (int s = 0; s < 2; s++)
            {
                _bufTs[s] = _pressTs[s] = _swatTs[s] = _swLs[s] = _catchTs[s] = _pickTs[s] = _stripTs[s] = -99;
                _bufMoves[s] = 0; _catchModes[s] = 0; _hitSticks[s] = false; _swLists[s] = null;
                _attempts[s].Clear();
            }
        }

        /// <summary>The human took another man: the press was the old one's.</summary>
        void DropPress()
        {
            _pressT = -99; _attempts[CxSide].Clear();
            // back on a man who is still in the lunge he was sent on: it is still that press
            if (Ctrl != null && Ctrl.Lunge && Ctrl.Press.Live(PlayT)) { _attempts[CxSide] = Ctrl.Press; _pressT = Ctrl.PressT; _hitStick = Ctrl.PressHit; }
        }

        static double Dist(Player a, Player b) => SimMath.Hypot(a.B.X - b.B.X, a.B.Z - b.B.Z);
        static double Dist(Player a, double x, double z) => SimMath.Hypot(a.B.X - x, a.B.Z - z);

        /// <summary>The back was bumped off his path and is already running away from the passer: the ball goes now, not when he is four yards gone.</summary>
        bool GoingBy(Player rb)
        {
            double dx = rb.B.X - Passer.B.X, dz = rb.B.Z - Passer.B.Z;
            return PlayT > 0.3 && dx * dx + dz * dz < 2.2 * 2.2 && dx * rb.B.Vx + dz * rb.B.Vz > 1;
        }

        void TickLive(double dt)
        {
            PlayT += dt;
            if (ClockRunning && !Ot.Active && Conv == Rules.ConvType.None && !ConvPending && Clock > 0) Clock = Math.Max(0, Clock - dt);   // Dec 19 (Chris): no clock on a conversion try

            foreach (var p in All)
            {
                if (p.ActT > 0) { p.ActT -= dt; if (p.ActT <= 0) { if (p.Lunge) EndLunge(p); p.Act = Act.None; } }
                if (p.TackleCd > 0) p.TackleCd -= dt;
                if (p.Imm > 0) p.Imm -= dt;
                if (p.MoveCd > 0) p.MoveCd -= dt;
                if (p.Shed > 0) p.Shed -= dt;
                if (p.B.Down && p.Stun > 0) { p.Stun -= dt; if (p.Stun <= 0 && p != Ball.Holder) { p.B.Down = false; p.Lunge = false; p.Diving = false; p.LayOut = false; } }
            }

            // safety valve: no play runs forever
            if (PlayT > 25) { var hc = Ball.Holder; if (hc != null) EndPlay(hc.Offense ? End.Tackled : End.DefDowned, hc.B.X, hc.B.Z); else EndPlay(End.Incomplete, Ball.X, Ball.Z); return; }
            // a kick play runs its own script until someone fields the ball
            if (Kick != KickKind.None && !_ret) { KickPre(dt); return; }
            for (int s = 0; s < 2 && Phase == Phase.Live; s++) if (SideHuman(s) && !_inp[s].Auto) InSide(s, HumanButtons);
            if (Phase != Phase.Live) return;

            if (PThrow != null && Ball.Holder == Passer)
            {
                PThrow.Delay -= dt; PThrow.Wound += dt;
                if (PThrow.Delay <= 0) ReleasePass();
            }
            ExchangeTick();
            if (Play.Type == PlayType.Run && Play.Chain == null && !Handed && Ball.Holder == Passer)
            {
                var rb = O(OffRole.RB);
                if (Play.Id == "toss" || Play.Pitch)
                {
                    // a real pitch: the QB tosses it underhand and the ball is in the air until the back catches it
                    if (_pitchDur <= 0 && PlayT >= 0.28)
                    {
                        _pitchT0 = PlayT; _pitchDur = SimMath.Clamp(Dist(rb, Passer) / 11.0, 0.25, 0.5);
                        Passer.SetAct(Act.Pitch, 0.4, rb.B.X > Passer.B.X ? 1 : -1);
                        rb.SetAct(Act.Catch, _pitchDur + 0.12);
                    }
                    else if (_pitchDur > 0 && PlayT >= _pitchT0 + _pitchDur) Handoff(rb);
                }
                else if (Play.Id == "draw" ? PlayT > 0.75 : Dist(rb, Passer) < 1.4 || GoingBy(rb) || PlayT > (Play.Form == "tight" ? 0.85 : 1.3)) Handoff(rb);
            }
            if (Ball.Holder == Passer && Play.Type == PlayType.Pass && !Scramble && !Thrown && !Exchanging && Passer.B.Z > Los + 0.3)
            {
                Scramble = true;
                StatRush(Passer);
                Emit(EvKind.Toast, Passer == QB ? "SCRAMBLE!" : "KEEPS IT!");
            }

            // how long the passer has been running with it (out of the pocket, moving), for defenders' pass-to-run read
            if (Ball.Holder == Passer && !Thrown && !Handed && !Scramble && PlayT > 1.0)
            {
                double qs = SimMath.Hypot(Passer.B.Vx, Passer.B.Vz);
                bool running = qs > 3.2 && (Passer.B.Vz > 1.2 || Math.Abs(Passer.B.X - Bx) > 4.5);
                _qbRunT = running ? _qbRunT + dt : Math.Max(0, _qbRunT - dt * 2);
            }
            else if (Ball.Holder != Passer) _qbRunT = 0;

            LeaveBlocks();
            if (PlayT >= _planT) { PlanBlocks(); PlanPursuit(); _planT = PlayT + PlanEvery; }
            var car = Ball.Holder;
            foreach (var p in Off) { if (Reeling(p, dt)) continue; if (IsHuman(p)) InSide(p.TeamIdx, () => HumanMove(p, dt)); else OffenseAI(p, dt); }
            foreach (var d in Def) { if (Reeling(d, dt)) continue; if (IsHuman(d)) InSide(d.TeamIdx, () => HumanMove(d, dt)); else DefenseAI(d, dt); }
            Engagements(dt);
            SlideTick(dt);
            if (Phase != Phase.Live) return;
            DiveTick(dt);
            if (Phase != Phase.Live) return;
            if (Kick != KickKind.None) { EndZoneKneelTick(dt); if (Phase != Phase.Live) return; }
            WrapTick(dt);
            if (Phase != Phase.Live) return;
            foreach (var p in All) Move.UpdateTurbo(p.B, IsHuman(p) ? (Ball.Fl != null && p == Target ? SprintsToBall(p) : _inp[p.TeamIdx & 1].Turbo) : CpuTurbo(p), IsHuman(p), dt);
            if (car != null) car.B.Breakaway = IsBreakaway(car);

            Move.Separate(_bodies);
            Move.Integrate(_bodies, dt);

            BallTick(dt);
            if (Phase != Phase.Live) return;
            // a man with the ball who is on the ground is down, however he got there (nothing else would end the play)
            var dn = Ball.Holder;
            if (dn != null && dn.B.Down) { EndPlay(dn.Offense ? (dn.B.Z <= 0 ? End.Safety : End.Tackled) : End.DefDowned, dn.B.X, dn.B.Z); return; }
            TackleChecks();
            if (Phase != Phase.Live) return;
            BoundaryChecks();
        }

        // ================================================================ human input

        void HumanButtons()
        {
            if (Ctrl == null) return;
            bool offenseSide = Ctrl.Offense;
            if (offenseSide && Ball.Holder == Passer && Ctrl == Passer && !Exchanging)
            {
                if (_in.PassX) ThrowTo(O(OffRole.X));
                else if (_in.PassZ) ThrowTo(O(OffRole.Z));
                else if (_in.PassRB) ThrowTo(O(OffRole.RB));
                else if (_in.ThrowAway) HumanThrowAway();
            }
            if (Ctrl == Ball.Holder)
            {
                // the QB gives himself up; a man wrapped up fights to tear loose with any move button
                if (_in.Slide && CanSlide(Ctrl)) { StartSlide(Ctrl); _bufMove = 0; return; }
                if (_in.Dive && CanDive(Ctrl)) { StartDive(Ctrl); _bufMove = 0; return; }
                if (Ctrl.WrapBy != null) { if (_in.Action || _in.Spin || _in.StiffArm) WrapMash(Ctrl); _bufMove = 0; return; }
                double side = _in.JukeDir != 0 ? _in.JukeDir : _in.MoveX;
                if (_in.Action) { _bufMove = 1; _bufDir = side; _bufT = PlayT; }
                else if (_in.StiffArm) { _bufMove = 3; _bufDir = 0; _bufT = PlayT; }
                else if (_in.Spin) { _bufMove = 2; _bufDir = 0; _bufT = PlayT; }
                // a press that lands a beat early (mid-catch, still on cooldown) fires as soon as it is legal
                if (_bufMove != 0 && PlayT >= _bufT && PlayT - _bufT <= InputBuffer + 1e-9)
                {
                    if (_bufMove == 3 ? DoStiffArm(Ctrl) : DoCarrierMove(Ctrl, _bufMove == 1, _bufDir)) _bufMove = 0;
                }
                else _bufMove = 0;
                return;
            }
            _bufMove = 0;
            // a human receiver before the throw (career, skill positions): the action button calls for the ball
            if (offenseSide && Ctrl != Passer && _in.Action && Ball.Holder == Passer && Play.Type == PlayType.Pass && !Thrown && PThrow == null && !Scramble
                && Kick == KickKind.None && Ctrl.Route.Count > 0 && _callFor == null)
            {
                _callFor = Ctrl;
                Emit(EvKind.Toast, "CALLING FOR IT");
            }
            // a receiver the ball is in the air to picks how he catches it
            if (offenseSide && Ball.Fl != null && _in.Catch > 0) { _catchTs[CxSide] = PlayT; _catchModes[CxSide] = _in.Catch; }
            if (_in.Select > 0 && !offenseSide) SelectDefender(_in.Select - 1);
            else if (_in.Switch) SwitchPlayer();
            bool took = _in.Flick && FlickAct(), tackle = _in.Action && !took;   // both in one tick: the flick decides
            if (_in.Pick && !_in.Flick && Ball.Fl != null && !offenseSide) _pickTs[CxSide] = PlayT;
            // Dec 18 (Chris): DIVE on defense: lay out at the carrier. Get a hand on him and he goes down; miss and
            // you're on the turf, out of the play for a beat
            if (_in.Dive && !offenseSide && Ball.Holder != null && Ball.Holder.Offense != Ctrl.Offense && !Ctrl.B.Down && !Ctrl.Lunge
                && Ctrl.Eng == null && Ctrl.Wrapping == null && Ctrl.TackleCd <= 0 && !(Ball.Holder.SlideT >= 0 && !Ball.Holder.SlideLate))
                StartLunge(Ctrl, Ball.Holder, true, true);
            // the same button with the ball carried: rip at the ball on the next tackle (or as the second man in)
            if (_in.Pick && Ball.Fl == null && Ball.Holder != null && Ball.Holder.Offense != Ctrl.Offense && (!_in.Flick || !took && Dist(Ctrl, Ball.Holder) < FlickStrip))
            {
                _stripTs[CxSide] = PlayT;
                _attempts[CxSide].Press(PlayT, Contact.TacklePress.Button.Strip);
            }
            if (tackle)
            {
                _pressT = PlayT;
                _hitStick = _in.HitStick;
                if (Ball.Fl != null) _swatT = PlayT;   // a swat, not a try at a tackle
                else _attempts[CxSide].Press(PlayT, _in.HitStick ? Contact.TacklePress.Button.HitStick : Contact.TacklePress.Button.Tackle);
            }
            // a pressed tackle stays queued for a second: wrap up close, dive from farther out
            if (_pressT > -1 && PlayT - _pressT <= 1.0 && Ball.Holder != null && Ball.Holder.Offense != Ctrl.Offense && !Ctrl.B.Down && Ctrl.Eng == null && !Ctrl.Lunge
                && Ctrl.Wrapping == null && !(Ball.Holder.SlideT >= 0 && !Ball.Holder.SlideLate))
            {
                double k = Dist(Ctrl, Ball.Holder);
                // wrap up when close; dive only from just outside that, and only at a man running away from him;
                // otherwise the press stays queued until he's in range (no more diving short from 4 yards)
                var tc = Ball.Holder;
                double away = ((tc.B.X - Ctrl.B.X) * tc.B.Vx + (tc.B.Z - Ctrl.B.Z) * tc.B.Vz) / Math.Max(0.1, k);
                if (k < HumanWrapReach) StartLunge(Ctrl, tc, false);
                else if (k < 3.3 && away > 2.5) StartLunge(Ctrl, tc, true);
            }
            if (Ctrl.Lunge && !Ctrl.LayOut) { Ctrl.Press = _attempts[CxSide]; Ctrl.PressT = _pressT; Ctrl.PressHit = _hitStick; }
        }

        /// <summary>How soon after his lunge began a flick down still turns it into a dive (seconds).</summary>
        public const double FlickTurn = 0.3;
        /// <summary>A sideways flick with the runner farther off than this isn't a STRIP (yards): it was meant for a blocker, and would stay live.</summary>
        public const double FlickStrip = 6;

        /// <summary>
        /// Dec 28: a flick off TACKLE. The touch pressed TACKLE at once, so a plain tap is never late; the flick then takes
        /// that press back when it means something else. (Sideways off a block: STRIP, which keeps the press and its timing.) True when the press is gone.
        /// </summary>
        bool FlickAct()
        {
            var c = Ctrl;
            if (_in.Pick && IsBlocked(c)) { DropTackle(c); TryShed(c, _in.JukeDir < 0 ? -1 : 1); return true; }
            if (_in.Dive && !c.Offense && !c.LayOut && c.Eng == null && Ball.Holder != null && Ball.Holder.Offense != c.Offense)
            {
                // the wrap he had just started becomes the dive, from the speed he was running. A wrap that is still going hasn't had
                // its try: any wait on him is from reaching a runner who had just broken a tackle, and it goes with the wrap
                if (c.Lunge && PlayT - c.LungeAt <= FlickTurn + 1e-9) { c.Lunge = false; c.Diving = false; c.TackleCd = 0; c.B.Vx = c.RunVx; c.B.Vz = c.RunVz; }
                if (!c.Lunge) { DropTackle(c); return true; }
            }
            return false;
        }

        /// <summary>TACKLE wasn't what he meant: nothing of that press is left.</summary>
        void DropTackle(Player c) { _pressT = -99; _hitStick = false; _attempts[CxSide].Clear(); c.Press.Clear(); }

        /// <summary>
        /// The human's man. The stick is in the offense frame (the camera sits behind the offense). With the stick
        /// at rest the QB drops back on his own, a ball carrier keeps running upfield, and a target runs to the ball.
        /// </summary>
        void HumanMove(Player e, double dt)
        {
            var b = e.B;
            if (b.Down) { b.Vx *= 0.85; b.Vz *= 0.85; return; }
            if (e.WrapBy != null || e.Wrapping != null || e.SlideT >= 0 || e.DiveT >= 0) return;   // the wrap / the slide / the dive moves him
            if (e.Lunge)
            {
                // the player's lunge homes in on the ball carrier (tackle assist): keep the speed, bend the path
                var tc = Ball.Holder;
                if (tc != null && tc.Offense != e.Offense)
                {
                    double hx = tc.B.X + tc.B.Vx * 0.12 - b.X, hz = tc.B.Z + tc.B.Vz * 0.12 - b.Z, hm = SimMath.Hypot(hx, hz);
                    double sp = SimMath.Hypot(b.Vx, b.Vz);
                    if (hm > 0.05 && sp > 0.1)
                    {
                        double k = Math.Min(1, dt * (e.LayOut ? 3.5 : 9));   // a layout is committed: it bends only a little
                        b.Vx += (hx / hm * sp - b.Vx) * k; b.Vz += (hz / hm * sp - b.Vz) * k;
                        b.Face = DetMath.Atan2(b.Vx, b.Vz);
                    }
                }
                return;
            }
            if (e.Offense && ExchangeAI(e, dt)) return;
            double ix = _in.MoveX, iz = _in.MoveZ, m = SimMath.Hypot(ix, iz);
            bool holding = Ball.Holder == e;
            bool latched = !holding && !e.Offense && StickLatched(ix, iz, m);
            // let go of the stick on defense and he plays his assignment like the CPU would (he never tackles on his own)
            if ((m < 0.15 || latched) && !e.Offense && !holding && Kick == KickKind.None && e.Eng == null && !e.IsAct(Act.Stumble)) { DefenseAI(e, dt); return; }
            // a human receiver before the throw (career, skill positions): with the stick at rest his route runs itself
            if (m < 0.15 && e.Offense && !holding && e != Passer && Kick == KickKind.None && Ball.Holder == Passer && !Thrown && !Handed && PThrow == null) { OffenseAI(e, dt); return; }
            if (e == Passer && holding && m < 0.15 && _passT0 >= 0 && !Scramble && !Thrown && Play.Type == PlayType.Pass) { TrickDrop(e, dt); return; }
            bool inPocket = e == Passer && holding && !Scramble && Play.Type == PlayType.Pass && !Thrown;
            double top = b.Caps.Top;
            if (e.IsAct(Act.Spin)) top *= 0.82;
            if (e.IsAct(Act.StiffArm)) top *= 0.93;
            if (e.IsAct(Act.Stumble)) top *= e.Offense ? 0.8 : 0.5;
            // a passer running with it (dropback, before he throws) carries it like a quarterback, not a back
            if (holding && e == Passer && !Thrown && !Handed && Kick == KickKind.None && Play != null && Play.Type == PlayType.Pass) top *= QbRunScale;
            if (e.Eng != null) top *= 0.3;
            if (e == Passer && holding && Play.Type == PlayType.Run && !Handed) { MeshStep(e, dt); return; }   // the thumb is already pushing for the back: it must not walk the passer off with the ball
            if (Ball.Fl != null && Target == e && e.Offense) { RunToBall(e, top, dt); return; }
            if (m < 0.15)
            {
                if (inPocket)
                {
                    if (Play.PlayAction && PlayT < PaMeshEnd) PlayActionFake(e, dt);
                    else if (Play.PlayAction && PlayT < 1.6) Move.MoveToward(b, Bx - Flip * 6.5, Los - 6.2, 5.4 * Rules.ArcadeRules.SpeedScale, dt);
                    else if (Play.Screen && PlayT < 1.1) Move.MoveToward(b, b.X, Los - 8.5, 4.5 * Rules.ArcadeRules.SpeedScale, dt);
                    else if (PlayT < 1.0) Move.MoveToward(b, b.X, Los - 7.2, 4.5 * Rules.ArcadeRules.SpeedScale, dt);
                    else Move.MoveToward(b, b.X, b.Z, 0, dt);
                    return;
                }
                // a returner in his own end zone stays put with the stick let go (standing there, he takes a knee)
                if (holding && ReturnerInEndZone) { Move.MoveToward(b, b.X, b.Z, 0, dt); return; }
                if (holding) { ix = 0; iz = e.Offense ? 1 : -1; m = 1; }
                else if (Ball.Loose && !_looseIsPass) { Move.MoveToward(b, Ball.X, Ball.Z, top, dt, 10); return; }
                else { Move.MoveToward(b, b.X, b.Z, 0, dt); return; }
            }
            double s = top * Math.Min(1, m) / m;
            double vx = ix * s, vz = iz * s;
            // pursuit assist: steering roughly at the ball carrier bends the run onto a good angle
            var car = Ball.Holder;
            if (car != null && car != e && car.Offense != e.Offense && m > 0.3)
            {
                double k = Dist(e, car);
                if (k < 6)
                {
                    var ip = Contact.ContactMath.InterceptPoint(car.B.X, car.B.Z, car.B.Vx, car.B.Vz, b.X, b.Z, top, 1.2);
                    double ax = ip.X - b.X, az = ip.Z - b.Z, am = SimMath.Hypot(ax, az);
                    if (am > 0.1 && (ax * ix + az * iz) / (am * m) > 0.3)
                    {
                        double w = AssistStrength * SimMath.Clamp((6 - k) / 4, 0, 1);
                        double sp = SimMath.Hypot(vx, vz);
                        double nx = vx / sp * (1 - w) + ax / am * w, nz = vz / sp * (1 - w) + az / am * w, nm = SimMath.Hypot(nx, nz);
                        vx = nx / nm * sp; vz = nz / nm * sp;
                    }
                }
            }
            if (e.IsAct(Act.Juke))
            {
                double u = 1 - e.ActT / e.ActDur, f = DetMath.Sin(Math.PI * u) * 4.6 * Rules.ArcadeRules.SpeedScale * e.ActDir;
                vx += DetMath.Cos(b.Face) * f; vz -= DetMath.Sin(b.Face) * f;
            }
            Move.Drive(b, vx, vz, dt, 9);
        }

        /// <summary>
        /// Stiff arm: the carrier shoots the arm on the side of the nearest tackler (ActDir +1 right, -1 left, in his
        /// own frame) and keeps most of his speed. In a tackle try it counts as CarrierMove.Stiff (strong against an
        /// arm tackle from the side, weak against a dive or a big man squared up).
        /// </summary>
        bool DoStiffArm(Player c)
        {
            if (c.MoveCd > 0 || c.B.Down || c.WrapBy != null || c.SlideT >= 0 || (c == Passer && !Scramble && !Handed && Play.Type == PlayType.Pass && !Thrown)) return false;
            Player near = null; double nd = 1e9;
            foreach (var d in c.Offense ? Def : Off)
            {
                if (d.B.Down) continue;
                double dd = Dist(d, c);
                if (dd < nd) { nd = dd; near = d; }
            }
            int dir = 1;
            if (near != null)
            {
                double rx = near.B.X - c.B.X, rz = near.B.Z - c.B.Z;
                // his right in field terms: (cos face, -sin face), the same frame the juke uses
                dir = rx * DetMath.Cos(c.B.Face) - rz * DetMath.Sin(c.B.Face) >= 0 ? 1 : -1;
            }
            c.SetAct(Act.StiffArm, 0.55, dir);
            c.MoveCd = 0.9;
            return true;
        }

        /// <summary>Juke (or spin) for a ball carrier. dirHint: stick x (or swipe side), picks the juke side. False when not allowed yet.</summary>
        bool DoCarrierMove(Player c, bool juke, double dirHint)
        {
            if (c.MoveCd > 0 || c.B.Down || c.WrapBy != null || c.SlideT >= 0 || (c == Passer && !Scramble && !Handed && Play.Type == PlayType.Pass && !Thrown)) return false;
            if (juke)
            {
                int dir = dirHint > 0.2 ? 1 : dirHint < -0.2 ? -1 : (Rng.Next() < 0.5 ? -1 : 1);
                c.SetAct(Act.Juke, 0.38, dir);
                c.MoveCd = 0.8;
            }
            else
            {
                c.SetAct(Act.Spin, 0.45);
                c.MoveCd = 1.0;
            }
            return true;
        }

        /// <summary>
        /// Switch to the man best placed to make the play: not tied up with a blocker and not already beaten.
        /// Tapping again within a second steps to the next-best man (switchDef in the reference game).
        /// </summary>
        void SwitchPlayer()
        {
            if (Ctrl == null) return;
            var team = Ctrl.Offense ? Off : Def;
            if (Phase == Phase.PreSnap) { SwitchDefender(true); return; }
            var car = Ball.Holder;
            // his team has the ball (a pick, a recovery, a return): SWITCH takes the ball carrier
            if (car != null && car != Ctrl && car.Offense == Ctrl.Offense && car.TeamIdx == Ctrl.TeamIdx && !car.B.Down) { Ctrl = car; DropPress(); return; }
            double rx = car != null ? car.B.X : Ball.Fl != null ? Ball.Fl.Ex : Ball.X;
            double rz = car != null ? car.B.Z : Ball.Fl != null ? Ball.Fl.Ez : Ball.Z;
            var list = new System.Collections.Generic.List<(double k, Player p)>();
            foreach (var d in team)
            {
                if (d.B.Down || d.Lunge || d == Ball.Holder || (d.TeamIdx & 1) != CxSide) continue;
                double k = SimMath.Hypot(d.B.X - rx, d.B.Z - rz);
                if (d.Eng != null) k += 6;
                if (car != null && car.Offense != d.Offense && (car.Offense ? d.B.Z < car.B.Z - 1 : d.B.Z > car.B.Z + 1)) k += 4;
                list.Add((k, d));
            }
            list.Sort((a, b) => a.k.CompareTo(b.k));
            if (list.Count == 0) return;
            Player pick = null;
            if (_swList != null && PlayT - _swL < 1 && _swList.Length > 1)
            {
                int i = Array.IndexOf(_swList, Ctrl);
                pick = _swList[(i + 1) % _swList.Length];
                if (pick == Ctrl || pick.B.Down) pick = null;
            }
            else
            {
                _swList = new Player[list.Count];
                for (int i = 0; i < list.Count; i++) _swList[i] = list[i].p;
            }
            if (pick == null) foreach (var c in list) if (c.p != Ctrl) { pick = c.p; break; }
            _swL = PlayT;
            if (pick != null) { Ctrl = pick; DropPress(); if (!pick.Offense) LatchStick(); }
        }

        // Dec 20: after a live switch on defense the stick is latched: the push that was steering the old man (a DL
        // after the QB) doesn't send the new one (a corner) the same way. He plays the ball like the CPU until the
        // stick is let go or moved clearly off that direction (about 35 degrees). Per side.
        readonly bool[] _latchOn = new bool[2];
        readonly double[] _latchX = new double[2], _latchZ = new double[2];
        const double LatchCos = 0.82;

        void LatchStick()
        {
            double ix = _in.MoveX, iz = _in.MoveZ, m = SimMath.Hypot(ix, iz);
            int s = CxSide;
            _latchOn[s] = (Phase == Phase.Live || CanWalk) && m >= 0.15;   // Dec 27: before the snap too, now that the stick walks him
            if (_latchOn[s]) { _latchX[s] = ix / m; _latchZ[s] = iz / m; }
        }

        bool StickLatched(double ix, double iz, double m)
        {
            int s = CxSide;
            if (!_latchOn[s]) return false;
            if (m < 0.15 || (ix * _latchX[s] + iz * _latchZ[s]) / m < LatchCos) { _latchOn[s] = false; return false; }
            return true;
        }

        /// <summary>The human's stick is latched after a switch (tests).</summary>
        public bool StickLatchedFor(int side) => _latchOn[side & 1];

        /// <summary>Tap a defender to take him (role index). Not a man on the ground or the one already controlled.</summary>
        void SelectDefender(int role)
        {
            if (role < 0 || role >= Def.Length) return;
            var d = Def[role];
            if (d == null || (d.TeamIdx & 1) != CxSide || d == Ctrl || (Phase == Phase.Live && d.B.Down)) return;
            Ctrl = d; DropPress();
            if (!d.Offense) LatchStick();
        }

        /// <summary>Pre-snap: step through the defenders left to right.</summary>
        void SwitchDefender(bool pre)
        {
            if (!DefHuman || Poss == CxSide) return;   // only the defense steps through its men before the snap
            var l = new System.Collections.Generic.List<Player>(Def);
            l.Sort((a, b) => a.B.X.CompareTo(b.B.X));
            int i = l.IndexOf(Ctrl);
            Ctrl = l[(i + 1) % l.Count];
            LatchStick();
        }

        bool CpuTurbo(Player p)
        {
            var car = Ball.Holder;
            if (car == Passer && !p.Offense && RunsWithHisMan(p)) return true;
            if (car == null) return Ball.Fl != null && (p == Target || (!p.Offense && (Dist(p, Ball.Fl.Ex, Ball.Fl.Ez) < 10 || RunsWithDeepBall(p))));
            if (p == car) return !(p == Passer && !Scramble && !Handed);
            // chasing a runner: always sprint once he's past the line (a 14-yard cutoff let breakaways go untouched)
            if (car.Offense != p.Offense) return Kick != KickKind.None || (car != Passer || Scramble || Handed) && (Dist(p, car) < 14 || (car.Offense ? car.B.Z > Los : car.B.Z < Los));
            return false;
        }

        bool IsBreakaway(Player car)
        {
            var opp = car.Offense ? Def : Off;
            foreach (var o in opp)
            {
                if (o.B.Down) continue;
                if (car.Offense ? o.B.Z > car.B.Z - 0.5 : o.B.Z < car.B.Z + 0.5) return false;
            }
            return true;
        }

        void BoundaryChecks()
        {
            var car = Ball.Holder;
            if (car == null) return;
            var b = car.B;
            if (car.Offense)
            {
                if (b.Z >= 100 && Math.Abs(b.X) <= Field.HalfWidth) { EndPlay(End.Touchdown, b.X, b.Z); return; }
                // Dec 17: out of his own end zone (the back line or the sideline) the play is over at once: a
                // touchback on a kick return, a safety otherwise. Before, only the sideline counted and he could
                // run on past the end line toward the stands.
                bool outBack = b.Z < -Field.EndZoneDepth;
                if (Math.Abs(b.X) > Field.HalfWidth || outBack)
                {
                    if (b.Z < 0 && Kick == KickKind.None) { EndPlay(End.Safety, b.X, b.Z); return; }
                    EndPlay(End.OutOfBounds, b.X, b.Z); return;
                }
            }
            else
            {
                if (b.Z <= 0 && Math.Abs(b.X) <= Field.HalfWidth) { EndPlay(End.DefTouchdown, b.X, b.Z); return; }
                // a punt or a pick taken out of the back of his own end zone: touchback
                if (Math.Abs(b.X) > Field.HalfWidth || b.Z > 100 + Field.EndZoneDepth) { EndPlay(End.DefDowned, b.X, b.Z); return; }
            }
        }
    }
}
