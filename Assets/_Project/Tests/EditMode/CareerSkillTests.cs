using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Career at a skill position: the human starts on his own receiver, the CPU quarterback runs the play, BALL! gets it thrown to him.</summary>
    public class CareerSkillTests
    {
        static TeamInfo Home() => RosterFactory.Make("Home", "Home", "HOM", 0x1F4E9C, 0xFFFFFF, 78, 11);
        static TeamInfo Away() => RosterFactory.Make("Away", "Away", "AWY", 0xB0262B, 0xFFFFFF, 76, 22);

        [Test]
        public void Receiver_StartsOnHimself_AndCallsForTheBall()
        {
            var m = new Match(Home(), Away(), 77, human: 0) { HumanUnit = 0, OffStartRole = (int)OffRole.X };
            int startedOnMe = 0, calledAndThrownToMe = 0, qbRanPlays = 0;
            bool called = false;
            for (int i = 0; i < 60 * 60 * 20 && m.Phase != Phase.Final && calledAndThrownToMe < 2; i++)
            {
                var input = default(MatchInput);
                if (m.Phase == Phase.PlayCall && m.NeedOffenseCall) m.ChooseOffense("slant");
                if (m.Phase == Phase.PreSnap) { input.Snap = true; called = false; }
                bool ours = m.Poss == 0 && m.Kick == KickKind.None;
                if (ours && m.Phase == Phase.Live && m.Play.Type == PlayType.Pass && !m.Thrown)
                {
                    if (m.PlayT < 0.05 && m.CtrlOf(0) == m.O(OffRole.X)) startedOnMe++;
                    if (m.PlayT > 0.3 && !called) { input.Action = true; called = true; }
                    if (m.CtrlOf(0) != m.QB && m.Ball.Holder == m.QB) qbRanPlays++;
                }
                m.Tick(input, 1.0 / 60);
                if (ours && called && m.Thrown && m.Target == m.O(OffRole.X)) { calledAndThrownToMe++; called = false; }
                m.Events.Clear();
            }
            Assert.Greater(startedOnMe, 0, "the human starts the snap on his receiver, not the quarterback");
            Assert.Greater(qbRanPlays, 0, "the CPU quarterback holds the ball while the human runs the route");
            Assert.Greater(calledAndThrownToMe, 0, "BALL! gets the pass thrown to the human's receiver");
        }
    }
}
