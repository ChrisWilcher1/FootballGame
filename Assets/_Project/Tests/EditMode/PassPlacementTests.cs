using System;
using System.Collections.Generic;
using System.Linq;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 28 (Chris: "if you lead a receiver and you swipe it up, it throws it way ahead of them"; a swipe down should
    /// bring it back for separation): a placed pass stays where the receiver can get to it, the thumb still on the left
    /// stick doesn't take him off the ball, lobs can be placed too, and the ring shows the spot the throw really goes to.
    /// </summary>
    public class PassPlacementTests
    {
        const double Dt = 1.0 / 60;
        static readonly string[] Plays = Playbook.Plays.Where(p => p.Type == PlayType.Pass && !p.Screen && !p.PlayAction && p.Cat != PlayCat.Trick && p.Id != "qbdraw").Select(p => p.Id).ToArray();

        struct Throw { public double Off, Sep, SpotX, SpotZ, RingX, RingZ, Room, AutoZ, AutoX, Speed; public Flight F; public bool Caught, Made; }

        /// <summary>One snap with a person at quarterback: he throws to the most open man, this way, and keeps pushing the stick (or not).</summary>
        static Throw One(uint seed, bool bullet, double ax, double az, double stick = 0, int power = 0)
        {
            var m = new Match(League.Build((int)(seed % 10), seed), League.Build((int)((seed + 3) % 10), seed + 5), seed, new DrillMode { Kind = DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
            var r = new Throw(); Player to = null; Flight fl = null;
            for (int i = 0; i < 60 * 30; i++)
            {
                if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(Plays[seed % Plays.Length]); m.ChooseDefense(DefenseCalls.Calls[seed % 9].Id); }
                var inp = new MatchInput { Snap = m.Phase == Phase.PreSnap };
                if (m.Phase == Phase.Live && to == null && m.PlayT > 1.5 && m.Ball.Holder == m.Passer)
                {
                    var open = new[] { m.Off[(int)OffRole.X], m.Off[(int)OffRole.Z] }.Where(e => e.Route.Count > 0 && !e.B.Down && e.B.Z > m.Los + 3).ToArray();
                    if (open.Length > 0)
                    {
                        to = open.OrderByDescending(e => Near(m, e)).First();
                        inp.PassX = to == open[0] && to == m.Off[(int)OffRole.X]; inp.PassZ = !inp.PassX;
                        inp.PassBullet = bullet; inp.BulletPower = power; inp.AimX = ax; inp.AimZ = az;
                        var ring = m.PredictPass(to, bullet, ax, az, power / 100.0); var auto = m.PredictPass(to, bullet, 0, 0);
                        r.Room = m.SpotRoom(ring, bullet); r.RingX = ring.X; r.RingZ = ring.Z; r.AutoX = auto.X; r.AutoZ = auto.Z;
                    }
                }
                if (to != null && m.Phase == Phase.Live) inp.MoveZ = stick;
                m.Tick(inp, Dt); m.Events.Clear();
                if (fl == null && to != null && m.Ball.Fl != null) { fl = m.Ball.Fl; r.F = fl; r.Made = true; r.SpotX = fl.Ix; r.SpotZ = fl.Iz; }
                if (fl != null && m.Ball.Fl == null)
                {
                    r.Off = SimMath.Hypot(fl.Ix - to.B.X, fl.Iz - to.B.Z); r.Sep = Near(m, to); r.Caught = m.Ball.Holder == to; r.Speed = to.B.Speed;
                    return r;
                }
                if (to != null && m.Phase != Phase.Live) return new Throw();
            }
            return new Throw();
        }

        static double Near(Match m, Player e) => m.Def.Where(d => !d.B.Down).Select(d => SimMath.Hypot(d.B.X - e.B.X, d.B.Z - e.B.Z)).DefaultIfEmpty(9).Min();
        static List<Throw> Many(bool bullet, double ax, double az, double stick = 0, int power = 0) =>
            Enumerable.Range(0, 240).Select(i => One((uint)(300 + i * 7), bullet, ax, az, stick, power)).Where(t => t.Made).ToList();
        static double Share(List<Throw> t, Func<Throw, bool> f) => (double)t.Count(f) / t.Count;

        [Test]
        public void ASwipeUpStaysWithinHisReach([Values(false, true)] bool bullet)
        {
            var up = Many(bullet, 0, 5);
            Assert.Greater(up.Count, 80);
            double reach = Share(up, t => t.Off < 1.75), ahead = up.Average(t => t.SpotZ - t.AutoZ);
            TestContext.WriteLine($"within reach {reach:P0}, {ahead:0.0} yd farther than the auto spot");
            Assert.Greater(reach, 0.85, "it used to be about one in five");
            Assert.Greater(ahead, 1.0, "and it still leads him");
        }

        [Test]
        public void ASwipeDownBringsItBackAndOpensHimUp()
        {
            var plain = Many(true, 0, 0); var down = Many(true, 0, -5);
            Assert.Greater(Share(down, t => t.Off < 1.75), 0.9);
            Assert.Less(down.Average(t => t.SpotZ - t.AutoZ), -3, "it comes back toward the passer");
            Assert.Greater(down.Average(t => t.Sep), plain.Average(t => t.Sep) + 0.3, "more room than a throw to his spot");
        }

        [Test]
        public void AThumbStillPushingDoesNotTakeHimOffTheBall()
        {
            var rest = Many(false, 0, 0); var push = Many(false, 0, 0, 1); var back = Many(true, 0, -5, 1);
            TestContext.WriteLine($"caught: thumb at rest {Share(rest, t => t.Caught):P0}, pushing {Share(push, t => t.Caught):P0}, pushing on a swipe down {Share(back, t => t.Caught):P0}");
            Assert.Greater(Share(push, t => t.Off < 1.75), 0.9);
            Assert.Greater(Share(back, t => t.Off < 1.75), 0.9);
            Assert.AreEqual(Share(rest, t => t.Caught), Share(push, t => t.Caught), 0.12);
        }

        [Test]
        public void ALobIsLoftedPlacedAndCaughtOnTheRun()
        {
            var lob = Many(false, 0, 4); var bullet = Many(true, 0, 4); var tap = Many(false, 0, 0); var hold = Many(true, 0, 0);
            Assert.IsTrue(lob.All(t => t.F.Placed), "a lob can be placed");
            Assert.Greater(lob.Average(t => t.F.H), bullet.Average(t => t.F.H) * 1.5, "it goes higher");
            Assert.Greater(lob.Average(t => t.SpotZ - t.AutoZ), 1, "and it leads him");
            Assert.Greater(tap.Average(t => t.Speed), hold.Average(t => t.Speed), "he runs under a lob and stops for a bullet");
        }

        [Test]
        public void NothingIsAimedOutOfBounds([Values(-5, 0, 5)] double ax)
        {
            foreach (var t in Many(false, ax, 0))
            {
                Assert.LessOrEqual(Math.Abs(t.SpotX), Field.HalfWidth - 0.5);
                Assert.LessOrEqual(t.SpotZ, 100 + Field.EndZoneDepth);
            }
        }

        [Test]
        public void TheRingShowsWhereItGoes()
        {
            foreach (var (b, x, z) in new[] { (false, 0.0, 0.0), (true, 0.0, 5.0), (false, 3.0, 3.0), (true, 0.0, -5.0) })
            {
                var t = Many(b, x, z);
                var o = t.Select(q => SimMath.Hypot(q.RingX - q.SpotX, q.RingZ - q.SpotZ)).OrderBy(q => q).ToList(); TestContext.WriteLine($"median {o[o.Count / 2]:0.0}, 80% {o[o.Count * 8 / 10]:0.0}");
                double close = Share(t, q => SimMath.Hypot(q.RingX - q.SpotX, q.RingZ - q.SpotZ) < 1.5);
                TestContext.WriteLine($"{(b ? "bullet" : "lob")} {x},{z}: ring within 1.5 yd on {close:P0}");
                Assert.Greater(close, 0.75);
            }
        }

        [Test]
        public void AGreenRingIsAnEasierThrowThanAYellowOrRedOne()
        {
            foreach (bool bullet in new[] { false, true })
            {
                var t = Many(bullet, 0, 0); var open = t.Where(q => q.Room >= -1).ToList(); var tight = t.Where(q => q.Room < -1).ToList();
                double a = Share(open, q => q.Caught), b = Share(tight, q => q.Caught);
                TestContext.WriteLine($"{(bullet ? "bullet" : "lob")}: open {a:P0} of {open.Count}, tight or covered {b:P0} of {tight.Count}");
                Assert.Greater(open.Count, 15); Assert.Greater(tight.Count, 15);
                Assert.Greater(a, b + 0.08);
            }
        }

        [Test]
        public void HoldingLongerThrowsItHarder()
        {
            var firm = Many(true, 0, 0); var hard = Many(true, 0, 0, 0, 100);
            double a = firm.Average(t => t.F.T), b = hard.Average(t => t.F.T), sepA = firm.Average(t => t.Sep), sepB = hard.Average(t => t.Sep);
            TestContext.WriteLine($"in the air {a:0.00} s let go at once, {b:0.00} s held; nearest defender at the catch {sepA:0.0} and {sepB:0.0} yd");
            Assert.Less(b, a * 0.85, "it gets there sooner");
            Assert.Greater(sepB, sepA, "so the defender is farther off");
            Assert.Greater(Share(hard, q => SimMath.Hypot(q.RingX - q.SpotX, q.RingZ - q.SpotZ) < 1.5), 0.9, "and the ring still shows where");
            Assert.AreEqual(0, Many(false, 0, 0, 0, 100).Max(t => t.F.Power), "a lob has no power to hold for");
        }

        [Test]
        public void AskingForTheRingChangesNothing()
        {
            Match New() => new Match(League.Build(1, 7), League.Build(4, 9), 7, new DrillMode { Kind = DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
            var a = New(); var b = New();
            for (int i = 0; i < 60 * 40; i++)
            {
                foreach (var m in new[] { a, b }) if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense("curl"); m.ChooseDefense(DefenseCalls.Calls[0].Id); }
                if (b.Phase == Phase.Live && b.Ball.Holder == b.Passer) b.SpotRoom(b.PredictPass(b.Off[(int)OffRole.X], i % 2 == 0, 2, 4), i % 2 == 0);
                var inp = new MatchInput { Snap = true, Auto = true };
                a.Tick(inp, Dt); b.Tick(inp, Dt); a.Events.Clear(); b.Events.Clear();
                Assert.AreEqual(a.StateHash(), b.StateHash(), $"tick {i}");
            }
        }
    }
}
