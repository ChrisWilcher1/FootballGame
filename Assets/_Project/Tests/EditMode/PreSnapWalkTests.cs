using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 27 (Chris: "should you be able to move the players before the snap of defense? Just not past the yard line"):
    /// the stick walks the controlled defender before the snap and the line of scrimmage stops him.
    /// </summary>
    public class PreSnapWalkTests
    {
        const double Dt = 1.0 / 60;
        static Match Human(uint seed) => new Match(League.Build(2, seed), League.Build(5, seed + 3), seed, human: 0);

        /// <summary>Plays on until the CPU offense lines up for a normal play against the human defense.</summary>
        static Match AtTheLine(uint seed, string call = "zone")
        {
            var m = Human(seed);
            for (int i = 0; i < 60 * 60 * 20; i++)
            {
                if (m.Phase == Phase.PlayCall)
                {
                    if (m.NeedConvChoice) m.ChooseConversion(false);
                    if (m.NeedOffenseCall) m.ChooseOffense("curl");
                    if (m.NeedDefenseCall) m.ChooseDefense(call);
                }
                if (m.CanWalk && !m.OffHuman) return m;
                m.Tick(new MatchInput { Snap = true, Auto = true }, Dt); m.Events.Clear();
            }
            Assert.Fail("never got to a defensive snap"); return null;
        }

        static void Push(Match m, double x, double z, double sec)
        {
            for (int i = 0; i < sec * 60 && m.Phase == Phase.PreSnap; i++) m.Tick(new MatchInput { MoveX = x, MoveZ = z }, Dt);
        }

        [Test]
        public void TheStickWalksYourManAndNobodyElse()
        {
            var m = AtTheLine(7);
            var me = m.CtrlOf(0); double x = me.B.X, z = me.B.Z;
            var was = new double[14]; for (int i = 0; i < 14; i++) was[i] = m.All[i].B.X + 1000 * m.All[i].B.Z;
            Push(m, 0, 1, 1);
            Assert.That(me.B.Z - z, Is.InRange(2.5, Match.WalkSpeed), "about four yards back in a second");
            Assert.AreEqual(x, me.B.X, 0.6);
            Push(m, 0, 0, 0.5);
            Assert.Less(me.B.Speed, 0.05, "let go and he stops");
            for (int i = 0; i < 14; i++) if (m.All[i] != me) Assert.AreEqual(was[i], m.All[i].B.X + 1000 * m.All[i].B.Z, 1e-9, "the others stand still");
        }

        [Test]
        public void TurningBackDoesNotCarryHimSideways()
        {
            var m = AtTheLine(7);
            var me = m.CtrlOf(0); double x = me.B.X;
            Push(m, 0, 1, 0.6); Push(m, 0, -1, 0.4);
            Assert.AreEqual(x, me.B.X, 0.05, "a straight push back and forth keeps him on his line");
        }

        [Test]
        public void TheLineOfScrimmageStopsHim()
        {
            for (uint seed = 1; seed <= 6; seed++)
            {
                var m = AtTheLine(seed);
                var me = m.CtrlOf(0);
                while (m.Phase == Phase.PreSnap)
                {
                    m.Tick(new MatchInput { MoveX = seed % 2 == 0 ? 0.3 : -0.3, MoveZ = -1, Turbo = true }, Dt);
                    if (m.Phase == Phase.PreSnap) Assert.GreaterOrEqual(me.B.Z, m.Los + Match.WalkLine - 1e-9, "never past the line");
                }
                Assert.Less(me.B.Z, m.Los + 1.6, "he got up to the line");
            }
        }

        [Test]
        public void TheManYouTakeNextWaitsForANewPush()
        {
            var m = AtTheLine(7);
            Push(m, 0, 1, 0.5);
            var first = m.CtrlOf(0);
            m.Tick(new MatchInput { MoveZ = 1, Switch = true }, Dt);
            var next = m.CtrlOf(0); Assert.AreNotSame(first, next);
            double z = next.B.Z;
            Push(m, 0, 1, 0.4);
            Assert.AreEqual(z, next.B.Z, 1e-9, "the push that walked the last man isn't his");
            Push(m, 0, 0, 0.1); Push(m, 0, 1, 0.5);
            Assert.Greater(next.B.Z, z + 0.6, "a new push is");
        }

        [Test]
        public void AWalkedPressCornerCannotJam()
        {
            for (uint seed = 1; seed < 60; seed++)
            {
                var m = AtTheLine(seed, "cover1");
                Player w = null; foreach (var o in m.Off) if (o.JamBy != null) w = o;
                if (w == null) continue;
                var cb = w.JamBy;
                m.Tick(new MatchInput { Select = (int)cb.DRole + 1 }, Dt);
                Push(m, 0, 1, 1.5);
                while (m.Phase == Phase.PreSnap) m.Tick(default, Dt);
                Assert.IsNull(w.JamBy, "nobody has hands on the receiver");
                Assert.AreNotEqual(Act.Jam, w.Act);
                return;
            }
            Assert.Inconclusive("no press corner lined up");
        }

        [Test]
        public void WalkingKeepsReplaysExact()
        {
            var tape = new MatchTape(); var live = Human(31); var r = new SimRandom(5); double x = 0, z = 0;
            for (int i = 0; i < 60 * 150; i++)
            {
                if (live.NeedConvChoice) tape.Conv(live, false);
                if (live.NeedOffenseCall) tape.Offense(live, "curl");
                if (live.NeedDefenseCall) tape.Defense(live, "zone");
                if (i % 40 == 0) { x = r.Range(-1, 1); z = r.Range(-1, 1); }
                tape.Tick(live, new MatchInput { MoveX = x, MoveZ = z, Snap = live.HumanOnOffense && live.PhaseT > 1 }, Dt);
                live.Events.Clear();
            }
            var p = new MatchTape.Player(Human(31), tape); p.RunTo(tape.Ticks, Dt);
            Assert.AreEqual(live.StateHash(), p.Match.StateHash());
        }
    }
}
