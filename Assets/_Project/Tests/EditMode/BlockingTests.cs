using System;
using System.Collections.Generic;
using System.Linq;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Phase 2, blocking: who takes whom, how a block is won and lost, and what it does for the runner and the passer.
    /// The staged snaps use fixed seeds, so a result here only changes when the simulation does.
    /// </summary>
    public class BlockingTests
    {
        const double Dt = 1.0 / 60;
        static readonly string[] Calls = DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").Select(c => c.Id).ToArray();
        static readonly string[] Runs = { "counter", "dive", "toss", "zone", "power", "draw" };

        static Match Drill(uint seed, bool run, double line = 0, double front = 0)
        {
            var h = League.Build((int)(seed % 10), seed); var a = League.Build((int)((seed + 3) % 10), seed + 5);
            if (line > 0) for (int i = 0; i < 3; i++) foreach (var k in new[] { Rating.PBK, Rating.RBK, Rating.STR }) h.Offense[i].Athlete.Ratings.Set(k, line);
            if (front > 0) for (int i = 0; i < 4; i++) foreach (var k in new[] { Rating.PRS, Rating.BSH, Rating.STR }) a.Defense[i].Athlete.Ratings.Set(k, front);
            return new Match(h, a, seed, new DrillMode { Kind = run ? DrillKind.Run : DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
        }

        /// <summary>Plays one snap; each(m) runs after every live tick. auto = the CPU plays the human's side too.</summary>
        static void Snap(Match m, string play, string call, bool auto, Action each)
        {
            for (int i = 0; i < 60 * 60 && m.Phase != Phase.PlayCall; i++) { m.Tick(new MatchInput { Auto = auto }, Dt); m.Events.Clear(); }
            if (m.NeedOffenseCall) m.ChooseOffense(play);
            m.ChooseDefense(call);
            bool live = false;
            for (int i = 0; i < 60 * 40; i++)
            {
                m.Tick(new MatchInput { Snap = m.Phase == Phase.PreSnap, Auto = auto }, Dt); m.Events.Clear();
                if (m.Phase == Phase.Live) { live = true; each(); }
                else if (live) return;
            }
        }

        static double D(Player a, Player b) => SimMath.Hypot(a.B.X - b.B.X, a.B.Z - b.B.Z);
        static bool Blocked(Player d) => d.Eng != null && d.Eng.BlockOn == d;

        // ================================================================ the math

        [Test]
        public void ABetterStrongerBlockerHoldsLongerAndDrivesFurther()
        {
            foreach (bool run in new[] { false, true })
            {
                double even = BlockMath.Hold(0, run, 0.5), good = BlockMath.Hold(-20, run, 0.5), bad = BlockMath.Hold(20, run, 0.5);
                Assert.Greater(good, even * 1.5); Assert.Less(bad, even / 1.5);
                Assert.Greater(BlockMath.Drive(-20, 0, run, 0), BlockMath.Drive(20, 0, run, 0) + 0.5);
                Assert.Greater(BlockMath.Drive(0, 0, run, 0), BlockMath.Drive(0, 0, run, 1), "the man being blocked gains ground as he wins");
                for (double e = -80; e <= 80; e += 10) for (double r = 0; r <= 1; r += 0.25)
                    Assert.That(BlockMath.Hold(e, run, r), Is.InRange(BlockMath.MinHold, BlockMath.MaxHold));
            }
            Assert.Greater(BlockMath.Edge(80, 80, 95, 70), 0, "strength counts with equal skill");
            Assert.Greater(BlockMath.Edge(90, 80, 80, 80), BlockMath.Edge(80, 80, 90, 80), "skill counts for more than strength");
            Assert.Greater(BlockMath.Drive(0, 0.2, true, 0), BlockMath.Drive(0, 0, true, 0), "so does weight");
        }

        [Test]
        public void PositionAndMomentumDecideABlock()
        {
            Assert.AreEqual(1, BlockMath.PositionRate(1), 1e-9);
            for (double c = -1; c < 0.95; c += 0.05) Assert.GreaterOrEqual(BlockMath.PositionRate(c) + 1e-9, BlockMath.PositionRate(c + 0.05), "worse placed is never better");
            Assert.Greater(BlockMath.PositionRate(-0.5), 4);
            Assert.AreEqual(0, BlockMath.StartWin(1, 0), 1e-9, "square and at rest: an even start");
            Assert.Greater(BlockMath.StartWin(0.2, 0), 0.2, "a block from the side starts half lost");
            Assert.Greater(BlockMath.StartWin(1, 4), 0.15, "a man at full speed runs through part of it");
            Assert.Less(BlockMath.StartWin(-1, 9), 1);
            Assert.That(BlockMath.ArmShare(0), Is.InRange(0.05, 0.2)); Assert.Less(BlockMath.ArmShare(1), 0.5);
        }

        // ================================================================ assignments

        [Test]
        public void EachBlockerTakesHisOwnManAndTheRushersOnTheLineAreTaken()
        {
            foreach (var play in new[] { "slant", "curl", "post", "zone", "toss", "power" })
                foreach (var call in Calls)
                {
                    var m = Drill(7, Playbook.ById(play).Type == PlayType.Run);
                    if (m.NeedOffenseCall) m.ChooseOffense(play);
                    m.ChooseDefense(call);
                    for (int i = 0; i < 600 && m.Phase != Phase.PreSnap; i++) m.Tick(new MatchInput(), Dt);
                    var on = m.Off.Where(o => o.BlockOn != null).Select(o => o.BlockOn).ToList();
                    Assert.AreEqual(on.Count, on.Distinct().Count(), $"{play} v {call}: two men on one");
                    Assert.IsTrue(on.All(d => !d.Offense));
                    if (m.Play.Type == PlayType.Pass)
                    {
                        var up = m.Def.Where(d => d.Job.Type == JobType.Rush && !d.Job.Delay && d.B.Z < m.Los + 1.8).ToList();
                        Assert.AreEqual(Math.Min(3, up.Count), up.Count(on.Contains), $"{play} v {call}: rushers on the line without a man");
                    }
                    else Assert.GreaterOrEqual(on.Count, 4, $"{play} v {call}: the receivers block too");
                }
        }

        [Test]
        public void ALineSlidesWithTheRun()
        {
            // HB TOSS to the right and to the left: the men the line takes are further to that side
            double At(string play) { var m = Drill(7, true); if (m.NeedOffenseCall) m.ChooseOffense(play); m.ChooseDefense("rush3"); for (int i = 0; i < 600 && m.Phase != Phase.PreSnap; i++) m.Tick(new MatchInput(), Dt); return m.Off.Take(3).Where(o => o.BlockOn != null).Average(o => o.BlockOn.B.X - m.Bx); }
            Assert.Greater(Math.Abs(At("toss") - At(Playbook.Flipped("toss", true))), 0.5);
        }

        /// <summary>Dec 24, on film: the left guard ran across the pocket to the far edge rusher. The lineup plan aimed at whoever had the ball at the end of the last play.</summary>
        [Test]
        public void TheLineupPlanDoesNotDependOnTheLastPlay()
        {
            int crossed = 0, n = 0;
            for (uint s = 1; s <= 12; s++)
            {
                var m = Drill(s, false);
                foreach (var before in new[] { "verts", "screen", "curl" })
                {
                    Snap(m, before, "zone", true, () => { });
                    int k = 0; Snap(m, "curl", "cover1", true, () =>
                    {
                        if (k++ > 0) return;
                        n++;
                        var men = m.Off.Take(3).OrderBy(e => e.B.X).Select(e => e.BlockOn).ToArray();
                        for (int i = 0; i < 3; i++) if (men[i] == null || i > 0 && men[i].B.X < men[i - 1].B.X) { crossed++; break; }
                    });
                }
            }
            Assert.GreaterOrEqual(n, 30);
            Assert.AreEqual(0, crossed, "each lineman has the rusher on his side");
        }

        [Test]
        public void AManWhoShedsHisBlockGetsPastTheBlocker()
        {
            int sheds = 0, past = 0;
            for (uint s = 1; s <= 24; s++)
            {
                var m = Drill(s, false);
                var free = new Dictionary<Player, (Player Bl, double T)>(); var with = new Dictionary<Player, Player>();
                Snap(m, "curl", "rush3", false, () =>
                {
                    foreach (var d in m.Def)
                    {
                        if (d.Eng != null) { with[d] = d.Eng; free.Remove(d); continue; }
                        if (with.TryGetValue(d, out var bl)) { with.Remove(d); if (bl.BeatenBy == d) free[d] = (bl, m.PlayT); }
                        if (!free.TryGetValue(d, out var f) || m.PlayT - f.T < 0.7) continue;
                        free.Remove(d); sheds++;
                        if (D(d, m.QB) < D(f.Bl, m.QB)) past++;
                    }
                });
            }
            TestContext.WriteLine($"past his blocker 0.7 s after shedding him: {past} of {sheds}");
            Assert.Greater(sheds, 15); Assert.Greater(past, sheds * 0.7);
        }

        [Test]
        public void ThreeLinemenPickUpThreeRushers()
        {
            // before Phase 2 the third man came free every time and was on the passer 1.4 s after the snap
            int snaps = 0, free = 0;
            for (uint sd = 1; sd <= 12; sd++)
            {
                var m = Drill(sd * 37, false);
                foreach (var call in new[] { "cover1", "rush3" })
                {
                    bool got = false; var seen = new HashSet<Player>();
                    Snap(m, "post", call, false, () =>
                    {
                        foreach (var d in m.Def) { if (Blocked(d)) seen.Add(d); else if (m.PlayT < 2 && d.Job.Type == JobType.Rush && !seen.Contains(d) && D(d, m.QB) < 2) got = true; }
                    });
                    snaps++; if (got) free++;
                }
            }
            Assert.LessOrEqual(free, snaps / 6, $"a rusher nobody touched was on the passer inside 2 s on {free} of {snaps}");
        }

        // ================================================================ the blocks

        [Test]
        public void BlocksStartInTheWayStayThereAndEnd()
        {
            double longest = 0; int starts = 0, ticks = 0, between = 0, relock = 0, sheds = 0; double jump = 0;
            for (uint sd = 1; sd <= 10; sd++)
                foreach (bool run in new[] { true, false })
                {
                    var m = Drill(sd * 53, run); int k = (int)sd;
                    for (int s = 0; s < 6; s++)
                    {
                        var since = new Dictionary<Player, double>(); var off = new Dictionary<(Player, Player), double>(); var was = new Dictionary<Player, Player>();
                        var pos = new Dictionary<Player, (double x, double z)>();
                        Snap(m, run ? Runs[k++ % 6] : "curl", Calls[(k * 5 + s) % Calls.Length], true, () =>
                        {
                            foreach (var p in m.All)
                            {
                                if (pos.TryGetValue(p, out var q) && p.Eng != null) jump = Math.Max(jump, SimMath.Hypot(p.B.X - q.x, p.B.Z - q.z) - p.B.Speed * Dt);
                                pos[p] = (p.B.X, p.B.Z);
                            }
                            foreach (var d in m.Def)
                            {
                                was.TryGetValue(d, out var bl);
                                if (Blocked(d))
                                {
                                    Assert.AreSame(d, d.Eng.Eng); Assert.IsTrue(d.Eng.Offense);
                                    if (bl == null)
                                    {
                                        starts++; since[d] = m.PlayT;
                                        if (off.TryGetValue((d, d.Eng), out var t) && m.PlayT - t < Match.NoRelock - 0.05) relock++;
                                    }
                                    longest = Math.Max(longest, m.PlayT - since[d]);
                                    var h = m.Ball.Holder;
                                    if (h == m.QB && !run)
                                    {
                                        double ax = h.B.X - d.B.X, az = h.B.Z - d.B.Z, bx = d.Eng.B.X - d.B.X, bz = d.Eng.B.Z - d.B.Z;
                                        ticks++; if (ax * bx + az * bz > 0.6 * SimMath.Hypot(ax, az) * SimMath.Hypot(bx, bz)) between++;
                                    }
                                }
                                else if (bl != null) { off[(d, bl)] = m.PlayT; sheds++; }
                                was[d] = Blocked(d) ? d.Eng : null;
                            }
                        });
                    }
                }
            Assert.Greater(starts, 200); Assert.Greater(sheds, 80, "blocks end while the play goes on");
            Assert.Less(longest, BlockMath.MaxHold + 0.1, "nobody is locked up for good");
            Assert.AreEqual(0, relock, "a beaten blocker grabbed the same man again");
            Assert.Greater(between / (double)ticks, 0.85, "pass blockers are between their man and the passer");
            Assert.Less(jump, 0.08, "no snapping into or out of a block");
        }

        [Test]
        public void TheLineDecidesHowLongThePassersPocketLasts()
        {
            double Median(double line, double front)
            {
                var t = new List<double>();
                for (uint sd = 1; sd <= 10; sd++)
                {
                    var m = Drill(sd * 37, false, line, front);
                    foreach (var call in new[] { "cover1", "rush3", "cover1" })
                    {
                        double at = -1;
                        Snap(m, "post", call, false, () => { if (at < 0 && (m.PlayT > 7 || m.Def.Any(d => !d.B.Down && d.Eng == null && D(d, m.QB) < 2))) at = m.PlayT; if (at < 0) t.Add(0); });
                        t.RemoveAll(x => x == 0); t.Add(at < 0 ? 0.01 : at);
                    }
                }
                t.Sort(); return t[t.Count / 2];
            }
            double weak = Median(65, 92), even = Median(80, 80), strong = Median(92, 65);
            TestContext.WriteLine($"three rushers, seconds until a free man is on a passer who holds it: weak line {weak:0.00}, even {even:0.00}, strong {strong:0.00}");
            Assert.Greater(even, weak + 0.3); Assert.Greater(strong, even + 0.5);
            Assert.Greater(weak, 1.5, "even a weak line gives him a moment"); Assert.Less(even, 4.5, "and no line holds all day");
        }

        [Test]
        public void ABetterLineOpensMoreRoomForTheBack()
        {
            (double before, double stuffed) Go(double line, double front)
            {
                double sum = 0; int n = 0, st = 0;
                System.Threading.Tasks.Parallel.For(0, 16, g =>
                {
                    var m = Drill((uint)(1000 + g * 37), true, line, front); int k = g;
                    for (int s = 0; s < 15; s++)
                    {
                        double far = -99; bool hit = false;
                        m.OnTackleTry = _ => hit = true;
                        Snap(m, Runs[k++ % 6], Calls[(k * 7 + s) % Calls.Length], true, () => { if (!hit && m.Handed && m.Ball.Holder != null) far = m.Ball.Holder.B.Z - m.Los; });
                        lock (Runs) { sum += SimMath.Clamp(far, -6, 20); n++; if (far < 0.5) st++; }
                    }
                });
                return (sum / n, st / (double)n);
            }
            var weak = Go(65, 92); var strong = Go(92, 65);
            TestContext.WriteLine($"yards before anyone tries a tackle: weak line {weak.before:0.00} ({weak.stuffed:P0} hit at or behind the line), strong {strong.before:0.00} ({strong.stuffed:P0})");
            Assert.Greater(strong.before, weak.before + 0.7); Assert.Less(strong.stuffed, weak.stuffed);
        }

        // ================================================================ the person playing

        [Test]
        public void SwitchingToABlockedDefenderKeepsHisBlockAndFightingItFreesHim()
        {
            double Held(bool fight)
            {
                double total = 0;
                for (uint sd = 1; sd <= 8; sd++)
                {
                    var m = new Match(League.Build(1, sd), League.Build(6, sd + 5), sd, new DrillMode { Kind = DrillKind.Tackle, Reps = DrillMode.NoLimit }, human: 0);
                    bool switched = false; Player man = null; double from = 0, held = 0;
                    for (int i = 0; i < 60 * 60 && held == 0; i++)
                    {
                        if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense("zone"); m.ChooseDefense("rush3"); }
                        var inp = new MatchInput { Snap = m.Phase == Phase.PreSnap };
                        if (m.Phase == Phase.Live)
                        {
                            if (man == null)
                            {
                                man = m.Def.FirstOrDefault(d => Blocked(d) && d != m.Ctrl);
                                if (man != null) { inp.Select = man.Slot + 1; from = m.PlayT; }
                            }
                            else if (!switched) { Assert.AreSame(man, m.Ctrl, "the tap picked him"); switched = true; }
                            else if (man.Eng == null || m.PlayT < from) held = Math.Max(0.02, m.PlayT - from);
                            if (switched && fight) { inp.MoveX = man.B.X > m.Bx ? 1 : -1; }
                        }
                        else if (switched) held = 1.5;
                        m.Tick(inp, Dt); m.Events.Clear();
                    }
                    total += held;
                }
                return total / 8;
            }
            double still = Held(false), fighting = Held(true);
            TestContext.WriteLine($"on the block for {still:0.00}s with the stick at rest, {fighting:0.00}s fighting it");
            Assert.Less(fighting, still);
        }

        [Test]
        public void TheSameSeedPlaysTheSameGameWithBlocksAndSwitching()
        {
            ulong Go()
            {
                var m = new Match(League.Build(2, 5), League.Build(4, 9), 77, human: 0); ulong h = 0;
                for (int i = 0; i < 60 * 60 * 3 && m.Phase != Phase.Final; i++)
                {
                    m.Tick(new MatchInput { Snap = i % 90 == 0, Switch = i % 47 == 0, MoveX = Math.Sin(i * 0.01), MoveZ = Math.Cos(i * 0.013), Action = i % 61 == 0 }, Dt);
                    m.Events.Clear(); if (i % 60 == 0) h = h * 31 + m.StateHash();
                }
                return h;
            }
            Assert.AreEqual(Go(), Go());
        }
    }
}
