using System.Linq;
using FootballGame.Game.Perf;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>The phone speed test's numbers mean what the report says they mean.</summary>
    public class PerfSummaryTests
    {
        [Test]
        public void ASteadyRunHasNoLateFrames()
        {
            var s = PerfSummary.Of(Enumerable.Repeat(1000f / 60, 600).ToList(), 60);
            Assert.AreEqual(60, s.AverageFps, 0.01);
            Assert.AreEqual(10, s.Seconds, 0.01);
            Assert.AreEqual(1000.0 / 60, s.P99Ms, 0.01);
            Assert.AreEqual(0, s.LateFrames);
        }

        [Test]
        public void StuttersShowInThePercentilesAndTheLateCount()
        {
            // 100 frames: 94 good, 5 slow, 1 very slow, in no order
            var ms = Enumerable.Repeat(10f, 94).Concat(Enumerable.Repeat(30f, 5)).Append(90f).Reverse().ToList();
            var s = PerfSummary.Of(ms, 60);
            Assert.AreEqual(10, s.MedianMs, 0.001);
            Assert.AreEqual(30, s.P95Ms, 0.001);
            Assert.AreEqual(30, s.P99Ms, 0.001);
            Assert.AreEqual(90, s.WorstMs, 0.001);
            Assert.AreEqual(6, s.LateFrames);
            Assert.AreEqual(6, s.LatePercent, 0.001);
        }

        [Test]
        public void TheTargetDecidesWhatIsLate()
        {
            var ms = Enumerable.Repeat(16.7f, 100).ToList();
            Assert.AreEqual(0, PerfSummary.Of(ms, 60).LateFrames);
            Assert.AreEqual(100, PerfSummary.Of(ms, 120).LateFrames);
        }

        [Test]
        public void NothingRecordedIsNotAnError()
        {
            var s = PerfSummary.Of(new float[0], 60);
            Assert.AreEqual(0, s.Frames);
            Assert.AreEqual(0, s.AverageFps);
        }
    }
}
