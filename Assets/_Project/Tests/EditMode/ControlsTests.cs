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
        public void Stick_TurboIsASecondPushPastTheRing()
        {
            // Dec 28 (Chris: "I feel like I'm always using turbo on the joystick")
            const float On = 1.25f, Off = 1.08f;
            Assert.IsFalse(MatchControls.PastRing(1f, false, false, On, Off), "the whole ring runs at full speed without turbo");
            Assert.IsFalse(MatchControls.PastRing(1.2f, false, false, On, Off));
            Assert.IsTrue(MatchControls.PastRing(1.3f, false, false, On, Off));
            Assert.IsTrue(MatchControls.PastRing(1.15f, true, false, On, Off), "a thumb that wavers keeps it");
            Assert.IsFalse(MatchControls.PastRing(1f, true, false, On, Off), "easing back to the ring lets go");
            Assert.IsTrue(MatchControls.PastRing(1f, false, true, On, Off), "against the edge of the screen the ring is as far as he can push");
        }

        [Test]
        public void TurboTag_KeepsClearOfTheScorebug()
        {
            // iPhone SE: 1334 x 750 px, 2 px a point; the scorebug starts at 253 px
            var safe = new Rect(0, 0, 1334, 750); var bug = new Rect(253, 11, 828, 60);
            foreach (float w in new[] { 140f, 180f, 290f })
            {
                var (x, k) = MatchControls.TagPlace(220, w, 38, 48, bug, safe, 8);
                Assert.LessOrEqual(x + w * k / 2, 245.01f, "clear of the scorebug"); Assert.GreaterOrEqual(x - w * k / 2, -0.01f, "and on the screen");
                var (mx, mk) = MatchControls.TagPlace(1114, w, 38, 48, bug, safe, 8);
                Assert.AreEqual(1334 - x, mx, 0.01f, "the same left-handed"); Assert.AreEqual(k, mk, 0.001f);
            }
            Assert.AreEqual((220f, 1f), MatchControls.TagPlace(220, 140, 200, 48, bug, safe, 8), "above it: left alone");
            Assert.AreEqual((220f, 1f), MatchControls.TagPlace(220, 140, 38, 48, Rect.zero, safe, 8), "no scorebug: left alone");
        }

        [Test]
        public void Flicks_ARushedTapStaysATackle()
        {
            MatchControls.FlickWay F(float x, float y, bool all = true) => MatchControls.FlickOf(new Vector2(x, y), 28, 34, all);
            for (int deg = 0; deg < 360; deg += 5)
                Assert.AreEqual(MatchControls.FlickWay.None, F(24 * Mathf.Cos(deg * Mathf.Deg2Rad), 24 * Mathf.Sin(deg * Mathf.Deg2Rad)), $"a thumb that slips 24 points at {deg} degrees");
            Assert.AreEqual(MatchControls.FlickWay.Up, F(3, 30)); Assert.AreEqual(MatchControls.FlickWay.Down, F(-6, -40));
            Assert.AreEqual(MatchControls.FlickWay.Left, F(-40, 8)); Assert.AreEqual(MatchControls.FlickWay.Right, F(40, -8));
            Assert.AreEqual(MatchControls.FlickWay.None, F(40, -36), "between two ways: still the tackle");
            // the setting off: up, as before, and nothing else
            Assert.AreEqual(MatchControls.FlickWay.Up, F(20, 30, false));
            Assert.AreEqual(MatchControls.FlickWay.None, F(40, 0, false)); Assert.AreEqual(MatchControls.FlickWay.None, F(0, -40, false));
        }

        [Test]
        public void Stick_NoRoomOnlyTowardTheEdge()
        {
            Assert.IsTrue(MatchControls.NoRoom(new Vector2(5, 200), new Vector2(-50, 10), 14, 800, 400));
            Assert.IsFalse(MatchControls.NoRoom(new Vector2(5, 200), new Vector2(50, 10), 14, 800, 400), "pushing away from it");
            Assert.IsFalse(MatchControls.NoRoom(new Vector2(100, 200), new Vector2(-50, 10), 14, 800, 400), "room left");
            Assert.IsTrue(MatchControls.NoRoom(new Vector2(100, 5), new Vector2(3, -50), 14, 800, 400));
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
                ControlSettings.Assist = AssistLevel.High; ControlSettings.ApplyTo(m);
                Assert.AreEqual(0.55, m.AssistStrength, 1e-9); Assert.AreEqual(2.9, m.HumanWrapReach, 1e-9);
                ControlSettings.Assist = AssistLevel.Low; ControlSettings.ApplyTo(m);
                Assert.AreEqual(0.15, m.AssistStrength, 1e-9); Assert.IsFalse(m.AutoSwitchOnThrow);
                ControlSettings.Assist = AssistLevel.Medium; ControlSettings.ApplyTo(m);
                Assert.AreEqual(0.40, m.AssistStrength, 1e-9); Assert.AreEqual(2.6, m.HumanWrapReach, 1e-9);
            }
            finally { ControlSettings.Assist = keep; }
        }
    }
}
