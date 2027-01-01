using System;
using System.Linq;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Dec 28 (Chris): flicks off TACKLE on defense. Down turns the press into a dive, sideways into STRIP, or into SHED while he is blocked.</summary>
    public class DefenseFlickTests
    {
        const double Dt = 1.0 / 60;

        [Test]
        public void AFlickTravelsWithTheInput()
        {
            var i = new MatchInput { Flick = true, Pick = true, JukeDir = -1, BulletPower = 100, Select = 7, Catch = 3 };
            var q = InputCodec.Quantize(i);
            Assert.IsTrue(q.Flick && q.Pick); Assert.AreEqual(-1, q.JukeDir, 1e-9); Assert.AreEqual(100, q.BulletPower); Assert.AreEqual(7, q.Select);
            Assert.IsFalse(InputCodec.Quantize(new MatchInput { BulletPower = 100, Pick = true, Dive = true }).Flick);
            Assert.IsFalse(InputCodec.Same(i, new MatchInput { Pick = true, JukeDir = -1, BulletPower = 100, Select = 7, Catch = 3 }));
        }

        static Match NewGame(uint seed) => new Match(League.Build((int)(seed % 10), seed), League.Build((int)((seed + 3) % 10), seed + 5), seed, Difficulty.Pro, human: 0);

        /// <summary>Plays on by itself until the human's own man, a lineman, has been blocked this many ticks.</summary>
        static Match UntilBlocked(uint seed, int ticks)
        {
            var m = NewGame(seed); int held = 0;
            for (int i = 0; i < 60 * 60 * 10 && m.Phase != Phase.Final; i++)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) m.ChooseOffense("curl");
                if (m.NeedDefenseCall) m.ChooseDefense("zone");
                bool mine = m.DefHuman && !m.OffHuman && m.Kick == KickKind.None;
                var dl = m.Def[(int)DefRole.DL];
                var inp = new MatchInput { Snap = true, Auto = true };
                if (mine && m.Phase == Phase.PreSnap && m.CtrlOf(0) != dl) inp = new MatchInput { Select = (int)DefRole.DL + 1 };
                else if (mine && m.Phase == Phase.Live) inp = new MatchInput { MoveZ = -1 };
                m.Tick(inp, Dt); m.Events.Clear();
                held = mine && m.Phase == Phase.Live && m.CtrlOf(0) == dl && Match.IsBlocked(dl) && m.Ball.Holder == m.QB ? held + 1 : 0;
                if (held == ticks) return m;
            }
            Assert.Fail("never blocked"); return null;
        }

        static MatchInput Side(double dir) => new MatchInput { Flick = true, Pick = true, JukeDir = dir };

        [Test]
        public void ASidewaysFlickShedsABlockSometimes()
        {
            int shed = 0, held = 0, again = 0;
            for (uint s = 1; s <= 200; s++)
            {
                var m = UntilBlocked(s, 15); var me = m.CtrlOf(0); double dir = m.QB.B.X < me.B.X ? -1 : 1;
                m.Tick(Side(dir), Dt);
                bool off = m.Events.Any(e => e.Text == "SHED!"), no = m.Events.Any(e => e.Text == "HE HELD ON");
                Assert.IsTrue(off ^ no, "it works or it doesn't");
                if (off) { shed++; Assert.IsNull(me.Eng); Assert.Greater(me.B.Vx * dir, 0, "off on the side he flicked"); }
                else
                {
                    held++; Assert.IsNotNull(me.Eng); m.Events.Clear();
                    m.Tick(Side(dir), Dt);
                    if (m.CtrlOf(0) != me) continue;   // the throw moved control to another man, and he hasn't tried yet
                    again++;
                    Assert.IsFalse(m.Events.Any(e => e.Text == "SHED!" || e.Text == "HE HELD ON"), "he can't try again at once");
                }
            }
            TestContext.WriteLine($"shed {shed} of {shed + held}");
            Assert.Greater(again, held * 0.9, "nearly every second try was his own");
            Assert.That(shed / 200.0, Is.InRange(0.22, 0.55), "a real chance, never a sure thing");
        }

        [Test]
        public void ShedOddsRewardTimingAndTheBetterMan()
        {
            double O(double edge = 0, double age = 0.3, double toward = 2, int tries = 0) => BlockMath.ShedOdds(edge, age, toward, tries);
            Assert.Greater(O(), O(age: 0.02), "before the hands are on him"); Assert.Greater(O(), O(age: 1.2), "once he has settled");
            Assert.Greater(O(edge: 15), O() + 0.1); Assert.Less(O(edge: -15), O() - 0.1);
            Assert.Greater(O(), O(toward: -3), "away from the ball"); Assert.Greater(O(), O(tries: 1) * 2, "the second try is far worse");
            foreach (double e in new[] { -60.0, 60 }) Assert.That(O(edge: e), Is.InRange(BlockMath.ShedMin, BlockMath.ShedMax));
            // Chris, Dec 28: the rating decides it. Perfect timing doesn't make up for a poor one
            double Bsh(double b, double age = 0.3) => O(BlockMath.ShedEdge(b, 82, 85, 85), age);
            Assert.Less(Bsh(60), 0.1); Assert.That(Bsh(82), Is.InRange(0.3, 0.4)); Assert.Greater(Bsh(96), 0.55);
            Assert.Greater(Bsh(96, age: 1.2), Bsh(70) * 1.5, "a great shedder late beats a poor one on time");
        }

        [Test]
        public void EveryDefenderHasABlockSheddingRating()
        {
            foreach (uint seed in new uint[] { 1, 2, 3 })
                for (int t = 0; t < 10; t++)
                    foreach (var p in League.Build(t, seed).Defense) Assert.IsTrue(p.Athlete.Ratings.Get(Rating.BSH).HasValue, p.Group + " " + p.Name);
        }

        /// <summary>
        /// The human's man chases a runner from behind; the touch presses TACKLE, then the flick comes this many ticks later (-1: none).
        /// "flicked" is true for a flick that has something to change: he isn't being blocked, and the runner isn't already diving or sliding (for a STRIP: nor does he before contact),
        /// and he gets there before the flick has worn off. Regulation only: there are no fumbles, so no strips, in overtime.
        /// </summary>
        static Match.TackleTry Chase(uint seed, int flickAfter, MatchInput flick, out bool got, out bool flicked, bool button = false)
        {
            var m = NewGame(seed); Match.TackleTry t = default; bool have = false; int touch = -1, live = 0; double flickT = -99; bool fits = false, dived = false;
            m.OnTackleTry = x => { if (!have && x.Human) { have = true; t = x; dived = m.Ball.Holder != null && (m.Ball.Holder.DiveT >= 0 || m.Ball.Holder.SlideT >= 0); } };
            for (int i = 0; i < 60 * 60 * 40 && !have && m.Phase != Phase.Final && !m.Ot.Active; i++)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) m.ChooseOffense("curl");
                if (m.NeedDefenseCall) m.ChooseDefense("zone");
                var me = m.CtrlOf(0); var h = m.Ball.Holder; var inp = new MatchInput { Snap = true, Auto = true };
                bool on = m.Phase == Phase.Live && m.Kick == KickKind.None && m.DefHuman && !m.OffHuman && me != null && h != null && h.Offense && h != m.QB;
                if (!on) { touch = -1; live = 0; fits = false; }
                else
                {
                    live++;
                    double dx = h.B.X - me.B.X, dz = h.B.Z - me.B.Z, d = Math.Max(1e-6, SimMath.Hypot(dx, dz));
                    inp = new MatchInput { MoveX = dx / d, MoveZ = dz / d, Turbo = d > 3 };
                    if (touch < 0 && d < 2.5 && me.Eng == null && !me.B.Down) { touch = live; if (button) inp.Dive = true; else inp.Action = true; }
                    if (touch >= 0 && flickAfter >= 0 && live == touch + flickAfter) { flickT = m.PlayT; fits = me.Eng == null && h.DiveT < 0 && h.SlideT < 0; inp.Flick = true; inp.Pick = flick.Pick; inp.Dive = flick.Dive; inp.JukeDir = flick.JukeDir; }
                }
                m.Tick(inp, Dt); m.Events.Clear();
            }
            got = have; flicked = fits && (flick.Dive || !dived) && m.PlayT - flickT <= Match.StripWindow;
            return t;
        }

        [Test]
        public void AFlickTurnsTheTackleItStartedInto()
        {
            int n = 0, dive = 0, strip = 0, dives = 0, strips = 0;
            for (uint s = 1; s <= 160 && n < 110; s++)
            {
                var tap = Chase(s, -1, default, out bool got, out _);
                if (!got) continue;   // a game where his man never gets to the runner
                Assert.IsFalse(tap.LayOut || tap.Strip, "a tap is a tackle");
                var down = Chase(s, 4, new MatchInput { Dive = true }, out bool a, out bool fa); var side = Chase(s, 4, Side(1), out bool b, out bool fb);
                // touch and flick read in the same tick: the flick decides, and it is the DIVE button's dive, not a surer one
                var once = Chase(s, 0, new MatchInput { Dive = true }, out bool c, out _); var button = Chase(s, -1, default, out bool e, out _, true);
                Assert.AreEqual(e, c);
                if (!a || !b || !c) continue;
                n++;
                // the rest: he was already on him before the thumb had moved, or the flick had nothing to change
                if (fa) { dives++; if (down.LayOut) dive++; }
                if (fb) { strips++; if (side.Strip) strip++; }
                Assert.AreEqual(button.LayOut, once.LayOut); Assert.AreEqual(button.Final, once.Final, 1e-12);
            }
            Assert.Greater(n, 60);
            TestContext.WriteLine($"of {n}: dives {dive} of {dives} flicks, strips {strip} of {strips}");
            Assert.AreEqual(dives, dive); Assert.AreEqual(strips, strip);
            Assert.Greater(dives, 40); Assert.Greater(strips, 40);
        }
    }
}
