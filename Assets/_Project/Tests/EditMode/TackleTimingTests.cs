using System;
using System.IO;
using System.Text;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Tackle timing (Dec 23): the human's press has to matter. The lab tests stage one tackle, alone in the open, on a
    /// real match: same seeds, same start, same run at the carrier; only the button, the ratings or the angle differs.
    /// </summary>
    public class TackleTimingTests
    {
        const double Dt = 1.0 / 60;
        enum Angle { Front, Side, Rear }
        enum Press { None, Timed, Early, Late, Mash5, Mash8, Hold }

        struct Lab { public double Quality, Odds, Raw, Ceiling, Made, Capped, Max; public int N, Fumbles; public TackleTimingKind Kind; public double Approach; public bool HitStick, Diving; }

        // ---------------------------------------------------------------- the lab

        static Match Stage(uint seed, Angle angle, double tak, double btk, out Player car, out Player me)
        {
            var m = new Match(League.Build(1, 3), League.Build(6, 8), seed, new DrillMode { Kind = DrillKind.Tackle, Reps = DrillMode.NoLimit }, human: 0);
            for (int i = 0; i < 60 * 30; i++)
            {
                if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[0].Id);
                m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
                m.Events.Clear();
                if (m.Phase == Phase.Live && m.Ball.Holder != null && m.Ball.Holder.Offense && m.Ball.Holder != m.QB && m.Handed) break;
            }
            Assert.AreEqual(Phase.Live, m.Phase, "a run is under way");
            // the same man makes every one of these tackles, whoever the defense would have given the player on this snap
            if (m.CtrlOf(0).DRole != DefRole.DT2) m.Tick(new MatchInput { Select = (int)DefRole.DT2 + 1 }, Dt);
            Assert.AreEqual(DefRole.DT2, m.CtrlOf(0).DRole); Assert.AreEqual(Phase.Live, m.Phase);
            car = m.Ball.Holder; me = m.CtrlOf(0);
            int k = 0;
            foreach (var p in m.All)
            {
                p.Eng = null; p.Lunge = false; p.Diving = false; p.TackleCd = 0; p.Imm = 0; p.WrapBy = null; p.Wrapping = null; p.SetAct(Act.None, 0);
                if (p == car || p == me) { p.B.Down = false; p.Stun = 0; continue; }
                p.B.X = (k % 2 == 0 ? -1 : 1) * 24; p.B.Z = 5 + k++; p.B.Vx = p.B.Vz = 0; p.B.Down = true; p.Stun = 99;   // out of it, on the turf
            }
            car.B.X = 0; car.B.Z = 45; car.B.Vx = 0; car.B.Vz = 5; car.B.Face = 0;
            me.B.Vx = me.B.Vz = 0;
            if (angle == Angle.Front) { me.B.X = 0.3; me.B.Z = 57; }
            else if (angle == Angle.Side) { me.B.X = 8; me.B.Z = 51; }
            else { me.B.X = 0.3; me.B.Z = 40; }
            me.A.Ratings.Set(Rating.TAK, tak); car.A.Ratings.Set(Rating.BTK, btk);
            return m;
        }

        Act _move = Act.None;   // what the runner is doing the whole way in
        bool _turns;            // chased from behind, he turns side-on just before contact
        double _lead = 0.35;   // how far ahead of the runner he steers (seconds)

        /// <summary>One staged tackle. pressAt says whether to press on the tick that is this many before the no-press contact.</summary>
        bool Run(uint seed, Angle angle, double tak, double btk, Func<int, bool> pressAt, int contact, Func<MatchInput, MatchInput> button, out Match.TackleTry got, out int tick, out bool fumble, Action<Match> setup = null)
        {
            var m = Stage(seed, angle, tak, btk, out var car, out var me); setup?.Invoke(m);
            Match.TackleTry t = default; bool have = false, fum = false;
            m.OnTackleTry = x => { if (!have && x.Human) { have = true; t = x; } };
            tick = 0;
            for (int i = 1; i <= 300 && !have && m.Phase == Phase.Live; i++)
            {
                car.MoveCd = 9;   // no jukes: only the tackle is on trial
                if (_move != Act.None) car.SetAct(_move, 1);
                car.B.Vx = 0; car.B.Vz = angle == Angle.Rear ? 4 : 5; car.B.Face = 0;
                double lead = angle == Angle.Rear ? 0 : _lead, dx = car.B.X - me.B.X, dz = car.B.Z + car.B.Vz * lead - me.B.Z, d = SimMath.Hypot(dx, dz);
                if (_turns && d < 1.7) car.B.Face = Math.PI / 2;
                var inp = new MatchInput { MoveX = dx / d, MoveZ = dz / d };
                if (pressAt != null && pressAt(contact - i)) inp = button(inp);
                m.Tick(inp, Dt);
                tick = i;
            }
            for (int i = 0; i < 90 && have && m.Phase == Phase.Live; i++)
            {
                foreach (var e in m.Events) if (e.Text == "FUMBLE!" || e.Text == "STRIPPED!" || e.Text.StartsWith("FUMBLE...")) fum = true;
                m.Events.Clear();
                if (fum) break;
                m.Tick(new MatchInput { MoveX = 0.2 }, Dt);
            }
            foreach (var e in m.Events) if (e.Text == "FUMBLE!" || e.Text == "STRIPPED!" || e.Text.StartsWith("FUMBLE...")) fum = true;
            got = t; fumble = fum;
            return have;
        }

        static Func<int, bool> Plan(Press p)
        {
            switch (p)
            {
                case Press.Timed: return k => k == 14;
                case Press.Early: return k => k == 46;
                case Press.Late: return k => k == 0;
                case Press.Mash5: return k => k <= 46 && k % 12 == 2;
                case Press.Mash8: return k => k <= 46 && k % 7 == 6;
                case Press.Hold: return k => k <= 46;
                default: return null;
            }
        }

        static MatchInput Tackle(MatchInput i) { i.Action = true; return i; }
        static MatchInput Hit(MatchInput i) { i.Action = true; i.HitStick = true; return i; }
        static MatchInput Strip(MatchInput i) { i.Pick = true; return i; }

        Lab Many(Press p, Angle a = Angle.Front, double tak = 80, double btk = 80, Func<MatchInput, MatchInput> button = null, int n = 300, Action<Match> setup = null, uint first = 1) => Many(Plan(p), a, tak, btk, button, n, setup, first);

        Lab Many(Func<int, bool> plan, Angle a = Angle.Front, double tak = 80, double btk = 80, Func<MatchInput, MatchInput> button = null, int n = 300, Action<Match> setup = null, uint first = 1)
        {
            var r = new Lab(); int made = 0, capped = 0;
            for (uint s = first; s < first + n; s++)
            {
                Assert.IsTrue(Run(s, a, tak, btk, null, 0, Tackle, out _, out int contact, out _), "he gets there");
                Assert.IsTrue(Run(s, a, tak, btk, plan, contact, button ?? Tackle, out var t, out _, out bool fum, setup), "and with the press");
                r.N++; r.Odds += t.Final; r.Raw += t.P; r.Ceiling += t.Cap; r.Approach += t.Approach; r.Quality += t.Quality; r.Kind = t.Timing; r.HitStick = t.HitStick; r.Diving = t.Diving;
                if (t.Made) made++; if (t.OverCap) capped++; if (t.AtMax) r.Max++; if (fum) r.Fumbles++;
            }
            r.Odds /= r.N; r.Raw /= r.N; r.Ceiling /= r.N; r.Max /= r.N; r.Approach /= r.N; r.Quality /= r.N; r.Made = made / (double)r.N; r.Capped = capped / (double)r.N;
            return r;
        }

        // ---------------------------------------------------------------- does the button matter

        [Test]
        public void GoodTimingBeatsEveryOtherPress()
        {
            Lab timed = Many(Press.Timed, Angle.Side), square = Many(Press.Timed, n: 60);
            Assert.AreEqual(TackleTimingKind.Good, timed.Kind);
            foreach (var (p, kind) in new[] { (Press.None, TackleTimingKind.None), (Press.Early, TackleTimingKind.Early), (Press.Late, TackleTimingKind.Late), (Press.Mash5, TackleTimingKind.Mashed), (Press.Mash8, TackleTimingKind.Mashed), (Press.Hold, TackleTimingKind.Early) })
            {
                var x = Many(p, Angle.Side);
                Assert.AreEqual(kind, x.Kind, $"{p} is read as {kind}");
                Assert.Greater(timed.Odds, x.Odds + 0.08, $"timed against {p}: odds");
                Assert.Greater(timed.Made, x.Made + 0.04, $"timed against {p}: tackles that held");
                Assert.Greater(square.Odds, Many(p, n: 60).Odds + 0.03, $"timed against {p}, square on: the easiest tackle forgives most");
            }
            Assert.Greater(timed.Odds, 0.88, "a good press is reliable");
            Assert.Greater(Many(Press.None, Angle.Side).Odds, 0.6, "running into him without a press still works more often than not");
        }

        [Test]
        public void RatingsMatterWhateverTheTiming()
        {
            foreach (var p in new[] { Press.None, Press.Early, Press.Late, Press.Timed })
                foreach (Angle a in Enum.GetValues(typeof(Angle)))
                {
                    double weak = Many(p, a, 70, 90, n: 60).Odds, even = Many(p, a, 80, 80, n: 60).Odds, strong = Many(p, a, 90, 70, n: 60).Odds;
                    Assert.Greater(even, weak + 0.02, $"{p} {a}: 80 v 80 over 70 v 90");
                    Assert.Greater(strong, even + 0.02, $"{p} {a}: 90 v 70 over 80 v 80");
                }
        }

        [Test]
        public void AngleMatters()
        {
            foreach (var p in new[] { Press.None, Press.Timed })
            {
                // a hard matchup, where the ceiling hides the angle least
                Lab f = Many(p, Angle.Front, 70, 90, n: 100), s = Many(p, Angle.Side, 70, 90, n: 100), r = Many(p, Angle.Rear, 70, 90, n: 100);
                Assert.Greater(f.Approach, 0.4, "front"); Assert.That(s.Approach, Is.InRange(-0.3, 0.4), "side"); Assert.Less(r.Approach, -0.3, "rear");
                // timed, front and side both reach the ceiling even here; from behind stays under it
                if (p == Press.None) Assert.Greater(f.Odds, s.Odds + 0.03, "front over side");
                Assert.Greater(f.Odds, r.Odds + 0.02, $"{p}: front over rear");
            }
        }

        [Test]
        public void AMismatchWithoutAPressIsHardNotHopeless()
        {
            // the review's case: 70 Tackling, 90 Break Tackle, from the side, no press (36% in the first proposal)
            double none = Many(Press.None, Angle.Side, 70, 90, n: 100).Odds;
            Assert.That(none, Is.InRange(0.42, 0.6));
            Assert.Greater(Many(Press.Timed, Angle.Side, 70, 90, n: 100).Odds, none + 0.15, "and timing it is still the way to win it");
        }

        [Test]
        public void HitStickIsRiskierAndHitsHarder()
        {
            Lab wrap = Many(Press.Timed, Angle.Side), hit = Many(Press.Timed, Angle.Side, button: Hit), bad = Many(Press.Early, Angle.Side, button: Hit);
            Assert.IsTrue(hit.HitStick && bad.HitStick, "a badly timed hit stick is still a hit stick");
            Assert.Less(hit.Odds, wrap.Odds - 0.05, "it misses more than a wrap");
            Assert.AreEqual(TackleTiming.HitStickLoss, hit.Odds - bad.Odds, 0.12, "bad timing costs it up to 22 points");
            Assert.Greater(hit.Odds, bad.Odds + 0.08);
            Lab w = Many(Press.Timed), h = Many(Press.Timed, button: Hit);
            Assert.Greater(h.Fumbles, w.Fumbles + 5, "square on, it jars the ball loose more");
        }

        [Test]
        public void StripUsesTheSameTiming()
        {
            Lab good = Many(Press.Timed, button: Strip), early = Many(Press.Early, button: Strip), mash = Many(Press.Mash8, button: Strip), wrap = Many(Press.Timed);
            Assert.Greater(good.Odds, early.Odds + 0.05); Assert.Greater(good.Odds, mash.Odds + 0.05);
            Assert.Less(good.Odds, wrap.Odds - 0.03, "going for the ball loosens the tackle");
        }

        // ---------------------------------------------------------------- an early press gains nothing from its lunge (Dec 24)

        static readonly (double, double)[] Matchups = { (70, 90), (80, 80), (90, 70) };

        [Test]
        public void AnEarlyPressNeverBeatsNoPress([Values] AngleOf from)
        {
            // the same tackles, seed for seed. 46 to 100 ticks is 0.8 to 1.7 seconds before he'd have reached the runner
            var a = (Angle)from;
            foreach (var (tak, btk) in Matchups)
            {
                double none = Many(Press.None, a, tak, btk, n: 40).Odds;
                foreach (int k in new[] { 46, 50, 55, 60, 65, 80, 100 })
                {
                    var x = Many(t => t == k, a, tak, btk, n: 40);
                    Assert.LessOrEqual(x.Odds, none + 1e-9, $"{a}, {tak} v {btk}: pressed {k} ticks early");
                }
                foreach (var p in new[] { Press.Hold, Press.Mash5, Press.Mash8 })
                    Assert.LessOrEqual(Many(p, a, tak, btk, n: 40).Odds, none + 1e-9, $"{a}, {tak} v {btk}: {p}");
            }
        }

        [Test]
        public void AnEarlyLungeIsNotScoredAsBetterTimed([Values] AngleOf from)
        {
            // the lunge brings the contact forward; the press must not be rated on that shorter wait
            var a = (Angle)from;
            foreach (int k in new[] { 46, 55 })
            {
                Lab x = Many(t => t == k, a, n: 20);
                Assert.AreEqual(TackleTimingKind.Early, x.Kind); Assert.Less(x.Quality, TackleTiming.NoPress, $"{a}, {k} ticks early: worth less than no press");
            }
        }

        [Test]
        public void AGoodPressKeepsItsLeadFromEveryAngle([Values] AngleOf from)
        {
            // measured on 4dea18a, the build before the early press was fixed: a good press has to come out the same
            var a = (Angle)from;
            // (Phase 2, milestone 2: the contact geometry under the timing changed, and with it 70 v 90 from the side, 0.841
            // before, and from behind, 0.822, and 80 v 80 from behind, 0.911)
            // (Dec 28: a well timed press earns TackleLift too; up to 0.009 more)
            var was = new[] { new[] { 0.861, 0.913, 0.964 }, new[] { 0.857, 0.913, 0.964 }, new[] { 0.841, 0.914, 0.966 } }[(int)a];
            for (int i = 0; i < Matchups.Length; i++)
            {
                var (tak, btk) = Matchups[i];
                Lab good = Many(Press.Timed, a, tak, btk, n: 40);
                Assert.AreEqual(TackleTimingKind.Good, good.Kind); Assert.AreEqual(was[i], good.Odds, 0.001, $"{a}, {tak} v {btk}: unchanged");
                Assert.Greater(good.Odds, Many(Press.None, a, tak, btk, n: 40).Odds + 0.04, "over no press");
                Assert.Greater(good.Odds, Many(Press.Early, a, tak, btk, n: 40).Odds + 0.05, "over an early one");
            }
        }

        [Test]
        public void TheHeadStartOnlyMakesAPressEarlier()
        {
            const double W = 0.38;
            Assert.AreEqual(0, TackleTiming.HeadStart(0, 9, 7, 0, 5), 1e-12);
            Assert.AreEqual(0.08, TackleTiming.HeadStart(0.1, 9, 7, 0.2, 5), 1e-12, "0.4 yards further, closing at 5 yards a second");
            Assert.AreEqual(TackleTiming.MaxHeadStart, TackleTiming.HeadStart(0.5, 9, 7, 0.2, -3), 1e-12, "a runner he'd never have caught");
            for (double age = 0; age < 1.4; age += 0.02)
            {
                double plain = TackleTiming.Quality(age, 0, W, out _), q = TackleTiming.Quality(age, 0.15, 0, W, out _);
                Assert.LessOrEqual(q, plain + 1e-12);
                if (age + 0.15 <= W) Assert.AreEqual(plain, q, 1e-12, "inside the window, or late, nothing changes");
            }
        }

        [Test]
        public void APressScoredNoBetterThanNoneNeverBeatsIt([Values] AngleOf from)
        {
            // every tick around the point where an early press is worth exactly as much as none
            var a = (Angle)from; int close = 0;
            _lead = 0;   // straight at him: aimed ahead, a man coming from the front turns and brakes just before a no-press contact
            try
            {
                foreach (var (tak, btk) in new[] { (70.0, 90.0), (74, 82), (77, 85), (80, 80), (83, 79), (88, 84), (90, 70) })
                {
                    double none = Many(Press.None, a, tak, btk, n: 1).Odds;
                    for (int k = 26; k <= 60; k++)
                    {
                        var x = Many(t => t == k, a, tak, btk, n: 1);
                        if (x.Quality > TackleTiming.NoPress) continue;
                        if (x.Quality > 0.605) close++;
                        Assert.LessOrEqual(x.Odds, none + 1e-9, $"{a}, {tak} v {btk}: pressed {k} ticks early, quality {x.Quality:0.0000}");
                    }
                }
            }
            finally { _lead = 0.35; }
            Assert.Greater(close, 0, "some come just short of no press");
        }

        [Test]
        public void NorDoesItAgainstAMove([Values] AngleOf from, [Values(Act.StiffArm, Act.Juke, Act.Spin)] Act move) => NeverBeatsNoPress((Angle)from, move, false);

        [Test]
        public void NorWhenAManChasedTurnsAtTheEnd([Values(Act.StiffArm, Act.Juke, Act.Spin)] Act move) => NeverBeatsNoPress(Angle.Rear, move, true);

        void NeverBeatsNoPress(Angle a, Act move, bool turns)
        {
            // Dec 25: a lunge from farther out is a short dive, and a dive goes under a stiff arm
            int dives = 0;
            _lead = 0; _move = move; _turns = turns;
            try
            {
                foreach (var (tak, btk) in new[] { (70.0, 90.0), (80, 80), (95, 82) })
                {
                    double none = Many(Press.None, a, tak, btk, n: 1).Odds;
                    foreach (var hold in new[] { false, true })
                        for (int k = 14; k <= 60; k++)
                        {
                            var x = Many(t => t == k || hold && t < k && (k - t) % 10 == 0, a, tak, btk, n: 1);
                            if (x.Quality > TackleTiming.NoPress || x.Kind == TackleTimingKind.Late) continue;
                            if (x.Diving) dives++;
                            Assert.LessOrEqual(x.Odds, none + 1e-9, $"{a}, {move}, {tak} v {btk}: pressed {k} ticks early{(hold ? " and tapped" : "")}, {x.Kind}, dive {x.Diving}");
                        }
                }
            }
            finally { _lead = 0.35; _move = Act.None; _turns = false; }
            if (a == Angle.Rear) Assert.Greater(dives, 0, "some were short dives");
        }

        [Test]
        public void ABadPressDoesntStraightenABadLine([Values] AngleOf from, [Values] bool mashed)
        {
            // Dec 27: two men reach the runner at one spot, at one speed, off one bad line. One never pressed. The other pressed
            // badly, and his lunge turned him square into the runner: worth nothing to him, also when it made him no faster
            int straightened = 0;
            foreach (var (tak, btk) in Matchups)
                foreach (double speed in new[] { 5.0, 7, 9 })
                    foreach (double off in new[] { -1.2, -0.9, -0.6, 0.6, 0.9, 1.2 })
                    {
                        var none = AtContact((Angle)from, tak, btk, speed, off, false, false);
                        var bad = AtContact((Angle)from, tak, btk, speed, off, true, mashed);
                        string what = $"{from}, {tak} v {btk}, {speed} yd/s, {off} rad off line";
                        Assert.AreEqual(TackleTimingKind.None, none.Timing); Assert.AreEqual(mashed ? TackleTimingKind.Mashed : TackleTimingKind.Early, bad.Timing);
                        Assert.Less(bad.Quality, TackleTiming.NoPress, what);
                        if (bad.Glance < none.Glance - 0.1) straightened++;
                        Assert.LessOrEqual(bad.Final, none.Final + 1e-9, what);
                    }
            Assert.Greater(straightened, 5, "the lunges did straighten him");
        }

        /// <summary>
        /// The tackle try at a contact set up by hand, 0.77 seconds after an early press, or 0.4 seconds after the first of four taps. The match's
        /// own method is called straight, because a tick would move the two men differently and it wouldn't be the same contact.
        /// </summary>
        static Match.TackleTry AtContact(Angle a, double tak, double btk, double speed, double off, bool press, bool mashed)
        {
            var m = Stage(1, a, tak, btk, out var car, out var me);
            me.B.X = 0; me.B.Z = car.B.Z + 25;   // too far off for a lunge of his own
            for (int i = 0; i < 46; i++)
            {
                car.MoveCd = 9; car.B.X = 0; car.B.Vx = 0; car.B.Vz = 1; car.B.Face = 0;
                var inp = new MatchInput();
                m.Tick(press && (mashed ? i >= 22 && (i - 22) % 6 == 0 : i == 0) ? Tackle(inp) : inp, Dt);
            }
            Assert.AreEqual(Phase.Live, m.Phase); Assert.IsFalse(me.Lunge); Assert.AreSame(me, m.CtrlOf(0));
            double from = a == Angle.Front ? 0 : a == Angle.Side ? Math.PI / 2 : Math.PI;   // where he is, seen from the runner
            car.B.Vx = 0; car.B.Vz = a == Angle.Rear ? 2 : 5; car.B.Face = 0; car.SetAct(Act.None, 0);
            me.B.X = car.B.X + Math.Sin(from); me.B.Z = car.B.Z + Math.Cos(from);
            double vx = Math.Sin(from + Math.PI + off) * speed, vz = Math.Cos(from + Math.PI + off) * speed;
            me.B.Vx = vx; me.B.Vz = vz;
            if (press)
            {
                me.Lunge = true; me.RunSpeed = me.B.Speed; me.RunVx = vx; me.RunVz = vz; me.LungeAt = m.PlayT;
                // at the same speed, but closing straight on him
                double cz = car.B.Vz, sx = -Math.Sin(from), sz = -Math.Cos(from), along = cz * sz, across = cz * cz - along * along;
                double close = Math.Sqrt(speed * speed - across) - along;
                me.B.Vx = sx * close; me.B.Vz = cz + sz * close;
            }
            Match.TackleTry got = default; bool have = false;
            m.OnTackleTry = x => { have = true; got = x; };
            typeof(Match).GetMethod("AttemptTackle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(m, new object[] { me, car, false });
            Assert.IsTrue(have);
            return got;
        }

        [Test]
        public void ASternChaseGetsALongerWindow()
        {
            // Dec 28: closing slowly from behind, the lunge takes longer to land, so the press is given longer
            Assert.AreEqual(TackleTiming.ChaseSlack, TackleTiming.Chase(1, 0.5), 1e-12); Assert.AreEqual(TackleTiming.ChaseSlack, TackleTiming.Chase(1, -2), 1e-12, "not gaining at all");
            Assert.AreEqual(0, TackleTiming.Chase(1, 3), "closing like anyone else"); Assert.AreEqual(0, TackleTiming.Chase(0, 0.5), "from the front");
            for (double c = -1; c < 5; c += 0.1) Assert.LessOrEqual(TackleTiming.Chase(1, c + 0.1), TackleTiming.Chase(1, c) + 1e-12);
        }

        [Test]
        public void AWellTimedTackleHolds([Values] AngleOf from)
        {
            // Dec 28: a tackle that lands can still be torn out of. That second roll knew nothing of the press, and one in six
            // got away from behind
            int[] slips = new int[2], held = new int[2];
            for (int k = 0; k < 2; k++)
                for (uint s = 1; s <= 400; s++)
                {
                    var m = Stage(s, (Angle)from, 80, 80, out var car, out var me);
                    typeof(Match).GetMethod("StartWrap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        .Invoke(m, new object[] { me, car, 0.0, from == AngleOf.Rear, from == AngleOf.Front ? 0.0 : 1.0, CarrierMove.None, false, k == 1 });
                    if (car.WrapBreaks) slips[k]++; else held[k]++;
                }
            Assert.Less(slips[0], 400 * 0.13, "under one in eight"); Assert.Greater(slips[0], 0, "never certain");
            Assert.Less(slips[1], slips[0] * 0.7, "and a good press holds him better");
        }

        [Test]
        public void BreakingATackleCostsTheRunnerHisSpeed()
        {
            Assert.Less(ContactMath.BreakKeep(60), 0.5); Assert.AreEqual(0.7, ContactMath.BreakKeep(90), 1e-9);
            for (double b = 40; b < 99; b++) Assert.LessOrEqual(ContactMath.BreakKeep(b), ContactMath.BreakKeep(b + 1));
            Assert.Less(ContactMath.BreakKeep(99), 0.8, "less than anyone kept before Dec 28");
        }

        [Test]
        public void TheLungeIsCreditedFromNoPressUp()
        {
            Assert.AreEqual(0, TackleTiming.LungeCredit(0.5)); Assert.AreEqual(0, TackleTiming.LungeCredit(TackleTiming.NoPress));
            Assert.AreEqual(0.5, TackleTiming.LungeCredit(0.81), 1e-9); Assert.AreEqual(1, TackleTiming.LungeCredit(1), 1e-12);
        }

        public enum AngleOf { Front, Side, Rear }

        // ---------------------------------------------------------------- the press record and the curve

        [Test]
        public void MashingNeverRefreshesTheTime()
        {
            var a = new TacklePress(); a.Clear();
            Assert.IsFalse(a.Live(1));
            double t = 1; for (int i = 0; i < 20; i++, t += 0.2) a.Press(t, TacklePress.Button.Tackle);
            Assert.AreEqual(t - 1, a.Age(t), 1e-9, "still timed from the first press"); Assert.AreEqual(19, a.Repeats);
            Assert.IsTrue(a.Live(t), "and still an attempt, not a tackle nobody pressed for");
            a.Press(t + TackleTiming.AttemptGap + 0.3, TacklePress.Button.Tackle);
            Assert.AreEqual(0, a.Repeats, "after a pause it is a new try"); Assert.AreEqual(0, a.Age(t + TackleTiming.AttemptGap + 0.3), 1e-9);
        }

        [Test]
        public void HoldingIsOnePressAndAFlickIsNotMashing()
        {
            var a = new TacklePress(); a.Clear();
            for (int i = 0; i < 60; i++) a.Press(2 + i * Dt, TacklePress.Button.Tackle);
            Assert.AreEqual(0, a.Repeats); Assert.AreEqual(59 * Dt, a.Age(2 + 59 * Dt), 1e-9, "timed from when it went down");
            a.Clear(); a.Press(2, TacklePress.Button.Tackle); a.Press(2.12, TacklePress.Button.HitStick);
            Assert.AreEqual(0, a.Repeats, "TACKLE flicked up into a hit stick"); Assert.AreEqual(0.2, a.Age(2.2), 1e-9);
            a.Press(2.3, TacklePress.Button.HitStick); a.Press(2.4, TacklePress.Button.Tackle);
            Assert.AreEqual(2, a.Repeats, "but going back and forth is mashing");
        }

        [Test]
        public void TheCurveHasTheReviewedShape()
        {
            const double W = 0.38;
            double Q(double age, int rep = 0) => TackleTiming.Quality(age, rep, W, out _);
            Assert.AreEqual(0.65, Q(0), 1e-9); Assert.AreEqual(0.825, Q(0.04), 1e-9); Assert.AreEqual(1, Q(0.08), 1e-9);
            Assert.AreEqual(1, Q(W), 1e-9); Assert.AreEqual(0.75, Q(W + 0.175), 1e-9); Assert.AreEqual(0.5, Q(W + 0.35), 1e-9); Assert.AreEqual(0.5, Q(3), 1e-9);
            Assert.AreEqual(0.8, Q(0.2, 1), 1e-9); Assert.AreEqual(0.6, Q(0.2, 2), 1e-9); Assert.AreEqual(0.5, Q(0.2, 9), 1e-9);
            Assert.AreEqual(0.62, TackleTiming.NoPress);
            for (double p = -0.2; p < 1; p += 0.01) Assert.Greater(TackleTiming.Soften(p + 0.01), TackleTiming.Soften(p), "a better matchup is always better");
        }

        // ---------------------------------------------------------------- the soft cap

        [Test]
        public void TheSoftCapSqueezesInsteadOfCutting()
        {
            const double C = 0.92, K = C - 0.10, Max = TackleTiming.WrapCap;
            double F(double p, double c = C) => TackleTiming.SoftCap(p, c);
            // below and where the bend starts nothing changes
            Assert.AreEqual(0.05, F(-0.3)); Assert.AreEqual(0.62, F(0.62)); Assert.AreEqual(K, F(K), 1e-12);
            // it leaves that point without a jump or a kink
            Assert.AreEqual(K + 1e-6, F(K + 1e-6), 1e-9);
            // above it: k + 0.10(1 - exp(-(p - k) / 0.10))
            Assert.AreEqual(K + 0.10 * (1 - Math.Exp(-1)), F(C), 1e-12);
            Assert.AreEqual(K + 0.10 * (1 - Math.Exp(-2)), F(C + 0.10), 1e-12);
            Assert.Greater(F(1.05), F(0.95) + 0.01, "over the old ceiling a better tackle is still better");
            // always rising, never past its ceiling, never more than the contest said
            for (double c = 0.70; c <= Max + 1e-9; c += 0.01)
                for (double p = 0; p < 1.3; p += 0.01)
                {
                    Assert.LessOrEqual(F(p, c), Math.Min(c, Max) + 1e-9); Assert.LessOrEqual(F(p, c), Math.Max(p, 0.05) + 1e-12, "it only ever takes away");
                    Assert.Greater(F(p + 0.01, c), F(p, c) - (p < 0.06 ? 1e-12 : 0));
                }
            // near the maximum, with a ceiling that is the maximum
            Assert.Less(F(1.2, Max), Max); Assert.Greater(F(1.2, Max), 0.96); Assert.IsFalse(TackleTiming.AtMaximum(F(1.2, Max)));
            Assert.AreEqual(Max, F(9, Max), 1e-12); Assert.IsTrue(TackleTiming.AtMaximum(F(9, Max)));
        }

        [Test]
        public void OnlyAHumansStandingTackleGetsTheSoftCap()
        {
            int cpu = 0, soft = 0, hard = 0;
            void Check(Match.TackleTry t)
            {
                Assert.AreEqual(t.P > t.Cap, t.OverCap); Assert.AreEqual(TackleTiming.AtMaximum(t.Final), t.AtMax);
                if (t.Human && !t.Diving && !t.HitStick) { Assert.IsTrue(t.Soft); Assert.AreEqual(TackleTiming.SoftCap(t.P, t.Cap), t.Final, 1e-12); if (t.OverCap) { Assert.Less(t.Final, t.Cap); Assert.Greater(t.Final, t.Cap - 0.04, "just under it"); soft++; } return; }
                Assert.IsFalse(t.Soft);
                Assert.AreEqual(ContactMath.TackleCeiling(t.Btk, t.Diving && !t.HitStick), t.Cap, 1e-12, "the reference ceiling, nothing added");
                Assert.AreEqual(SimMath.Clamp(t.P, 0.05, t.Cap), t.Final, 1e-12, "and a hard limit");
                if (t.Human) hard++; else cpu++;
            }
            var m = new Match(League.Build(1, 3), League.Build(6, 8), 11, human: -1); m.OnTackleTry = Check;
            for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) { m.Tick(default, Dt); m.Events.Clear(); }
            Assert.Greater(cpu, 20);
            for (uint s = 1; s <= 25; s++)
            {
                Assert.IsTrue(Run(s, Angle.Side, 80, 80, null, 0, Tackle, out _, out int contact, out _));
                foreach (var b in new Func<MatchInput, MatchInput>[] { Tackle, Strip, Hit, Dive })
                { Assert.IsTrue(Run(s, Angle.Side, 80, 80, Plan(Press.Timed), contact, b, out var t, out _, out _)); Check(t); }
            }
            Assert.Greater(soft, 20); Assert.Greater(hard, 20);
        }

        [Test]
        public void TheDiveButtonKeepsItsOdds()
        {
            // measured on 04eec99, the build before any of the timing work: the average odds before the ceiling and the
            // tackles made in 40 staged layouts, with DIVE alone and with a TACKLE press on the same tick
            foreach (var (a, tackleFirst, odds, made) in DiveBefore)
            {
                double sum = 0; int n = 0;
                for (uint s = 1; s <= 40; s++)
                {
                    Assert.IsTrue(RunDive(s, a, tackleFirst, out var t));
                    Assert.IsTrue(t.LayOut); Assert.IsFalse(t.Soft); Assert.AreEqual(TackleTimingKind.None, t.Timing);
                    sum += t.P; if (t.Made) n++;
                }
                TestContext.WriteLine($"{a} {tackleFirst}: {sum / 40:0.000000} {n}");
                Assert.AreEqual(odds, sum / 40, 1e-4, $"{a}, TACKLE first {tackleFirst}"); Assert.AreEqual(made, n);
            }
        }

        // milestone 3: Stage gives every layout to the same man now, so four values moved by up to 0.004;
        // both versions give exactly these (a7aff56 with this Stage was measured for it)
        // Phase 2, milestone 2: the angle is a curve now, so the odds before the ceiling moved, but not the tackles made
        // (before: 0.9945806, 1.0491000, 0.9847806, 1.1191000, 0.9847806, 1.1191000)
        // Dec 25: a dive no longer loses speed at a full run, so from the side he arrives faster (before: 0.9278920, 1.0741920)
        // Dec 28: TackleLift, and a dive that flies farther (before: 1.0188606, 1.0491000, 0.9398440, 1.0749710, 1.0091200,
        // 1.1191000); the ceiling still decides, so the tackles made are the same
        static readonly (Angle, bool, double, int)[] DiveBefore = 
        {
            (Angle.Front, false, 1.068889, 30), (Angle.Front, true, 1.099100, 30), (Angle.Side, false, 0.976373, 30),
            (Angle.Side, true, 1.113115, 30), (Angle.Rear, false, 1.034120, 30), (Angle.Rear, true, 1.144100, 30),
        };

        static bool RunDive(uint seed, Angle a, bool tackleFirst, out Match.TackleTry got)
        {
            var m = Stage(seed, a, 80, 80, out var car, out var me);
            Match.TackleTry t = default; bool have = false, dived = false;
            m.OnTackleTry = x => { if (!have && x.Human) { have = true; t = x; } };
            for (int i = 1; i <= 300 && !have && m.Phase == Phase.Live; i++)
            {
                car.MoveCd = 9; car.B.Vx = 0; car.B.Vz = a == Angle.Rear ? 4 : 5; car.B.Face = 0;
                double dx = car.B.X - me.B.X, dz = car.B.Z - me.B.Z, d = SimMath.Hypot(dx, dz);
                var inp = new MatchInput { MoveX = dx / d, MoveZ = dz / d };
                if (d < 3 && !dived) { inp.Dive = true; inp.Action = tackleFirst; dived = true; }
                m.Tick(inp, Dt);
            }
            got = t;
            return have;
        }

        static MatchInput Dive(MatchInput i) { i.Dive = true; return i; }

        // ---------------------------------------------------------------- attempts, in a live play

        [Test]
        public void AfterTheGapANewPressIsANewAttempt()
        {
            var a = new TacklePress(); a.Clear();
            a.Press(1, TacklePress.Button.Tackle); a.Press(1.3, TacklePress.Button.Tackle);
            Assert.AreEqual(1, a.Repeats); Assert.AreEqual(0.5, a.Age(1.5), 1e-9);
            a.Press(1.3 + TackleTiming.AttemptGap - 0.01, TacklePress.Button.Tackle);
            Assert.AreEqual(2, a.Repeats, "just inside the gap: the same attempt"); Assert.AreEqual(1, a.Age(2), 1e-9);
            double t = 1.3 + 2 * TackleTiming.AttemptGap + 0.01;
            a.Press(t, TacklePress.Button.Tackle);
            Assert.AreEqual(0, a.Repeats, "just past it: a new one, nothing carried over"); Assert.AreEqual(0.1, a.Age(t + 0.1), 1e-9);

            // STRIP doesn't move him, so both presses meet the same contact
            Lab once = Many(k => k == 14, Angle.Side, button: Strip, n: 60), again = Many(k => k == 14 || k == 14 + 40, Angle.Side, button: Strip, n: 60), quick = Many(k => k == 14 || k == 14 + 25, Angle.Side, button: Strip, n: 60);
            Assert.AreEqual(TackleTimingKind.Good, again.Kind); Assert.AreEqual(once.Odds, again.Odds, 1e-9, "0.67 s apart: as good as one press");
            Assert.AreEqual(TackleTimingKind.Early, quick.Kind); Assert.Less(quick.Odds, once.Odds - 0.03, "0.42 s apart: one attempt, timed from its first press");
        }

        [Test]
        public void HoldingIsNotTapping()
        {
            Lab once = Many(k => k == 14, Angle.Side, button: Strip, n: 60), held = Many(k => k <= 14, Angle.Side, button: Strip, n: 60), taps = Many(k => k <= 14 && k % 4 == 2, Angle.Side, button: Strip, n: 60);
            Assert.AreEqual(TackleTimingKind.Good, held.Kind); Assert.AreEqual(once.Odds, held.Odds, 1e-9, "held from the right moment: the same press");
            Assert.AreEqual(TackleTimingKind.Mashed, taps.Kind); Assert.Less(taps.Odds, once.Odds - 0.05);
            // and held from too far out it is early, never refreshed
            Assert.AreEqual(TackleTimingKind.Early, Many(k => k <= 46, Angle.Side, button: Strip, n: 20).Kind);
        }

        [Test]
        public void ANewDefenderInheritsNoTiming()
        {
            foreach (bool bySelect in new[] { false, true })
                foreach (var button in new Func<MatchInput, MatchInput>[] { Tackle, Hit, Strip })
                {
                    int same = 0;
                    for (uint s = 1; s <= 10; s++)
                    {
                        var with = Switched(s, bySelect, button, true, out double since);
                        Assert.IsTrue(with.Human); Assert.Less(since, TackleTiming.PressLife, "the old press would still have counted");
                        Assert.AreEqual(TackleTimingKind.None, with.Timing, $"select {bySelect}, seed {s}: the new man hasn't pressed");
                        Assert.AreEqual(TackleTiming.NoPress, with.Quality); Assert.IsFalse(with.HitStick);
                        if (Switched(s, bySelect, button, false, out _).Timing != TackleTimingKind.None) same++;
                    }
                    Assert.AreEqual(10, same, "a press after the switch is his own");
                }
        }

        /// <summary>The first man presses far from the play, then control goes to another man right by the carrier.</summary>
        static Match.TackleTry Switched(uint seed, bool bySelect, Func<MatchInput, MatchInput> button, bool pressBefore, out double since)
        {
            var m = Stage(seed, Angle.Rear, 80, 80, out var car, out var old);
            old.B.Z = 25;
            int role = Array.FindIndex(m.Def, d => d != old); var man = m.Def[role];
            man.B.Down = false; man.Stun = 0; man.B.X = 0.3; man.B.Z = 52; man.B.Vx = man.B.Vz = 0;
            Match.TackleTry t = default; bool have = false; double pressed = -9, at = 0;
            m.OnTackleTry = x => { if (!have) { have = true; t = x; at = m.PlayT; } };
            for (int i = 1; i <= 240 && !have && m.Phase == Phase.Live; i++)
            {
                car.MoveCd = 9; car.B.Vx = 0; car.B.Vz = 5; car.B.Face = 0;
                var inp = new MatchInput();
                if (i == (pressBefore ? 1 : 4)) { inp = button(inp); pressed = m.PlayT + Dt; }
                if (i == 3) { if (bySelect) inp.Select = role + 1; else inp.Switch = true; }
                m.Tick(inp, Dt);
                if (i == 3) Assert.AreSame(man, m.CtrlOf(0), "control moved");
            }
            Assert.IsTrue(have, "the new man gets there");
            since = at - pressed;
            return t;
        }

        [Test]
        public void SwitchingAwayDoesntHideAPress([Values] bool bySelect, [Values] AngleOf from)
        {
            var a = (Angle)from; int kept = 0, cpu = 0;
            _lead = 0;
            try
            {
                foreach (var (tak, btk) in Matchups)
                {
                    double none = Many(Press.None, a, tak, btk, n: 1).Odds;
                    Assert.IsTrue(Run(1, a, tak, btk, null, 0, Tackle, out _, out int contact, out _));
                    for (int j = 1; j <= 16; j++)
                    {
                        // sent in early, then control goes to a man far from the play, for good or for a moment
                        foreach (bool back in new[] { false, true })
                        {
                            var early = SwitchedAway(a, tak, btk, bySelect, back, k => k == 46, Tackle, contact, j, out bool lunging);
                            if (!lunging) continue;
                            kept++;
                            Assert.IsTrue(early.Human); Assert.AreEqual(TackleTimingKind.Early, early.Timing, $"{a} {tak} v {btk}, away {j} ticks before, back {back}");
                            Assert.LessOrEqual(early.Final, none + 1e-9, "no better than not pressing");
                        }
                        var good = SwitchedAway(a, tak, btk, bySelect, false, k => k == 14, Tackle, contact, j, out bool sent);
                        if (sent) { Assert.IsTrue(good.Human); Assert.Greater(good.Quality, 0.9, "on his own he can get there a moment later"); Assert.Greater(good.Final, none + 0.04, "and a good press isn't lost"); }
                        var hit = SwitchedAway(a, tak, btk, bySelect, false, k => k == 14, Hit, contact, j, out sent);
                        if (sent) Assert.IsTrue(hit.HitStick || hit.Diving, "a hit stick stays one");
                        // a man nobody sent in is the CPU's, as before
                        if (!SwitchedAway(a, tak, btk, bySelect, false, null, Tackle, contact, j, out _).Human) cpu++;
                    }
                }
            }
            finally { _lead = 0.35; }
            Assert.Greater(kept, 5); Assert.Greater(cpu, 5);
        }

        /// <summary>The human's man is on his way; control goes to a far man this many ticks before the no-press contact.</summary>
        static Match.TackleTry SwitchedAway(Angle a, double tak, double btk, bool bySelect, bool back, Func<int, bool> pressAt, Func<MatchInput, MatchInput> button, int contact, int leave, out bool lunging)
        {
            var m = Stage(1, a, tak, btk, out var car, out var me);
            int far = Array.FindIndex(m.Def, d => d != me), mine = Array.IndexOf(m.Def, me);
            var other = m.Def[far]; other.B.Down = false; other.Stun = 0; other.B.X = 20; other.B.Z = 25;
            Match.TackleTry t = default; bool have = false; lunging = false;
            m.OnTackleTry = x => { if (!have) { have = true; t = x; } };
            for (int i = 1; i <= 300 && !have && m.Phase == Phase.Live; i++)
            {
                car.MoveCd = 9; car.B.Vx = 0; car.B.Vz = a == Angle.Rear ? 4 : 5; car.B.Face = 0;
                var c = m.CtrlOf(0); double dx = car.B.X - c.B.X, dz = car.B.Z - c.B.Z, d = SimMath.Hypot(dx, dz);
                var inp = new MatchInput { MoveX = dx / d, MoveZ = dz / d };
                int k = contact - i;
                if (pressAt != null && pressAt(k)) inp = button(inp);
                if (k == leave) { lunging = me.Lunge; if (bySelect) inp.Select = far + 1; else inp.Switch = true; }
                if (back && k == leave - 2) inp.Select = mine + 1;
                m.Tick(inp, Dt);
            }
            Assert.IsTrue(have, "he still gets there");
            return t;
        }

        // Dec 28 (Chris): STRIP is "definitely a gamble where you'll most likely miss the tackle, but you have a chance to strip the
        // ball". Before, it was a tackle at 85% of its odds with three times the fumbles, and this test held it to that
        [TestCase(1u)]
        [TestCase(100001u)]
        public void StripIsAGamble(uint first)
        {
            const int n = 2000;
            (double Out, double Made, double Miss) Rate(Press p, Angle a)
            {
                int rip = 0, made = 0;
                for (uint s = first; s < first + n; s++)
                {
                    Assert.IsTrue(Run(s, a, 80, 80, null, 0, Tackle, out _, out int contact, out _));
                    Assert.IsTrue(Run(s, a, 80, 80, Plan(p), contact, Strip, out var t, out _, out bool fum));
                    Assert.IsTrue(t.Strip); Assert.IsFalse(t.Stripped && t.Made, "one or the other");
                    if (t.Stripped) { rip++; Assert.IsTrue(fum, "the ball is on the ground"); }
                    if (t.Made) made++;
                }
                return (rip / (double)n, made / (double)n, 1 - (rip + made) / (double)n);
            }
            foreach (var a in new[] { Angle.Front, Angle.Rear })
            {
                var good = Rate(Press.Timed, a); var early = Rate(Press.Early, a);
                TestContext.WriteLine($"{a}: timed {good}, early {early}");
                Assert.Greater(good.Miss, 0.5, "even timed right he most likely misses");
                Assert.That(good.Out, Is.InRange(0.10, 0.26), "but the ball can come out");
                Assert.Less(early.Out, good.Out, "timing helps the hands"); Assert.Greater(early.Miss, good.Miss, "and the tackle");
            }
        }

        // ---------------------------------------------------------------- determinism and versions

        static int _softTries;   // tackles on the tapes whose odds went through the soft cap

        static MatchTape PlayTape(uint seed, int ticks, out ulong hash)
        {
            var m = new Match(League.Build(2, 4), League.Build(5, 9), seed, human: 0); var tape = new MatchTape(); var r = new SimRandom(seed + 1);
            int tries = 0, soft = 0; m.OnTackleTry = t => { if (t.Human) { tries++; if (t.Soft && t.OverCap) soft++; } };
            while (tape.Ticks < ticks && m.Phase != Phase.Final)
            {
                if (m.NeedConvChoice) tape.Conv(m, false);
                if (m.NeedOffenseCall) tape.Offense(m, "curl");
                if (m.NeedDefenseCall) tape.Defense(m, DefenseCalls.Calls[0].Id);
                bool def = m.Phase == Phase.Live && m.HumanOnDefense && m.Ball.Holder != null && m.CtrlOf(0) != null;
                var i = new MatchInput { Snap = true, Auto = !def };
                if (def)
                {
                    var me = m.CtrlOf(0); double dx = m.Ball.X - me.B.X, dz = m.Ball.Z - me.B.Z, d = SimMath.Hypot(dx, dz) + 1e-6;
                    i.MoveX = dx / d; i.MoveZ = dz / d; i.Action = r.Next() < 0.08; i.HitStick = r.Next() < 0.3; i.Pick = r.Next() < 0.02;
                }
                tape.Tick(m, i, Dt); m.Events.Clear();
            }
            Assert.Greater(tries, 0, "the tape has human tackles on it"); _softTries += soft;
            hash = m.StateHash();
            return tape;
        }

        [Test]
        public void TheSameInputsAreTheSameGame()
        {
            _softTries = 0;
            // four games with tackles by the player in them: about one in 24 has none (rules 28: seed 3; rules 27: seed 19)
            foreach (uint s in new uint[] { 1, 2, 4, 5 })
            {
                var tape = PlayTape(s, 60 * 60 * 12, out ulong h);
                PlayTape(s, 60 * 60 * 12, out ulong again);
                Assert.AreEqual(h, again, "played twice");
                var p = new MatchTape.Player(new Match(League.Build(2, 4), League.Build(5, 9), s, human: 0), MatchTape.FromBytes(tape.ToBytes()));
                p.RunTo(tape.Ticks, Dt);
                Assert.AreEqual(h, p.Match.StateHash(), "saved, loaded and replayed");
            }
            Assert.Greater(_softTries, 0, "with tackles over the cap in them");
        }

        [Test]
        public void TapesAndLogsFromOtherRulesAreNotPlayed()
        {
            var tape = new MatchTape();
            tape.Tick(new Match(League.Build(2, 4), League.Build(5, 9), 1, human: 0), default, Dt);
            var bytes = tape.ToBytes();
            Assert.IsTrue(MatchTape.FromBytes(bytes).Playable);
            // a version-1 tape: the same bytes without the rules number
            var old = new MemoryStream(); old.Write(bytes, 0, 3); old.WriteByte(1); old.Write(bytes, 8, bytes.Length - 8);
            var back = MatchTape.FromBytes(old.ToArray());
            Assert.AreEqual(1, back.Rules); Assert.AreEqual(1, back.Ticks, "it still reads"); Assert.IsFalse(back.Playable);
            Assert.Throws<InvalidOperationException>(() => new MatchTape.Player(new Match(League.Build(2, 4), League.Build(5, 9), 1, human: 0), back));

            // and one from the first version of the tackle timing (rules 2), in today's file format
            var two = (byte[])bytes.Clone(); two[4] = 2; two[5] = two[6] = two[7] = 0;
            Assert.AreEqual(Match.RulesVersion, BitConverter.ToInt32(bytes, 4), "where the rules number is");
            back = MatchTape.FromBytes(two);
            Assert.AreEqual(2, back.Rules); Assert.IsFalse(back.Playable);

            var s = new MatchSession(new MatchSetup { Seed = 5, Home = 1, Away = 6, HomeSeed = 5, AwaySeed = 10, Human = 0 });
            for (int i = 0; i < 90; i++) s.Step();
            s.Finish();
            bytes = s.Log.ToBytes();
            Assert.AreEqual(-1, MatchSession.Replay(MatchLog.FromBytes(bytes)).firstBadTick);
            old = new MemoryStream(); old.Write(bytes, 0, 3); old.WriteByte(3); old.Write(bytes, 8, bytes.Length - 8);
            var log = MatchLog.FromBytes(old.ToArray());
            Assert.AreEqual(1, log.Rules); Assert.AreEqual(90, log.EndTick);
            Assert.Throws<InvalidOperationException>(() => MatchSession.Replay(log));
        }

        // ---------------------------------------------------------------- the numbers, for the report

        [Test]
        public void WriteTheLabReport()
        {
            var sb = new StringBuilder("staged tackles, wrap: average final odds (share over the ceiling before the soft cap / share at the 97% maximum)\n");
            foreach (var (tak, btk) in new[] { (70, 90), (80, 80), (90, 70) })
                foreach (Angle a in Enum.GetValues(typeof(Angle)))
                {
                    sb.Append($"{tak} v {btk} {a,-5}");
                    foreach (Press p in Enum.GetValues(typeof(Press))) { var x = Many(p, a, tak, btk, n: 60); sb.Append($"  {p} {100 * x.Odds:0} ({100 * x.Capped:0}/{100 * x.Max:0})"); }
                    sb.AppendLine();
                }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/tackle_timing.txt", sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }
    }
}
