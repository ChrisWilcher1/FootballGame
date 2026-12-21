using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    public class WeatherTests
    {
        [Test]
        public void RoofsStayDry()
        {
            foreach (var v in Venues.All)
                for (uint s = 0; s < 500; s++)
                    if (v.Roof != RoofKind.Open) Assert.IsFalse(Weather.For(v, s * 7919u).Falling, v.Name);
        }

        [Test]
        public void SameSeedAndVenueGiveTheSameWeather()
        {
            // both phones in an online game build it on their own
            foreach (var v in Venues.All)
                for (uint s = 1; s < 200; s++)
                {
                    var a = Weather.For(v, s); var b = Weather.For(v, s);
                    Assert.AreEqual(a.Kind, b.Kind); Assert.AreEqual(a.Amount, b.Amount);
                }
        }

        [Test]
        public void WeatherComesSometimesAndFollowsTheOdds()
        {
            const int N = 4000;
            foreach (var v in Venues.All)
            {
                if (v.Roof != RoofKind.Open) continue;
                Weather.Odds(v, out uint wantRain, out uint wantSnow);
                Assert.Less(wantRain + wantSnow, 50u, v.Name + ": most games are dry");
                int rain = 0, snow = 0;
                for (uint s = 0; s < N; s++)
                {
                    var w = Weather.For(v, s);   // neighboring seeds must not share their weather
                    if (w.Kind == WeatherKind.Rain) rain++; else if (w.Kind == WeatherKind.Snow) snow++;
                    if (w.Falling) Assert.That(w.Amount, Is.InRange(0.55f, 1f));
                }
                Assert.That(rain * 100f / N, Is.EqualTo((float)wantRain).Within(4f), v.Name + " rain");
                Assert.That(snow * 100f / N, Is.EqualTo((float)wantSnow).Within(4f), v.Name + " snow");
                if (v.Backdrop == Backdrop.Mesas) Assert.AreEqual(0, snow, "no snow in the desert");
            }
        }

        [Test]
        public void DressingLeavesTheVenueAlone()
        {
            var v = Venues.All[1];
            var wet = new Weather(WeatherKind.Rain, 1f).Dress(v);
            Assert.AreEqual(SkyKind.Day, v.Sky);
            Assert.AreEqual(SkyKind.Overcast, wet.Sky);
            Assert.AreEqual(v.Name, wet.Name);
            Assert.AreSame(v, Weather.Clear.Dress(v));
        }
    }
}
