using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Career mode's weekly drill on the real engine: reps from one spot, judged, then the drill ends.</summary>
    public class DrillTests
    {
        [Test]
        public void RepsAreJudgedByTheDrillsGoal()
        {
            Assert.IsTrue(DrillMode.Judge(DrillKind.Pass, false, false, false, 7));
            Assert.IsFalse(DrillMode.Judge(DrillKind.Pass, true, false, false, 0), "incomplete");
            Assert.IsFalse(DrillMode.Judge(DrillKind.Pass, false, false, false, 3), "too short");
            Assert.IsFalse(DrillMode.Judge(DrillKind.Pass, false, false, true, 0), "interception");
            Assert.IsTrue(DrillMode.Judge(DrillKind.Run, false, true, false, 65), "TD");
            Assert.IsFalse(DrillMode.Judge(DrillKind.Run, false, false, false, 2));
            Assert.IsTrue(DrillMode.Judge(DrillKind.Tackle, false, false, false, 2), "stopped short");
            Assert.IsTrue(DrillMode.Judge(DrillKind.Tackle, false, false, true, 0), "takeaway");
            Assert.IsFalse(DrillMode.Judge(DrillKind.Tackle, false, true, false, 65), "gave up a TD");
        }

        [TestCase(DrillKind.Pass), TestCase(DrillKind.Run), TestCase(DrillKind.Tackle)]
        public void ADrillPlaysItsRepsAndEnds(DrillKind kind)
        {
            var d = new DrillMode { Kind = kind };
            var m = new Match(League.Build(0, 3), League.Build(5, 4), 99, d, human: -1);
            int off = kind == DrillKind.Tackle ? 1 : 0;
            int ticks = 0;
            while (m.Phase != Phase.Final && ticks++ < 60 * 60 * 10)
            {
                if (m.Phase == Phase.Live) Assert.AreEqual(off, m.Poss, "the same side has the ball every rep");
                if (m.Phase == Phase.PreSnap) Assert.AreEqual(35.0, m.Los, 1e-9, "every rep from the 35");
                m.Tick(default, 1.0 / 60);
                m.Events.Clear();
            }
            Assert.AreEqual(Phase.Final, m.Phase, "the drill ends");
            Assert.AreEqual("drill", m.WhyFinal);
            Assert.AreEqual(5, d.Rep);
            Assert.That(d.Good, Is.InRange(0, 5));
            Assert.AreEqual(0, m.Score.H + m.Score.A, "nothing is scored in a drill");
            int att = 0, car = 0;
            foreach (var kv in m.Stats.All) { att += kv.Value.Att; car += kv.Value.Car; }
            if (kind == DrillKind.Pass) Assert.AreEqual(0, car - SumScrambles(m), "pass drills call only pass plays");
            if (kind != DrillKind.Pass) Assert.AreEqual(0, att, "run and tackling drills call only runs");
            TestContext.WriteLine($"{kind}: {d.Good} of {d.Reps} good, att {att} car {car}");
        }

        // a QB scramble counts as a carry on a pass play
        static int SumScrambles(Match m)
        {
            int n = 0;
            foreach (var kv in m.Stats.All) if (kv.Key.Group == FootballGame.Sim.Players.PositionGroup.QB) n += kv.Value.Car;
            return n;
        }

        [Test]
        public void OneDrillAWeekByPosition()
        {
            Assert.AreEqual(DrillKind.Pass, CareerRules.FieldDrill(CareerRules.DrillFor(CareerPos.QB)));
            Assert.AreEqual(DrillKind.Pass, CareerRules.FieldDrill(CareerRules.DrillFor(CareerPos.WR)));
            Assert.AreEqual(DrillKind.Run, CareerRules.FieldDrill(CareerRules.DrillFor(CareerPos.RB)));
            Assert.AreEqual(DrillKind.Tackle, CareerRules.FieldDrill(CareerRules.DrillFor(CareerPos.S)));
            var s = CareerRules.NewCareer(new CreatedPlayer { Pos = CareerPos.RB }, null, 5);
            Assert.IsTrue(CareerRules.CanTrain(s));
            Assert.AreEqual(2, CareerRules.Train(s, 4));
            Assert.IsFalse(CareerRules.CanTrain(s), "one drill a week");
            CareerRules.RecordGame(s, 21, 14, new StatLine { Car = 10, RushYd = 60 });
            Assert.IsTrue(CareerRules.CanTrain(s), "a new week, a new drill");
        }
    }
}
