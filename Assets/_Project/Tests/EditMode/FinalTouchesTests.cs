using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Final touches (Dec 15): the playbook (tabs, coach's picks, new plays, flip, schemes, no huddle) and the match
    /// tape that drives replays, the broadcast cut-away and resuming a game.
    /// </summary>
    public class FinalTouchesTests
    {
        const double Dt = 1.0 / 60;
        static Match NewMatch(uint seed, int human = 0) => new Match(League.Build(1, seed), League.Build(4, seed + 9), seed, human: human);

        // ---------------------------------------------------------------- playbook

        [Test]
        public void EveryFormationHasPlaysAndEveryTabIsFilled()
        {
            foreach (var f in Playbook.Formations.Keys)
            {
                int n = 0; foreach (var p in Playbook.Plays) if (p.Form == f) n++;
                Assert.GreaterOrEqual(n, 2, f + " has real plays");
            }
            foreach (PlayCat c in Enum.GetValues(typeof(PlayCat)))
            {
                int n = 0; foreach (var p in Playbook.Plays) if (p.Cat == c && !Playbook.NeedsTe(p)) n++;
                Assert.That(n, Is.InRange(3, 6), Playbook.CatName(c) + " tab fits on one screen");
            }
            int te = 0; foreach (var p in Playbook.Plays) if (Playbook.NeedsTe(p)) te++;
            Assert.That(te, Is.InRange(3, 6), "the TIGHT END tab fits on one screen");
            var ids = new HashSet<string>();
            foreach (var p in Playbook.Plays) Assert.IsTrue(ids.Add(p.Id), "unique id " + p.Id);
            Assert.GreaterOrEqual(Playbook.Plays.Length, 25);
        }

        [Test]
        public void FlipMarkRoundTrips()
        {
            Assert.AreEqual("slant!", Playbook.Flipped("slant", true));
            Assert.AreEqual("slant", Playbook.Flipped("slant!", false));
            Assert.AreEqual("slant", Playbook.ById("slant!").Id);
            Assert.IsTrue(Playbook.IsFlipped("mesh!"));
        }

        [Test]
        public void FlipMirrorsTheFormation()
        {
            double XAt(string id)
            {
                var m = NewMatch(5);
                for (int i = 0; i < 60 * 300 && !(m.Phase == Phase.PreSnap && m.Play != null && m.Kick == KickKind.None && m.HumanOnOffense); i++)
                {
                    if (m.NeedConvChoice) m.ChooseConversion(false);
                    if (m.NeedOffenseCall) m.ChooseOffense(id);
                    if (m.NeedDefenseCall) m.ChooseDefense("zone");
                    var inp = default(MatchInput);
                    if (m.Phase == Phase.PreSnap && m.PhaseT > 0.6 && !m.HumanOnOffense) inp.Snap = true;
                    if (m.Phase == Phase.PreSnap && m.Kick != KickKind.None && m.PhaseT > 0.6) inp.Snap = true;
                    m.Tick(inp, Dt);
                    m.Events.Clear();
                }
                Assert.IsTrue(m.HumanOnOffense && m.Phase == Phase.PreSnap, $"reached a human snap ({m.Phase} kick {m.Kick} poss {m.Poss} t {m.TickNo})");
                return m.O(OffRole.X).B.X - m.Bx;
            }
            double a = XAt("slant"), b = XAt("slant!");
            Assert.Greater(a, 5, "X lines up on the right as drawn");
            Assert.Less(b, -5, "flipped: X on the left");
        }

        [Test]
        public void CoachPicksFitTheSituationAndSpreadAcrossTabs()
        {
            var goal = new CallSituation { Down = 1, Los = 97, ToGo = 3, Seed = 4 };
            foreach (var id in PlayCaller.CoachPicks(goal, OffScheme.Balanced, null))
                Assert.AreNotEqual(PlayCat.Deep, Playbook.ById(id).Cat, "no deep shots at the goal line: " + id);
            var long3 = new CallSituation { Down = 3, Los = 40, ToGo = 14, Seed = 9 };
            var picks = PlayCaller.CoachPicks(long3, OffScheme.Balanced, null);
            Assert.AreEqual(3, picks.Count);
            var cats = new HashSet<PlayCat>(); foreach (var id in picks) cats.Add(Playbook.ById(id).Cat);
            Assert.AreEqual(3, cats.Count, "three different kinds of play");
            foreach (var id in picks) Assert.AreNotEqual(PlayCat.Run, Playbook.ById(id).Cat, "no runs on 3rd and 14");
            // featured career plays come first when they fit
            var f = PlayCaller.CoachPicks(long3, OffScheme.Balanced, new[] { "dagger" });
            Assert.AreEqual("dagger", f[0]);
            // picks never touch the match's random numbers
            var m = NewMatch(3);
            uint before = m.Rng.State;
            PlayCaller.CoachPicks(m.CallSit(), OffScheme.Ground, null);
            Assert.AreEqual(before, m.Rng.State);
        }

        [Test]
        public void SchemesShapeTheCpuCalls()
        {
            var sit = new CallSituation { Down = 1, Los = 35, ToGo = 10 };
            int Runs(OffScheme k) { int n = 0; var r = new SimRandom(11); for (int i = 0; i < 2000; i++) if (Playbook.ById(PlayCaller.CpuCall(sit, k, r.Next())).Type == PlayType.Run) n++; return n; }
            Assert.Greater(Runs(OffScheme.Ground), Runs(OffScheme.AirRaid) * 2, "a ground team runs far more than an air raid team");
            Assert.AreEqual(OffScheme.Ground, League.Teams[1].OffScheme);
        }

        /// <summary>Dec 27: the line to gain is midfield or the goal, so a normal 1st down is 1st and 30. That isn't a passing down.</summary>
        [Test]
        public void TheCpuRunsOnFirstDownAndThrowsWhenBehind()
        {
            double Runs(int down, double toGo, bool late = false, int margin = 0)
            {
                var sit = new CallSituation { Down = down, Los = 50 - toGo, ToGo = toGo, Late = late, Margin = margin };
                int n = 0; var r = new SimRandom(12);
                for (int i = 0; i < 4000; i++) if (Playbook.ById(PlayCaller.CpuCall(sit, OffScheme.Balanced, r.Next())).Type == PlayType.Run) n++;
                return n / 4000.0;
            }
            Assert.That(Runs(1, 30), Is.InRange(0.28, 0.45), "1st and 30");
            Assert.That(Runs(2, 18), Is.InRange(0.22, 0.40), "2nd down, on schedule");
            Assert.Less(Runs(2, 30), Runs(2, 18) - 0.05, "2nd down, nothing gained on 1st");
            Assert.Less(Runs(3, 25), 0.15, "3rd and long");
            Assert.Less(Runs(1, 30, late: true, margin: -7), 0.18, "behind in the last minute");
        }

        [Test]
        public void NoHuddleShortensTheDeadBall()
        {
            double DeadTime(bool hurry)
            {
                var m = NewMatch(21);
                double t = 0; bool counting = false; int seen = 0;
                for (int i = 0; i < 60 * 60 * 6 && seen < 3; i++)
                {
                    if (m.NeedConvChoice) m.ChooseConversion(false);
                    if (m.NeedOffenseCall) { m.ChooseOffense("slant"); m.HurryUp = hurry; }
                    if (m.NeedDefenseCall) m.ChooseDefense("zone");
                    var inp = default(MatchInput);
                    if (m.Phase == Phase.PreSnap && m.PhaseT > 0.6) inp.Snap = true;
                    else if (m.Phase == Phase.Live && m.HumanOnOffense && m.PlayT > 1.2) inp.PassX = true;
                    bool wasDead = m.Phase == Phase.Dead && m.HumanOnOffense && m.Kick == KickKind.None && m.LastEnd != End.Touchdown;
                    m.Tick(inp, Dt);
                    if (wasDead) { t += Dt; counting = true; }
                    else if (counting) { counting = false; seen++; }
                    m.Events.Clear();
                }
                return t / Math.Max(1, seen);
            }
            Assert.Less(DeadTime(true), DeadTime(false) - 0.5);
        }

        // ---------------------------------------------------------------- tape

        static MatchTape Record(Match m, int ticks, uint seed)
        {
            var tape = new MatchTape();
            var r = new SimRandom(seed);
            string[] offs = { "slant", "mesh!", "dive", "verts", "spacing", "power" };
            string[] defs = { "zone", "cover1", "blitz" };
            for (int i = 0; i < ticks && m.Phase != Phase.Final; i++)
            {
                if (m.NeedConvChoice) tape.Conv(m, r.Next() < 0.3);
                if (m.NeedOffenseCall) { tape.Offense(m, offs[(int)(r.Next() * offs.Length)]); if (r.Next() < 0.3) tape.HurryUp(m, true); }
                if (m.NeedDefenseCall) tape.Defense(m, defs[(int)(r.Next() * defs.Length)]);
                var inp = default(MatchInput);
                if (m.Phase == Phase.PreSnap && m.PhaseT > 0.5 + r.Next()) inp.Snap = true;
                else if (m.Phase == Phase.Live)
                {
                    inp.MoveX = Math.Round(r.Next() * 2 - 1, 3); inp.MoveZ = Math.Round(r.Next(), 3); inp.Turbo = r.Next() < 0.5;
                    if (r.Next() < 0.02) inp.PassX = true;
                    if (r.Next() < 0.03) inp.Action = true;
                }
                if (i == 3000) tape.Assist(m, 0.55, 2.9, 0.2, true);
                tape.Tick(m, inp, Dt);
                m.Events.Clear();
            }
            return tape;
        }

        [Test]
        public void TapeReplaysTheSameGame()
        {
            var live = NewMatch(41);
            var tape = Record(live, 60 * 60 * 3, 7);
            var p = new MatchTape.Player(NewMatch(41), tape);
            p.RunTo(tape.Ticks, Dt);
            Assert.AreEqual(live.TickNo, p.Match.TickNo);
            Assert.AreEqual(live.StateHash(), p.Match.StateHash(), "same game, tick for tick");
            // and through bytes (resume after the app closes)
            var back = MatchTape.FromBytes(tape.ToBytes());
            Assert.AreEqual(tape.Ticks, back.Ticks);
            var q = new MatchTape.Player(NewMatch(41), back);
            q.RunTo(back.Ticks, Dt);
            Assert.AreEqual(live.StateHash(), q.Match.StateHash(), "same game from a saved tape");
            Assert.Less(tape.ToBytes().Length, 700_000, "even random stick input every tick stays small on disk");
        }

        [Test]
        public void GhostReachesEachSnapExactly()
        {
            var live = NewMatch(8);
            var tape = Record(live, 60 * 60 * 2, 3);
            // a ghost that stops at a snap tick and then plays the play again shows the same play
            var ghost = new MatchTape.Player(NewMatch(8), tape);
            int half = tape.Ticks / 2;
            ghost.RunTo(half, Dt);
            var check = new MatchTape.Player(NewMatch(8), tape);
            check.RunTo(half, Dt);
            Assert.AreEqual(check.Match.StateHash(), ghost.Match.StateHash());
            ghost.RunTo(tape.Ticks, Dt);
            Assert.AreEqual(live.StateHash(), ghost.Match.StateHash());
        }
    }
}
