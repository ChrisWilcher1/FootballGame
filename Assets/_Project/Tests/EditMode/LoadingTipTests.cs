using System.Collections.Generic;
using FootballGame.Game;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Dec 28: the coach tip on the loading screen fits what you play, changes every game, and has an off switch.</summary>
    public class LoadingTipTests
    {
        bool _on;
        [SetUp] public void Before() { _on = Tips.On; Tips.On = true; Tips.Reset(); }
        [TearDown] public void After() { Tips.On = _on; }

        [Test]
        public void EveryGameGetsTheNextTipThenStartsOver([Values] Tips.Who who)
        {
            var all = Tips.LoadingFor(who);
            Assert.GreaterOrEqual(all.Count, 4);
            var seen = new HashSet<string>();
            for (int i = 0; i < all.Count; i++) Assert.IsTrue(seen.Add(Tips.NextForLoading(who)), "a repeat before all were shown");
            Assert.AreEqual(all[0], Tips.NextForLoading(who));
        }

        [Test]
        public void TipsFitWhatYouPlay()
        {
            foreach (var t in Tips.LoadingFor(Tips.Who.Defender)) StringAssert.DoesNotContain("receiver's button", t);
            foreach (var who in new[] { Tips.Who.Quarterback, Tips.Who.Runner })
                foreach (var t in Tips.LoadingFor(who)) StringAssert.DoesNotContain("tap TACKLE", t);
        }

        [Test]
        public void TipsOffMeansNoTip()
        {
            Tips.On = false;
            Assert.IsNull(Tips.NextForLoading(Tips.Who.Everyone));
        }
    }
}
