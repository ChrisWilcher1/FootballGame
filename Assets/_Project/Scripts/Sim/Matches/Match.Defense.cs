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
            if (d.Lunge || d.Wrapping != null || d.WrapBy != null || d.SlideT >= 0) return;
            b.Pedal = false;
            // a missed wrap-up: he stumbles and gathers himself before he can chase again
            if (d.IsAct(Act.Stumble)) { Move.MoveToward(b, b.X + b.Vx * 0.3, b.Z + b.Vz * 0.3, b.Caps.Top * 0.35, dt, 5); return; }
            if (Kick != KickKind.None) { ReturnAI(d, dt); return; }
            var car = Ball.Holder;
            double top = b.Caps.Top;

            if (car == d) { CarrierAI(d, dt); return; }
            if (d.Eng != null)
            {
                // on a block, either side of it: Engagements moves both men
                return;
            }
            if (Returning) { Escort(d, car, dt); return; }
            if (Ball.Loose && !_looseIsPass) { Move.MoveToward(b, Ball.X, Ball.Z, top * 1.05, dt, 9); return; }

            if (GoAround(d, dt)) return;
            var job = d.Job;
            bool rushing = job.Type == JobType.Rush;
            double react = Attr.React(d.A, Ctx(d));

            // the ball in the air: break on where he thinks it's coming down, once he has seen it go. A man defender
            // running with his back to the passer has to turn and find it first (Awareness); one who just lost a step
            // is still recovering. Only a man close enough to make a play goes for the ball.
            var fl = Ball.Fl;
            if (fl != null && !fl.Away && !rushing)
            {
                double see = react + AirReactAdd - ReadsThrow(d, fl) + FindBallDelay(d) + Math.Max(0, d.BeatT);
                // once a deep man has seen the throw he has seen it: turning to run used to make him lose it again, and he dithered
                if (PlayT - fl.T0 > see && job.Deep && Play.Fake == FakeKind.None) d.SawT0 = fl.T0;
                if (PlayT - fl.T0 > see || d.SawT0 == fl.T0)
                {
                    var g = DefenseCalls.FlightGuess(fl.Ex, fl.Ez, fl.t, fl.T, Eff(d, Rating.AWR), d.NoiseX, d.NoiseZ);
                    double miss = Unread(d, fl);
                    if (miss > 0) { g.X -= fl.OffX * miss; g.Z -= fl.OffZ * miss; }
                    double range = job.Type == JobType.Man ? (fl.Tgt != null && job.On == fl.Tgt.ORole ? 9 : 5) : Attr.ZoneRange(d.A, Ctx(d)) + 1;
                    // Dec 17 (Chris: "where are the safeties?"): a deep defender goes for any ball he can still get to
                    // (most of the way there by the time it comes down). Before, the middle safety only broke on balls
                    // within his zone range (8-16 yd), so a go route on the sideline never saw him leave the middle.
                    if (DeepHelp && job.Deep) range = Math.Max(range, b.Caps.Top * AirSpeed * Math.Max(0, fl.T - fl.t) + (RunsWithDeepBall(d) ? DeepBallSlack : 3));
                    if (Dist(d, g.X, g.Z) < range)
                    {
                        Move.MoveToward(b, g.X, g.Z, top * AirSpeed * (PlayT - fl.T0 > see + 0.3 ? 1.02 : 0.98), dt, 9);
                        return;
                    }
                }
            }

            // QB on the run behind the line: underneath zone defenders read pass-to-run and come up;
            // man defenders stay on their man and deep zones stay deep until he crosses the line
            bool readRun = car == Passer && !Scramble && !Thrown && !Handed && job.Type == JobType.Zone && !job.Deep
                           && _qbRunT > react * 0.8 + SimMath.Lerp(0.55, 0.15, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1))
                           && Dist(d, car) < 16 && (!RollFix || !DeepThreat(d));
            // Dec 17, QB scrambles: the linebacker who isn't rushing becomes the spy once the passer takes off (mirrors
            // him 4-5 yards off the line, then fills when he crosses it), and a man defender whose man stayed short
            // (inside 5 yards of the line) comes off him to the passer. A dropback QB used to run free for 7 a carry.
            if (car == Passer && !Scramble && !Thrown && !Handed && !rushing && Play.Type == PlayType.Pass && _qbRunT > SpyRead(d))
            {
                if (d.DRole == DefRole.LB && job.Type != JobType.Rush) { Move.MoveToward(b, Passer.B.X, Math.Max(Los + 3.5, Passer.B.Z + 4), top * 0.95, dt); return; }
                if (job.Type == JobType.Man && (RollFix ? ShortMan(Off[(int)job.On]) : Off[(int)job.On].B.Z < Los + 5) && Dist(d, car) < 12) { PursueCarrier(d, car, dt, false); return; }
                if (RollFix && Bite(d, car, dt)) return;
            }
            // Dec 20: a fake run out of a punt or field goal: the rush keeps coming at the punter / holder for a beat
            // before it finds the ball (better readers sooner; a safe unit is looking for it)
            if (Fooled(d) && car != null && car != Passer) { Move.MoveToward(b, Passer.B.X, Passer.B.Z, top, dt); return; }
            // a ball carrier other than the passer in the pocket: pursue, once he has read it
            if (car != null && car.Offense && ChasesTheFake(d, react, dt)) return;
            bool smells = car != null && car != QB && Exchanging && SmellsIt(d);
            if (car != null && !smells && car.Offense && (car != Passer || Scramble || rushing || job.Type == JobType.Spy || readRun))
            {
                double since = Handed || Thrown ? PlayT - _possT : 0;
                if (car == Passer || since > react)
                {
                    PursueCarrier(d, car, dt, rushing && car == Passer && !Scramble);
                    return;
                }
            }

            if (KeysRun(d)) { FitRun(d, dt); return; }

            // play action: underneath defenders step up to the run fake, deep ones freeze a beat; better
            // readers (Awareness) recover sooner
            if (Play.PlayAction && car == Passer && !Thrown && !rushing)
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
                case JobType.Spy: Move.MoveToward(b, Passer.B.X, Math.Max(Los + 4.5, Passer.B.Z + 5), top * 0.9, dt); break;
                default: if (!LaneStep(d, Passer, dt)) Move.MoveToward(b, Passer.B.X, Passer.B.Z, top, dt); break;
            }
        }

        /// <summary>
        /// Dec 17 (2), roll-out deep shots. Chris went 5 for 5 deep: rolling to the sideline pulled the corner up
        /// every time (a man corner whose receiver was still inside 5 yards, or a flat corner reading run) and his man
        /// ran free behind him. Now coverage holds until the passer crosses the line, and a bite is a mistake that
        /// depends on Awareness and chance: one roll per play, a short false step toward the passer, then he recovers.
        /// </summary>
        public bool RollFix = true;
        /// <summary>Deep defenders break on any deep ball they can reach (see the air-ball read in DefenseAI).</summary>
        public bool DeepHelp = true;

        /// <summary>His man's whole route stays short (blocking back, flat, quick out), so coming off him is safe.</summary>
        bool ShortMan(Player w)
        {
            if (w.B.Z >= Los + 5) return false;
            foreach (var pt in w.Route) if (pt.Z > Los + 6) return false;
            return true;
        }

        bool GoesDeep(Player w) { foreach (var pt in w.Route) if (pt.Z > Los + 14) return true; return false; }

        /// <summary>Is a deep defender already on top of this receiver (within 7 yards across, deeper than him)?</summary>
        bool DeepOver(Player w)
        {
            foreach (var d in Def) if (d.Job.Deep && !d.B.Down && d.B.Z > w.B.Z && Math.Abs(d.B.X - w.B.X) < 7) return true;
            return false;
        }

        /// <summary>An underneath defender with a receiver going deep through his area carries him instead of reading run.</summary>
        bool DeepThreat(Player d)
        {
            foreach (var role in Roles.Eligible)
            {
                var w = Off[(int)role];
                if (w.Route.Count == 0 || w.BlockOn != null) continue;
                bool deepRoute = false;
                foreach (var pt in w.Route) if (pt.Z > Los + 12) { deepRoute = true; break; }
                if (deepRoute && Math.Abs(w.B.X - d.B.X) < 7 && w.B.Z > d.B.Z - 3 && w.B.Z < d.B.Z + 6) return true;
            }
            return false;
        }

        /// <summary>One chance per play to bite on the passer on the move: 30% for a poor reader, 4% for an elite one,
        /// halved for a deep defender and when he's far from the passer. A bite is 0.35-0.65 s of stepping downhill.</summary>
        bool Bite(Player d, Player car, double dt)
        {
            if (!d.BiteRolled)
            {
                d.BiteRolled = true;
                double aw = SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1);
                double ch = SimMath.Lerp(BiteMax, BiteMin, aw) * (d.Job.Deep ? 0.5 : 1) * (Dist(d, car) < 15 ? 1 : 0.5);
                if (Rng.Next() < ch) d.BiteT = PlayT + Rng.Range(0.35, 0.65);
            }
            if (PlayT >= d.BiteT) return false;
            Move.MoveToward(d.B, SimMath.Lerp(d.B.X, car.B.X, 0.5), Math.Max(Los + 1, d.B.Z - 3), d.B.Caps.Top * 0.85, dt);
            return true;
        }

        /// <summary>Bite chance at Awareness 50 and 99 (see <see cref="Bite"/>).</summary>
        public double BiteMax = 0.30, BiteMin = 0.04;

        /// <summary>How long the passer has to be on the move before this defender reads the scramble (Awareness).</summary>
        /// <summary>Dec 20: a CPU rusher on a fake run who hasn't read it yet (he runs on at the punter / holder and
        /// doesn't go for the man with the ball).</summary>
        bool Fooled(Player d) => Kick == KickKind.None && Play != null && Play.Fake != FakeKind.None && Play.Type == PlayType.Run && !d.Offense
                                 && d.Job.Type == JobType.Rush && !IsHuman(d) && PlayT < FakeRead(d);

        /// <summary>Dec 20: how long a rusher keeps after the kicker before he reads the fake run.</summary>
        double FakeRead(Player d)
        {
            if (Call != null && Call.St == StMode.Safe) return 0.3;
            double aw = SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1);
            // the field goal fake takes longer to develop (the kicker comes from 9 yards deep); a block unit is all in
            double t = Play.Fake == FakeKind.FieldGoal ? SimMath.Lerp(2.2, 1.45, aw) : SimMath.Lerp(1.4, 0.8, aw);
            // and some see it sooner than others (his read noise for the play)
            return t + d.NoiseX * 0.35 + (Call != null && Call.St == StMode.Block ? 0.15 : 0);
        }
        double SpyRead(Player d) => (0.25 + SimMath.Lerp(0.35, 0.05, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1))) * Level(d).React;

        double _possT; // when the current carrier got the ball (catch / handoff)
        double _qbRunT; // how long the passer has been on the move behind the line

        /// <summary>Pursuit angle: the intercept point at his own speed; a contain rusher keeps outside leverage on the passer.</summary>
        void PursueCarrier(Player d, Player car, double dt, bool passRush)
        {
            var b = d.B;
            double sp = b.Caps.Top;
            double tx, tz;
            if (car.SlideT >= 0 && !car.SlideLate && !IsHuman(d)) { if (car.SlideT > SlideSeen) { PullOff(d, car, dt); return; } }
            if (passRush)
            {
                if (LaneStep(d, car, dt)) return;
                RushAim(d, car, out tx, out tz);
            }
            else
            {
                // take a deeper angle than the straight intercept: plan for him to be a step faster than he is now,
                // and a defender already downfield never turns back toward the line (no over-pursuit, no cutback lane)
                double cs = SimMath.Hypot(car.B.Vx, car.B.Vz);
                bool fake = Play.Fake != FakeKind.None;   // the kick fakes keep the pursuit they were balanced with
                double look = fake ? 2 : PursuitT;
                // Dec 17: a man already behind the carrier (relative to where he's running) doesn't plan for a faster
                // carrier, and one who can't win the race (no intercept inside 2 s) no longer aims 2 s down the
                // carrier's path, which had him running alongside or away; he closes on a short lead instead
                bool behind = cs > 0.5 && (b.X - car.B.X) * car.B.Vx + (b.Z - car.B.Z) * car.B.Vz < 0;
                double k = cs > 0.5 && !behind ? 1.15 : 1;
                // a runner going sideways will turn up the field: the farther away a man is, the more he runs to where that
                // will be. Aiming at the sideways run put the far-side men a step behind him all the way down the field.
                double cvx = car.B.Vx, cvz = car.B.Vz, turn = fake ? 0 : TurnUp * SimMath.Clamp((Dist(d, car) - 4) / 6, 0, 1), up = car.Offense ? cs : -cs;
                if (!behind && turn > 0 && cvz * up < up * up) { cvx *= 1 - turn; cvz = SimMath.Lerp(cvz, up, turn); }
                var ip = ContactMath.InterceptPoint(car.B.X, car.B.Z, cvx * k, cvz * k, b.X, b.Z, sp, look);
                // nobody catches a man who gets a step faster still; the last man out in the middle then has to plan for the
                // man he sees, or he runs flat across the field and arrives behind him
                if (!fake && k > 1 && ip.T >= look - 0.001) ip = ContactMath.InterceptPoint(car.B.X, car.B.Z, cvx, cvz, b.X, b.Z, sp, look);
                tx = ip.X; tz = ip.Z;
                if (ip.T >= look - 0.001 || behind)
                {
                    double lead = SimMath.Clamp(Dist(d, car) / Math.Max(1, sp) * 0.45, 0.12, 0.55);
                    // a man still in front of him who can't quite win the race cuts him off as deep as it takes to get there with
                    // him: the runner's burst won't last (short of that he crossed the field and arrived two yards behind)
                    if (!behind && !fake && (b.Z - car.B.Z) * (car.Offense ? 1 : -1) > 1.5) lead = Math.Max(lead, Math.Min(LongLead, Dist(d, car) / Math.Max(1, sp) * 0.9));
                    tx = car.B.X + car.B.Vx * lead; tz = car.B.Z + car.B.Vz * lead;
                }
                double ahead = car.Offense ? b.Z - car.B.Z : car.B.Z - b.Z;     // + = the defender is between him and the goal
                if (ahead > 1.5 && Dist(d, car) > 3)
                {
                    tz = car.Offense ? Math.Max(tz, car.B.Z + 1.2) : Math.Min(tz, car.B.Z - 1.2);
                    // squeeze toward his line rather than chase across the field
                    tx = SimMath.Lerp(tx, car.B.X, fake ? 0.35 : 0);
                }
                if (car.Offense) KeepRole(d, car, ref tx, ref tz, ref sp);
            }
            Move.MoveToward(b, tx, tz, sp, dt, 9);
            if (!IsHuman(d) && Dist(d, car) < WrapReach && d.TackleCd <= 0 && car.Imm <= 0 && d.Wrapping == null && !(car.SlideT >= 0 && !car.SlideLate)) StartLunge(d, car, false);
        }

        /// <summary>How long a delayed blitzer sits in his disguise before he goes (Dec 18).</summary>
        public const double BlitzDelay = 0.55;

        /// <summary>
        /// Dec 18 (Chris: the blitzes all went "right in the middle"): a blitzer runs his lane before he turns on the
        /// passer. A delayed man holds his disguise a beat (creeping toward his lane), a gap man hits the line at his
        /// gap, an edge man runs outside the line to the passer's depth and then bends in (keeping contain). Returns
        /// false once he's through (or the play has broken down) and the plain rush takes over.
        /// </summary>
        bool LaneStep(Player d, Player qb, double dt)
        {
            var j = d.Job;
            if (d.LaneDone || j.Type != JobType.Rush || !j.Blitz) return false;
            var b = d.B;
            if (Scramble || PlayT > 2.4 || qb == null) { d.LaneDone = true; return false; }
            double sp = b.Caps.Top;
            if (j.Delay && PlayT < BlitzDelay)
            {
                // sit in the disguise: shuffle toward the lane, a step at a time, eyes on the passer
                Move.MoveToward(b, SimMath.Lerp(b.X, d.LaneX, 0.5), Math.Max(Los + 1.2, b.Z - 0.8), sp * 0.4, dt);
                b.Face = DetMath.Atan2(qb.B.X - b.X, qb.B.Z - b.Z);
                return true;
            }
            if (j.Lane == RushLane.Straight) { d.LaneDone = true; return false; }
            var pt = DefenseCalls.RushPoint(j, d.LaneX, Los, qb.B.Z);
            // through the line (gap) or level with the passer (edge): bend to him
            double through = j.Lane == RushLane.Edge ? pt.Z + 0.6 : Los + 0.1;
            if (b.Z <= through || Dist(d, pt.X, pt.Z) < 1.4) { d.LaneDone = true; return false; }
            // an edge rusher bends as he gets deep: aim a little inside the corner the closer he is to the passer's depth
            double tx = pt.X;
            if (j.Lane == RushLane.Edge)
            {
                double prog = SimMath.Clamp((Los + 1.5 - b.Z) / Math.Max(1, Los + 1.5 - pt.Z), 0, 1);
                tx = SimMath.Lerp(pt.X, qb.B.X, prog * 0.5);
            }
            Move.MoveToward(b, tx, pt.Z, sp, dt, 9);
            return true;
        }

        /// <summary>
        /// Extra time before a defender sees a throw: none if he is facing the passer, up to half a second for a man
        /// defender running with his back to the ball (better Awareness turns and finds it sooner).
        /// </summary>
        double FindBallDelay(Player d)
        {
            var b = d.B;
            double qx = Passer.B.X - b.X, qz = Passer.B.Z - b.Z, qm = SimMath.Hypot(qx, qz);
            if (qm < 0.1) return 0;
            double facing = (DetMath.Sin(b.Face) * qx + DetMath.Cos(b.Face) * qz) / qm;   // 1 = looking right at the passer
            if (facing > 0.2) return 0;
            double aw = SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1);
            return Level(d).React * SimMath.Lerp(0.5, 0.18, aw) * SimMath.Clamp((0.2 - facing) / 1.0, 0.3, 1);
        }

        /// <summary>
        /// The receiver just made a sharp break: how long this defender keeps running the old way before he plants and
        /// turns. Route running, agility and burst against man coverage, agility and burst, and how sharp the cut was,
        /// plus a little luck. A good corner on an average receiver usually loses nothing; a great route runner on a
        /// weak corner gets two or three yards.
        /// </summary>
        double LostStep(Player d, Player w)
        {
            double route = Eff(w, Rating.RTE) * 0.65 + Eff(w, Rating.AGI) * 0.22 + Eff(w, Rating.ACL) * 0.13;
            double cov = Eff(d, Rating.MCV) * 0.6 + Eff(d, Rating.AGI) * 0.25 + Eff(d, Rating.ACL) * 0.15;
            double edge = SimMath.Clamp((route - cov) / 16, -2.0, 2.2);
            double sharp = SimMath.Clamp(w.BreakDa / (Math.PI / 2), 0.4, 1.3);
            double lost = (LostStepBase + LostStepPerEdge * edge + Rng.Range(-0.08, 0.12)) * sharp;
            if (d.Job.Press && w.JamKind == 1) lost += 0.04;   // a press corner who whiffed on the jam is already turned around
            return SimMath.Clamp(lost, 0, 0.62);
        }

        /// <summary>Tuning for <see cref="LostStep"/> (seconds): the lost step for an even matchup and per rating edge.</summary>
        public double LostStepBase = 0.06, LostStepPerEdge = 0.26;   // Dec 17: per edge 0.18 -> 0.26, route running counts for more
        /// <summary>
        /// Coverage tuning (Dec 14, from 64-96 game CPU runs: receivers with 2+ yards at the catch went from 25% to 40%,
        /// completion and interceptions about where they were). ManGap*: how much a better route runner trails his man
        /// (rating points per yard, max yards). ZoneLeashK: share of Zone Range an underneath zone may chase. ZoneSwK: share
        /// of zone reaction time it takes to pick up a new receiver. DeepLean: how far a deep zone leans to the receiver.
        /// AirSpeed / AirReactAdd: speed and extra reaction (seconds) breaking on a thrown ball.
        /// </summary>
        public double ManGapScale = 13, ManGapMax = 2.8, ZoneLeashK = 0.5, ZoneSwK = 1.0, DeepLean = 0.75, AirSpeed = 0.97, AirReactAdd = 0.1;

        /// <summary>How fast an off man must have seen his receiver come upfield before he backs up, and
        /// how many yards over him he then keeps at least.</summary>
        public double GiveGround = 2, BackUp = 2.2;

        /// <summary>Man coverage (jobTarget "man"): inside leverage, a cushion, anticipation from Awareness, a reaction lag on the break.</summary>
        void CoverMan(Player d, double dt)
        {
            var b = d.B;
            var w = Off[(int)d.Job.On];
            if (w.Route.Count == 0 || w.BlockOn != null) { CoverZone(d, Job.ZoneAt(ZoneSpot.Hook, ZoneSide.M), dt); return; }
            if (JamCover(d, w, dt)) return;
            double rct = Math.Max(0.08, Attr.React(d.A, Ctx(d)));
            if (w.BreakN != d.SeenBreakN)
            {
                d.SeenBreakN = w.BreakN;
                double lost = LostStep(d, w);
                if (lost > 0.03)
                {
                    d.BeatT = lost + rct * 0.35;
                    d.BeatAntT = d.BeatT + 0.35;
                    d.BeatVx = b.Vx; d.BeatVz = b.Vz;
                }
            }
            if (d.BeatT > 0)
            {
                // beaten on the break: still carrying his weight the old way, slowing to plant
                d.BeatT -= dt;
                b.Pedal = false;
                Move.Drive(b, d.BeatVx * 0.75, d.BeatVz * 0.75, dt, 5);
                return;
            }
            if (d.BeatAntT > 0) d.BeatAntT -= dt;
            d.SeenVx += (w.B.Vx - d.SeenVx) * Math.Min(1, dt / rct);
            d.SeenVz += (w.B.Vz - d.SeenVz) * Math.Min(1, dt / rct);
            double lev = d.Job.Press ? 0 : 0.55 * (Math.Sign(Bx - w.B.X) == 0 ? 1 : Math.Sign(Bx - w.B.X));
            double mcv = Eff(d, Rating.MCV);
            double gap = SimMath.Clamp(((Eff(w, Rating.RTE) * 0.6 + Eff(w, Rating.AGI) * 0.4) - mcv) / ManGapScale, -0.9, ManGapMax);   // an elite cover man sits tighter on an average route runner
            // anticipation: a smart defender plays where his man is going, but not while he is recovering from a lost step
            double ant = d.BeatAntT > 0 ? 0 : rct * SimMath.Lerp(0.3, 0.8, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1));
            double mx = w.B.X + lev + d.SeenVx * ant - d.SeenVx * 0.12 * (1 + gap);
            double mz = w.B.Z + d.SeenVz * ant + (d.Job.Press ? 0.7 : 1.0) - d.SeenVz * 0.1 - gap;
            // Dec 17: off man keeps his cushion on the stem. He used to aim a yard over his man from the snap, so a
            // corner 6 yards off came forward to meet a go route and got run past. Now, while the receiver is still
            // on his vertical stem, the corner gives ground and keeps 2.5-3.5 yards (more with Awareness) on top.
            if (DeepHelp && !d.Job.Press && w.BreakN == 0 && d.SeenVz > 2)
            {
                double cushion = SimMath.Lerp(2.5, 3.5, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1));
                // Dec 25: and he does give ground. He stood where he was until the receiver was level, and was beaten from a standstill
                mz = Math.Max(mz, d.SeenVz > GiveGround && Play.Fake == FakeKind.None ? Math.Max(Math.Min(b.Z, w.B.Z + cushion), w.B.Z + BackUp) : Math.Min(b.Z, w.B.Z + cushion));
            }
            double cx = mx - w.B.X, cz = mz - w.B.Z, cm = SimMath.Hypot(cx, cz);
            if (cm < 0.95)
            {
                double ux = cm > 0.01 ? cx / cm : (Math.Sign(lev) == 0 ? 1 : Math.Sign(lev)), uz = cm > 0.01 ? cz / cm : 0;
                mx = w.B.X + ux * 0.95; mz = w.B.Z + uz * 0.95;
            }
            double sp = b.Caps.Top * (0.96 + (mcv - 60) / 500);
            Steer(d, mx, mz, sp, dt);
        }

        /// <summary>
        /// Zone: drop to the landmark and guard the area. He works toward a receiver who comes into it but stays on a
        /// leash (wider with better Zone Coverage), so the spaces between zones stay open; picking up a new receiver
        /// costs him his zone reaction time, so a receiver crossing from one zone to the next is briefly free.
        /// </summary>
        void CoverZone(Player d, Job job, double dt)
        {
            var b = d.B;
            var ctx = new AlignCtx { Bx = Bx, L = Los, S = Flip, Xx = O(OffRole.X).B.X, Zx = O(OffRole.Z).B.X, Te = Playbook.NeedsTe(Play) };
            var lm = DefenseCalls.Landmark(job, ctx, Call);
            // Dec 17 IQ pass: the middle safety rotates toward a passer who rolls out (that's where the ball goes)
            if (IqPass && job.Zone == ZoneSpot.DeepM && Ball.Holder == Passer && !Thrown && Math.Abs(Passer.B.X - Bx) > 4)
                lm = (SimMath.Clamp(SimMath.Lerp(lm.X, Passer.B.X, 0.35), -Field.HalfWidth + 3, Field.HalfWidth - 3), lm.Z);
            double zr = Attr.ZoneRange(d.A, Ctx(d));                     // 8 (poor) .. 16 (elite) yards
            // Dec 17: the middle safety reads both sides (a vertical on either hash or the numbers), not just what's
            // in front of him; before, with the outside receivers out of his 12 yards he picked the back and came down
            double RR = job.Deep ? (DeepHelp && job.Zone == ZoneSpot.DeepM ? 20 : 12) : 8;
            Player best = null; double bk = 1e9;
            foreach (var role in Roles.Eligible)
            {
                var w = Off[(int)role];
                if (w.Route.Count == 0 || w.BlockOn != null || w.B.Z < Los - (job.Deep ? 0.5 : 4)) continue;
                double dd = SimMath.Hypot(w.B.X - lm.X, (w.B.Z - lm.Z) * (job.Deep ? 0.6 : 1));
                if (dd > RR + (w == d.ZoneTgt ? 1.5 : 0)) continue;
                double sc = (job.Deep ? -w.B.Z : dd) - (w == d.ZoneTgt ? 1.5 : 0);   // stick with the man he has
                if (sc < bk) { bk = sc; best = w; }
            }
            bool fake = Play.Fake != FakeKind.None;   // the kick fakes keep the coverage they were balanced with
            bool help = best == null && !job.Deep && !fake && (best = Uncovered(d, lm.X, lm.Z, RR + ZoneHelp)) != null;
            double react = Attr.ZoneReact(d.A, Ctx(d));
            if (best != d.ZoneTgt) { d.ZoneTgt = best; d.ZoneSwT = PlayT; d.SeenVx = 0; d.SeenVz = job.Deep && best != null ? Math.Max(DeepHold + 1, best.B.Vz) : 0; }   // (a deep man takes it for a deep route until he sees otherwise)
            double tx = lm.X, tz = lm.Z;
            if (best != null && PlayT > react && PlayT - d.ZoneSwT > react * ZoneSwK)
            {
                if (job.Deep)
                {
                    // over the top, but a deep third or half keeps leaning on his landmark
                    tx = job.Zone == ZoneSpot.DeepM && !fake ? SimMath.Lerp(lm.X, MiddleOfThreats(best), MiddleLean) : SimMath.Lerp(lm.X, best.B.X, fake ? 0.55 : DeepLean); tz = Math.Max(fake || job.Zone == ZoneSpot.DeepM ? lm.Z : MatchDepth(d, best, lm.Z, react, dt), best.B.Z + (job.Zone == ZoneSpot.DeepM && !fake ? MiddleCushion : 2.5));
                    // a vertical closing on his depth: turn and run with him (no more backpedaling while he runs by)
                    if (DeepHelp && best.B.Vz > 4 && best.B.Z > b.Z - (job.Zone == ZoneSpot.DeepM && !fake ? MiddleCushion : 5))
                    {
                        b.Pedal = false;
                        double ddx = tx - b.X, ddz = tz - b.Z, dm = SimMath.Hypot(ddx, ddz);
                        if (dm > 0.05) { double sp2 = Math.Min(b.Caps.Top, dm * 4); Move.Drive(b, ddx / dm * sp2, ddz / dm * sp2, dt, 7); return; }
                    }
                }
                else
                {
                    // underneath: between the receiver and the passer, on a leash around his spot
                    double px = best.B.X, pz = best.B.Z, close = fake ? 0.6 : ZoneClose;
                    if (!fake) LaneSpot(d, best, react, dt, out px, out pz);
                    tx = SimMath.Lerp(lm.X, px, close); tz = SimMath.Lerp(lm.Z, pz, close);
                    double leash = SimMath.Clamp(zr * (fake ? 0.3 : ZoneLeashK), 3.5, fake ? 7 : ZoneLeashMax) + (help ? ZoneHelp * 0.6 : 0);
                    // seam carry: a receiver running vertical through a hook/curl zone with nobody deep over him is
                    // carried up to 6 yards past the landmark before he's passed off
                    if (IqPass && best.B.Vz > 4 && best.B.Z > b.Z && GoesDeep(best) && !DeepOver(best)) { tz = Math.Max(tz, Math.Min(best.B.Z + 1, lm.Z + 6)); leash += 4; }
                    double ox = tx - lm.X, oz = tz - lm.Z, om = SimMath.Hypot(ox, oz);
                    if (om > leash) { tx = lm.X + ox / om * leash; tz = lm.Z + oz / om * leash; }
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
            b.Pedal = Ball.Fl == null && Ball.Holder == Passer;
            Move.Drive(b, vx, vz, dt, 7, Passer.B.X, Passer.B.Z);
        }
    }
}
