using System;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 25 (Chris): "it's not allowing me to switch players when I'm on punt return and the ball has been kicked."
    /// SWITCH works for the return team from the snap on, and the man he takes is his to steer.
    /// </summary>
    public class PuntReturnSwitchTests
    {
        const double Dt = 1.0 / 60;

        /// <summary>Plays on until the CPU's punt to the human is in the air (null: no punt in this game).</summary>
        static Match PuntInTheAir(uint seed, bool stopAtSnap = false)
        {
            var m = new Match(League.Build(1, seed), League.Build(6, seed + 5), seed, human: 0);
            for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) m.ChooseOffense("curl");
                if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[0].Id);
                bool ours = m.Kick == KickKind.Punt && m.Poss == 1;
                m.Tick(new MatchInput { Snap = true, Auto = !ours }, Dt);
                m.Events.Clear();
                if (ours && m.Phase == Phase.Live && (stopAtSnap || m.Kicked && m.Ball.Fl != null && m.Ball.Fl.Kick)) return m;
            }
            return null;
        }

        static void Run(Match m, MatchInput i, int ticks)
        {
            for (int t = 0; t < ticks && m.Phase == Phase.Live && m.Ball.Fl != null; t++) { m.Tick(i, Dt); m.Events.Clear(); }
        }

        static void ForPunts(int want, Func<Match, bool> check, bool stopAtSnap = false)
        {
            int n = 0;
            for (uint g = 0; g < 30 && n < want; g++)
            {
                var m = PuntInTheAir(900 + g * 31, stopAtSnap);
                if (m != null && check(m)) n++;
            }
            Assert.AreEqual(want, n, "enough CPU punts to check");
        }

        [Test]
        public void SwitchTakesAnotherManWhileThePuntIsInTheAir() => ForPunts(4, m =>
        {
            Assert.AreSame(m.Returner, m.Ctrl, "he starts as the returner");
            m.Tick(new MatchInput { Switch = true }, Dt);
            var first = m.Ctrl;
            Assert.AreNotSame(m.Returner, first, "SWITCH takes a blocker");
            Assert.IsFalse(first.Offense, "on his own team");
            Run(m, default, 5);
            m.Tick(new MatchInput { Switch = true }, Dt);
            Assert.AreNotSame(first, m.Ctrl, "tapping again steps on");
            Run(m, default, 63);
            if (m.Ball.Fl == null) return false;
            for (int k = 0; k < 8 && m.Ctrl != m.Returner; k++) { m.Tick(new MatchInput { Switch = true }, Dt); Run(m, default, 1); }
            Assert.AreSame(m.Returner, m.Ctrl, "and he can get back to the returner");
            return true;
        });

        [Test]
        public void SwitchWorksBetweenTheSnapAndThePunt() => ForPunts(2, m =>
        {
            Assert.IsFalse(m.Kicked);
            m.Tick(new MatchInput { Switch = true }, Dt);
            Assert.AreNotSame(m.Returner, m.Ctrl);
            return true;
        }, stopAtSnap: true);

        [Test]
        public void TheManHeTakesGoesWhereTheStickGoes() => ForPunts(3, m =>
        {
            m.Tick(new MatchInput { Switch = true }, Dt);
            var man = m.Ctrl;
            double dir = man.B.X > 0 ? -1 : 1, x0 = man.B.X;
            Run(m, new MatchInput { MoveX = dir }, 45);
            Assert.AreSame(man, m.Ctrl);
            Assert.Greater((man.B.X - x0) * dir, 2.5, "he runs the way the stick is pushed");
            return true;
        });

        /// <summary>The Dec 20 rule holds here too: a stick still held from the last man doesn't send the new one off.</summary>
        [Test]
        public void AStickStillHeldDoesNotSendTheNewManOff() => ForPunts(3, m =>
        {
            var held = new MatchInput { MoveX = 1 };
            m.Tick(new MatchInput { MoveX = 1, Switch = true }, Dt);
            var man = m.Ctrl;
            Run(m, held, 20);
            Assert.IsTrue(m.StickLatchedFor(0), "held the same way: still the old man's push");
            Assert.Greater(man.B.Vz, 1, "he drops back to set up the return, as he would on his own");
            Run(m, default, 3);
            double x0 = man.B.X;
            Run(m, held, 30);
            Assert.IsFalse(m.StickLatchedFor(0), "letting go clears it");
            Assert.Greater(man.B.X, x0 + 1, "and the same push now steers him");
            return true;
        });

        [Test]
        public void HeGetsTheReturnerAtTheCatchAndAWaveStillCounts()
        {
            int caught = 0, waved = 0;
            for (uint g = 0; g < 40 && (caught < 2 || waved < 2); g++)
            {
                var m = PuntInTheAir(900 + g * 31);
                if (m == null) continue;
                bool wave = g % 2 == 0;
                if (wave) m.Tick(new MatchInput { Catch = 2 }, Dt);
                m.Tick(new MatchInput { Switch = true }, Dt);
                Run(m, default, 60 * 8);
                if (m.Ball.Holder != m.Returner || m.Returner == null) continue;   // a touchback or a bouncing ball
                if (wave) { Assert.AreEqual("FAIR CATCH", m.ResultText); waved++; }
                else if (m.Phase == Phase.Live) { Assert.AreSame(m.Returner, m.Ctrl, "the ball is his to run"); caught++; }
            }
            Assert.GreaterOrEqual(caught, 2, "a punt was returned");
            Assert.GreaterOrEqual(waved, 2, "a wave was honoured");
        }

        /// <summary>The same on a kickoff return: SWITCH in the air, steer him, and the returner is yours at the catch.</summary>
        [Test]
        public void KickoffReturnsWorkTheSameWay()
        {
            int kicks = 0, returns = 0;
            for (uint g = 0; g < 30 && (kicks < 4 || returns < 2); g++)
            {
                uint seed = 300 + g * 13;
                var m = new Match(League.Build(1, seed), League.Build(6, seed + 5), seed, human: 0);
                for (int t = 0; t < 60 * 20 && !(m.Phase == Phase.Live && m.Kicked); t++) { m.Tick(default, Dt); m.Events.Clear(); }
                if (m.Kick != KickKind.Kickoff || m.Poss != 0 || m.Ball.Fl == null) continue;   // the human kicked this one
                Assert.AreSame(m.Returner, m.Ctrl);
                m.Tick(new MatchInput { MoveX = 1, Switch = true }, Dt);
                var man = m.Ctrl;
                Assert.AreNotSame(m.Returner, man, "SWITCH takes a blocker");
                Assert.IsTrue(man.Offense, "on the return team");
                Assert.IsTrue(m.StickLatchedFor(0), "a stick still held doesn't send him off");
                Run(m, default, 5);
                double dir = man.B.X > 0 ? -1 : 1, x0 = man.B.X;
                Run(m, new MatchInput { MoveX = dir }, 45);
                Assert.Greater((man.B.X - x0) * dir, 2.5, "he runs the way the stick is pushed");
                kicks++;
                Run(m, default, 60 * 8);
                if (m.Phase == Phase.Live && m.Ball.Holder == m.Returner) { Assert.AreSame(m.Returner, m.Ctrl, "the ball is his to run"); returns++; }
            }
            Assert.GreaterOrEqual(kicks, 4, "enough CPU kickoffs to check");
            Assert.GreaterOrEqual(returns, 2, "some were returned");
        }
    }
}
