using FootballGame.Sim.Core;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Players;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Behaviour checks for the simulation core that don't need the reference engine.</summary>
    public class SimCoreTests
    {
        [Test]
        public void Clock_RunsSixtyTicksPerSecondWhateverTheFrameRate()
        {
            foreach (double fps in new[] { 30.0, 60.0, 120.0, 47.3 })
            {
                var c = new SimClock();
                int ticks = 0;
                int frames = (int)System.Math.Round(fps * 10);
                for (int f = 0; f < frames; f++) { int n = c.Accumulate(1.0 / fps); for (int i = 0; i < n; i++) c.Advance(); ticks += n; }
                Assert.That(ticks, Is.InRange(599, 601), $"{fps} fps");
            }
        }

        [Test]
        public void Clock_CapsALongHitch()
        {
            var c = new SimClock();
            Assert.That(c.Accumulate(3.0), Is.LessThanOrEqualTo((int)(SimClock.MaxFrameTime * SimClock.TicksPerSecond) + 1));
        }

        [Test]
        public void SameSeedAndInputs_GiveTheSameRun()
        {
            Assert.AreEqual(Run(20261208), Run(20261208));
            Assert.AreNotEqual(Run(20261208), Run(7));
        }

        // 10,000 ticks of four bodies chasing random targets and colliding; returns a fingerprint of the end state
        private static string Run(uint seed)
        {
            var rng = new SimRandom(seed);
            var sys = new MovementSystem(new AttributeModel());
            var bodies = new Body[4];
            for (int i = 0; i < 4; i++)
            {
                var a = new Athlete();
                a.Ratings.Set(Rating.SPD, 70 + i * 7).Set(Rating.AGI, 65 + i * 6).Set(Rating.ACL, 75 + i * 5).Set(Rating.STR, 70);
                bodies[i] = new Body { Id = i, Team = i % 2, Athlete = a, X = i * 2, Z = 50 };
                sys.RefreshCaps(bodies[i]);
            }
            double tx = 0, tz = 50;
            for (int t = 0; t < 10000; t++)
            {
                if (t % 90 == 0) { tx = rng.Range(-20, 20); tz = rng.Range(10, 90); }
                foreach (var b in bodies)
                {
                    sys.UpdateTurbo(b, rng.Chance(0.5), true, SimClock.Dt);
                    sys.MoveToward(b, tx, tz, b.Caps.Top, SimClock.Dt);
                }
                sys.Separate(bodies);
                sys.Integrate(bodies, SimClock.Dt);
            }
            var sb = new System.Text.StringBuilder();
            foreach (var b in bodies) sb.Append(b.X.ToString("R")).Append(',').Append(b.Z.ToString("R")).Append(';');
            return sb.ToString();
        }

        [Test]
        public void FullSpeedReversal_ForcesAPlantNotAnInstantTurn()
        {
            var sys = new MovementSystem(new AttributeModel());
            var a = new Athlete();
            a.Ratings.Set(Rating.SPD, 90).Set(Rating.AGI, 85).Set(Rating.ACL, 88);
            var e = new Body { Athlete = a, Z = 20 };
            sys.RefreshCaps(e);
            for (int i = 0; i < 120; i++) { sys.Drive(e, 0, e.Caps.Top, SimClock.Dt); sys.Integrate(new[] { e }, SimClock.Dt); }
            double before = e.Speed;
            sys.Drive(e, 0, -e.Caps.Top, SimClock.Dt);
            Assert.That(e.Vz, Is.GreaterThan(0), "still moving forward one tick after asking to reverse");
            Assert.That(e.Speed, Is.LessThan(before), "he brakes");
            Assert.That(e.Cut, Is.GreaterThan(1), "a reversal is a full plant");
        }

        [Test]
        public void Turbo_DrainsInThreeSecondsAndRefillsInFive()
        {
            var t = new TurboTuning();
            double tb = 1;
            for (int i = 0; i < 180; i++) tb = TurboMath.Tick(tb, true, SimClock.Dt, t);
            Assert.That(tb, Is.EqualTo(0).Within(1e-9));
            for (int i = 0; i < 300; i++) tb = TurboMath.Tick(tb, false, SimClock.Dt, t);
            Assert.That(tb, Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void SimAssembly_HasNoUnityReference()
        {
            var asm = typeof(SimClock).Assembly;
            foreach (var r in asm.GetReferencedAssemblies())
                Assert.That(r.Name.StartsWith("UnityEngine") || r.Name.StartsWith("UnityEditor"), Is.False, r.Name);
        }
    }
}
