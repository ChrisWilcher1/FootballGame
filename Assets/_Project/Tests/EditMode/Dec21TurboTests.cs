using FootballGame.Sim.Matches;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 21 (Chris: "does the turbo run out? It seemed like the turbo was good the whole way through a sprint down the
    /// sideline"). Holding turbo used to restart it at 2% of the bar, so it pulsed on a third of the time after emptying.
    /// Now an empty bar leaves the runner GASSED until it refills to the restart mark, and it refills slowly while he is
    /// still sprinting flat out.
    /// </summary>
    public class Dec21TurboTests
    {
        const double Dt = 1.0 / 60;

        static (Match m, Body b) Runner()
        {
            var team = League.Build(1, 11);
            var m = new Match(team, League.Build(2, 9), 5, human: 0);
            var b = new Body { Athlete = team.Offense[(int)OffRole.RB].Athlete, Carrying = true };
            m.Move.RefreshCaps(b); m.Move.ResetForSnap(b); b.Carrying = true;
            return (m, b);
        }

        static void Step(Match m, Body b, bool turbo)
        {
            m.Move.UpdateTurbo(b, turbo, true, Dt);
            m.Move.Drive(b, 0, b.Caps.Top, Dt, 9);
            m.Move.Integrate(new[] { b }, Dt);
        }

        [Test]
        public void FullFieldSprint_EmptiesTheBarAndStaysGassed()
        {
            var (m, b) = Runner();
            double emptyAt = -1, offAfterEmpty = 0, onAfterEmpty = 0;
            while (b.Z < 100)
            {
                Step(m, b, true);
                if (emptyAt < 0 && b.TurboGassed) emptyAt = b.Z;
                if (emptyAt >= 0 && b.Z < emptyAt + 25) { if (b.TurboOn) onAfterEmpty++; else offAfterEmpty++; }
            }
            Assert.That(emptyAt, Is.InRange(20, 40), "one burst is good for about 30 yards");
            Assert.AreEqual(0, onAfterEmpty, "no turbo for the next 25 yards once he is gassed (it used to pulse back on at 2%)");
            Assert.Greater(offAfterEmpty, 0);
        }

        [Test]
        public void GassedRunner_RecoversFasterWhenHeEasesUp()
        {
            var (m, b) = Runner();
            while (!b.TurboGassed) Step(m, b, true);
            double sprintT = 0; while (b.TurboGassed && sprintT < 20) { Step(m, b, true); sprintT += Dt; }
            var (m2, b2) = Runner();
            while (!b2.TurboGassed) Step(m2, b2, true);
            double easyT = 0;
            while (b2.TurboGassed && easyT < 20) { m2.Move.UpdateTurbo(b2, true, true, Dt); m2.Move.Drive(b2, 0, b2.Caps.Top * 0.5, Dt, 9); m2.Move.Integrate(new[] { b2 }, Dt); easyT += Dt; }
            Assert.That(easyT, Is.InRange(1.2, 2.0), "jogging, the bar is back to the restart mark in about 1.5 s");
            Assert.That(sprintT, Is.GreaterThan(easyT * 2.5), "still flat out, it takes far longer");
        }

        [Test]
        public void TheSnapClearsGassed()
        {
            var (m, b) = Runner();
            while (!b.TurboGassed) Step(m, b, true);
            m.Move.ResetForSnap(b);
            Assert.IsFalse(b.TurboGassed);
            Assert.AreEqual(1, b.TurboEnergy);
        }
    }
}
