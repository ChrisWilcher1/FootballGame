using System;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Dec 25: the direction picked before the pull is where the kick goes (the aim line shows PredictKick).</summary>
    public class KickDirectionTests
    {
        const double Dt = 1.0 / 60;
        static Match Game(uint seed) => new Match(League.Build(1, seed), League.Build(6, seed + 5), seed, Difficulty.Pro, 0);

        /// <summary>Plays on until the human's side is about to make this kick.</summary>
        static bool ToKick(Match m, KickKind kind, double bx = 3.0)
        {
            for (int t = 0; t < 60 * 60 * 10 && m.Phase != Phase.Final; t++)
            {
                if (m.Phase == Phase.PreSnap && m.Kick == kind && m.HumanKicks) return true;
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall)
                {
                    if (kind == KickKind.Punt) { m.SetSituation(4, 40, 46, 0); m.ChooseOffense("punt"); }
                    else if (kind == KickKind.FieldGoal) { m.SetSituation(4, 72, 77, bx); m.ChooseOffense("fg"); }
                    else m.ChooseOffense("slant");
                }
                if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[0].Id);
                m.Tick(new MatchInput { Auto = true, Snap = m.Phase == Phase.PreSnap && m.PhaseT > 1 }, Dt);
                m.Events.Clear();
            }
            return false;
        }

        [TestCase(KickKind.Kickoff, -14)]
        [TestCase(KickKind.Kickoff, 14)]
        [TestCase(KickKind.Punt, -14)]
        [TestCase(KickKind.Punt, 14)]
        public void KickComesDownWhereItWasPointed(KickKind kind, double aim)
        {
            int kicked = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                var m = Game(seed);
                if (!ToKick(m, kind)) continue;
                var want = m.PredictKick(0.85, aim);
                Assert.Greater(Math.Abs(want.X), 8, "this aim is well off the middle");
                m.Tick(new MatchInput { KickGo = true, KickPower = 0.85, KickAim = aim }, Dt);
                for (int t = 0; t < 600 && !m.Kicked; t++) m.Tick(default, Dt);
                Assert.IsTrue(m.Kicked);
                if (m.Blocked) continue;
                kicked++;
                Assert.AreEqual(want.X, m.KickLandX, 3.5, $"seed {seed}");
            }
            Assert.Greater(kicked, 2);
        }

        /// <summary>Chris (Dec 25): you line a field goal up yourself. Straight ahead from the hash heads for the upright, not the middle.</summary>
        [TestCase(-3.0)]
        [TestCase(0.0)]
        [TestCase(3.0)]
        public void FieldGoalStraightAheadGoesStraight(double bx)
        {
            var m = Game(3);
            Assert.IsTrue(ToKick(m, KickKind.FieldGoal, bx));
            Assert.AreEqual(bx, m.PredictKick(0.85, m.StraightKickAim).X, 0.01);
            Assert.LessOrEqual(Math.Abs(m.StraightKickAim), m.MaxKickAim);
        }

        /// <summary>From the hash aim 0 is between the posts; pointed 6 degrees off, the kick misses that side.</summary>
        [Test]
        public void FieldGoalStartsOnThePostsAndCanBePointedOff()
        {
            var m = Game(3);
            Assert.IsTrue(ToKick(m, KickKind.FieldGoal));
            Assert.AreEqual(0, m.PredictKick(0.85, 0).X, 0.01);
            Assert.Less(m.PredictKick(0.85, -6).X, -Match.UprightHalf);
            Assert.Greater(m.PredictKick(0.85, 6).X, Match.UprightHalf);
        }
    }
}
