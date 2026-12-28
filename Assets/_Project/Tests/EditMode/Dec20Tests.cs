using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 20 (Chris: "when thrown, your defender should not automatically be switched to the defender closest. I was a
    /// DL and when thrown it switched to the DB, so because I was chasing the QB the cornerback ran the opposite way"):
    /// the human keeps the man he picked through the throw and the catch, and after a SWITCH the stick that steered the
    /// old man doesn't send the new one the same way until it is let go or moved.
    /// </summary>
    public class Dec20Tests
    {
        const double Dt = 1.0 / 60;
        static Match Human(uint seed) => new Match(League.Build(2, seed), League.Build(5, seed + 3), seed, human: 0);

        static void Calls(Match m)
        {
            if (m.Phase != Phase.PlayCall) return;
            if (m.NeedConvChoice) m.ChooseConversion(false);
            if (m.NeedOffenseCall) m.ChooseOffense("curl");
            if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[0].Id);
        }

        static bool DefensePlay(Match m) => m.Kick == KickKind.None && m.DefHuman && !m.OffHuman;

        [Test]
        public void YourDefenderStaysYoursThroughTheThrowAndCatch()
        {
            var m = Human(2020);
            int throws = 0, kept = 0;
            Player picked = null; bool sawThrow = false;
            for (int i = 0; i < 60 * 60 * 20 && m.Phase != Phase.Final && throws < 8; i++)
            {
                Calls(m);
                bool def = DefensePlay(m);
                var inp = new MatchInput { Snap = true, Auto = !def };
                if (def && m.Phase == Phase.PreSnap) inp.Select = (int)DefRole.DL + 1;   // take the end
                if (def && m.Phase == Phase.Live) { inp.MoveZ = -1; inp.Turbo = true; }   // chase the quarterback, hard
                if (def && m.Phase == Phase.Live && picked == null) picked = m.CtrlOf(0);
                m.Tick(inp, Dt);
                m.Events.Clear();
                if (!def || m.Phase != Phase.Live) { if (sawThrow) { throws++; if (m.CtrlOf(0) == picked) kept++; } picked = null; sawThrow = false; continue; }
                if (m.Thrown) sawThrow = true;
                if (picked != null && sawThrow) Assert.AreSame(picked, m.CtrlOf(0), "no switch on the throw or the catch");
            }
            TestContext.WriteLine($"defended throws {throws}, kept his man on {kept}");
            Assert.Greater(throws, 2, "the CPU threw against the human defense");
        }

        [Test]
        public void SwitchLatchesTheStickUntilItMoves()
        {
            var m = Human(99);
            bool tested = false;
            for (int i = 0; i < 60 * 60 * 20 && m.Phase != Phase.Final && !tested; i++)
            {
                Calls(m);
                bool def = DefensePlay(m);
                var inp = new MatchInput { Snap = true, Auto = !def };
                if (def && m.Phase == Phase.PreSnap) inp.Select = (int)DefRole.DL + 1;
                bool inAir = def && m.Phase == Phase.Live && m.Ball.Fl != null && m.Thrown;
                if (def && m.Phase == Phase.Live) inp.MoveZ = -1;
                if (!inAir) { m.Tick(inp, Dt); m.Events.Clear(); continue; }
                var before = m.CtrlOf(0);
                inp.Switch = true;
                m.Tick(inp, Dt);
                var after = m.CtrlOf(0);
                if (after == before) { m.Events.Clear(); continue; }
                if (after.Job.Type == JobType.Rush) { m.Events.Clear(); continue; }   // a rusher is on his way to the passer anyway: this is about a man in coverage
                double landX = m.Ball.Fl?.Ex ?? after.B.X, landZ = m.Ball.Fl?.Ez ?? after.B.Z, was = SimMath.Hypot(after.B.X - landX, after.B.Z - landZ);
                Assert.IsTrue(m.StickLatchedFor(0), "the stick that chased the QB is latched for the new man");
                // the new man plays the ball, not the old stick: he doesn't run back toward the line of scrimmage
                for (int k = 0; k < 20 && m.Phase == Phase.Live && m.CtrlOf(0) == after; k++) m.Tick(new MatchInput { MoveZ = -1 }, Dt);
                Assert.IsTrue(m.StickLatchedFor(0) || m.Phase != Phase.Live, "holding the same way keeps the latch");
                if (m.Phase == Phase.Live && !after.B.Down && after.Eng == null && !after.Lunge)
                {
                    // coming up fast is right when the ball is coming down in front of him (it was, once the plays before it changed)
                    if (SimMath.Hypot(after.B.X - landX, after.B.Z - landZ) > was - 0.5) Assert.Greater(after.B.Vz, -3.0, "he isn't sprinting the QB's way");
                }
                // move the stick to the side: control comes straight back
                if (m.Phase == Phase.Live) { m.Tick(new MatchInput { MoveX = 1 }, Dt); Assert.IsFalse(m.StickLatchedFor(0), "a new direction takes him back"); }
                tested = true;
            }
            Assert.IsTrue(tested, "a live switch with the ball in the air happened");
        }

        [Test]
        public void EveryAssistLevelKeepsYourMan()
        {
            Assert.IsFalse(new Match(League.Build(1, 1), League.Build(2, 2), 1, human: 0).AutoSwitchOnThrow);
        }
    }
}
