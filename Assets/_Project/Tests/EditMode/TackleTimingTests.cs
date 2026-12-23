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

        struct Lab { public double Odds, Made, Capped; public int N, Fumbles; public TackleTimingKind Kind; public double Approach; public bool HitStick; }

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

        /// <summary>One staged tackle. pressAt says whether to press on the tick that is this many before the no-press contact.</summary>
        static bool Run(uint seed, Angle angle, double tak, double btk, Func<int, bool> pressAt, int contact, Func<MatchInput, MatchInput> button, out Match.TackleTry got, out int tick, out bool fumble)
        {
            var m = Stage(seed, angle, tak, btk, out var car, out var me);
            Match.TackleTry t = default; bool have = false, fum = false;
            m.OnTackleTry = x => { if (!have && x.Human) { have = true; t = x; } };
            tick = 0;
            for (int i = 1; i <= 300 && !have && m.Phase == Phase.Live; i++)
            {
                car.MoveCd = 9;   // no jukes: only the tackle is on trial
                car.B.Vx = 0; car.B.Vz = angle == Angle.Rear ? 4 : 5; car.B.Face = 0;
                double lead = angle == Angle.Rear ? 0 : 0.35, dx = car.B.X - me.B.X, dz = car.B.Z + car.B.Vz * lead - me.B.Z, d = SimMath.Hypot(dx, dz);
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

        static Lab Many(Press p, Angle a = Angle.Front, double tak = 80, double btk = 80, Func<MatchInput, MatchInput> button = null, int n = 300)
        {
            var r = new Lab(); int made = 0, capped = 0;
            for (uint s = 1; s <= n; s++)
            {
                Assert.IsTrue(Run(s, a, tak, btk, null, 0, Tackle, out _, out int contact, out _), "he gets there");
                Assert.IsTrue(Run(s, a, tak, btk, Plan(p), contact, button ?? Tackle, out var t, out _, out bool fum), "and with the press");
                r.N++; r.Odds += SimMath.Clamp(t.P, 0.05, t.Cap); r.Approach += t.Approach; r.Kind = t.Timing; r.HitStick = t.HitStick;
                if (t.Made) made++; if (t.P >= t.Cap) capped++; if (fum) r.Fumbles++;
            }
            r.Odds /= r.N; r.Approach /= r.N; r.Made = made / (double)r.N; r.Capped = capped / (double)r.N;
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

        // ---------------------------------------------------------------- determinism and versions

        static MatchTape PlayTape(uint seed, int ticks, out ulong hash)
        {
            var m = new Match(League.Build(2, 4), League.Build(5, 9), seed, human: 0); var tape = new MatchTape(); var r = new SimRandom(seed + 1);
            int tries = 0; m.OnTackleTry = t => { if (t.Human) tries++; };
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
            Assert.Greater(tries, 0, "the tape has human tackles on it");
            hash = m.StateHash();
            return tape;
        }

        [Test]
        public void TheSameInputsAreTheSameGame()
        {
            for (uint s = 1; s <= 4; s++)
            {
                var tape = PlayTape(s, 60 * 60 * 12, out ulong h);
                PlayTape(s, 60 * 60 * 12, out ulong again);
                Assert.AreEqual(h, again, "played twice");
                var p = new MatchTape.Player(new Match(League.Build(2, 4), League.Build(5, 9), s, human: 0), MatchTape.FromBytes(tape.ToBytes()));
                p.RunTo(tape.Ticks, Dt);
                Assert.AreEqual(h, p.Match.StateHash(), "saved, loaded and replayed");
            }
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
            var sb = new StringBuilder("staged tackles, wrap: average odds after the ceiling (share at the ceiling)\n");
            foreach (var (tak, btk) in new[] { (70, 90), (80, 80), (90, 70) })
                foreach (Angle a in Enum.GetValues(typeof(Angle)))
                {
                    sb.Append($"{tak} v {btk} {a,-5}");
                    foreach (Press p in Enum.GetValues(typeof(Press))) { var x = Many(p, a, tak, btk, n: 60); sb.Append($"  {p} {100 * x.Odds:0} ({100 * x.Capped:0})"); }
                    sb.AppendLine();
                }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/tackle_timing.txt", sb.ToString());
            TestContext.WriteLine(sb.ToString());
        }
    }
}
