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
        /// <summary>Wrap-up lunge (or a dive from farther out) at the carrier.</summary>
        /// <summary>Dec 18: how long a DIVE-button layout flies (seconds) and how long a man who misses one stays down.</summary>
        /// <summary>Every tackle try, for tests and tuning probes (not used by the game).</summary>
        public struct TackleTry
        {
            public bool Human, Diving, Made; public double Tak, Btk, P;
            // Dec 23: P is before the ceiling, Cap is the ceiling (with what timing added); Final is what was rolled against.
            // Soft: the odds bend toward Cap (a human's timed standing tackle), else they are cut off at it. OverCap: P was
            // above Cap. AtMax: Final is at the absolute maximum, TackleTiming.WrapCap
            public double Final; public bool Soft, OverCap, AtMax;
            public double Glance, Help;   // Phase 2: see ContactGeometry
            // Quality and Timing are for a human's timed tries
            public double Cap, Quality, Approach; public TackleTimingKind Timing; public bool HitStick, LayOut, Strip; public CarrierMove Move;
            public double StripP; public bool Stripped;   // a strip: the odds the ball came out, and whether it did (then Made is false and Final wasn't rolled)
        }
        public Action<TackleTry> OnTackleTry;
        public double RatingSwing = 0.0034;

        public double LayOutTime = 0.55, DiveMissStun = 1.4;

        /// <summary>Yards a second a lunge adds to a man already at a full run: with the DIVE button, and with TACKLE (a computer tackler only keeps his speed).</summary>
        public double DiveBurst = 4.5, LungeBurst = 1.5;

        void StartLunge(Player d, Player car, bool dive, bool layOut = false)
        {
            var b = d.B;
            // a layout leads the runner (where he'll be when you get there)
            double lead = layOut ? SimMath.Clamp(Dist(d, car) / 9, 0.1, 0.4) : dive ? 0 : 0.2;
            double dx = car.B.X + car.B.Vx * lead - b.X, dz = car.B.Z + car.B.Vz * lead - b.Z, m = SimMath.Hypot(dx, dz);
            if (m < 1e-6) m = 1;
            double lu = Math.Min(7 * ArcadeRules.SpeedScale, b.Speed + (layOut ? 3.8 : 3.2) * ArcadeRules.SpeedScale);
            // never slower than he was running (the limit used to brake a man at full speed); DIVE always throws him forward
            lu = Math.Max(lu, b.Speed + (layOut ? DiveBurst : IsHuman(d) ? LungeBurst : 0));
            d.RunSpeed = b.Speed; d.RunVx = b.Vx; d.RunVz = b.Vz; d.LungeAt = PlayT; d.Press.Clear();
            b.Vx = dx / m * lu; b.Vz = dz / m * lu;
            b.Face = DetMath.Atan2(dx, dz);
            d.Lunge = true; d.Diving = dive; d.LayOut = layOut;
            d.SetAct(dive ? Act.Dive : Act.Tackle, layOut ? LayOutTime : dive ? 0.5 : 0.42);
            if (layOut) d.TackleCd = 0;
        }

        /// <summary>A lunge that found nobody: a dive ends on the ground.</summary>
        void EndLunge(Player d)
        {
            d.Lunge = false;
            // Dec 18: a whiffed dive is a man on the turf, not a stumble (Chris: no popping straight back up to chase)
            if (d.Diving) { d.B.Down = true; d.Stun = DiveMissStun; }
            d.Diving = false; d.LayOut = false;
            d.TackleCd = 0.3;
        }

        /// <summary>Tackle tries and the ones that held, by a human-controlled tackler and by the CPU (tuning and tests).</summary>
        public int HumanTackles, HumanTacklesMade, CpuTackles, CpuTacklesMade;
        /// <summary>Tackles made by a man still on a block (Phase 2; not reported through OnTackleTry, whose odds they don't use).</summary>
        public int ArmTackles;
        /// <summary>Added to a tackle from behind (Dec 18).</summary>
        public double BehindAssist = 0.07;
        /// <summary>
        /// Dec 28 (Chris: "players break tackles way too easily, like they break out in the open so well"): a tackle is a
        /// little surer (a human's as far as he timed it, less from behind, never a hit stick), and breaking one costs the runner his speed (ContactMath.BreakKeep; he kept 80%)
        /// while a tackler who stays on his feet keeps more of his and can try again sooner.
        /// </summary>
        public double TackleLift = 0.05, MissKeep = 0.7, MissCooldown = 0.55;

        /// <summary>Share of the reference big-hit fumble odds the arcade game uses (its 20-50% is too swingy over a short game).</summary>
        public const double BigHitFumbleShare = 0.35;
        /// <summary>A CPU tackler who misses a plain wrap-up also only stumbles (true) or goes down like before (false).</summary>
        public bool CpuStumblesOnMiss = true;

        const double LungeReach = 1.15, RunReach = 0.95;

        void TackleChecks()
        {
            var car = Ball.Holder;
            if (car == null || car.B.Down) return;
            if (car.SlideT >= 0 && !car.SlideLate) return;   // a QB who gave himself up in time can't be hit
            var tacklers = car.Offense ? Def : Off;
            InReach(tacklers, car);
            foreach (var d in _reach)
            {
                if (d.B.Down || d.TackleCd > 0 || d == car.WrapBy || d.Wrapping != null) continue;
                if (Fooled(d)) continue;   // Dec 20: still going for the kicker
                double reach = (d.Lunge ? LungeReach : RunReach) + (IsHuman(d) && Human >= 0 ? 0.4 : 0);
                // a man on a block gets one arm out when the runner goes right by him (Phase 2); a blocker doesn't tackle
                if (d.Eng != null) { if (d.Eng.BlockOn != d || car.WrapBy != null || car.Imm > 0) continue; reach = RunReach; }
                if (Dist(d, car) >= reach) continue;
                // he's already wrapped up: the second man finishes it
                if (car.WrapBy != null) { GangFinish(car, d); return; }
                d.TackleCd = 0.5;
                if (car.Imm > 0) continue;
                bool dv = d.Diving;
                if (AttemptTackle(d, car, dv)) return;
            }
        }

        readonly System.Collections.Generic.List<Player> _reach = new System.Collections.Generic.List<Player>(7);

        /// <summary>The men close enough to try him, best placed first: near, and in his way more than behind him. Between
        /// equals the order of the roster decides, which used to decide it all.</summary>
        void InReach(Player[] team, Player car)
        {
            _reach.Clear();
            foreach (var d in team)
            {
                if (Dist(d, car) >= LungeReach + 0.4) continue;
                double mine = Placement(d, car); int at = _reach.Count;
                while (at > 0 && Placement(_reach[at - 1], car) > mine) at--;
                _reach.Insert(at, d);
            }
        }

        /// <summary>Yards from the runner, less up to a quarter yard for being in front of him (lower is better).</summary>
        static double Placement(Player d, Player car) => Dist(d, car) - 0.25 * DetMath.Cos(DetMath.Atan2(d.B.X - car.B.X, d.B.Z - car.B.Z) - car.B.Face);

        /// <summary>Share of a carrier move's effect a quarterback gets (pocket passer / mobile QB); none after he's beaten a man with one.</summary>
        public double QbMoveShare = 0.4, QbMobileMoveShare = 0.65;

        double MoveShare(Player car)
        {
            if (car != QB) return 1;
            if (car.MovesWon >= 1) return 0;
            bool mobile = (Eff(car, Rating.SPD) + Eff(car, Rating.AGI)) / 2 >= 82;
            return mobile ? QbMobileMoveShare : QbMoveShare;
        }

        /// <summary>
        /// One tackle try (attemptTackle): skill first. A human tackler's timing comes from when he pressed TACKLE (see
        /// <see cref="TackleTiming"/>; the DIVE button's layout is its own commitment and isn't timed);
        /// the CPU's from Awareness. The carrier's move (juke, spin) counts if it fits the angle. A tackle that lands
        /// at speed against a man still driving his legs becomes a wrap-and-drive (see <see cref="StartWrap"/>).
        /// </summary>
        bool AttemptTackle(Player d, Player car, bool diving)
        {
            var cb = car.B; var db = d.B;
            double rel = DetMath.Atan2(db.X - cb.X, db.Z - cb.Z) - cb.Face;
            bool front = DetMath.Cos(rel) > 0.25, behind = DetMath.Cos(rel) < -0.3;
            double tak = Eff(d, Rating.TAK), btk = Eff(car, Rating.BTK);
            var mv = car.IsAct(Act.Juke) ? CarrierMove.Juke : car.IsAct(Act.Spin) ? CarrierMove.Spin : car.IsAct(Act.StiffArm) ? CarrierMove.Stiff : CarrierMove.None;
            int helpers = 0; double help = 0;
            var team = d.Offense ? Off : Def;
            double mx = db.X - cb.X, mz = db.Z - cb.Z, mm = Math.Max(1e-6, SimMath.Hypot(mx, mz));
            foreach (var o in team)
            {
                if (o == d || o.B.Down || o.Eng != null) continue;
                double k = Dist(o, car);
                if (k < 1.7) helpers++;
                help += ContactGeometry.Help(k, ((o.B.X - cb.X) * mx + (o.B.Z - cb.Z) * mz) / (mm * Math.Max(1e-6, k)));
            }
            double rear = ContactGeometry.Rear(DetMath.Cos(rel)), glance = Glance(d, car, db.Vx, db.Vz);
            // a lunge goes at the man: leading him a little doesn't make a good line worse
            double ranGlance = d.Lunge ? Glance(d, car, d.RunVx, d.RunVz) : glance;
            if (d.Lunge) glance = Math.Min(glance, ranGlance);
            // a man the human sent in and then switched away from is still judged by that press, not as a CPU tackler
            bool left = !IsHuman(d) && d.Lunge && !d.LayOut && d.Press.Live(PlayT);
            bool hum = IsHuman(d) || left;
            var at = left ? d.Press : _attempts[d.TeamIdx & 1];
            // no fumbles in overtime, and a runner already diving or sliding is going down: there it is a plain tackle, not a gamble.
            // The DIVE button (or a flick down) is its own commitment
            bool strip = Stripping(d) && !d.LayOut && !Ot.Active && car.DiveT < 0 && car.SlideT < 0;
            double qt; bool passive = false;
            bool timed = hum && !d.LayOut;
            var timing = TackleTimingKind.None;
            // hit stick (more below): keeps its own timing and odds
            bool hs = timed && !diving && at.Live(PlayT) && (left ? d.PressHit : _hitSticks[d.TeamIdx & 1]) && PlayT - (left ? d.PressT : _pressTs[d.TeamIdx & 1]) < TackleTiming.PressLife;
            double headStart = 0, chase = 0;
            if (timed && d.Lunge && !hs)
            {
                // how fast he'd be closing had he kept running
                double gx = cb.X - db.X, gz = cb.Z - db.Z, g = Math.Max(1e-6, SimMath.Hypot(gx, gz)), sp = Math.Max(1e-6, db.Speed);
                double closing = (gx * (db.Vx * d.RunSpeed / sp - cb.Vx) + gz * (db.Vz * d.RunSpeed / sp - cb.Vz)) / g;
                headStart = TackleTiming.HeadStart(PlayT - d.LungeAt, db.Speed, d.RunSpeed, LungeReach - RunReach, closing);
                chase = TackleTiming.Chase(rear, closing);
            }
            if (timed)
            {
                if (at.Live(PlayT)) qt = TackleTiming.Quality(at.Age(PlayT), headStart, at.Repeats, ContactMath.TackleWindow(tak, btk) + TackleTiming.WindowSlack + chase, out timing);
                else { qt = TackleTiming.NoPress; passive = true; }   // running into him still wraps more often than not (arcade assist)
            }
            else if (hum) qt = LayOutQuality(d.TeamIdx & 1, tak, btk);
            else qt = SimMath.Clamp(0.66 + 0.3 * SimMath.Clamp((Eff(d, Rating.AWR) - 55) / 40, 0, 1) + (Rng.Next() - 0.5) * 0.1, 0.45, 0.97);

            var tin = new TackleInput
            {
                Qt = qt, Passive = passive, Approach = DetMath.Cos(rel), Squared = front && db.Speed < 2.5 * ArcadeRules.SpeedScale && !diving,
                Type = diving ? TackleType.Dive : TackleType.Wrap, Tak = tak, Btk = btk,
                TWt = d.A.Weight, CWt = car.A.Weight, TSpd = db.Speed / ArcadeRules.SpeedScale, CSpd = cb.Speed / ArcadeRules.SpeedScale, Helpers = helpers, Move = mv,
                MoveTired = false, CAgi = Eff(car, Rating.AGI), CStr = Eff(car, Rating.STR), TStr = Eff(d, Rating.STR),
                TSmall = d.Group == PositionGroup.CB || d.Group == PositionGroup.S,
                Smooth = true, Glance = glance, Help = help
            };
            var odds = ContactMath.TackleContest(tin);
            // a quarterback's moves are a fraction of a back's (and one stiff arm a run is all he gets)
            double share = mv != CarrierMove.None ? MoveShare(car) : 1;
            if (share < 1)
            {
                var plain = tin; plain.Move = CarrierMove.None;
                var o0 = ContactMath.TackleContest(plain);
                odds.P = o0.P + (odds.P - o0.P) * share;
            }
            // the human assist: earned by timing (Dec 23; a flat 0.12 before, which put every human tackle at the cap, pressed or not)
            double earned = timed ? TackleTiming.Earned(qt) : 0;
            // the lunge gets him there; it only makes the tackle surer as far as the press was well timed. An early or
            // mashed one goes from the odds at the speed he was running, without a dive's edge from behind, to the lunge's own
            if (timed && d.Lunge && !hs && (timing == TackleTimingKind.Early || timing == TackleTimingKind.Mashed))
            {
                var run = tin; run.TSpd = Math.Min(tin.TSpd, d.RunSpeed / ArcadeRules.SpeedScale);
                run.Glance = ranGlance;   // nor does it straighten out a bad line, whether or not it made him faster
                double was = odds.P, ran = AsRun(run);
                // a dive is surer than a wrap from behind, and under a stiff arm: none of that for a bad press
                if (diving) { run.Type = TackleType.Wrap; ran = Math.Min(ran, AsRun(run)); }
                odds.P = ran + (was - ran) * TackleTiming.LungeCredit(qt);
            }
            double AsRun(TackleInput o)
            {
                double all = ContactMath.TackleContest(o).P;
                if (share >= 1) return all;
                o.Move = CarrierMove.None; double plain = ContactMath.TackleContest(o).P;
                return plain + (all - plain) * share;
            }
            double assist = timed ? TackleTiming.Bonus * earned : hum ? 0.12 : 0;
            // hit stick: timed right, it is a real big hit (power from speed, weight and angle): it lands harder and
            // jars the ball loose more, but misses more from the side or behind and against a strong runner
            // Dec 23: badly timed it is still a hit stick, and misses more (it used to turn into a safe wrap)
            double hitPow = 0;
            double p;
            if (hs)
            {
                var bh = ContactMath.BigHitOdds(new BigHitInput { TSpd = db.Speed / ArcadeRules.SpeedScale, TWt = d.A.Weight, Approach = DetMath.Cos(rel), Tak = tak, Btk = btk, Helpers = helpers, Move = mv, Smooth = true, Glance = glance, Help = help });
                hitPow = bh.Power;
                p = (bh.P + 0.08) * ArcadeRules.TackleMult - TackleTiming.HitStickLoss * (1 - qt) / (1 - TackleTiming.EarlyFloor);
            }
            else p = (odds.P + assist) * ArcadeRules.TackleMult;
            // Dec 19 (Chris): ratings must matter on both sides. On top of the reference contest's own TAK-BTK term
            // (golden-tested, /180), a second swing so 20 points of TAK over BTK, or the other way, moves the odds ~7%
            // Only where a human is in the tackle (his tackler or his carrier): CPU-vs-CPU it made the best roster win
            // 81% of a round robin (the BTK ceiling below already carries ratings there)
            if (hum || IsHuman(car)) p += RatingSwing * (tak - btk + 4);
            if (car == Passer && !Scramble && !Handed && !Thrown) p += 0.08;
            // Dec 18: a man who has run a carrier down from behind gets a hand on him more often (an ankle or a jersey);
            // chasing from behind was where tackling felt hardest
            if (!hs) p += BehindAssist * rear + TackleLift * (1 - rear / 2) * (timed ? earned : 1);
            if (car.SlideT >= 0) p += 0.15;   // a late slide: he's already going down
            if (timed && !hs && !diving && mv == CarrierMove.None) p = TackleTiming.Soften(p);
            if (strip) p *= StripTackleK * (1 - StripTackleBack * rear);
            double cap = ContactMath.TackleCeiling(btk, diving && !hs);
            // a human's standing wrap or strip: timing lifts the ceiling, and the odds bend toward it instead of being cut off.
            // Dives, hit sticks and every CPU tackle keep the hard limit
            bool soft = timed && !diving && !hs;
            if (soft) cap = Math.Min(TackleTiming.WrapCap, cap + TackleTiming.CapBonus * earned);
            double final = soft ? TackleTiming.SoftCap(p, cap) : SimMath.Clamp(p, TackleTiming.MinOdds, cap);
            bool arm = d.Eng != null;
            if (arm)
            {
                // off a block: a fraction of the odds, and a miss is only a hand on him (no stagger, no broken tackle)
                final *= BlockMath.ArmShare(d.BlkWin);
                if (_blockRng.Next() >= final) return false;
                WorkBeaten(d.Eng); Release(d); ArmTackles++;
            }
            double stripP = strip && !arm ? StripOdds(d, car, qt, rear) : 0;
            bool stripped = stripP > 0 && Rng.Next() < stripP;
            bool ok = !stripped && (arm || Rng.Next() < final);
            if (stripped) { }
            else if (hum) { HumanTackles++; if (ok) HumanTacklesMade++; } else { CpuTackles++; if (ok) CpuTacklesMade++; }
            if (!arm) OnTackleTry?.Invoke(new TackleTry
            {
                Human = hum, Diving = diving, Made = ok, Tak = tak, Btk = btk, P = p, Cap = cap, Final = final, Soft = soft, OverCap = p > cap, AtMax = TackleTiming.AtMaximum(final), Quality = qt, Approach = DetMath.Cos(rel),
                Timing = timing, HitStick = hs, LayOut = d.LayOut, Strip = strip, StripP = stripP, Stripped = stripped, Move = mv, Glance = glance, Help = help,
            });
            double ux = cb.X - db.X, uz = cb.Z - db.Z, um = SimMath.Hypot(ux, uz);
            if (um < 1e-6) um = 1;
            ux /= um; uz /= um;
            d.Lunge = false; d.Diving = false; d.LayOut = false;
            if (stripped) { StripOut(d, car, diving); return true; }
            if (ok)
            {
                // a diving tackler takes him down and ends up on the ground with him
                if (diving) { db.Down = true; d.Stun = 1.0; }
                bool sack = car == Passer && !Thrown && !Handed && !Scramble && car.Offense && cb.Z < Los;
                double ff = ContactMath.FallForward(car.A.Weight, cb.Speed / ArcadeRules.SpeedScale, d.A.Weight, db.Speed / ArcadeRules.SpeedScale, DetMath.Cos(rel));
                // a wrap at speed against a man still driving his legs: he carries the tackler a beat before he goes down
                // a defender who flies in square at speed is a big hit: that stops him on the spot (no drive)
                bool big = front && (hs ? hitPow > 0.5 : db.Speed > 5.6 * ArcadeRules.SpeedScale && d.A.Weight >= 1);
                bool instant = big || hs || diving || sack || helpers >= 2 || car.SlideT >= 0 || car.DiveT >= 0 || cb.Speed < 1.6 * ArcadeRules.SpeedScale || ff < -0.25 || !WrapAndDrive;
                if (!instant)
                {
                    StartWrap(d, car, ff, behind, 1 - ContactGeometry.Front(DetMath.Cos(rel)), mv, false, timed && qt >= TackleTiming.WellTimed);
                    return true;
                }
                d.SetAct(Act.Tackle, 0.5);
                if (helpers >= 2) Emit(EvKind.Toast, "GANG TACKLE");
                else if (odds.Kind == TackleKind.Ankle) Emit(EvKind.Toast, "ANKLE TACKLE");
                double fall = Math.Max(-0.8, ff) * 0.5;
                CompleteTackle(d, car, helpers, mv, behind, big, hs, hitPow, false, fall);   // his try at the ball is over
                return true;
            }
            // broken tackle: each move has its own reaction. A plain missed wrap-up only staggers the tackler, so he can
            // still chase; a whiffed dive or hit stick, or one beaten by a move, puts him on the ground.
            car.Imm = 0.45;
            bool stays = mv == CarrierMove.None && !diving && !hs && (hum || CpuStumblesOnMiss);
            if (stays)
            {
                d.SetAct(Act.Stumble, SimMath.Clamp(0.7 - (Eff(d, Rating.AGI) - 60) / 200, 0.4, 0.75));
                d.TackleCd = MissCooldown;
            }
            else { db.Down = true; d.Stun = diving ? DiveMissStun : mv == CarrierMove.None ? 0.8 : 1.2; }
            string txt;
            if (mv == CarrierMove.Juke && front) { txt = "JUKED!"; db.Vx *= 0.9; db.Vz *= 0.9; }
            else if (mv == CarrierMove.Spin && !front) { txt = "SPUN AWAY!"; db.Vx *= 0.9; db.Vz *= 0.9; }
            else if (mv != CarrierMove.None) { txt = mv == CarrierMove.Juke ? "JUKED!" : mv == CarrierMove.Stiff ? "STIFF ARM!" : mv == CarrierMove.Truck ? "TRUCKED!" : "SPUN AWAY!"; db.Vx *= 0.5; db.Vz *= 0.5; }
            else
            {
                txt = hum && hs ? "WHIFFED!" : strip ? "MISSED THE STRIP" : timed && qt < TackleTiming.WellTimed ? MissText(timing) : hum && odds.Why == TackleWhy.Angle ? "BAD ANGLE" : "BROKEN TACKLE";
                db.Vx *= MissKeep; db.Vz *= MissKeep;
                double lat = DetMath.Cos(db.Face) * ux - DetMath.Sin(db.Face) * uz;
                car.SetAct(Act.Stumble, ContactMath.StumbleTime(Eff(car, Rating.AGI), Eff(car, Rating.STR)), lat > 0 ? 1 : -1);
                double keep = ContactMath.BreakKeep(btk);
                cb.Vx *= keep; cb.Vz *= keep;
            }
            if (mv != CarrierMove.None) car.MovesWon++;
            StatMissedTackle(d); WorkEscape(car, mv != CarrierMove.None);
            Emit(EvKind.Toast, txt, cb.X, cb.Z);
            return false;
        }

        /// <summary>How much of a glancing hit it is with the tackler moving like this (see <see cref="ContactGeometry.Glance"/>).</summary>
        static double Glance(Player d, Player car, double vx, double vz) =>
            ContactGeometry.Glance(car.B.X - d.B.X, car.B.Z - d.B.Z, (vx - car.B.Vx) / ArcadeRules.SpeedScale, (vz - car.B.Vz) / ArcadeRules.SpeedScale);

        /// <summary>Tells the player what his timing did to a tackle that broke.</summary>
        static string MissText(TackleTimingKind k) =>
            k == TackleTimingKind.None ? "PRESS TACKLE!" : k == TackleTimingKind.Early ? "TOO EARLY" : k == TackleTimingKind.Late ? "TOO LATE" : "TAP ONCE!";

        /// <summary>A plain broken tackle, whatever the toast tells the tackler about it (sound and commentary treat them alike).</summary>
        public static bool IsBrokenTackle(string toast) =>
            toast == "BROKEN TACKLE" || toast == "PRESS TACKLE!" || toast == "TOO EARLY" || toast == "TOO LATE" || toast == "TAP ONCE!" || toast == "BAD ANGLE" || toast == "MISSED THE STRIP";

        /// <summary>The DIVE button's layout keeps its odds from before Dec 23: a TACKLE press on the way in counts, none is 0.8.</summary>
        double LayOutQuality(int side, double tak, double btk)
        {
            double dl = PlayT - _pressTs[side], W = ContactMath.TackleWindow(tak, btk) + 0.5;
            if (_pressTs[side] <= -1 || dl >= 1.4) return 0.8;
            return dl <= W ? 1 : SimMath.Clamp(1 - (dl - W) / 0.6, 0.7, 1);
        }

        /// <summary>Wrap-and-drive on (false: every tackle that lands drops him on the spot, as before Dec 16).</summary>
        public bool WrapAndDrive = true;

        /// <summary>He's down: stats, the fumble roll, the sack call and where the ball is spotted. fall = yards the pile moves
        /// toward the goal the carrier attacks (negative = driven back).</summary>
        void CompleteTackle(Player d, Player car, int helpers, CarrierMove mv, bool behind, bool big, bool hs, double hitPow, bool strip, double fall)
        {
            var cb = car.B;
            cb.Down = true;
            Emit(EvKind.Hit, big ? "BIG HIT!" : "", cb.X, cb.Z, big ? 1 : 0.45);
            bool sack = car == Passer && !Thrown && !Handed && !Scramble && car.Offense && cb.Z < Los;
            double fum = FumbleOdds(car, helpers, mv, behind, big, hs, hitPow, strip, sack);
            double tz = cb.Z + (car.Offense ? fall : -fall);
            StatTackle(d, car, sack);
            if (big || hs || car.SlideLate) MaybeInjure(car, InjuryOnBigHit * (car.SlideLate ? 2 : 1));
            bool fumbled = Rng.Next() < fum && !Ot.Active;
            if (fumbled && !sack && Rng.Next() < FumbleFallOn)
            {
                // it squirts out as he lands and he smothers it: a scare, the offense keeps it at the spot
                if (StatsOn) S(car).Fum++;
                Emit(EvKind.Toast, "FUMBLE... HE FELL ON IT", cb.X, cb.Z);
                fumbled = false;
            }
            if (fumbled)
            {
                StatFumble(car, d);
                StartFumble(car, PThrow != null && car == Passer ? "STRIP SACK!" : strip ? "STRIPPED!" : "FUMBLE!");
                PThrow = null;
                cb.Down = true; car.Stun = 1.0;
                return;
            }
            if (sack) Emit(EvKind.Big, "SACKED!", cb.X, cb.Z);
            PThrow = null;
            if (car.Offense)
            {
                // the ball, not the body, has to break the plane: a carrier going forward near the goal line reaches it out
                double ballZ = tz + (cb.Vz > 0.5 && tz > 98 ? ArcadeRules.GoalReach : 0);
                if (ballZ >= 100 && Math.Abs(cb.X) <= Field.HalfWidth) { Emit(EvKind.Toast, "BREAKS THE PLANE!", cb.X, 100); EndPlay(End.Touchdown, cb.X, 100.2); }
                else EndPlay(tz <= 0 ? End.Safety : End.Tackled, cb.X, Math.Min(tz, 99.9));
            }
            else EndPlay(End.DefDowned, cb.X, tz);
        }
    }
}
