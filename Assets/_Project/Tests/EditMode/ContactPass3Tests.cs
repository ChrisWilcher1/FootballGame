using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Contact pass 3 (Dec 16): press jams with real outcomes, the QB slide, wrap-and-drive tackles, and the new input
    /// bit on the wire and on tape.
    /// </summary>
    public class ContactPass3Tests
    {
        static Match Cpu(uint seed) => new Match(League.Build(2, seed), League.Build(5, seed + 3), seed, human: -1);

        [Test]
        public void SlideSurvivesTheWire()
        {
            var i = new MatchInput { Slide = true, Pick = true, MoveZ = 1 };
            var q = InputCodec.Quantize(i);
            Assert.IsTrue(q.Slide); Assert.IsTrue(q.Pick);
            Assert.IsFalse(InputCodec.Quantize(new MatchInput { Pick = true }).Slide);
        }

        [Test]
        public void PressJamsHaveAllThreeOutcomes()
        {
            int[] kinds = new int[4];
            double reroute = 0; int jammed = 0;
            for (uint g = 0; g < 4; g++)
            {
                var m = Cpu(40 + g);
                var x0 = new double[m.Off.Length];
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    bool snapTick = m.Phase == Phase.PreSnap;
                    m.Tick(default, 1.0 / 60);
                    if (snapTick && m.Phase == Phase.Live)
                        for (int k = 0; k < m.Off.Length; k++) { var w = m.Off[k]; if (w.JamBy != null) { kinds[w.JamKind]++; x0[k] = w.B.X; } }
                    if (m.Phase == Phase.Live)
                        for (int k = 0; k < m.Off.Length; k++)
                        {
                            var w = m.Off[k];
                            if (w.JamKind == 3 && w.JamBy != null && w.JamT <= 1.0 / 60 + 1e-9) { reroute += Math.Abs(w.B.X - x0[k]); jammed++; }
                        }
                    m.Events.Clear();
                }
            }
            Assert.Greater(kinds[1], 0, "corners whiff on some jams");
            Assert.Greater(kinds[2], 0, "some jams are a hand fight");
            Assert.Greater(kinds[3], 0, "some jams knock the receiver off his line");
            if (jammed > 0) Assert.Greater(reroute / jammed, 0.4, "a jammed receiver is rerouted sideways, not crawling straight ahead");
        }

        [Test]
        public void WrapsDragAFewYardsAndSomeBreakFree()
        {
            // Dec 28: half as many tear loose from an arm tackle, so twice the games
            int wraps = 0, broke = 0, gang = 0; double drag = 0;
            for (uint g = 0; g < 12; g++)
            {
                var m = Cpu(70 + g);
                Player wrapped = null; double z0 = 0;
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    m.Tick(default, 1.0 / 60);
                    var h = m.Ball.Holder;
                    if (wrapped == null && m.Phase == Phase.Live && h != null && h.WrapBy != null) { wrapped = h; z0 = h.B.Z; wraps++; }
                    else if (wrapped != null && (wrapped.WrapBy == null || m.Phase != Phase.Live))
                    {
                        drag += (wrapped.B.Z - z0) * (wrapped.Offense ? 1 : -1);
                        wrapped = null;
                    }
                    foreach (var e in m.Events) { if (e.Text == "BROKE FREE!") broke++; if (e.Text == "GANG TACKLE") gang++; }
                    m.Events.Clear();
                }
            }
            Assert.Greater(wraps, 20, "tackles at speed become wrap-and-drive");
            Assert.Greater(broke, 0, "some runners tear loose");
            Assert.Greater(gang, 0, "a second man finishes wraps");
            double avg = drag / wraps;
            Assert.That(avg, Is.InRange(0.1, 2.5), "a wrapped runner drags the tackler a yard or so, not ten");
        }

        [Test]
        public void QbSlideSpotsTheBallWhereItStarts()
        {
            int clean = 0, tries = 0, games = 0;
            for (uint seed = 5; seed < 17; seed++)   // some games have no clean slide in them, so look at twelve
            {
                var m = new Match(League.Build(1, 5), League.Build(4, 14), seed, human: 0);
                double spot = 0; bool sliding = false, checkNext = false; int had = clean;
                for (int i = 0; i < 60 * 60 * 40 && m.Phase != Phase.Final && clean < had + 2; i++)
                {
                    if (m.NeedConvChoice) m.ChooseConversion(false);
                    if (m.NeedOffenseCall) m.ChooseOffense("curl");
                    if (m.NeedDefenseCall) m.ChooseDefense("cover2");
                    var inp = default(MatchInput);
                    if (m.Phase == Phase.PreSnap && m.PhaseT > 0.6) inp.Snap = true;
                    else if (m.Phase == Phase.Live && m.HumanOnOffense && m.Kick == KickKind.None && m.Ball.Holder == m.QB)
                    {
                        // run straight up the field and give himself up three yards past the line
                        inp.MoveZ = 1; inp.Turbo = true;
                        if (m.QB.B.Z > m.Los + 3 && m.QB.SlideT < 0) { inp.Slide = true; spot = m.QB.B.Z; sliding = true; tries++; }
                    }
                    bool wasLive = m.Phase == Phase.Live;
                    m.Tick(inp, 1.0 / 60);
                    foreach (var e in m.Events) if (e.Text == "LATE SLIDE!") sliding = false;
                    if (wasLive && m.Phase != Phase.Live && sliding) { checkNext = m.LastEnd == End.Tackled; sliding = false; }
                    if (checkNext && m.Phase == Phase.PreSnap && m.Kick != KickKind.None) checkNext = false;   // the half ended on the slide: a kickoff is next
                    if (checkNext && m.Phase == Phase.PreSnap)
                    {
                        checkNext = false;
                        if (m.HumanOnOffense && Math.Abs(m.Los - spot) < 0.75) clean++;
                        else if (m.HumanOnOffense) Assert.Fail($"slide started at {spot:0.0}, next snap from {m.Los:0.0}");
                    }
                    m.Events.Clear();
                }
                if (clean > had) games++;
            }
            TestContext.WriteLine($"{tries} slides, {clean} clean, in {games} of 12 games");
            Assert.Greater(tries, 0, "the QB got out and slid");
            Assert.GreaterOrEqual(clean, 1, "a clean slide is spotted where it started");
        }

        [Test]
        public void InjuriesOnlyWhenTurnedOnAndTheStarterComesBack()
        {
            int Count(Match m, string what)
            {
                int n = 0;
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    m.Tick(default, 1.0 / 60);
                    foreach (var e in m.Events) if (e.Text != null && e.Text.EndsWith(what)) n++;
                    m.Events.Clear();
                }
                return n;
            }
            Assert.AreEqual(0, Count(Cpu(11), "SHAKEN UP"), "quick games never have injuries");
            var on = Cpu(11);
            var starter = on.Teams[0].Offense[(int)OffRole.RB];
            on.EnableInjuries(0, true, (int)OffRole.RB);
            on.InjuryOnBigHit = 1;
            int hurt = Count(on, "SHAKEN UP");
            Assert.Greater(hurt, 0, "big hits shake men up when injuries are on");
            Assert.AreSame(starter, on.Teams[0].Offense[(int)OffRole.RB], "the protected star never leaves");
        }
    }
}
