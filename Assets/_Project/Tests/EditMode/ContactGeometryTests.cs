using System;
using System.Collections.Generic;
using System.Linq;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Phase 2, milestone 2: where and how a tackler meets the runner.</summary>
    public class ContactGeometryTests
    {
        const double Dt = 1.0 / 60;

        static TackleInput Even(double degrees) => new TackleInput
        {
            Qt = 0.8, Approach = Math.Cos(degrees * Math.PI / 180), Type = TackleType.Wrap, Tak = 80, Btk = 80, TWt = 1, CWt = 1, TSpd = 5, CSpd = 5,
            CAgi = 80, CStr = 80, TStr = 80, Smooth = true
        };

        static double P(TackleInput o) => ContactMath.TackleContest(o).P;

        [Test]
        public void NoStepInTheAngle()
        {
            double worst = 0;
            foreach (var type in new[] { TackleType.Wrap, TackleType.Dive })
                foreach (var move in new[] { CarrierMove.None, CarrierMove.Juke, CarrierMove.Spin, CarrierMove.Stiff })
                    foreach (double speed in new[] { 1.0, 2.5, 6 })
                    {
                        double last = double.NaN;
                        for (double deg = 0; deg <= 180; deg++)
                        {
                            var o = Even(deg); o.Type = type; o.Move = move; o.TSpd = speed; o.Qt = 0.5;   // low enough that no limit hides a step
                            double p = P(o);
                            if (!double.IsNaN(last)) worst = Math.Max(worst, Math.Abs(p - last));
                            last = p;
                        }
                    }
            TestContext.WriteLine($"largest change for one degree: {worst * 100:0.00} points");
            Assert.Less(worst, 0.02, "one degree never moves the odds by two points (it was up to 12.6)");
        }

        [Test]
        public void FrontBeatsSideBeatsRear()
        {
            Assert.Greater(P(Even(0)), P(Even(90)) + 0.05);
            Assert.Greater(P(Even(90)), P(Even(180)) + 0.05);
        }

        [Test]
        public void SettingHisFeetHelpsAndDivesFromBehindStillWork()
        {
            var set = Even(0); set.TSpd = 1.5; set.Qt = 0.5; var run = set; run.TSpd = 3.5;
            Assert.Greater(P(set), P(run), "squared up beats running into him");
            var wrap = Even(180); var dive = wrap; dive.Type = TackleType.Dive;
            Assert.Greater(P(dive), P(wrap), "from behind a dive is the better try");
            wrap = Even(0); dive = wrap; dive.Type = TackleType.Dive;
            Assert.Less(P(dive), P(wrap), "from the front it isn't");
        }

        [Test]
        public void StrengthMattersWithinLimits()
        {
            var weak = Even(90); weak.TStr = 50; var strong = weak; strong.TStr = 99;
            Assert.That(P(strong) - P(weak), Is.InRange(0.04, 0.08));
        }

        [Test]
        public void OverRunningHimCosts()
        {
            // the runner is a yard straight ahead of the tackler
            Assert.AreEqual(0, ContactGeometry.Glance(0, 1, 0, 7), 1e-9, "right through him");
            Assert.AreEqual(0, ContactGeometry.Glance(0, 1, 0, 0), 1e-9, "standing with him");
            Assert.AreEqual(1, ContactGeometry.Glance(0, 1, 7, 0), 1e-9, "flying past");
            Assert.AreEqual(1, ContactGeometry.Glance(0, 1, 0, -7), 1e-9, "already going away");
            double slow = ContactGeometry.Glance(0, 1, 1.5, 0.5), fast = ContactGeometry.Glance(0, 1, 6, 2);
            Assert.Greater(fast, slow * 2, "the same line hurts more the faster he goes");
            var good = Even(90); var bad = good; bad.Glance = 1;
            Assert.That(P(good) - P(bad), Is.InRange(0.08, 0.25));
        }

        [Test]
        public void HelpDependsOnWhereItComesFrom()
        {
            Assert.Greater(ContactGeometry.Help(1, -1), ContactGeometry.Help(1, 1) + 0.3, "the far side closes the way out");
            Assert.Greater(ContactGeometry.Help(1, 0), ContactGeometry.Help(2, 0), "closer is better");
            Assert.AreEqual(0, ContactGeometry.Help(3, -1), 1e-9, "too far to help");
            double last = ContactGeometry.Help(0, 0);
            for (double d = 0; d < 3; d += 0.05) { double h = ContactGeometry.Help(d, 0); Assert.Less(Math.Abs(h - last), 0.1, "no edge to it"); last = h; }
        }

        [Test]
        public void NobodyJumpsIntoAWrap()
        {
            int wraps = 0; double worst = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                var m = new Match(League.Build((int)(seed % 10), seed), League.Build((int)((seed + 3) % 10), seed + 5), seed, new DrillMode { Kind = DrillKind.Run, Reps = DrillMode.NoLimit }, human: 0);
                var was = new Dictionary<Player, (double X, double Z)>(); Player by = null; int snaps = 0;
                for (int i = 0; i < 60 * 60 * 10 && snaps < 40; i++)
                {
                    if (m.Phase == Phase.PlayCall)
                    {
                        if (m.NeedOffenseCall) m.ChooseOffense(new[] { "power", "counter", "zone", "draw" }[snaps % 4]);
                        if (m.NeedDefenseCall) m.ChooseDefense("zone");
                    }
                    var before = m.Phase;
                    m.Tick(new MatchInput { Snap = true, Auto = true }, Dt); m.Events.Clear();
                    if (before == Phase.Live && m.Phase != Phase.Live) snaps++;
                    if (before == Phase.Live && m.Phase == Phase.Live)
                    {
                        var now = m.Ball.Holder?.WrapBy;
                        if (now != null)
                        {
                            if (now != by) wraps++;
                            var p = was[now]; worst = Math.Max(worst, SimMath.Hypot(now.B.X - p.X, now.B.Z - p.Z) - now.B.Speed * Dt);
                        }
                        by = now;
                    }
                    foreach (var p in m.All) was[p] = (p.B.X, p.B.Z);
                }
            }
            TestContext.WriteLine($"{wraps} wraps, largest jump {worst:0.000} yd");
            Assert.Greater(wraps, 30); Assert.Less(worst, 0.2);
        }

        [Test]
        public void TheBestPlacedManGoesFirst()
        {
            // two free defenders reach the runner on the same tick: the nearer one, in front, makes the try, whatever his place on the roster
            foreach (bool swap in new[] { false, true })
            {
                var m = new Match(League.Build(1, 3), League.Build(6, 8), 5, new DrillMode { Kind = DrillKind.Run, Reps = DrillMode.NoLimit }, human: 0);
                for (int i = 0; i < 60 * 30; i++)
                {
                    if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense("power"); if (m.NeedDefenseCall) m.ChooseDefense("zone"); }
                    m.Tick(new MatchInput { Snap = true, Auto = true }, Dt); m.Events.Clear();
                    if (m.Phase == Phase.Live && m.Handed && m.Ball.Holder != null && m.Ball.Holder != m.QB) break;
                }
                var car = m.Ball.Holder; int k = 0;
                foreach (var p in m.All)
                {
                    p.Eng = null; p.BlockOn = null; p.Lunge = false; p.TackleCd = 0; p.Imm = 0; p.SetAct(Act.None, 0);
                    if (p == car) continue;
                    p.B.X = (k % 2 == 0 ? -1 : 1) * 24; p.B.Z = 5 + k++; p.B.Vx = p.B.Vz = 0; p.B.Down = true; p.Stun = 99;
                }
                car.B.X = 0; car.B.Z = 45; car.B.Vx = 0; car.B.Vz = 5; car.B.Face = 0; car.MoveCd = 9;
                Player front = m.Def[swap ? 5 : 1], back = m.Def[swap ? 1 : 5];
                foreach (var d in new[] { front, back }) { d.B.Down = false; d.Stun = 0; d.B.Vx = d.B.Vz = 0; }
                front.A.Ratings.Set(Rating.TAK, 91); back.A.Ratings.Set(Rating.TAK, 61);
                front.B.X = 0; front.B.Z = 45.85; back.B.X = 0.5; back.B.Z = 44.4; back.B.Vz = 5;
                double tak = -1; m.OnTackleTry = t => { if (tak < 0) tak = t.Tak; };
                for (int i = 0; i < 6 && tak < 0; i++) m.Tick(new MatchInput { Auto = true }, Dt);
                Assert.Greater(tak, 76, swap ? "front man later on the roster" : "front man earlier on the roster");
            }
        }
    }
}
