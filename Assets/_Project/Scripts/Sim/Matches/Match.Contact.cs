using System;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// Contact pass 3 (Dec 16): press coverage with a real release, the QB slide, wrap-and-drive tackles and
    /// stripping the ball. All of it is decided here with the match's own random stream, so online play stays in step.
    /// </summary>
    public sealed partial class Match
    {
        // ================================================================ press coverage

        /// <summary>Jam outcome odds: whiff (clean release, corner beaten) and jam (rerouted) at an even matchup, and per
        /// rating point of Release over the corner's (Man Coverage + Strength) / 2.</summary>
        public double JamWhiffBase = 0.15, JamWhiffSlope = 1.0 / 150, JamWinBase = 0.40, JamWinSlope = 1.0 / 100;

        /// <summary>At the line: how the receiver's release against the press will go. JamKind 1 = the corner whiffs
        /// (clean release, corner turned around), 2 = hand fight (a short delay), 3 = jammed (knocked back and rerouted).</summary>
        void SetupJam(Player w, Player d)
        {
            double edge = Eff(w, Rating.REL) - (Eff(d, Rating.MCV) + Eff(d, Rating.STR)) / 2;
            double pw = SimMath.Clamp(JamWhiffBase + edge * JamWhiffSlope, 0.05, 0.35);
            double pj = SimMath.Clamp(JamWinBase - edge * JamWinSlope, 0.12, 0.7);
            double r = Rng.Next();
            w.JamKind = r < pw ? 1 : r < pw + pj ? 3 : 2;
            double scale = Attr.PressDelay(w.A, d.A, Ctx(w));   // 0.05 (great release) .. 0.7 (overmatched)
            w.JamDur = w.JamKind == 1 ? 0.22 : w.JamKind == 2 ? 0.25 + 0.4 * scale : 0.4 + 0.5 * scale;
            w.JamT = w.JamDur;
            // he releases toward where his route goes; straight up the field he picks a side
            double gx = w.Route.Count > 0 ? w.Route[0].X - w.B.X : 0;
            w.JamSide = Math.Abs(gx) > 0.3 ? Math.Sign(gx) : (Rng.Next() < 0.5 ? -1 : 1);
            w.JamBy = d;
        }

        /// <summary>The receiver's release while the corner has hands on him: footwork, not slow motion. True while it runs.</summary>
        bool JamRelease(Player e, double dt)
        {
            if (e.JamT <= 0 || e.JamBy == null) return false;
            e.JamT -= dt;
            double u = SimMath.Clamp(1 - e.JamT / Math.Max(0.01, e.JamDur), 0, 1), ss = ArcadeRules.SpeedScale, sd = e.JamSide;
            double vx, vz;
            switch (e.JamKind)
            {
                case 1:   // jab step to the release side and gone: the punch lands on air
                    vx = sd * 4.2 * DetMath.Sin(Math.PI * u); vz = 2.0 + 4.5 * u; break;
                case 2:   // hand fight at the line: chopping feet, working the corner's hands off, then through
                    vx = sd * 1.7; vz = 0.6 + 3.0 * u * u; break;
                default:  // jammed: the punch knocks him back a step, then he has to go around (rerouted off his stem)
                    if (u < 0.32) { vx = sd * 0.4; vz = -1.1; }
                    else { double k = (u - 0.32) / 0.68; vx = sd * 3.1 * (1 - 0.4 * k); vz = 0.8 + 3.6 * k; }
                    break;
            }
            Move.Drive(e.B, vx * ss, vz * ss, dt, 14);
            if (e.JamT <= 0)
            {
                var c = e.JamBy;
                if (e.JamKind == 1 && c != null && !c.B.Down)
                {
                    // whiffed: he lunged at the spot the receiver left and has to turn and run
                    c.BeatT = 0.38 + Rng.Range(0, 0.12); c.BeatAntT = c.BeatT + 0.35;
                    c.BeatVx = -sd * 1.6 * ss; c.BeatVz = 0.4 * ss;
                }
                e.JamBy = null;
            }
            return true;
        }

        /// <summary>The press corner during the jam: punch and mirror an arm's length in front (or lunge at air on a whiff).</summary>
        bool JamCover(Player d, Player w, double dt)
        {
            if (w.JamBy != d || w.JamT <= 0) return false;
            var b = d.B; double ss = ArcadeRules.SpeedScale;
            b.Pedal = false;
            if (w.JamKind == 1)
            {
                // the punch goes where the receiver was: carried a step the wrong way
                Move.Drive(b, -w.JamSide * 1.8 * ss, 0.5 * ss, dt, 12);
            }
            else
            {
                double give = w.JamKind == 2 ? 0.9 : 0.82;   // hands on: an arm's length, right in his face
                Move.MoveToward(b, w.B.X + w.JamSide * 0.12, w.B.Z + give, b.Caps.Top, dt, 16);
            }
            b.Face = DetMath.Atan2(w.B.X - b.X, w.B.Z - b.Z);
            return true;
        }

        // ================================================================ QB slide

        /// <summary>How long the slide runs before the whistle (seconds).</summary>
        public const double SlideTime = 0.55;

        /// <summary>A QB with the ball out of the pocket may give himself up (not in the pocket: that would be a sack).</summary>
        bool CanSlide(Player c) =>
            c == QB && Ball.Holder == c && !c.B.Down && c.SlideT < 0 && c.WrapBy == null
            && (Scramble || c.B.Z > Los);

        /// <summary>Feet first: the ball is spotted where the slide starts. A defender already on him makes it late (no protection).</summary>
        void StartSlide(Player c)
        {
            c.SlideT = 0; c.SlideX = c.B.X; c.SlideZ = c.B.Z;
            c.SlideLate = false;
            foreach (var d in c.Offense ? Def : Off)
            {
                if (d.B.Down || d.Eng != null) continue;
                if (Dist(d, c) < 1.35 || d.Lunge && Dist(d, c) < 2.2) { c.SlideLate = true; break; }
            }
            c.B.Low = true;
            c.SetAct(Act.Slide, SlideTime + 0.6);
            c.MoveCd = 9;
            Emit(EvKind.Toast, c.SlideLate ? "LATE SLIDE!" : "QB SLIDES", c.B.X, c.B.Z);
        }

        /// <summary>How long into the slide a defender sees it and starts to pull up (seconds).</summary>
        const double SlideSeen = 0.12;

        /// <summary>A quarterback has given himself up: the chase is off. A defender brakes to stop short of him, and one
        /// who can't stop in time goes past him on the side he is already on.</summary>
        void PullOff(Player d, Player car, double dt)
        {
            const double Brake = 14;
            var b = d.B;
            double dx = b.X - car.B.X, dz = b.Z - car.B.Z, k = Math.Max(0.01, SimMath.Hypot(dx, dz)), room = 1.8;
            foreach (var o in All) if (o != d && o != car && !o.B.Down && Dist(o, car) < k) room += 0.7;   // the later ones stay farther back, no crowd over him
            double sp = Math.Sqrt(2 * Brake * Math.Max(0, k - room));
            if (k < room - 0.3 && b.Speed < 2.5) { StepBack(d, car, dt); return; }
            if (sp < 0.5) { Move.MoveToward(b, b.X, b.Z, 0, dt, 9); return; }
            // the open side: where he would pass him if he ran on
            double v = b.Speed, side = v > 1 ? Math.Sign(-dx * b.Vz + dz * b.Vx) : 1;
            if (side == 0) side = 1;
            double ex = car.B.X + dx / k * room, ez = car.B.Z + dz / k * room;
            if (v > 1) { ex += -b.Vz / v * side * -1.2; ez += b.Vx / v * side * -1.2; }
            Move.MoveToward(b, ex, ez, Math.Min(b.Caps.Top, sp), dt, 9);
        }

        /// <summary>He ended up on top of a man who gave himself up: he backs off him, eyes on him.</summary>
        void StepBack(Player d, Player car, double dt)
        {
            var b = d.B;
            double dx = b.X - car.B.X, dz = b.Z - car.B.Z, k = SimMath.Hypot(dx, dz);
            if (k < 0.05) { dx = 0; dz = d.Offense ? -1 : 1; k = 1; }
            b.FaceAt = DetMath.Atan2(-dx, -dz);
            Move.MoveToward(b, b.X + dx / k * 2, b.Z + dz / k * 2, 2.6, dt, 14);
        }

        /// <summary>The slide in motion: he loses his speed over about a yard and a half; then the whistle at the start spot.</summary>
        void SlideTick(double dt)
        {
            var c = Ball.Holder;
            if (c == null || c.SlideT < 0 || c.B.Down) return;
            c.SlideT += dt;
            double k = DetMath.Exp(-dt * 3.2);
            c.B.Vx *= k; c.B.Vz *= k;
            if (c.SlideT >= SlideTime)
            {
                EndPlay(c.Offense ? End.Tackled : End.DefDowned, c.SlideX, c.SlideZ);
            }
        }

        /// <summary>The CPU quarterback slides when he has his yards and the hit is coming, or two men are about to arrive.</summary>
        bool CpuSlide(Player e)
        {
            if (!CanSlide(e)) return false;
            int near = 0, close = 0;
            foreach (var d in e.Offense ? Def : Off)
            {
                if (d.B.Down || d.Eng != null) continue;
                double k = Dist(d, e);
                if (k < 4.0) near++;
                if (k < 2.6) close++;
            }
            bool made = e.B.Z >= FirstDown || e.B.Z >= Los + 6;
            if (close >= 1 && (made || near >= 2)) { StartSlide(e); return true; }
            return false;
        }

        // ================================================================ carrier dive (Dec 17)

        /// <summary>How long a dive is in the air before he lands and the whistle goes (seconds), and how far past his
        /// body the ball reaches when he lands (yards).
        /// Dec 18 (Chris: "dive ... at least a couple of yards"): 0.42 s / 0.9 yd and a 4.2 launch went about a yard and a
        /// half from a standstill; now about 3 yards standing and up to about 4 at full speed.</summary>
        public const double DiveTime = 0.5, DiveReach = 1.1, DiveLaunchMin = 5.0, DiveLaunchMax = 7.5, DiveDrag = 2.2;

        /// <summary>Any ball carrier on his feet may dive: not the QB still in the pocket (or before a handoff).</summary>
        bool CanDive(Player c) =>
            Ball.Holder == c && !c.B.Down && c.DiveT < 0 && c.SlideT < 0 && c.WrapBy == null && !c.IsAct(Act.Catch)
            && !(c == Passer && !Scramble && !Thrown && (Play == null || Play.Type == PlayType.Pass || !Handed) && Kick == KickKind.None);

        /// <summary>He launches the way he is running (upfield if he's standing): a burst, then he skids down.</summary>
        void StartDive(Player c)
        {
            var b = c.B;
            double sp = SimMath.Hypot(b.Vx, b.Vz), dx, dz;
            if (sp > 1.0) { dx = b.Vx / sp; dz = b.Vz / sp; }
            else { dx = 0; dz = c.Offense ? 1 : -1; }
            double v = SimMath.Clamp(sp * 1.05, DiveLaunchMin * Rules.ArcadeRules.SpeedScale, DiveLaunchMax * Rules.ArcadeRules.SpeedScale);
            c.DiveT = 0; c.DiveVx = dx; c.DiveVz = dz;
            b.Vx = dx * v; b.Vz = dz * v; b.Face = DetMath.Atan2(dx, dz);
            c.SetAct(Act.CarrierDive, DiveTime + 0.9);
            c.MoveCd = 9;
            Emit(EvKind.Toast, "DIVES!", b.X, b.Z);
        }

        /// <summary>The dive in the air: the ball breaking the plane scores; on landing the ball is spotted at his outstretched arms.</summary>
        void DiveTick(double dt)
        {
            var c = Ball.Holder;
            if (c == null || c.DiveT < 0 || c.B.Down) return;
            var b = c.B;
            c.DiveT += dt;
            double k = DetMath.Exp(-dt * DiveDrag);
            b.Vx *= k; b.Vz *= k;
            double reach = DiveReach * SimMath.Clamp(c.DiveT / DiveTime, 0, 1);
            // a defender standing in his path meets him in the air: the dive stops there, short of the plane
            foreach (var d in c.Offense ? Def : Off)
            {
                if (d.B.Down || d.Eng != null) continue;
                double ox = d.B.X - b.X, oz = d.B.Z - b.Z, od = SimMath.Hypot(ox, oz);
                if (od < 1.05 && (ox * c.DiveVx + oz * c.DiveVz) > 0.35 * od)
                {
                    reach = Math.Min(reach, Math.Max(0, od - 0.6));
                    double sx = b.X + c.DiveVx * reach, sz0 = b.Z + c.DiveVz * reach;
                    b.Down = true; b.Vx = 0; b.Vz = 0;
                    d.SetAct(Act.Tackle, 0.45);
                    Emit(EvKind.Toast, "STOPPED SHORT!", sx, sz0);
                    double ssz = c.Offense ? Math.Min(sz0, 99.9) : sz0;
                    if (c.Offense) EndPlay(ssz <= 0 && Kick == KickKind.None ? End.Safety : End.Tackled, sx, ssz);
                    else EndPlay(End.DefDowned, sx, ssz);
                    return;
                }
            }
            double bx = b.X + c.DiveVx * reach, bz = b.Z + c.DiveVz * reach;
            if (Math.Abs(bx) <= Field.HalfWidth)
            {
                if (c.Offense && bz >= 100) { Emit(EvKind.Toast, "BREAKS THE PLANE!", bx, 100); EndPlay(End.Touchdown, bx, 100.2); return; }
                if (!c.Offense && bz <= 0) { EndPlay(End.DefTouchdown, bx, bz); return; }
            }
            if (c.DiveT < DiveTime) return;
            b.Down = true; b.Vx = 0; b.Vz = 0;
            double sz = c.Offense ? Math.Min(bz, 99.9) : bz;
            if (c.Offense) EndPlay(sz <= 0 && Kick == KickKind.None ? End.Safety : End.Tackled, bx, sz);
            else EndPlay(End.DefDowned, bx, sz);
        }

        /// <summary>The CPU carrier dives for the goal line, or for the marker on a late down, when a tackler is about to get him.</summary>
        bool CpuDive(Player e)
        {
            if (!CanDive(e)) return false;
            var b = e.B;
            double toGoal = e.Offense ? 100 - b.Z : b.Z, toMark = e.Offense && Kick == KickKind.None ? FirstDown - b.Z : 99;
            bool goal = toGoal > 0.4 && toGoal < 2.6, marker = Down >= 3 && toMark > 0.2 && toMark < 1.8;
            if (!goal && !marker) return false;
            foreach (var d in e.Offense ? Def : Off)
            {
                if (d.B.Down || d.Eng != null) continue;
                if (Dist(d, e) < 2.2) { StartDive(e); return true; }
            }
            return false;
        }

        // ================================================================ strip

        /// <summary>When each side last pressed STRIP (the PICK button with the ball carried), and how long it stays live.</summary>
        readonly double[] _stripTs = { -99, -99 };
        public const double StripWindow = 0.8;
        /// <summary>
        /// Dec 28 (Chris): STRIP is "definitely a gamble where you'll most likely miss the tackle, but you have a chance to strip
        /// the ball". It used to be a tackle at 85% of its odds that made three times the fumbles, which was still under 1 in 25.
        /// Now he goes for the ball first (StripOdds) and, if he misses it, has StripTackleK of his tackle odds left.
        /// StripFumbleK: a second man ripping at a runner who is already held.
        /// </summary>
        public const double StripFumbleK = 3.0, StripTackleK = 0.33;
        /// <summary>Share of those tackle odds a strip from straight behind gives up: the ball comes out more often from there, and he still most likely misses.</summary>
        public double StripTackleBack = 0.15;
        /// <summary>Odds the ball comes out at an even matchup, timed right.</summary>
        public double StripBase = 0.22;
        /// <summary>Share of the runner's speed the loose ball loses when it is ripped out (a fumble in a tackle starts with half of it).</summary>
        public double StripBack = 0.45;
        /// <summary>How long a stripped runner stumbles on, slowing down, before he goes after the ball (seconds).</summary>
        public double StripReel = 0.55;

        /// <summary>Just stripped: nobody steers him yet, he staggers on the way he was going.</summary>
        bool Reeling(Player p, double dt)
        {
            if (p.StripT <= 0) return false;
            p.StripT -= dt;
            if (p.B.Down || Ball.Holder == p) { p.StripT = 0; return false; }
            double k = DetMath.Exp(-dt * 2.5);
            p.B.Vx *= k; p.B.Vz *= k;
            return true;
        }

        /// <summary>The hands on the ball: timing, his Tackling against the runner's Carrying and Strength; easier from behind, where the runner doesn't see it.</summary>
        double StripOdds(Player d, Player car, double quality, double rear) =>
            SimMath.Clamp(StripBase * quality * (1 + 0.3 * rear) * (1 + (Eff(d, Rating.TAK) - 75) / 80) * (1 - (Eff(car, Rating.STR) - 60) / 200) * Attr.FumbleMult(car.A, Ctx(car)), 0.02, 0.35);

        /// <summary>He got the ball out and the runner is still on his feet.</summary>
        void StripOut(Player d, Player car, bool diving)
        {
            bool sack = PThrow != null && car == Passer;
            Emit(EvKind.Hit, "", car.B.X, car.B.Z, 0.45);
            StatFumble(car, d);
            StartFumble(car, sack ? "STRIP SACK!" : "STRIPPED!");
            PThrow = null;
            // it comes out behind him: his legs carry him on past it before he can stop and turn around
            car.StripT = StripReel;
            Ball.Vx -= car.B.Vx * StripBack; Ball.Vz -= car.B.Vz * StripBack;
            car.SetAct(Act.Stumble, 0.6, Rng.Next() < 0.5 ? -1 : 1);
            d.SetAct(Act.Tackle, 0.35); d.TackleCd = 0.5;
            if (diving) { d.B.Down = true; d.Stun = 1.0; }
        }

        /// <summary>How often a CPU second man rips at the ball as he arrives on a wrapped-up carrier.</summary>
        public double CpuGangStrip = 0.25;

        bool Stripping(Player d) => IsHuman(d) && PlayT - _stripTs[d.TeamIdx & 1] <= StripWindow + 1e-9;

        // ================================================================ wrap and drive

        /// <summary>
        /// How often an even runner tears out of a tackle that already held: hit square, and grabbed by an arm. It is a second
        /// roll after the tackle's own, and until Dec 28 it was 0.17 by an arm, however good the press had been: one tackle in
        /// six from behind or the side got away after it was made. WellTimedSlip: what a well timed press leaves of it.
        /// </summary>
        public double WrapSlip = 0.06, WrapSlipLoose = 0.08, WellTimedSlip = 0.3;

        /// <summary>Contact lands but the runner still has his legs: he drags the tackler (or is driven back) for a beat.
        /// loose: how little of him the tackler has, 0 square in front to 1 an arm from the side or behind. wellTimed: the
        /// human pressed at the right moment, so he has hold of him.</summary>
        void StartWrap(Player d, Player car, double ff, bool behind, double loose, CarrierMove mv, bool strip, bool wellTimed)
        {
            var cb = car.B;
            double tak = Eff(d, Rating.TAK), btk = Eff(car, Rating.BTK), str = Eff(car, Rating.STR);
            car.WrapBy = d; d.Wrapping = car;
            car.WrapT = 0;
            car.WrapDur = SimMath.Clamp(0.36 + 0.16 * ff + (str - tak) / 250, 0.3, 0.8) * (car == QB ? 0.75 : 1);
            double drive = SimMath.Clamp(WrapDrive + 0.1 * ff, 0.12, 0.5);
            car.WrapVx = cb.Vx * drive; car.WrapVz = cb.Vz * drive;
            double brk = (wellTimed ? WellTimedSlip : 1) * SimMath.Lerp(WrapSlip, WrapSlipLoose, loose) * SimMath.Clamp(1 + (btk - tak) / 40, 0.4, 2) * (car == QB ? 0.4 : 1) * (strip ? 2 : 1);
            car.WrapBreaks = Rng.Next() < brk;
            car.WrapBehind = behind; car.WrapStrip = strip; car.WrapMashed = false;
            car.WrapMove = (int)mv;
            double ox = d.B.X - cb.X, oz = d.B.Z - cb.Z, om = SimMath.Hypot(ox, oz);
            if (om < 1e-6) { ox = -DetMath.Sin(cb.Face); oz = -DetMath.Cos(cb.Face); }
            car.WrapOx = ox; car.WrapOz = oz;   // where he is; WrapTick closes him up to WrapGap
            d.Lunge = false; d.Diving = false;
            d.SetAct(Act.Wrap, car.WrapDur + 0.3);
            car.SetAct(Act.Wrap, car.WrapDur + 0.3);
            Emit(EvKind.Hit, "", cb.X, cb.Z, 0.35);
        }

        /// <summary>A human runner fighting in the wrap (any move button): one extra chance to tear loose.</summary>
        void WrapMash(Player car)
        {
            if (car.WrapBy == null || car.WrapMashed) return;
            car.WrapMashed = true;
            if (car.WrapBreaks) return;
            double edge = (Eff(car, Rating.BTK) + Eff(car, Rating.STR)) / 2 - Eff(car.WrapBy, Rating.TAK);
            double p = SimMath.Clamp(0.13 + edge / 250, 0.05, 0.28) * (car == QB ? 0.4 : 1);
            if (Rng.Next() < p) car.WrapBreaks = true;
        }

        void ClearWrap(Player car)
        {
            if (car.WrapBy != null) car.WrapBy.Wrapping = null;
            car.WrapBy = null;
            if (car.Act == Act.Wrap) car.SetAct(Act.None, 0);
        }

        /// <summary>Runs every live tick after everyone has steered: the pair moves as one until he goes down or breaks free.</summary>
        void WrapTick(double dt)
        {
            var car = Ball.Holder;
            if (car == null || car.WrapBy == null) return;
            var d = car.WrapBy;
            if (d.B.Down || car.B.Down) { ClearWrap(car); return; }
            car.WrapT += dt;
            double u = SimMath.Clamp(car.WrapT / car.WrapDur, 0, 1), k = 1 - 0.6 * u;
            car.B.Vx = car.WrapVx * k; car.B.Vz = car.WrapVz * k;
            // he pulls himself in to the runner instead of appearing against him
            double gap = SimMath.Hypot(car.WrapOx, car.WrapOz), to = gap + SimMath.Clamp(WrapGap - gap, -WrapPull * dt, WrapPull * dt);
            car.WrapOx *= to / gap; car.WrapOz *= to / gap;
            d.B.X = car.B.X + car.WrapOx; d.B.Z = car.B.Z + car.WrapOz;
            d.B.Vx = car.B.Vx; d.B.Vz = car.B.Vz;
            d.B.Face = DetMath.Atan2(-car.WrapOx, -car.WrapOz);
            if (car.WrapT < car.WrapDur) return;
            if (car.WrapBreaks)
            {
                // he tears loose: the tackler's grip slides off and he goes down
                ClearWrap(car);
                d.B.Down = true; d.Stun = 0.8; d.TackleCd = 0.8;
                car.Imm = 0.5;
                car.B.Vx = car.WrapVx * 1.6; car.B.Vz = car.WrapVz * 1.6;
                car.SetAct(Act.Stumble, 0.3, Rng.Next() < 0.5 ? -1 : 1);
                StatMissedTackle(d); WorkEscape(car, false);
                Emit(EvKind.Toast, "BROKE FREE!", car.B.X, car.B.Z);
                return;
            }
            FinishWrap(car, null);
        }

        /// <summary>The wrap ends with him on the ground; helper = a second man who arrived and finished it.</summary>
        void FinishWrap(Player car, Player helper)
        {
            var d = car.WrapBy;
            bool strip = car.WrapStrip;
            if (helper != null)
            {
                helper.SetAct(Act.Tackle, 0.5); helper.TackleCd = 0.5; helper.Lunge = false; helper.Diving = false;
                if (Stripping(helper) || !IsHuman(helper) && Rng.Next() < CpuGangStrip) strip = true;
            }
            var mv = (CarrierMove)car.WrapMove;
            ClearWrap(car);
            d.SetAct(Act.Tackle, 0.5);
            int helpers = helper != null ? 1 : 0;
            var team = d.Offense ? Off : Def;
            foreach (var o in team) if (o != d && o != helper && !o.B.Down && o.Eng == null && Dist(o, car) < 1.7) helpers++;
            double ff = ContactMath.FallForward(car.A.Weight, car.B.Speed / ArcadeRules.SpeedScale, d.A.Weight * (helper != null ? 2 : 1), 2, 1);
            double fall = SimMath.Clamp(ff * 0.35, -0.3, 0.5);
            if (helpers >= 2 || helper != null) Emit(EvKind.Toast, "GANG TACKLE");
            CompleteTackle(d, car, helpers, mv, car.WrapBehind, false, false, 0, strip, fall);
        }

        /// <summary>A second defender reaches a man who is already wrapped up: the pile goes down now.</summary>
        void GangFinish(Player car, Player helper) => FinishWrap(car, helper);

        /// <summary>Fumble odds when he goes down (expert panel, Dec 16: about 0.8-1 a game in a 42-snap game).</summary>
        double FumbleOdds(Player car, int helpers, CarrierMove mv, bool behind, bool big, bool hs, double hitPow, bool strip, bool sack)
        {
            double f = sack ? (PThrow != null ? 0.12 : 0.05) : FumbleBase;
            if (behind) f *= sack ? 1.5 : 2;
            if (helpers >= 2) f *= 1.6;
            if (mv != CarrierMove.None) f += 0.015;
            if (big) f += 0.01;
            if (car == QB && !sack) f *= 1.5;
            if (strip) f *= StripFumbleK;
            double mult = Attr.FumbleMult(car.A, Ctx(car));
            f *= (1 - (Eff(car, Rating.STR) - 60) / 200) * mult;
            if (hs) f += ContactMath.BigHitFumble(hitPow, false) * BigHitFumbleShare * mult;
            return SimMath.Clamp(f, 0, 0.6);
        }

        /// <summary>How close the two stand in a wrap (yards), and how fast the tackler closes up to that (yards a second).</summary>
        public double WrapGap = 0.78, WrapPull = 5;
        /// <summary>Share of his speed a wrapped runner keeps driving forward (before momentum).</summary>
        public double WrapDrive = 0.26;
        /// <summary>Share of fumbles the carrier smothers himself as he goes down (the offense keeps it, play over).</summary>
        public double FumbleFallOn = 0.25;

        /// <summary>Base fumble chance on an ordinary tackle (before Carrying, hits from behind, gang tackles).</summary>
        public double FumbleBase = 0.009;

        // ================================================================ injuries (career only)

        /// <summary>Career games only (Chris, Dec 16): now and then a man is shaken up after a big hit and sits a few
        /// snaps while a backup plays. Never in quick games, drills or head-to-head. The career star is never hurt.</summary>
        public bool Injuries { get; private set; }
        /// <summary>Chance a big hit shakes the ball carrier up (a late slide counts as a big hit).</summary>
        public double InjuryOnBigHit = 0.05;
        RosterSpot _protect;
        sealed class Hurt { public int Team, Slot; public bool Offense; public RosterSpot Starter; public int Snaps; }
        readonly System.Collections.Generic.List<Hurt> _hurt = new System.Collections.Generic.List<Hurt>();

        /// <summary>Turn injuries on; protect = the team / unit / slot of the career star (team -1: nobody protected).</summary>
        public void EnableInjuries(int team, bool offense, int slot)
        {
            Injuries = true;
            _protect = team >= 0 && slot >= 0 ? (offense ? Teams[team].Offense : Teams[team].Defense)[slot] : null;
        }

        /// <summary>After a big hit: maybe he's shaken up (out 2-4 snaps).</summary>
        void MaybeInjure(Player p, double odds)
        {
            if (!Injuries || p.Spot == null || p.Spot == _protect || Ot.Active) return;
            if (p.Offense && p.Spot == Teams[p.TeamIdx].TightEnd) return;   // he has no backup
            foreach (var h in _hurt) if (h.Team == p.TeamIdx && h.Offense == p.Offense && h.Slot == p.Slot) return;
            if (Rng.Next() >= odds) return;
            var team = Teams[p.TeamIdx];
            var unit = p.Offense ? team.Offense : team.Defense;
            var st = unit[p.Slot];
            unit[p.Slot] = Backup(st, p.TeamIdx * 31 + p.Slot);
            _hurt.Add(new Hurt { Team = p.TeamIdx, Offense = p.Offense, Slot = p.Slot, Starter = st, Snaps = 2 + (int)(Rng.Next() * 3) });
            Emit(EvKind.Toast, st.Name.ToUpperInvariant() + " IS SHAKEN UP", p.B.X, p.B.Z);
        }

        /// <summary>A play is set up: count down each hurt man's snaps on the sideline and send him back in when it's done.</summary>
        void InjuryTick()
        {
            for (int i = _hurt.Count - 1; i >= 0; i--)
            {
                var h = _hurt[i];
                if (--h.Snaps > 0) continue;
                var team = Teams[h.Team];
                (h.Offense ? team.Offense : team.Defense)[h.Slot] = h.Starter;
                _hurt.RemoveAt(i);
                Emit(EvKind.Info, h.Starter.Name.ToUpperInvariant() + " IS BACK IN");
            }
        }

        static readonly string[] BackupLast = { "Ellis", "Moreno", "Pratt", "Dunn", "Vaughn", "Keller", "Shaw", "Lyons", "Nash", "Ortiz" };

        /// <summary>The backup: the same position, about eight points lower across the board.</summary>
        static RosterSpot Backup(RosterSpot st, int k)
        {
            var a = new Athlete { Weight = st.Athlete.Weight };
            foreach (Rating r in Enum.GetValues(typeof(Rating)))
            {
                var v = st.Athlete.Ratings.Get(r);
                if (v.HasValue) a.Ratings.Set(r, SimMath.Clamp(v.Value - 8, 35, 99));
            }
            return new RosterSpot { Name = BackupLast[(k % BackupLast.Length + BackupLast.Length) % BackupLast.Length], Number = (st.Number + 40) % 100, Group = st.Group, Athlete = a, Overall = Math.Max(40, st.Overall - 8) };
        }
    }
}
