using System;
using System.Collections.Generic;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// The kicking game: kickoffs (to start each half and after every score), punts and field goals on 4th down.
    /// A kick play runs its own script until somebody fields the ball (the run-up, the snap to the punter or the
    /// holder, coverage lanes, the return team setting up). Once a returner has it, the normal live play takes over:
    /// the returner runs with the CPU carrier logic (or the player's stick), his teammates block and the coverage
    /// pursues and tackles with the usual tackle model.
    /// Kickoffs are played in the receiving team's frame (the receivers are the offense, attacking +z); punts and
    /// field goals in the kicking team's frame (the punt returner is a defender running back toward z = 0).
    /// </summary>
    public sealed partial class Match
    {
        public KickKind Kick { get; private set; }
        /// <summary>Who kicks (kickoff: the kicking team's safety; punt: the QB; field goal: the back, the QB holds).</summary>
        public Player Kicker { get; private set; }
        /// <summary>Who fields the kick (kickoff: the back; punt: the safety).</summary>
        public Player Returner { get; private set; }
        public double KickLandX { get; private set; }
        public double KickLandZ { get; private set; }
        /// <summary>The ball is off the foot.</summary>
        public bool Kicked => _kicked;
        /// <summary>A field goal is being held for the kick (the holder kneels with the ball on the spot).</summary>
        public bool KickHeld => _held;

        /// <summary>Longest field goal the play menu offers (yards).</summary>
        public const double MaxFieldGoal = 63;
        /// <summary>Half the gap between the uprights: 18 ft 6 in apart.</summary>
        public const double UprightHalf = 3.08;

        bool _ret, _kicked, _fgGood, _fgCalled, _fairCatch, _held, _fielded;
        // Dec 17: a human punt returner calls the fair catch himself (FAIR CATCH while it's in the air); a kick fielded
        // in the end zone is live: run it out, or stand still and he takes a knee (EndZoneKneel)
        bool _fairAsk, _ezCpuKneel;
        double _ezStill;
        /// <summary>The human returner has waved for a fair catch on this punt.</summary>
        public bool FairCatchCalled => _fairAsk;
        /// <summary>How long a returner standing in his end zone waits before he takes a knee (human / CPU), seconds.</summary>
        public const double KneelAfter = 1.2, CpuKneelAfter = 0.6;
        /// <summary>The ball carrier is a kick returner standing in his own end zone (he can still run it out).</summary>
        public bool ReturnerInEndZone => Kick != KickKind.None && _fielded && Ball.Holder != null && Ball.Holder == Returner && InOwnEndZone(Ball.Holder);
        /// <summary>0..1 toward the automatic knee while he stands still in the end zone.</summary>
        public double KneelProgress => ReturnerInEndZone ? SimMath.Clamp(_ezStill / KneelAfter, 0, 1) : 0;
        bool InOwnEndZone(Player c) => c.Offense ? c.B.Z < 0 : c.B.Z > 100;
        double _kPow = -1, _kAim;   // the human's kick: power 0..1 (-1 = automatic) and aim in degrees

        /// <summary>The human's side is kicking this play (kickoff: the kicking team is the defense in the match frame).</summary>
        public bool HumanKicks => Human >= 0 && Kick != KickKind.None && (Kick == KickKind.Kickoff ? HumanOnDefense : HumanOnOffense);
        /// <summary>Most a kick can be aimed off its default line (degrees).</summary>
        public double MaxKickAim => Kick == KickKind.FieldGoal ? 12 : 22;
        /// <summary>Power past this is over-swung: longer, but sprays.</summary>
        public const double KickSweetMax = 0.92;

        void TakeHumanKick()
        {
            _kPow = SimMath.Clamp(_in.KickPower, 0, 1);
            _kAim = SimMath.Clamp(_in.KickAim, -MaxKickAim, MaxKickAim);
        }

        static double OverSwing(double p) => Math.Max(0, (p - KickSweetMax) / (1 - KickSweetMax));
        static double Tan(double deg) => Math.Tan(deg * Math.PI / 180);
        double KickoffDist(double p) => SimMath.Lerp(14, 72, p);
        double PuntDist(double p) => SimMath.Lerp(24, 54, p);
        /// <summary>Longest field goal this power carries (yards).</summary>
        public static double FieldGoalRange(double p) => 30 + 38 * p;

        /// <summary>
        /// Where a human kick with this power and aim would come down with no error (the aim preview).
        /// Kickoff and punt: the landing spot. Field goal: where it crosses the goal line plane (z = 110), and whether it carries.
        /// </summary>
        public (double X, double Z, bool Carries) PredictKick(double power, double aimDeg)
        {
            double p = SimMath.Clamp(power, 0, 1), a = SimMath.Clamp(aimDeg, -MaxKickAim, MaxKickAim);
            switch (Kick)
            {
                case KickKind.Kickoff:
                {
                    double d = KickoffDist(p);
                    return (SimMath.Clamp(Ball.X + Tan(a) * d, -Field.HalfWidth + 1, Field.HalfWidth - 1), Los - d, true);
                }
                case KickKind.Punt:
                {
                    double d = PuntDist(p);
                    return (SimMath.Clamp(Bx + Tan(a) * d, -Field.HalfWidth + 1, Field.HalfWidth - 1), Math.Min(Los - 13 + d, 108), true);
                }
                case KickKind.FieldGoal:
                {
                    double sz = Los - 7, toPosts = 110 - sz;
                    // aim 0 points at the middle of the uprights from wherever the ball is spotted
                    double ang = Math.Atan2(-Bx, toPosts) + a * Math.PI / 180;
                    return (Bx + Math.Tan(ang) * toPosts, 110, FieldGoalRange(p) >= ArcadeRules.FieldGoalDistance(Los));
                }
            }
            return (Ball.X, Ball.Z, false);
        }
        /// <summary>The field goal aim that sends the ball straight up the field from where it's spotted (degrees; 0 aims at the
        /// middle of the posts). A person's kick starts here (Chris, Dec 25): from a hash it has to be lined up.</summary>
        public double StraightKickAim => Kick == KickKind.FieldGoal ? Math.Atan2(Bx, 110 - (Los - 7)) * 180 / Math.PI : 0;
        double _kickAt = -1;
        string _fgText;

        // Dec 20: blocked kicks. At the snap a roll (by the unit: block, return, safe) picks the man who comes free;
        // he gets to the kick point and the ball comes off his hands only if he's really there when it's kicked.
        Player _blockBy;
        bool _blocked;
        /// <summary>This punt or field goal was blocked (the ball is loose, anybody's).</summary>
        public bool Blocked => _blocked;
        /// <summary>The man coming free to block this kick (null when nobody is).</summary>
        public Player BlockBy => _blockBy;
        StMode KickMode => Call != null && Call.Kick != FakeKind.None ? Call.St : StMode.Return;

        /// <summary>The block roll at the snap: how often the unit gets a man free (the geometry still has to work).</summary>
        void RollBlock()
        {
            var mode = KickMode;
            double odds = Kick == KickKind.Punt ? (mode == StMode.Block ? 0.16 : mode == StMode.Return ? 0.025 : 0)
                                                : (mode == StMode.Block ? 0.15 : mode == StMode.Return ? 0.035 : 0);
            double r = Rng.Next();
            _blockBy = null;
            if (r >= odds) return;
            bool left = r < odds * 0.5;
            if (Kick == KickKind.Punt) _blockBy = mode == StMode.Block ? D(left ? DefRole.OLBL : DefRole.LB) : D(DefRole.OLBL);
            else _blockBy = D(left ? DefRole.CBX : DefRole.CBZ);
            // he times the snap: already moving when the ball is
            _blockBy.B.Vz = -4.5;
        }

        /// <summary>The free man's path: around the edge of the protection, then at the spot the ball comes off the foot.</summary>
        void BlockerRun(Player d, double tx, double tz, double dt)
        {
            var b = d.B;
            double side = Math.Sign(b.X - Bx); if (side == 0) side = 1;
            double edgeZ = Los - (Kick == KickKind.Punt ? 2.6 : 2.0);
            // until he's through the line he aims past the edge of the protection (a far point: no easing up), then at the ball
            if (b.Z > edgeZ) Move.MoveToward(b, Bx + side * (Kick == KickKind.Punt ? 3.2 : 3.0), Los - 7, b.Caps.Top * 1.1, dt, 9);
            else Move.MoveToward(b, tx, tz - 2, b.Caps.Top * 1.1, dt, 9);
        }

        /// <summary>The kick comes off the blocker's hands: a live ball, anybody's.</summary>
        void BlockKick(double x, double z)
        {
            _kicked = true; _blocked = true; _ret = true; _held = false;
            QB.B.Carrying = false;
            Ball.Holder = null; Ball.Fl = null;
            Ball.Loose = true; _looseIsPass = false; Ball.LooseT = 0; _fumOff = true; _fumZ = z;
            Ball.X = x; Ball.Z = z; Ball.Y = 1.1;
            Ball.Vx = Rng.Range(-3, 3); Ball.Vy = Rng.Range(2.5, 5); Ball.Vz = Kick == KickKind.Punt ? -Rng.Range(3, 8) : Rng.Range(-6, 2);
            _blockBy.SetAct(Act.Dive, 0.5);
            foreach (var p in All) p.B.FaceAt = null;
            Emit(EvKind.Big, Kick == KickKind.Punt ? "PUNT BLOCKED!" : "KICK BLOCKED!", x, z);
            Emit(EvKind.Kick, "BLOCKED", x, z);
        }

        /// <summary>4th down and not a try: the offense may punt (not from inside the other team's 25).</summary>
        public bool CanPunt => Phase == Phase.PlayCall && PuntAllowed;
        /// <summary>4th down and in range: the offense may try a field goal.</summary>
        public bool CanFieldGoal => Phase == Phase.PlayCall && FieldGoalAllowed;
        bool PuntAllowed => ArcadeRules.Kicking && Down == 4 && Conv == ConvType.None && !ConvPending && Los <= 75;
        bool FieldGoalAllowed => ArcadeRules.Kicking && Down == 4 && Conv == ConvType.None && !ConvPending && ArcadeRules.FieldGoalDistance(Los) <= MaxFieldGoal;

        // ================================================================ setup

        /// <summary>A kickoff to <paramref name="receiver"/>, kicked from <paramref name="from"/> in the receiving team's frame.</summary>
        void StartKickoff(int receiver, double from)
        {
            Poss = receiver;
            Conv = ConvType.None;
            ConvPending = false;
            Down = 1;
            Los = from;
            FirstDown = 100;
            _offPick = null; _defPick = null;
            LoadUnits();
            // Dec 17: the quarterback doesn't play on the kick return team; a corner takes his spot (LoadUnits puts him back)
            var cb = Teams[Poss].Defense[(int)DefRole.CBX];
            if (cb != null) { var q = Off[(int)OffRole.QB]; q.Spot = cb; q.B.Athlete = cb.Athlete; }
            Bx = 0;
            SetupKick(Kicks.Kickoff, KickKind.Kickoff);
        }

        /// <summary>The CPU offense's call on 4th down: kick the field goal in range, punt from its own side of the field,
        /// go for it when it's short, when it's late and they have to, or when they can't punt.</summary>
        string CpuFourthDown()
        {
            var k = FourthKickPlan();
            if (k == null) return null;
            // Dec 20: now and then the CPU fakes it (more often when it's short and the defense might sell out to block)
            double togo = FirstDown - Los;
            double odds = k == "punt" ? (togo <= 3 && Los >= 35 ? 0.07 : 0.025) : (togo <= 3 ? 0.06 : 0.025);
            double r = Rng.Next();
            if (r < odds)
            {
                bool run = r < odds * 0.5;
                return k == "punt" ? (run ? "fakepuntrun" : "fakepuntpass") : (run ? "fakefgrun" : "fakefgpass");
            }
            return k;
        }

        /// <summary>What the CPU offense's book does on this 4th down (no fakes, no random numbers): "punt", "fg" or
        /// null to go for it. The defense's play caller reads it too.</summary>
        string FourthKickPlan()
        {
            if (!ArcadeRules.Kicking || Down != 4 || Conv != ConvType.None || ConvPending) return null;
            double togo = FirstDown - Los;
            int lead = Score[Poss] - Score[1 - Poss];
            bool late = (Half == 2 && Clock < 45) || Ot.Active;
            double fg = ArcadeRules.FieldGoalDistance(Los);
            if (fg <= 55)
            {
                // a field goal that doesn't help late (down by more than 3) is no use: go for it
                if (late && lead < -3) return null;
                if (togo <= 1.5 && Los >= 90 && !late) return null;
                return "fg";
            }
            if (late && lead <= 0) return null;
            if (Los < 62 && togo > 2.5) return "punt";
            if (Los < 45) return "punt";
            return null;
        }

        void SetupKick(OffPlay pl, KickKind k)
        {
            if (k != KickKind.Kickoff) RestoreQb();
            Play = pl;
            Call = _defPick != null ? DefenseCalls.ById(_defPick) : DefenseCalls.Calls[0];
            // Dec 20: the special teams unit the defense sent out (a normal call gets the plain return / rush unit)
            if (k == KickKind.Punt) Call = DefenseCalls.ForKick(Call, FakeKind.Punt);
            else if (k == KickKind.FieldGoal) Call = DefenseCalls.ForKick(Call, FakeKind.FieldGoal);
            _blockBy = null; _blocked = false;
            Kick = k;
            PlayT = 0; _qbRunT = 0; _paFaked = false; _pitchDur = 0; Thrown = false; Handed = false; Scramble = false; PThrow = null; Target = null;
            _readInit = false; _rbRead = 0; _qbTuck = false; ResetPocket();
            _ret = false; _kicked = false; _fgGood = false; _fgCalled = false; _fairCatch = false; _held = false; _fielded = false; _kickAt = -1; _fgText = null;
            _fairAsk = false; _ezCpuKneel = false; _ezStill = 0;
            _kPow = -1; _kAim = 0;
            Kicker = null; Returner = null;
            Flip = 1;
            Bx = SimMath.Clamp(Bx, -Field.HashHalf, Field.HashHalf);
            double L = Los, bx = Bx;
            const double Up = 0, Back = Math.PI;   // facing +z / facing -z

            switch (k)
            {
                case KickKind.Kickoff:
                {
                    // receiving team (offense) deep, kicking team (defense) lined up 5 yards behind the tee
                    bx = Bx = 0;
                    Kicker = D(DefRole.S);
                    Place(Kicker, -1.4, L + 7.5, Back);
                    double[] lanes = { -20, -13, -6.5, 6.5, 13, 20 };
                    int li = 0;
                    foreach (var d in Def) if (d != Kicker) Place(d, lanes[li++], L + 5.5, Back);
                    Returner = O(OffRole.RB);
                    double deep = L - 61;
                    Place(Returner, 0, deep, Up);
                    Place(QB, 0, deep + 11, Up);
                    Place(O(OffRole.C), 0, L - 22, Up);
                    Place(O(OffRole.LG), -9, L - 21, Up);
                    Place(O(OffRole.RG), 9, L - 21, Up);
                    Place(O(OffRole.X), -16, L - 14, Up);
                    Place(O(OffRole.Z), 16, L - 14, Up);
                    Ball.Reset(0, L);
                    Ball.Y = 0.3; Ball.RotX = -1.35;   // standing on the tee
                    break;
                }
                case KickKind.Punt:
                {
                    Kicker = QB;
                    Returner = D(DefRole.S);
                    PlaceKickOffense(k, 1);
                    PlaceKickDefense(k, Call, 1);
                    Ball.Reset(bx, L);
                    Ball.X = bx; Ball.Z = L; Ball.Y = 0.25;
                    break;
                }
                default:
                {
                    // field goal: snapper and guards, two wings, the QB holds 7 yards back, the back kicks
                    Kicker = O(OffRole.RB);
                    PlaceKickOffense(k, 1);
                    PlaceKickDefense(k, Call, 1);
                    Ball.Reset(bx, L);
                    Ball.X = bx; Ball.Z = L; Ball.Y = 0.25;
                    break;
                }
            }

            // who the human has: the returner when receiving, a cover man when kicking off or punting
            _ctrl[0] = _ctrl[1] = null; _latchOn[0] = _latchOn[1] = false;   // no stick latch left over from the last play
            if (OffHuman) _ctrl[Poss] = k == KickKind.Kickoff ? Returner : k == KickKind.Punt ? O(OffRole.X) : QB;
            if (DefHuman) _ctrl[1 - Poss] = k == KickKind.Punt ? Returner : D(DefRole.LB);
            // Dec 20: a human on defense gets the same beat as on a normal play to read it and check into a block or safe call
            _aiSnapT = k != KickKind.Kickoff && DefHuman && !OffHuman ? Rng.Range(3.3, 4.1) : Rng.Range(1.0, 1.6);
            SetPhase(Phase.PreSnap);
            Emit(EvKind.Info, pl.Name);
        }

        /// <summary>
        /// The punt or field goal unit's spots (s mirrors it: a fake run to the other side). The real kick and its
        /// fakes use the same spots, so the defense can't tell them apart.
        /// </summary>
        void PlaceKickOffense(KickKind k, double s)
        {
            double L = Los, bx = Bx;
            const double Up = 0;
            if (k == KickKind.Punt)
            {
                Place(O(OffRole.C), bx, L - 0.9, Up);
                Place(O(OffRole.LG), bx - s * 1.5, L - 0.9, Up);
                Place(O(OffRole.RG), bx + s * 1.5, L - 0.9, Up);
                Place(O(OffRole.RB), bx + s * 0.7, L - 6, Up);
                Place(QB, bx, L - 13, Up);
                Place(O(OffRole.X), Clampx(bx - s * 19), L - 0.9, Up);
                Place(O(OffRole.Z), Clampx(bx + s * 19), L - 0.9, Up);
            }
            else
            {
                double hz = L - 7;
                Place(O(OffRole.C), bx, L - 0.9, Up);
                Place(O(OffRole.LG), bx - s * 1.2, L - 0.9, Up);
                Place(O(OffRole.RG), bx + s * 1.2, L - 0.9, Up);
                Place(O(OffRole.X), bx - s * 2.5, L - 1.3, Up);
                Place(O(OffRole.Z), bx + s * 2.5, L - 1.3, Up);
                Place(QB, bx + s * 0.6, hz - 0.1, Up);
                double kx = bx - s * 2.0, kz = hz - 2.6;
                Place(O(OffRole.RB), kx, kz, Math.Atan2(bx - kx, hz - kz));
                QB.SetAct(Act.Hold, 99);
            }
            foreach (var p in new[] { O(OffRole.C), O(OffRole.LG), O(OffRole.RG) }) p.SetAct(Act.Stance, 99);
        }

        /// <summary>
        /// Dec 20: the return / block / safe unit's spots. Block walks the backers up and pinches the corners in off
        /// the gunners (they're released free); safe backs the backers off over the up-back and keeps the corners on
        /// the gunners; the field goal safe unit stands up three men in zones behind a three-man rush.
        /// </summary>
        void PlaceKickDefense(KickKind k, DefCall call, double s)
        {
            double L = Los, bx = Bx;
            const double Back = Math.PI;
            var mode = call != null ? call.St : StMode.Return;
            var stance = new List<DefRole> { DefRole.DL, DefRole.DT2 };
            if (k == KickKind.Punt)
            {
                Place(D(DefRole.DL), bx - s * 0.8, L + 0.9, Back);
                Place(D(DefRole.DT2), bx + s * 0.8, L + 0.9, Back);
                Place(D(DefRole.S), bx * 0.5, Math.Min(L + 40, 104), Back);
                switch (mode)
                {
                    case StMode.Block:
                        Place(D(DefRole.OLBL), bx - s * 2.6, L + 1.0, Back);
                        Place(D(DefRole.LB), bx + s * 2.6, L + 1.0, Back);
                        Place(D(DefRole.CBX), bx - s * 5.4, L + 1.2, Back);
                        Place(D(DefRole.CBZ), bx + s * 5.4, L + 1.2, Back);
                        stance.Add(DefRole.OLBL); stance.Add(DefRole.LB);
                        break;
                    case StMode.Safe:
                        Place(D(DefRole.OLBL), bx + s * 1.2, L + 4.5, Back);
                        Place(D(DefRole.LB), bx - s * 0.8, L + 6.0, Back);
                        Place(D(DefRole.CBX), Clampx(bx - s * 18.6), L + 1.4, Back);
                        Place(D(DefRole.CBZ), Clampx(bx + s * 18.6), L + 1.4, Back);
                        break;
                    default:
                        Place(D(DefRole.OLBL), bx - s * 3.2, L + 1.2, Back);
                        Place(D(DefRole.LB), bx + s * 3.4, L + 3.5, Back);
                        Place(D(DefRole.CBX), Clampx(bx - s * 18), L + 1.6, Back);
                        Place(D(DefRole.CBZ), Clampx(bx + s * 18), L + 1.6, Back);
                        break;
                }
            }
            else
            {
                Place(D(DefRole.DL), bx - s * 0.6, L + 0.9, Back);
                Place(D(DefRole.DT2), bx + s * 0.6, L + 0.9, Back);
                switch (mode)
                {
                    case StMode.Safe:
                        Place(D(DefRole.LB), bx + s * 2.0, L + 1.0, Back);
                        Place(D(DefRole.OLBL), bx - s * 3.0, L + 4.0, Back);
                        Place(D(DefRole.CBX), bx - s * 5.5, L + 3.5, Back);
                        Place(D(DefRole.CBZ), bx + s * 5.5, L + 3.5, Back);
                        Place(D(DefRole.S), bx, L + 11, Back);
                        stance.Add(DefRole.LB);
                        break;
                    default:
                        bool blk = mode == StMode.Block;
                        Place(D(DefRole.OLBL), bx - s * 2.0, L + 1.0, Back);
                        Place(D(DefRole.LB), bx + s * 2.0, L + 1.0, Back);
                        Place(D(DefRole.CBX), bx - s * (blk ? 4.7 : 4.2), L + (blk ? 1.0 : 1.2), Back);
                        Place(D(DefRole.CBZ), bx + s * (blk ? 4.7 : 4.2), L + (blk ? 1.0 : 1.2), Back);
                        Place(D(DefRole.S), bx, L + 9, Back);
                        stance.Add(DefRole.OLBL); stance.Add(DefRole.LB);
                        if (blk) { stance.Add(DefRole.CBX); stance.Add(DefRole.CBZ); }
                        break;
                }
            }
            foreach (var r in stance) D(r).SetAct(Act.Stance, 99);
        }

        // ================================================================ the snap and the kick

        void KickSnap()
        {
            PlayT = 0;
            Thrown = true; Handed = true;   // no pocket and no handoff: the passing and run logic stays out of it
            switch (Kick)
            {
                case KickKind.Kickoff:
                    ClockRunning = false;   // the clock starts when the returner touches it
                    Emit(EvKind.Snap, "KICKOFF");
                    break;
                case KickKind.Punt:
                    if (!Ot.Active) ClockRunning = true;
                    RollBlock();
                    SnapTo(QB, QB.B.X, QB.B.Z, 0.62);
                    Emit(EvKind.Snap, "HIKE");
                    break;
                default:
                    if (!Ot.Active) ClockRunning = true;
                    RollBlock();
                    SnapTo(QB, Bx, Los - 7, 0.42);
                    Emit(EvKind.Snap, "HIKE");
                    break;
            }
        }

        /// <summary>The long snap: a low, quick flight from the center's hands to the punter's (or the holder's).</summary>
        void SnapTo(Player to, double x, double z, double T)
        {
            var c = O(OffRole.C);
            Ball.Holder = null;
            Ball.Fl = new Flight
            {
                Sx = c.B.X, Sz = c.B.Z + 0.5, Sy = 0.35, Ex = x, Ez = z + 0.4, Ix = x, Iz = z + 0.4, T = T, t = 0, H = 0.2,
                Tgt = to, T0 = PlayT, Type = AttributeModel.ThrowType.Bullet, Snap = true
            };
        }

        /// <summary>Before anyone fields the kick: the scripted part of a kick play.</summary>
        void KickPre(double dt)
        {
            if (_kicked || Kick != KickKind.FieldGoal) for (int s = 0; s < 2 && Phase == Phase.Live; s++) if (SideHuman(s) && !_inp[s].Auto) InSide(s, HumanKickButtons);
            switch (Kick)
            {
                case KickKind.Kickoff: KickoffPre(dt); break;
                case KickKind.Punt: PuntPre(dt); break;
                default: FieldGoalPre(dt); break;
            }
            if (Phase != Phase.Live || _ret) return;
            foreach (var p in All) Move.UpdateTurbo(p.B, _kicked && p != Kicker, false, dt);
            Move.Separate(_bodies);
            Move.Integrate(_bodies, dt);
            BallTick(dt);
        }

        /// <summary>
        /// Once the ball is in the air: the cover team's human can SWITCH (or tap a man) and steer his man; the punt
        /// returner's human can wave for the fair catch. Dec 25 (Chris): the punt return team can SWITCH too, from the
        /// snap on; before, the button did nothing until somebody fielded the ball.
        /// </summary>
        void HumanKickButtons()
        {
            if (Ctrl == null) return;
            if (Kick == KickKind.Punt && !Ctrl.Offense)
            {
                if (_kicked && Ctrl == Returner && _in.Catch == 2 && !_fairAsk) { _fairAsk = true; Emit(EvKind.Toast, "FAIR CATCH CALL", Ctrl.B.X, Ctrl.B.Z); }
                else if (_in.Select > 0) SelectDefender(_in.Select - 1);
                else if (_in.Switch) SwitchPlayer();
                return;
            }
            if (Kick == KickKind.Kickoff && Ctrl.Offense)
            {
                // the kickoff return team, the same way
                var was = Ctrl;
                if (_in.Switch) SwitchPlayer();
                if (Ctrl != was) LatchStick();
                return;
            }
            if (!_kicked) return;
            bool covering = Kick == KickKind.Kickoff ? !Ctrl.Offense : Kick == KickKind.Punt && Ctrl.Offense;
            if (!covering) return;
            if (_in.Select > 0 && !Ctrl.Offense) SelectDefender(_in.Select - 1);
            else if (_in.Switch) SwitchPlayer();
        }

        /// <summary>The human is steering this cover man (stick pushed); let go and he runs his lane again.</summary>
        bool Steering(Player p) => _kicked && IsHuman(p) && p != Returner && SimMath.Hypot(_inp[p.TeamIdx & 1].MoveX, _inp[p.TeamIdx & 1].MoveZ) >= 0.15;

        /// <summary>
        /// Dec 25: a man of the return team the human switched to is his to steer while the kick is in the air (a stick
        /// still held from the last man doesn't count). False: he sets up the return on his own.
        /// </summary>
        bool SteerReturnMan(Player p, double dt)
        {
            if (!_kicked || !IsHuman(p) || p == Returner) return false;
            bool latched = false;   // looked at with the stick at rest too: letting go is what clears it
            InSide(p.TeamIdx, () => latched = StickLatched(_in.MoveX, _in.MoveZ, SimMath.Hypot(_in.MoveX, _in.MoveZ)));
            if (latched || !Steering(p)) return false;
            p.B.FaceAt = null;
            InSide(p.TeamIdx, () => HumanMove(p, dt));
            return true;
        }

        /// <summary>Move toward a spot while facing a fixed direction (a blocker giving ground, a returner settling under it).</summary>
        void MoveFacing(Player p, double x, double z, double sp, double face, double dt)
        {
            Move.MoveToward(p.B, x, z, sp, dt, 8);
            p.B.FaceAt = face;
        }

        void KickoffPre(double dt)
        {
            double K = Los;
            if (!_kicked)
            {
                // the run-up: the kicker approaches the tee from his left; the coverage walks up so they reach the line as he kicks
                var kb = Kicker.B;
                double tx = Bx - 0.35, tz = K + 0.5;
                Move.MoveToward(kb, tx, tz, 6.6, dt, 9);
                foreach (var d in Def) if (d != Kicker) Move.MoveToward(d.B, d.B.X, K + 1.0, 4.6, dt, 6);
                foreach (var o in Off) Move.MoveToward(o.B, o.B.X, o.B.Z, 0, dt);
                if (_kickAt < 0 && (SimMath.Hypot(kb.X - tx, kb.Z - tz) < 0.8 || PlayT > 1.7)) { Kicker.SetAct(Act.Kick, 0.6); _kickAt = PlayT + 0.34; }
                if (_kickAt >= 0 && PlayT >= _kickAt) BootKickoff();
                return;
            }
            double lx = KickLandX, lz = KickLandZ;
            // coverage: sprint down the lanes, squeezing toward where it's coming down; the kicker hangs back as the safety
            foreach (var d in Def)
            {
                var b = d.B;
                if (Steering(d)) { InSide(d.TeamIdx, () => HumanMove(d, dt)); continue; }
                if (d == Kicker) { Move.MoveToward(b, lx * 0.3, Math.Max(lz + 22, K - 28), b.Caps.Top * 0.75, dt); continue; }
                double prog = SimMath.Clamp((K - b.Z) / Math.Max(1, K - lz), 0, 1);
                double cx = b.X + (lx - b.X) * (0.12 + 0.55 * prog);
                Move.MoveToward(b, cx, lz + 3, b.Caps.Top, dt, 8);
            }
            // return team: the returner settles under it, the up-back in front of him, the front line drops back and turns to block
            foreach (var o in Off)
            {
                var b = o.B;
                if (o == Returner) { MoveFacing(o, lx, lz, b.Caps.Top * 0.95, 0, dt); continue; }
                if (SteerReturnMan(o, dt)) continue;
                if (o == QB) { MoveFacing(o, lx * 0.6, lz + 6, 6.5, 0, dt); continue; }
                double wz = lz + (o.Slot <= (int)OffRole.RG ? 17 : 12);
                MoveFacing(o, b.X * 0.97, wz, 6.2, 0, dt);
            }
        }

        void BootKickoff()
        {
            _kicked = true;
            double K = Los;
            double T;
            if (_kPow >= 0)
            {
                var (px, pz, _) = PredictKick(_kPow, _kAim);
                double ov = OverSwing(_kPow), e = 1.5 + ov * 7;
                KickLandX = SimMath.Clamp(px + Rng.Range(-1, 1) * e, -Field.HalfWidth + 1, Field.HalfWidth - 1);
                KickLandZ = pz + Rng.Range(-1, 1) * (1.5 + ov * 4);
                T = SimMath.Lerp(1.5, 4.3, _kPow) + Rng.Range(-0.1, 0.1);
                if (_kPow < 0.3) Emit(EvKind.Toast, "ONSIDE KICK!", Ball.X, Ball.Z);
            }
            else
            {
                KickLandX = Rng.Range(-9, 9);
                KickLandZ = K - Rng.Range(57, 71);
                T = Rng.Range(3.7, 4.3);
            }
            Ball.Holder = null;
            Ball.Fl = new Flight
            {
                Sx = Ball.X, Sz = Ball.Z, Sy = 0.3, Ex = KickLandX, Ez = KickLandZ, Ix = KickLandX, Iz = KickLandZ, T = T, t = 0,
                H = ContactMath.ArcHeight(T), Tgt = Returner, T0 = PlayT, Type = AttributeModel.ThrowType.Lob, Kick = true
            };
            Emit(EvKind.Kick, "KICKOFF", Ball.X, Ball.Z);
        }

        void PuntPre(double dt)
        {
            double L = Los;
            if (!_kicked)
            {
                // protection holds its ground, the rush comes, the gunners release and the return men jam them
                foreach (var o in new[] { O(OffRole.C), O(OffRole.LG), O(OffRole.RG), O(OffRole.RB) })
                    if (PlayT > 0.25) MoveFacing(o, o.B.X, Math.Max(L - (o == O(OffRole.RB) ? 6.5 : 2.2), o.B.Z - 0.4), 1.8, 0, dt);
                foreach (var g in new[] { O(OffRole.X), O(OffRole.Z) }) Move.MoveToward(g.B, g.B.X * 0.92, g.B.Z + 6, g.B.Caps.Top * 0.55, dt);
                var mode = KickMode;
                foreach (var d in Def)
                {
                    if (d == Returner) { Move.MoveToward(d.B, d.B.X, d.B.Z, 0, dt); continue; }
                    if (d == _blockBy) { if (PlayT > 0.05) BlockerRun(d, QB.B.X, QB.B.Z + 1.0, dt); continue; }
                    bool cb = d.DRole == DefRole.CBX || d.DRole == DefRole.CBZ;
                    // Dec 20: the block unit sends everybody (the corners from the edges), the safe unit rushes two and
                    // keeps the backers home on the up-back and the punter; the return unit jams the gunners
                    if (mode == StMode.Block) { if (PlayT > 0.08) Move.MoveToward(d.B, QB.B.X, QB.B.Z, d.B.Caps.Top * (cb ? 0.95 : 0.85), dt); continue; }
                    if (cb) { Move.MoveToward(d.B, d.B.X * 0.95, d.B.Z + 3, d.B.Caps.Top * 0.5, dt); continue; }
                    if (mode == StMode.Safe && (d.DRole == DefRole.OLBL || d.DRole == DefRole.LB)) { Move.MoveToward(d.B, d.B.X, d.B.Z, 0, dt); continue; }
                    if (PlayT > 0.15) Move.MoveToward(d.B, QB.B.X, QB.B.Z, d.B.Caps.Top * (mode == StMode.Safe ? 0.6 : 0.72), dt);
                }
                // the punter catches the snap, takes his two steps and drops it onto his foot
                if (Ball.Holder == QB)
                {
                    Move.MoveToward(QB.B, QB.B.X, L - 11, 2.2, dt);
                    if (_kickAt < 0 && PlayT > 0.9) { QB.SetAct(Act.Kick, 0.7, 1); _kickAt = PlayT + 0.4 + (_blockBy != null ? 0.35 : 0); Emit(EvKind.Info, "PUNT DROP", QB.B.X, QB.B.Z); }
                    if (_kickAt >= 0 && PlayT >= _kickAt)
                    {
                        // the free man got there: it comes off his hands
                        if (_blockBy != null && !_blockBy.B.Down && Dist(_blockBy, QB.B.X, QB.B.Z + 1.0) < 2.3) BlockKick(QB.B.X, QB.B.Z + 1.0);
                        else BootPunt();
                    }
                }
                else Move.MoveToward(QB.B, QB.B.X, QB.B.Z, 0, dt);
                return;
            }
            double lx = KickLandX, lz = KickLandZ;
            foreach (var o in Off)
            {
                var b = o.B;
                if (Steering(o)) { InSide(o.TeamIdx, () => HumanMove(o, dt)); continue; }
                if (o == QB) { Move.MoveToward(b, lx * 0.4, Math.Min(lz - 18, L + 8), b.Caps.Top * 0.6, dt); continue; }
                double prog = SimMath.Clamp((b.Z - L) / Math.Max(1, lz - L), 0, 1);
                double cx = b.X + (lx - b.X) * (0.1 + 0.5 * prog);
                Move.MoveToward(b, cx, lz - 3, b.Caps.Top * 0.95, dt, 8);
            }
            int k = 0;
            foreach (var d in Def)
            {
                var b = d.B;
                if (d == Returner) { MoveFacing(d, lx, lz, b.Caps.Top * 0.95, Math.PI, dt); continue; }
                if (SteerReturnMan(d, dt)) { k++; continue; }
                // the return team peels back to set up in front of the returner
                double wx = lx + (k % 2 == 0 ? -1 : 1) * (3 + k * 1.5), wz = lz - 10 - (k % 3) * 2.5;
                k++;
                MoveFacing(d, wx, wz, b.Caps.Top * 0.85, Math.PI, dt);
            }
        }

        void BootPunt()
        {
            _kicked = true;
            double L = Los;
            double T;
            if (_kPow >= 0)
            {
                double ov = OverSwing(_kPow), d = PuntDist(_kPow);
                KickLandX = SimMath.Clamp(QB.B.X + Tan(_kAim) * d + Rng.Range(-1, 1) * (2 + ov * 8), -Field.HalfWidth + 1, Field.HalfWidth - 1);
                KickLandZ = Math.Min(QB.B.Z + d + Rng.Range(-1, 1) * (2 + ov * 5), 108);
                T = SimMath.Lerp(3.0, 4.7, _kPow) - ov * 0.6;   // an over-swung punt is a line drive: less hang time for the cover men
            }
            else
            {
                KickLandX = SimMath.Clamp(QB.B.X + Rng.Range(-8, 8), -Field.HalfWidth + 4, Field.HalfWidth - 4);
                KickLandZ = Math.Min(L + Rng.Range(35, 49), 108);
                T = Rng.Range(3.8, 4.6);
            }
            double sx = QB.B.X, sz = QB.B.Z + 0.6;
            QB.B.Carrying = false;
            Ball.Holder = null;
            Ball.Fl = new Flight
            {
                Sx = sx, Sz = sz, Sy = 0.7, Ex = KickLandX, Ez = KickLandZ, Ix = KickLandX, Iz = KickLandZ, T = T, t = 0,
                H = ContactMath.ArcHeight(T), Tgt = KickLandZ >= 100 ? null : Returner, T0 = PlayT, Type = AttributeModel.ThrowType.Lob, Kick = true
            };
            Emit(EvKind.Kick, "PUNT", sx, sz);
        }

        void FieldGoalPre(double dt)
        {
            double L = Los, hz = L - 7, bx = Bx;
            // the line holds, the rush pushes into it; the wings seal the edges
            foreach (var o in new[] { O(OffRole.C), O(OffRole.LG), O(OffRole.RG), O(OffRole.X), O(OffRole.Z) })
                if (PlayT > 0.2) MoveFacing(o, o.B.X, Math.Max(L - 1.8, o.B.Z - 0.3), 1.2, 0, dt);
            var mode = KickMode;
            foreach (var d in Def)
            {
                if (d.DRole == DefRole.S) { Move.MoveToward(d.B, d.B.X, d.B.Z, 0, dt); continue; }
                if (d == _blockBy && !_kicked) { if (PlayT > 0.05) BlockerRun(d, bx + Math.Sign(d.B.X - bx) * 1.0, L - 3.4, dt); continue; }
                bool cb = d.DRole == DefRole.CBX || d.DRole == DefRole.CBZ;
                // Dec 20: the safe unit rushes three and sits the rest in their zones for the fake; the block unit comes hard
                if (mode == StMode.Safe && (cb || d.DRole == DefRole.OLBL)) { Move.MoveToward(d.B, d.B.X, d.B.Z, 0, dt); continue; }
                double sp = mode == StMode.Block ? (cb ? 0.9 : 0.7) : 0.55;
                if (PlayT > 0.1) Move.MoveToward(d.B, SimMath.Lerp(d.B.X, bx, 0.3), hz, d.B.Caps.Top * sp, dt);
            }
            MoveFacing(QB, bx + 0.6, hz - 0.1, 1, -0.35, dt);
            if (_held) Ball.Y = Math.Max(0.28, Ball.Y - dt * 5);
            var kb = Kicker.B;
            if (!_kicked)
            {
                // the kicker waits for the hold, then two steps and the kick
                if (_held && PlayT > 0.55)
                {
                    double tx = bx - 0.45, tz = hz - 0.55;
                    Move.MoveToward(kb, tx, tz, 4.6, dt, 9);
                    if (_kickAt < 0 && (SimMath.Hypot(kb.X - tx, kb.Z - tz) < 0.6 || PlayT > 1.6)) { Kicker.SetAct(Act.Kick, 0.6); _kickAt = PlayT + 0.34 + (_blockBy != null ? 0.12 : 0); }
                }
                else Move.MoveToward(kb, kb.X, kb.Z, 0, dt);
                if (_kickAt >= 0 && PlayT >= _kickAt)
                {
                    // the free man is in the backfield in the ball's path when it comes off the foot: blocked
                    if (_blockBy != null && !_blockBy.B.Down && _blockBy.B.Z < L - 1.0 && Math.Abs(_blockBy.B.X - bx) < 3.6) BlockKick(bx + Math.Sign(_blockBy.B.X - bx) * 0.6, L - 3.0);
                    else BootFieldGoal();
                }
                return;
            }
            Move.MoveToward(kb, kb.X + 0.2, kb.Z + 1.2, 2, dt);
            // the ball reaches the posts: the officials' signal comes now, the ball keeps going
            var f = Ball.Fl;
            if (!_fgCalled && (f == null || Ball.Z >= 110))
            {
                _fgCalled = true;
                Emit(EvKind.Big, _fgText, Ball.X, Ball.Z);
            }
        }

        void BootFieldGoal()
        {
            _kicked = true;
            _held = false;
            QB.SetAct(Act.Hold, 0.5);
            double sx = Ball.X, sz = Ball.Z;
            double toPosts = 110 - sz;
            double dist = ArcadeRules.FieldGoalDistance(Los);
            double postX, ez = Math.Min(sz + toPosts * 1.18, 117), H = 6 + toPosts * 0.12;
            bool shortK = false;
            if (_kPow >= 0)
            {
                // the human's kick: where he aimed, plus a miss that grows with distance and with an over-swing
                var (px, _, carries) = PredictKick(_kPow, _kAim);
                double ov = OverSwing(_kPow);
                px += Rng.Range(-1, 1) * (0.35 + dist * 0.012 + ov * 3.0);
                if (!carries)
                {
                    shortK = true; _fgGood = false; postX = SimMath.Clamp(px, -2, 2); ez = 107.5; H = 4.5 + toPosts * 0.05; _fgText = "SHORT!";
                }
                else
                {
                    _fgGood = Math.Abs(px) <= UprightHalf;
                    postX = px;
                    _fgText = _fgGood ? "IT'S GOOD!" : px < 0 ? "WIDE LEFT!" : "WIDE RIGHT!";
                }
            }
            else if ((_fgGood = Rng.Next() < ArcadeRules.FieldGoalOdds(dist))) { postX = Rng.Range(-2.1, 2.1); _fgText = "IT'S GOOD!"; }
            else if (dist >= 47 && Rng.Next() < 0.4)
            {
                // short: it dies before the crossbar
                shortK = true; postX = Rng.Range(-1.5, 1.5); ez = 107.5; H = 4.5 + toPosts * 0.05; _fgText = "SHORT!";
            }
            else
            {
                double w = Rng.Range(-6.5, 6.5);
                postX = w < 0 ? Math.Min(w, -3.6) : Math.Max(w, 3.6);
                _fgText = postX < 0 ? "WIDE LEFT!" : "WIDE RIGHT!";
            }
            // it crosses the plane of the posts (z = 110) at u = toPosts / (ez - sz) of the flight
            double uPost = shortK ? 1 : toPosts / (ez - sz);
            double ex = sx + (postX - sx) / Math.Max(0.5, uPost);
            double T = (ez - sz) / 24 + 0.45;
            Ball.Holder = null;
            Ball.Fl = new Flight
            {
                Sx = sx, Sz = sz, Sy = 0.3, Ex = ex, Ez = ez, Ix = ex, Iz = ez, T = T, t = 0, H = H, Tgt = null, T0 = PlayT,
                Type = AttributeModel.ThrowType.Lob, Kick = true
            };
            Emit(EvKind.Kick, "FIELD GOAL", sx, sz);
        }

        // ================================================================ the ball comes down

        void ResolveKickFlight(Flight f)
        {
            Ball.Fl = null;
            if (f.Snap)
            {
                if (Kick == KickKind.Punt) { Ball.Holder = QB; QB.B.Carrying = true; QB.SetAct(Act.Catch, 0.25); }
                else { _held = true; Ball.X = Bx; Ball.Z = Los - 7; Ball.Y = 1.0; Ball.RotX = -1.3; Ball.RotZ = 0; }
                return;
            }
            if (Kick == KickKind.FieldGoal)
            {
                if (!_fgCalled) { _fgCalled = true; Emit(EvKind.Big, _fgText, Ball.X, Ball.Z); }
                EndPlay(End.FieldGoal, Ball.X, Ball.Z);
                return;
            }
            double lx = f.Ex, lz = f.Ez;
            // a human returner may field a punt anywhere he can get under it, end zone included; the CPU lets one
            // coming down in the end zone go for the touchback
            bool humanRet = Returner != null && IsHuman(Returner) && !Returner.B.Down;
            bool humanUnder = humanRet && Dist(Returner, lx, lz) < 2.6 && lz < 109;
            if (Kick == KickKind.Punt && lz >= 100 && !humanUnder)
            {
                // into the end zone: touchback
                Emit(EvKind.Toast, "TOUCHBACK", lx, lz);
                EndPlay(End.DefDowned, lx, 100);
                return;
            }
            var team = Kick == KickKind.Kickoff ? Off : Def;
            Player r = null; double rd = 2.6;
            if (Returner != null && !Returner.B.Down && Dist(Returner, lx, lz) < rd) r = Returner;
            else foreach (var p in team) { if (p.B.Down) continue; double k = Dist(p, lx, lz); if (k < rd) { rd = k; r = p; } }
            // a punt coming down inside his 7: the CPU lets it go and hopes it bounces into the end zone
            if (Kick == KickKind.Punt && lz >= 93 && !(humanUnder && r == Returner)) r = null;
            if (r == null)
            {
                // nobody there: it bounces around until someone falls on it
                Ball.Loose = true; _looseIsPass = false; Ball.LooseT = 0;
                Ball.X = lx; Ball.Z = lz; Ball.Y = 1.0;
                Ball.Vx = Rng.Range(-2, 2); Ball.Vy = 3; Ball.Vz = (Kick == KickKind.Kickoff ? -1 : 1) * Rng.Range(1, 4);
                _ret = true;
                Emit(EvKind.Big, "LOOSE BALL!", lx, lz);
                return;
            }
            r.SetAct(Act.Catch, 0.25);
            // fielded in the end zone: the ball is live. A human runs it out or stands still to take a knee; the CPU
            // kneels on a deep one and brings out a shallow one
            if (Kick == KickKind.Kickoff && lz < 0 && !IsHuman(r)) _ezCpuKneel = lz < -3.5;
            if (Kick == KickKind.Punt)
            {
                // his call: no automatic fair catch for the human, also when he switched to a blocker (Dec 25: the CPU's
                // caution waved off nearly every return the moment he took another man). A wave before the switch stands.
                if (IsHuman(r) || DefHuman && IsHuman(_ctrl[1 - Poss])) _fairCatch = _fairAsk;
                else
                {
                    // a cover man closing on him as it comes down: he waves for the fair catch
                    foreach (var o in Off) if (!o.B.Down && Dist(o, r) < 9) { _fairCatch = true; break; }
                    if (lz >= 86) _fairCatch = true;   // fielded inside his own 14: no risk worth taking
                }
                if (_fairCatch)
                {
                    Ball.Holder = r; r.B.Carrying = true;
                    Emit(EvKind.Toast, r.B.Z >= 100 ? "TOUCHBACK" : "FAIR CATCH", lx, lz);
                    EndPlay(End.DefDowned, r.B.X, r.B.Z);
                    return;
                }
            }
            TakeBall(r);
            Returner = r;
            _ret = true; _fielded = true;
            if (!Ot.Active && Clock > 0) ClockRunning = true;
            foreach (var p in All) p.B.FaceAt = null;
            if (Kick == KickKind.Punt)
            {
                _turnover = PossEnd.Punt;
                if (DefHuman) _ctrl[1 - Poss] = r;
                if (OffHuman) _ctrl[Poss] = NearestTo(Off, r);
            }
            else
            {
                if (OffHuman) _ctrl[Poss] = r;
                AutoSwitch(r);
            }
            AssignReturnBlocks(r);
            Emit(EvKind.Info, "RETURN", r.B.X, r.B.Z);
        }

        /// <summary>At the catch, each man on the return team takes the nearest cover man nobody else has.</summary>
        void AssignReturnBlocks(Player car)
        {
            var team = car.Offense ? Off : Def;
            var opp = car.Offense ? Def : Off;
            var taken = new List<Player>(7);
            foreach (var e in team)
            {
                e.BlockOn = null;
                if (e == car || e.B.Down) continue;
                Player best = null; double bd = 22;
                foreach (var o in opp)
                {
                    if (o.B.Down || taken.Contains(o)) continue;
                    double k = Dist(e, o) + Dist(o, car) * 0.35;
                    if (k < bd) { bd = k; best = o; }
                }
                if (best != null) { e.BlockOn = best; taken.Add(best); }
            }
        }

        /// <summary>Everyone but a human-run man once the kick has been fielded: block for the returner or chase him.</summary>
        void ReturnAI(Player p, double dt)
        {
            var b = p.B;
            var car = Ball.Holder;
            if (car == p) { CarrierAI(p, dt); return; }
            if (car == null)
            {
                // a bouncing punt nobody fielded: the return team stays off it (touching it makes it live for the
                // kicking team), the cover men try to down it
                if (Ball.Loose && Kick == KickKind.Punt && !_fielded && !p.Offense && !_blocked) { Move.MoveToward(b, b.X, Math.Min(b.Z, Ball.Z - 4), b.Caps.Top * 0.5, dt); return; }
                if (Ball.Loose) Move.MoveToward(b, Ball.X, Ball.Z, b.Caps.Top, dt, 9);
                else Move.MoveToward(b, b.X, b.Z, 0, dt);
                return;
            }
            if (car.Offense == p.Offense)
            {
                if (p.BlockOn != null || p.Eng != null) { BlockAI(p, dt); return; }
                Escort(p, car, dt);
                return;
            }
            if (p.Eng != null) return;   // being blocked: Engagements moves both men
            PursueCarrier(p, car, dt, false);
        }

        // ================================================================ the whistle on a kick play

        /// <summary>Spots the ball after a kick play. True when it has settled everything (else the normal rules apply:
        /// return touchdowns, a fumble lost on the return).</summary>
        bool EndKick(End kind, double x, double z, int off)
        {
            var k = Kick;
            // Dec 20: a blocked field goal is a live ball: the normal rules spot it (a turnover on downs, the defense's
            // ball where it was downed, a scoop and score, or a first down if the kicking team picks it up and gets there)
            if (k == KickKind.FieldGoal && _blocked) return false;
            if (k == KickKind.FieldGoal || (kind == End.FieldGoal))
            {
                if (_fgGood && kind == End.FieldGoal)
                {
                    ResultText = "FIELD GOAL " + OffTeam.Abbr;
                    Emit(EvKind.Score, "FIELD GOAL!", x, z);
                    _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.FG, Score = Score, Ot = Ot });
                }
                else
                {
                    ResultText = "NO GOOD · " + DefTeam.Abbr + " BALL";
                    _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.FgMiss, Start = ArcadeRules.MissedFieldGoalStart(Los), Score = Score, Ot = Ot });
                    Bx = -Bx;
                }
                return true;
            }
            if (k == KickKind.Kickoff)
            {
                switch (kind)
                {
                    case End.Touchback: case End.Safety: case End.Incomplete:
                        ResultText = "TOUCHBACK";
                        NewSeries(ArcadeRules.KickoffTouchback, 0);
                        return true;
                    case End.Tackled: case End.OutOfBounds:
                    {
                        if (z <= 0) { ResultText = "TOUCHBACK"; NewSeries(ArcadeRules.KickoffTouchback, 0); return true; }   // down in his own end zone
                        double spot = SimMath.Clamp(z, 1, 99);
                        NewSeries(spot, x);
                        ResultText = "RETURN TO THE " + SpotText();
                        return true;
                    }
                }
                return false;   // a return touchdown, or the kicking team came up with a fumble
            }
            // punt
            switch (kind)
            {
                case End.DefDowned:
                {
                    if (_turnover != PossEnd.None && _turnover != PossEnd.Punt) return false;   // a loose ball the return team fell on: a normal change of possession
                    double start = z >= 100 ? ArcadeRules.DriveStart : SimMath.Clamp(100 - z, 1, 99);
                    ResultText = _blocked ? "BLOCKED PUNT · " + DefTeam.Abbr + " BALL" : z >= 100 ? "TOUCHBACK" : _fairCatch ? "FAIR CATCH" : !_fielded ? "PUNT OUT OF BOUNDS" : "PUNT RETURN";
                    _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.Punt, Start = start, Score = Score, Ot = Ot });
                    Bx = SimMath.Clamp(-x, -Field.HashHalf, Field.HashHalf);
                    return true;
                }
                case End.Tackled: case End.OutOfBounds:
                    if (!_fielded)
                    {
                        // nobody fielded it and the punting team downed it: the receiving team's ball at the spot
                        ResultText = _blocked ? "BLOCKED PUNT · " + DefTeam.Abbr + " BALL" : "PUNT DOWNED";
                        _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.Punt, Start = SimMath.Clamp(100 - z, 1, 99), Score = Score, Ot = Ot });
                        Bx = SimMath.Clamp(-x, -Field.HashHalf, Field.HashHalf);
                        return true;
                    }
                    // the return man fumbled and the punting team came up with it: their ball, first down at the spot
                    NewSeries(SimMath.Clamp(z, 1, 99), x);
                    ResultText = "FUMBLE · " + OffTeam.Abbr + " BALL";
                    return true;
                case End.Incomplete:
                    ResultText = "PUNT";
                    _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.Punt, Start = SimMath.Clamp(100 - Ball.Z, 1, 99), Score = Score, Ot = Ot });
                    return true;
            }
            return false;
        }

        /// <summary>
        /// A returner who fielded it in his end zone: standing still there (KneelAfter seconds for the human, a
        /// beat for the CPU on a deep kick) he takes a knee for the touchback; running it out keeps it live.
        /// </summary>
        void EndZoneKneelTick(double dt)
        {
            if (!ReturnerInEndZone) { _ezStill = 0; return; }
            var c = Ball.Holder;
            if (c.WrapBy != null || c.DiveT >= 0) { _ezStill = 0; return; }
            bool human = IsHuman(c);
            double sp = SimMath.Hypot(c.B.Vx, c.B.Vz);
            if (!human && !_ezCpuKneel) { _ezStill = 0; return; }
            if (!human) { c.B.Vx *= 0.8; c.B.Vz *= 0.8; }
            _ezStill = sp < 1.3 || !human ? _ezStill + dt : 0;
            if (_ezStill < (human ? KneelAfter : CpuKneelAfter)) return;
            c.SetAct(Act.Kneel, 2);
            c.B.Vx = 0; c.B.Vz = 0;
            Emit(EvKind.Toast, "TOUCHBACK", c.B.X, c.B.Z);
            if (c.Offense) EndPlay(End.Touchback, c.B.X, c.B.Z);
            else EndPlay(End.DefDowned, c.B.X, 100);
        }

        /// <summary>A new set of downs for the team with the ball (after a kickoff return or a recovered muff).</summary>
        void NewSeries(double spot, double x)
        {
            Los = spot;
            Down = 1;
            FirstDown = ArcadeRules.FirstDownLine(Los);
            Bx = SimMath.Clamp(x, -Field.HashHalf, Field.HashHalf);
            LastGain = 0;
            _after = null;
        }
    }
}
