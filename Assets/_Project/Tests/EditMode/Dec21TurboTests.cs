using FootballGame.Sim.Matches;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Players;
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

        /// <summary>Yards a full bar takes him from a standing start.</summary>
        static double Burst(double sta)
        {
            var (m, b) = Runner();
            var keep = b.Athlete.Ratings; b.Athlete.Ratings = keep.Clone().Set(Rating.STA, sta);
            m.Move.RefreshCaps(b);
            while (!b.TurboGassed) Step(m, b, true);
            return b.Z;
        }

        [Test]
        public void BetterStaminaMakesTurboLastLonger()
        {
            double low = Burst(55), mid = Burst(72), good = Burst(85), best = Burst(97);
            TestContext.WriteLine($"a full bar carries him: STA 55 {low:0.0} yd, 72 {mid:0.0}, 85 {good:0.0}, 97 {best:0.0}");
            Assert.Greater(mid, low + 3); Assert.Greater(good, mid + 5, "you can feel it"); Assert.Greater(best, good + 4);
            Assert.Less(best, 60, "nobody has it for a whole field");
        }

        [Test]
        public void EveryPlayerHasHisOwnStamina()
        {
            double backLo = 99, backHi = 0, line = 0, back = 0; int n = League.Teams.Length;
            for (int t = 0; t < n; t++)
            {
                var team = League.Build(t, 11); var again = League.Build(t, 11);
                for (int i = 0; i < Roles.Count; i++)
                {
                    Assert.IsTrue(team.Offense[i].Athlete.Ratings.Has(Rating.STA)); Assert.IsTrue(team.Defense[i].Athlete.Ratings.Has(Rating.STA));
                    Assert.AreEqual(team.Offense[i].Athlete.Ratings.Get(Rating.STA), again.Offense[i].Athlete.Ratings.Get(Rating.STA), "the same every time");
                }
                double rb = team.Offense[(int)OffRole.RB].Athlete.Ratings.Get(Rating.STA).Value;
                back += rb / n; line += team.Offense[0].Athlete.Ratings.Get(Rating.STA).Value / n;
                backLo = System.Math.Min(backLo, rb); backHi = System.Math.Max(backHi, rb);
            }
            TestContext.WriteLine($"running backs {backLo:0}-{backHi:0}, average {back:0}; linemen {line:0}");
            Assert.Greater(backHi - backLo, 8, "backs differ"); Assert.Greater(back, line + 6, "a back outlasts a lineman");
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
