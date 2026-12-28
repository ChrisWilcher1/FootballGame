using System;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Dec 28 (Chris): one timeout per half for each team, no carryover; it stops the clock until the next snap.</summary>
    public class TimeoutTests
    {
        const double Dt = MatchSession.Dt;

        static Match New(uint seed, int human = 0) => new Match(League.Build(2, 11), League.Build(6, 12), seed, Difficulty.Pro, human);

        static void Set(Match m, string property, object value) => typeof(Match).GetProperty(property).SetValue(m, value);

        static readonly MatchInput Auto = new MatchInput { Auto = true };

        /// <summary>One tick of a game that plays itself: calls, snaps and an autopilot for whoever is human.</summary>
        static void Step(Match m, MatchTape tape = null)
        {
            if (m.NeedConvChoice) { if (tape != null) tape.Conv(m, false); else m.ChooseConversion(false); }
            if (m.NeedOffenseCall) { if (tape != null) tape.Offense(m, "slant"); else m.ChooseOffense("slant"); }
            if (m.NeedDefenseCall) { if (tape != null) tape.Defense(m, "zone"); else m.ChooseDefense("zone"); }
            var i = Auto; i.Snap = m.Phase == Phase.PreSnap && m.PhaseT > 1;
            if (tape != null) tape.Tick(m, i, Dt); else m.Tick(i, Dt);
        }

        static bool RunUntil(Match m, Func<Match, bool> stop, MatchTape tape = null)
        {
            for (int t = 0; t < 1500 * 60 && m.Phase != Phase.Final; t++)
            {
                if (stop(m)) return true;
                m.Events.Clear();
                Step(m, tape);
            }
            return false;
        }

        [Test]
        public void ItStopsTheClockUntilTheNextSnapAndIsSpent()
        {
            foreach (var when in new[] { Phase.Dead, Phase.PlayCall, Phase.PreSnap })
            {
                var m = New(3);
                Assert.IsTrue(RunUntil(m, x => x.Phase == when && x.CanTimeout(0)), $"the clock was running in {when}");
                double clock = m.Clock, los = m.Los; int down = m.Down;
                m.Events.Clear();
                Assert.IsTrue(m.Timeout(0));
                Assert.AreEqual(0, m.TimeoutsLeft(0)); Assert.AreEqual(1, m.TimeoutsLeft(1), "the other team keeps its own");
                Assert.IsTrue(m.Events.Exists(e => e.Text == Match.TimeoutText + m.Teams[0].Abbr), "it is announced");
                Assert.IsFalse(m.CanTimeout(1), "the clock is stopped: nothing for the other team to stop");
                while (m.Phase != Phase.Live) { Assert.AreEqual(clock, m.Clock, $"stopped in {when}, still {m.Phase}"); Step(m); }
                Assert.AreEqual(los, m.Los); Assert.AreEqual(down, m.Down);
                Assert.IsTrue(m.ClockRunning, "the snap starts it again");
                Assert.IsFalse(m.Timeout(0), "not during a play");
                Assert.IsFalse(RunUntil(m, x => x.Half == 2 || x.CanTimeout(0)) && m.Half == 1, "only one a half");
            }
        }

        [Test]
        public void EachHalfHasOneAndNoneCarriesOver()
        {
            var m = New(5);
            Assert.IsTrue(RunUntil(m, x => x.CanTimeout(0)));
            m.Timeout(0);
            Assert.IsTrue(RunUntil(m, x => x.Half == 2));
            Assert.AreEqual(1, m.TimeoutsLeft(0), "a used one comes back");
            Assert.AreEqual(1, m.TimeoutsLeft(1), "an unused one isn't added");
        }

        [Test]
        public void ItCannotBeWastedWhenTheClockIsStopped()
        {
            var m = New(7);
            Assert.IsFalse(m.ClockRunning, "before the kickoff");
            Assert.IsFalse(m.Timeout(0));
            Assert.AreEqual(1, m.TimeoutsLeft(0));
            Assert.IsTrue(RunUntil(m, x => x.Phase == Phase.Dead && x.LastEnd == End.Incomplete && x.Kick == KickKind.None));
            Assert.IsFalse(m.CanTimeout(0), "an incomplete pass has stopped it");
        }

        [Test]
        public void TheTapeHasItAndPlaysBackTheSameGame()
        {
            var tape = new MatchTape(); var m = New(9);
            Assert.IsFalse(tape.Timeout(m, 0), "none now");
            Assert.AreEqual(0, tape.Cmds.Count, "and nothing on the tape");
            Assert.IsTrue(RunUntil(m, x => x.Phase == Phase.PreSnap && x.CanTimeout(0), tape));
            Assert.IsTrue(tape.Timeout(m, 0));
            for (int t = 0; t < 1200; t++) Step(m, tape);
            var again = new MatchTape.Player(New(9), MatchTape.FromBytes(tape.ToBytes()));
            again.RunTo(tape.Ticks, Dt);
            Assert.AreEqual(m.StateHash(), again.Match.StateHash());
            Assert.AreEqual(0, again.Match.TimeoutsLeft(0));
        }

        [Test]
        public void OnlineBothPhonesStopTheClockOnTheSameTick()
        {
            var setup = new MatchSetup { Seed = 21, Home = 2, Away = 6, HomeSeed = 11, AwaySeed = 12, Difficulty = Difficulty.Pro };
            var (la, lb) = LoopbackLink.Pair(5);
            var a = new LockstepPeer(setup, 0, la, 6); var b = new LockstepPeer(setup, 1, lb, 6);
            var peers = new[] { a, b };
            int asked = 0;
            for (int t = 0; t < 60 * 240 && a.Match.Phase != Phase.Final; t++)
            {
                foreach (var p in peers)
                {
                    var m = p.Match; bool off = m.Poss == p.Side;
                    if (m.NeedConvChoice && off) p.Call(CmdKind.Conv, "1");
                    if (m.NeedOffenseCall && off) p.Call(CmdKind.Offense, "slant");
                    if (m.NeedDefenseCall && !off) p.Call(CmdKind.Defense, "zone");
                    // the guest taps it over and over, before the snap too: only one can count
                    if (p.Side == 1 && m.CanTimeout(1)) { p.Call(CmdKind.Timeout, ""); asked++; }
                    p.Local(new MatchInput { Auto = true, Snap = m.Phase == Phase.PreSnap && m.PhaseT > 1.2 });
                    p.Pump();
                    m.Events.Clear();
                }
                la.Advance();
            }
            Assert.Greater(asked, 1);
            Assert.AreEqual(-1, a.DesyncTick); Assert.AreEqual(-1, b.DesyncTick);
            Assert.Greater(a.Checked, 20);
            int calls = 0; foreach (var c in a.Session.Log.Commands) if (c.Kind == CmdKind.Timeout) { calls++; Assert.AreEqual(1, c.Side); }
            Assert.That(calls, Is.InRange(1, 2), "one a half at most");
            a.Session.Finish();
            Assert.AreEqual(-1, MatchSession.Replay(MatchLog.FromBytes(a.Session.Log.ToBytes())).firstBadTick, "the log proves it");
        }

        /// <summary>Between plays with the clock running, the given team's ball, then the score, half and clock as asked.</summary>
        static Match Late(int human, int poss, int half, double clock, int margin, double los)
        {
            var m = New(11, human);
            Assert.IsTrue(RunUntil(m, x => x.Phase == Phase.Dead && x.PhaseT < 0.1 && x.ClockRunning && x.Clock > 60 && x.Poss == poss && x.Kick == KickKind.None));
            Set(m, "Half", half); Set(m, "Clock", clock); Set(m, "Los", los);
            m.Score = default; m.Score[1 - human] = 20 + margin; m.Score[human] = 20;
            for (int t = 0; t < 60; t++) Step(m);
            return m;
        }

        [Test]
        public void TheComputerSavesItForWhenItMatters()
        {
            const int cpu = 1;
            void Check(bool used, int poss, int half, double clock, int margin, double los, string why) =>
                Assert.AreEqual(used ? 0 : 1, Late(0, poss, half, clock, margin, los).TimeoutsLeft(cpu), why);
            Check(true, cpu, 2, 20, -3, 40, "behind with the ball, late");
            Check(true, cpu, 2, 20, 0, 40, "level with the ball, late");
            Check(true, 0, 2, 40, -3, 40, "behind and needs the ball back");
            Check(true, cpu, 1, 20, 6, 60, "in reach of points before halftime");
            Check(false, cpu, 2, 20, 3, 40, "ahead: it wants the clock to run");
            Check(false, 0, 2, 40, 3, 40, "ahead on defense");
            Check(false, cpu, 2, 60, -3, 40, "too early");
            Check(false, cpu, 1, 20, 0, 15, "deep in its own end before halftime");
            Check(false, 0, 2, 40, -24, 40, "out of reach");
            // a person's own timeout is never spent for him
            Assert.AreEqual(1, Late(0, 0, 2, 20, 7, 40).TimeoutsLeft(0), "the player is behind: his call");
        }
    }
}
