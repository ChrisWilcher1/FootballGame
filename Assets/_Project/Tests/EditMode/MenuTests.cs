using System.Linq;
using FootballGame.Game.Menu;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>The menu's own arithmetic: fitting the screen, stepping through choices, and drawing its plates.</summary>
    public class MenuTests
    {
        // the safe area of each device, in the canvas's units (1920 x 1080, expanded)
        [TestCase(2019f, 1022f, true, TestName = "iPhone 16 Pro")]
        [TestCase(1920f, 1080f, false, TestName = "iPhone SE")]
        [TestCase(1920f, 1302f, false, TestName = "iPad")]
        public void AStageFitsInsideTheScreen(float w, float h, bool inset)
        {
            float k = MenuStage.ScaleFor(w, h, inset);
            Assert.LessOrEqual(MenuPage.Width * k, w + 0.01f);
            Assert.LessOrEqual(MenuPage.Height * k, h + 0.01f);
            Assert.Greater(k, 1.3f, "and nearly fills it");
        }

        [Test]
        public void ChoicesGoAroundBothWays()
        {
            Assert.AreEqual(2, SettingsPage.Around(-1, 3)); Assert.AreEqual(0, SettingsPage.Around(3, 3));
            float v = 0.85f; var seen = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 4; i++) { seen.Add(Mathf.RoundToInt(v * 100)); v = SettingsPage.Step(v, 1, 0.85f, 1.3f); }
            CollectionAssert.AreEqual(new[] { 85, 100, 115, 130 }, seen);
            Assert.AreEqual(0.85f, v, 1e-4f, "past the largest is the smallest");
            Assert.AreEqual(1.3f, SettingsPage.Step(0.85f, -1, 0.85f, 1.3f), 1e-4f);
        }

        [Test]
        public void ARampBlendsBetweenItsSteps()
        {
            var r = new Ramp(180, (0f, Color.black), (0.5f, Color.white), (1f, Color.black));
            Assert.AreEqual(0f, r.Of(-1f).r, 1e-4f); Assert.AreEqual(0.5f, r.Of(0.25f).r, 1e-4f);
            Assert.AreEqual(1f, r.Of(0.5f).r, 1e-4f); Assert.AreEqual(0f, r.Of(2f).r, 1e-4f);
        }

        [Test]
        public void CutCornersNeverCross()
        {
            var c = MenuPlate.Corners(new Rect(0, 0, 100, 20), 40);
            Assert.AreEqual(10f, c[0].x, 1e-4f, "a corner is at most half of the short side");
            Assert.IsTrue(c.All(p => p.x >= 0 && p.x <= 100 && p.y >= 0 && p.y <= 20));
        }

        [Test]
        public void LinesInCapitalsBecomeSentences()
        {
            Assert.AreEqual("Ball security", MenuWords.Plain("BALL SECURITY"));
            Assert.AreEqual("Connected. Checking the line", MenuWords.Plain("CONNECTED  \u00b7  CHECKING THE LINE"));
            Assert.AreEqual("3 TD, no INT", MenuWords.Plain("3 TD, NO INT"));
            Assert.AreEqual("Turn on Wi-Fi", MenuWords.Plain("TURN ON WI-FI"));
            Assert.AreEqual("Already said by Dave", MenuWords.Plain("Already said by Dave"), "a sentence stays as it was written");
            Assert.AreEqual("speed", MenuWords.Inside("SPEED")); Assert.AreEqual("TD passes", MenuWords.Inside("TD PASSES"));
            Assert.AreEqual("", MenuWords.Plain(null));
        }

        [Test]
        public void MovesEndWhereTheyShould()
        {
            Assert.AreEqual(1f, MenuMotion.Bounce(1f), 1e-4f); Assert.AreEqual(0f, MenuMotion.Bounce(0f), 1e-4f);
            Assert.Greater(MenuMotion.Bounce(0.7f), 1.03f, "a card goes past its size before it settles");
            Assert.AreEqual(1f, MenuMotion.EaseOut(5f), 1e-4f);
        }
    }
}
