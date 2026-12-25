using FootballGame.Game;
using FootballGame.Game.Controls;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>Touch control tuning (controls-spec.md section 5) and assist levels (section 7).</summary>
    public class ControlsTests
    {
        static Vector2 S(Vector2 raw, float snap = 0) => MatchControls.ShapeStick(raw, 0.10f, 0.75f, 1f, snap);

        [Test]
        public void Stick_DeadZoneGivesNothing()
        {
            Assert.AreEqual(Vector2.zero, S(new Vector2(0.09f, 0)));
            Assert.AreEqual(Vector2.zero, S(Vector2.zero));
        }

        [Test]
        public void Stick_FullSpeedBeforeTheEdge()
        {
            Assert.AreEqual(1f, S(new Vector2(0, 0.75f)).magnitude, 1e-4f);
            Assert.AreEqual(1f, S(new Vector2(0, 1.4f)).magnitude, 1e-4f);
            float half = S(new Vector2(0, 0.425f)).magnitude;
            Assert.AreEqual(0.5f, half, 1e-3f);
        }

        [Test]
        public void Stick_NorthSouthSnapStraightensNearlyStraightRuns()
        {
            Vector2 nearlyUp = new Vector2(Mathf.Sin(5 * Mathf.Deg2Rad), Mathf.Cos(5 * Mathf.Deg2Rad));
            Vector2 snapped = S(nearlyUp, 6f);
            Assert.AreEqual(0f, snapped.x, 1e-4f);
            Assert.Greater(snapped.y, 0.99f);
            Vector2 diagonal = S(new Vector2(0.7f, 0.7f), 6f);
            Assert.AreEqual(diagonal.x, diagonal.y, 1e-4f);
            Vector2 noSnap = S(nearlyUp, 0f);
            Assert.Greater(noSnap.x, 0.05f);
        }

        [Test]
        public void Kicking_SweetSpotReachesTheLongestFieldGoal()
        {
            Assert.Less(Match.FieldGoalRange(0.5), 50);
            Assert.GreaterOrEqual(Match.FieldGoalRange(Match.KickSweetMax), Match.MaxFieldGoal);
            Assert.Less(Match.FieldGoalRange(MatchControls.KickSweetMin), Match.MaxFieldGoal);
            Assert.AreEqual(Match.KickSweetMax, MatchControls.KickSweetMax, 1e-6);
        }

        /// <summary>Dec 25: the kick is pointed before the pull; a pull that isn't quite straight keeps the direction.</summary>
        [Test]
        public void Kicking_ACrookedPullKeepsTheDirection()
        {
            Assert.AreEqual(0f, MatchControls.KickSlideDeg(9f, 7f));
            Assert.AreEqual(0f, MatchControls.KickSlideDeg(-9f, 7f));
            Assert.AreEqual(3f, MatchControls.KickSlideDeg(31f, 7f), 1e-4f, "a real slide still fine-tunes");
            Assert.AreEqual(-3f, MatchControls.KickSlideDeg(-31f, 7f), 1e-4f);
        }

        [Test]
        public void Kicking_TheDirectionStaysUntilTheKick()
        {
            var go = new GameObject("ctl");
            try
            {
                var c = go.AddComponent<MatchControls>();
                c.PointKick(8f);
                Assert.AreEqual(0f, c.KickAimDeg, "nothing to point outside a kick");
                c.SetMode(ControlMode.Kick);
                Assert.IsFalse(c.KickPointed);
                c.PointKick(8f);
                c.SetMode(ControlMode.Kick);
                Assert.IsTrue(c.KickPointed);
                Assert.AreEqual(8f, c.KickAimDeg, 1e-4f);
                c.PointKick(-90f);
                Assert.AreEqual(-c.KickMaxAimDeg, c.KickAimDeg, 1e-4f, "no further than the kick can go");
                c.SetMode(ControlMode.Hidden);
                c.SetMode(ControlMode.Kick);
                Assert.IsFalse(c.KickPointed);
                Assert.AreEqual(0f, c.KickAimDeg, "the next kick starts straight");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AssistLevels_ReachTheSim()
        {
            var home = RosterFactory.Make("Home", "Home", "HOME", 0x1E4FA0, 0xF2F2F2, 80, 1);
            var away = RosterFactory.Make("Away", "Away", "AWAY", 0xB3262C, 0xF2F2F2, 77, 2);
            var m = new Match(home, away, 3);
            var keep = ControlSettings.Assist;
            try
            {
                ControlSettings.EnsureLoaded();
                ControlSettings.Assist = AssistLevel.Rookie; ControlSettings.ApplyTo(m);
                Assert.AreEqual(0.55, m.AssistStrength, 1e-9); Assert.AreEqual(2.9, m.HumanWrapReach, 1e-9);
                ControlSettings.Assist = AssistLevel.AllPro; ControlSettings.ApplyTo(m);
                Assert.AreEqual(0.15, m.AssistStrength, 1e-9); Assert.IsFalse(m.AutoSwitchOnThrow);
                ControlSettings.Assist = AssistLevel.Pro; ControlSettings.ApplyTo(m);
                Assert.AreEqual(0.40, m.AssistStrength, 1e-9); Assert.AreEqual(2.6, m.HumanWrapReach, 1e-9);
            }
            finally { ControlSettings.Assist = keep; }
        }
    }
}
