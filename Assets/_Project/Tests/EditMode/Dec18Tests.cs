using System;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 18 (Chris: "still have an issue selecting players sometimes" and "zoom out to see what your players are
    /// supposed to do"): the CPU offense gives a human defense time to pick its man, and a defender taken while the
    /// coach cam holds the game goes in between ticks, on the tape, so replays and resume see the same game.
    /// </summary>
    public class Dec18Tests
    {
        const double Dt = 1.0 / 60;
        static Match Human(uint seed) => new Match(League.Build(1, seed), League.Build(6, seed + 5), seed, human: 0);

        static void Calls(Match m, Action<string> off, Action<string> def, MatchTape tape = null)
        {
            if (m.Phase != Phase.PlayCall) return;
            if (m.NeedConvChoice) { if (tape != null) tape.Conv(m, false); else m.ChooseConversion(false); }
            if (m.NeedOffenseCall) off("curl");
            if (m.NeedDefenseCall) def(DefenseCalls.Calls[0].Id);
        }

        static bool OnDefense(Match m) => m.Phase == Phase.PreSnap && m.Kick == KickKind.None && m.DefHuman && !m.OffHuman;

        [Test]
        public void CpuOffenseWaitsLongEnoughToPickYourMan()
        {
            var m = Human(4242);
            int seen = 0; double min = 99;
            for (int i = 0; i < 60 * 60 * 8 && seen < 6 && m.Phase != Phase.Final; i++)
            {
                Calls(m, id => m.ChooseOffense(id), id => m.ChooseDefense(id));
                bool def = OnDefense(m);
                double t = m.PhaseT;
                m.Tick(new MatchInput { Snap = true, Auto = !def }, Dt);
                m.Events.Clear();
                if (def && m.Phase == Phase.Live) { min = Math.Min(min, t); seen++; }
            }
            Assert.Greater(seen, 0, "the human defended at least one snap");
            Assert.GreaterOrEqual(min, 3.2, "the CPU offense waits 3.3 s or more before it snaps on a human defense");
        }

        [Test]
        public void CoachCamPickIsOnTheTapeAndReplays()
        {
            var live = Human(77);
            var tape = new MatchTape();
            int picks = 0, switches = 0;
            for (int i = 0; i < 60 * 60 * 6 && live.Phase != Phase.Final && picks < 4; i++)
            {
                Calls(live, id => tape.Offense(live, id), id => tape.Defense(live, id), tape);
                bool def = OnDefense(live);
                if (def && live.PhaseT > 0.5 && live.PhaseT < 0.52)
                {
                    // the coach cam: take the safety, then step once with SWITCH, all between two ticks
                    tape.Pick(live, (int)DefRole.S);
                    Assert.AreSame(live.D(DefRole.S), live.CtrlOf(live.Human), "the safety is yours at once");
                    var before = live.CtrlOf(live.Human);
                    tape.Pick(live, -1);
                    Assert.AreNotSame(before, live.CtrlOf(live.Human), "SWITCH stepped to another defender");
                    tape.Pick(live, (int)DefRole.CBZ);
                    Assert.AreSame(live.D(DefRole.CBZ), live.CtrlOf(live.Human));
                    picks++; switches++;
                }
                tape.Tick(live, new MatchInput { Snap = true, Auto = !def }, Dt);
                live.Events.Clear();
            }
            Assert.Greater(picks, 0, "picked on defense");
            var p = new MatchTape.Player(Human(77), MatchTape.FromBytes(tape.ToBytes()));
            p.RunTo(tape.Ticks, Dt);
            Assert.AreEqual(live.StateHash(), p.Match.StateHash(), "the replayed game is the same game");
        }

        [Test]
        public void PickDoesNothingOnOffenseOrAfterTheSnap()
        {
            var m = Human(5);
            bool offChecked = false, liveChecked = false;
            for (int i = 0; i < 60 * 60 * 8 && m.Phase != Phase.Final && !(offChecked && liveChecked); i++)
            {
                Calls(m, id => m.ChooseOffense(id), id => m.ChooseDefense(id));
                var mine = m.CtrlOf(m.Human);
                if (m.Phase == Phase.PreSnap && m.OffHuman && !offChecked && mine != null) { m.HumanPick((int)DefRole.S); Assert.AreSame(mine, m.CtrlOf(m.Human)); offChecked = true; }
                if (m.Phase == Phase.Live && m.DefHuman && !liveChecked && mine != null) { m.HumanPick((int)DefRole.S); Assert.AreSame(mine, m.CtrlOf(m.Human)); liveChecked = true; }
                m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
                m.Events.Clear();
            }
            Assert.IsTrue(offChecked && liveChecked);
        }

        // ---------------------------------------------------------------- Dec 18 evening: dives, tackling, fatigue

        [Test]
        public void CarrierDiveGoesAboutThreeYards()
        {
            var gains = new System.Collections.Generic.List<double>();
            for (uint g = 0; g < 6 && gains.Count < 8; g++)
            {
                var m = Human(900 + g * 11);
                double startZ = 0; bool diving = false, stopped = false, wait = false; int poss = -1, score = -1;
                for (int i = 0; i < 60 * 60 * 10 && m.Phase != Phase.Final && gains.Count < 8; i++)
                {
                    Calls(m, id => m.ChooseOffense("dive"), id => m.ChooseDefense(id));
                    var inp = new MatchInput { Snap = true, Auto = !m.OffHuman };
                    var c = m.CtrlOf(m.Human);
                    if (m.Phase == Phase.Live && m.OffHuman && m.Kick == KickKind.None && c != null && m.Ball.Holder == c && c != m.QB && !diving && m.PlayT > 0.9 && c.WrapBy == null)
                    { inp.Dive = true; startZ = c.B.Z; diving = true; stopped = false; poss = m.Poss; score = m.Score.H + m.Score.A; }
                    m.Tick(inp, Dt);
                    foreach (var e in m.Events) if (e.Text == "STOPPED SHORT!") stopped = true;
                    m.Events.Clear();
                    if (diving && m.Phase != Phase.Live) { diving = false; wait = true; }
                    if (wait && m.Phase == Phase.PlayCall)
                    {
                        wait = false;   // the next snap's spot is where the dive put the ball
                        if (!stopped && m.Poss == poss && m.Score.H + m.Score.A == score) gains.Add(m.Los - startZ);
                    }
                }
            }
            Assert.Greater(gains.Count, 2, "dives in the open");
            double max = 0; foreach (var x in gains) max = Math.Max(max, x);
            TestContext.WriteLine("dive gains: " + string.Join(", ", gains.ConvertAll(x => x.ToString("0.0"))));
            Assert.Greater(max, 2.5, "a dive in the open carries the ball more than two and a half yards");
        }

        [Test]
        public void MissedDefensiveDiveStaysDown()
        {
            Assert.GreaterOrEqual(new Match(League.Build(1, 3), League.Build(6, 8), 3, human: 0).DiveMissStun, 1.3, "a whiffed layout keeps him on the turf");
        }
    
        [Test]
        public void ClockStandsStillOnConversions()
        {
            // Dec 19 (Chris): no game clock on a try
            // (Dec 28: over several games, because a single one can end without a try)
            int tries = 0; uint seed = 77;
            var m = new Match(League.Build(1, 77), League.Build(6, 82), seed, human: -1);
            for (int i = 0; i < 60 * 60 * 90 && tries < 4; i++)
            {
                if (m.Phase == Phase.Final) m = new Match(League.Build(1, 77), League.Build(6, 82), ++seed, human: -1);
                if (m.NeedConvChoice) m.ChooseConversion(false);
                bool conv = m.Conv != FootballGame.Sim.Rules.ConvType.None || m.ConvPending;
                double c0 = m.Clock;
                var ph = m.Phase;
                m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
                m.Events.Clear();
                if (conv && (m.Conv != FootballGame.Sim.Rules.ConvType.None || m.ConvPending))
                {
                    Assert.AreEqual(c0, m.Clock, 1e-9, $"clock ran on a try ({ph})");
                    if (ph == Phase.Live && m.Phase == Phase.Dead) tries++;
                }
            }
            Assert.Greater(tries, 0, "saw a conversion try");
        }

        [Test]
        public void BreakTackleRatingAndDiveLeaveTheRunnerAChance()
        {
            // Dec 19 (Chris): a dive doesn't always bring him down, and a high BTK must show
            Assert.Less(FootballGame.Sim.Contact.ContactMath.TackleCeiling(95, false), FootballGame.Sim.Contact.ContactMath.TackleCeiling(65, false) - 0.12);
            Assert.Less(FootballGame.Sim.Contact.ContactMath.TackleCeiling(75, true), FootballGame.Sim.Contact.ContactMath.TackleCeiling(75, false) - 0.05);
            Assert.LessOrEqual(FootballGame.Sim.Contact.ContactMath.TackleCeiling(60, true), 0.9, "a dive is never a sure thing");
        }
    }
}
