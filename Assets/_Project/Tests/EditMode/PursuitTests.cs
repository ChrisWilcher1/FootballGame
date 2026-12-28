using System;
using System.Collections.Generic;
using System.Linq;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Phase 2, milestone 3: pursuit, run support, the pass rush and a passer on the move. Fixed seeds, so a result here only
    /// changes when the simulation does.
    /// </summary>
    public class PursuitTests
    {
        const double Dt = 1.0 / 60;
        static readonly string[] Calls = DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").Select(c => c.Id).ToArray();
        static readonly string[] Runs = { "counter", "dive", "toss", "zone", "power", "draw" };
        static readonly string[] Passes = Playbook.Plays.Where(p => p.Type == PlayType.Pass && p.Fake == FakeKind.None && p.Id != "qbdraw" && !p.Screen).Select(p => p.Id).ToArray();

        static Match Drill(uint seed, bool run, Action<TeamInfo, TeamInfo> rate = null)
        {
            var h = League.Build((int)(seed % 10), seed); var a = League.Build((int)((seed + 3) % 10), seed + 5);
            rate?.Invoke(h, a);
            return new Match(h, a, seed, new DrillMode { Kind = run ? DrillKind.Run : DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
        }

        /// <summary>Plays one snap; each(m) runs after every live tick, live gives the human's input (none = the CPU plays).</summary>
        static void Snap(Match m, string play, string call, Action each, Func<MatchInput> live = null)
        {
            for (int i = 0; i < 60 * 60 && m.Phase != Phase.PlayCall; i++) { m.Tick(new MatchInput { Auto = true }, Dt); m.Events.Clear(); }
            if (m.NeedOffenseCall) m.ChooseOffense(play);
            m.ChooseDefense(call);
            bool on = false;
            for (int i = 0; i < 60 * 40; i++)
            {
                var inp = m.Phase == Phase.Live && live != null ? live() : new MatchInput { Snap = m.Phase == Phase.PreSnap, Auto = live == null };
                m.Tick(inp, Dt);
                if (m.Phase == Phase.Live) { on = true; each(); }
                m.Events.Clear();
                if (on && m.Phase != Phase.Live) return;
            }
        }

        static double D(Player a, Player b) => SimMath.Hypot(a.B.X - b.B.X, a.B.Z - b.B.Z);

        // ================================================================ run support

        [Test]
        public void TheDefenseSharesOutTheRun()
        {
            int ticks = 0, forced = 0, wrongSide = 0;
            for (uint s = 1; s <= 6; s++)
            {
                var m = Drill(s, true);
                foreach (var play in Runs) foreach (var call in new[] { "zone", "cover1", "cover2" })
                    Snap(m, play, call, () =>
                    {
                        var car = m.Ball.Holder;
                        if (!m.Handed || car == null || !car.Offense) return;
                        foreach (var role in new[] { RunRole.Force, RunRole.Cutback, RunRole.Deep }) Assert.LessOrEqual(m.Def.Count(d => d.Role == role), 1, $"one {role} man at most");
                        if (car.B.Z > m.Los) return;
                        double side = Math.Abs(car.B.Vx) > 1 ? Math.Sign(car.B.Vx) : 0;
                        if (side == 0 || !m.Def.Any(d => !d.B.Down && d.Eng == null && d.B.Z > car.B.Z && (d.B.X - car.B.X) * side > 1)) return;
                        ticks++; if (m.Def.Any(d => d.Role == RunRole.Force || d.Role == RunRole.Deep)) forced++;
                        foreach (var d in m.Def) if (d.Role == RunRole.Force && (d.B.X - car.B.X) * side < -3) wrongSide++;
                    });
            }
            Assert.Greater(ticks, 500);
            Assert.Greater(forced / (double)ticks, 0.9, "somebody has the edge or the top while the back is behind the line");
            Assert.Less(wrongSide / (double)ticks, 0.02, "the edge man is outside the back");
        }

        [Test]
        public void RunsAreNeitherStuffedNorFree()
        {
            var g = new List<double>();
            for (uint s = 1; s <= 40; s++)
            {
                var m = Drill(s, true);
                for (int i = 0; i < 12; i++) { Snap(m, Runs[(i + s) % Runs.Length], Calls[(int)((i * 5 + s) % (uint)Calls.Length)], () => { }); g.Add(m.Drill.LastGain); }
            }
            double stuffed = g.Count(x => x <= 0.5) / (double)g.Count, ten = g.Count(x => x >= 10) / (double)g.Count;
            TestContext.WriteLine($"runs {g.Count}: stuffed {stuffed:P1}, 10+ {ten:P1}, avg {g.Average():0.0}");
            Assert.That(stuffed, Is.InRange(0.17, 0.33)); Assert.That(ten, Is.InRange(0.08, 0.19));
        }

        [Test]
        public void ReadingTheRunTakesTimeAndAwareness()
        {
            // when the linebacker stops dropping into his zone, on a power run
            double Starts(double awr)
            {
                double sum = 0; int n = 0;
                for (uint s = 1; s <= 30; s++)
                {
                    var m = Drill(s, true, (h, a) => { foreach (var d in a.Defense) d.Athlete.Ratings.Set(Rating.AWR, awr); });
                    double at = -1; bool dropped = false;
                    Snap(m, "power", "zone", () => { var lb = m.D(DefRole.LB); if (lb.B.Vz > 0.6) dropped = true; if (at < 0 && dropped && lb.B.Vz < 0.2) at = m.PlayT; });
                    if (at > 0) { Assert.Greater(at, 0.15, "nobody knows it's a run at the snap"); sum += at; n++; }
                }
                Assert.Greater(n, 20);
                return sum / n;
            }
            double sharp = Starts(99), slow = Starts(50);
            TestContext.WriteLine($"linebacker stops his drop at {sharp:0.00} s with 99 Awareness, {slow:0.00} s with 50");
            Assert.Greater(slow, sharp + 0.06);
        }

        [Test]
        public void AFarSideDefenderRunsToWhereTheBackWillBe()
        {
            // the corner away from a toss: when the back turns up the field he is still in front of him
            int n = 0, ahead = 0;
            for (uint s = 1; s <= 30; s++)
            {
                var m = Drill(s, true); bool done = false;
                Snap(m, "toss", "zone", () =>
                {
                    var car = m.Ball.Holder;
                    if (done || !m.Handed || car == null || !car.Offense || car.B.Z < m.Los + 4) return;
                    done = true;
                    var far = m.Def.Where(d => d.DRole >= DefRole.CBX && !d.B.Down && d.Eng == null).OrderByDescending(d => Math.Abs(d.B.X - car.B.X)).FirstOrDefault();
                    if (far == null) return;
                    n++; if (far.B.Z > car.B.Z) ahead++;
                });
            }
            TestContext.WriteLine($"far defender still in front {ahead} of {n}");
            Assert.Greater(n, 10); Assert.Greater(ahead / (double)n, 0.75);
        }

        // ================================================================ pass rush

        [Test]
        public void RushersPickTheirMoveFromWhatTheyAreGoodAt()
        {
            Dictionary<RushMove, int> Moves(double str, double agi)
            {
                var seen = Enum.GetValues(typeof(RushMove)).Cast<RushMove>().ToDictionary(x => x, _ => 0);
                for (uint s = 1; s <= 25; s++)
                {
                    var m = Drill(s, false, (h, a) => { for (int i = 0; i < 3; i++) { a.Defense[i].Athlete.Ratings.Set(Rating.STR, str); a.Defense[i].Athlete.Ratings.Set(Rating.AGI, agi); } });
                    foreach (var call in new[] { "cover1", "sfire" })
                    {
                        var had = new HashSet<Player>();
                        Snap(m, "curl", call, () =>
                        {
                            foreach (var d in m.Def.Take(3)) if (d.Eng != null && d.Job.Type == JobType.Rush && !m.Thrown && had.Add(d))   // the three whose ratings were set, not the blitzers
                            {
                                seen[d.Move]++;
                                if (d.Job.Contain) Assert.AreNotEqual(RushMove.Inside, d.Move, "a contain man doesn't give up the edge");
                            }
                        });
                    }
                }
                return seen;
            }
            var strong = Moves(95, 55); var quick = Moves(60, 95);
            TestContext.WriteLine("strong " + string.Join(" ", strong) + "  quick " + string.Join(" ", quick));
            Assert.Greater(strong[RushMove.Power], quick[RushMove.Power] * 2);
            foreach (var k in new[] { RushMove.Outside, RushMove.Inside }) { Assert.Greater(strong[k], 0); Assert.Greater(quick[k], 5); }
        }

        // ================================================================ the passer

        static double ScrambleShare(double spd, out double sacks)
        {
            int n = 0, runs = 0, sacked = 0;
            for (uint s = 1; s <= 50; s++)
            {
                var m = Drill(s, false, (h, a) => h.Offense[(int)OffRole.QB].Athlete.Ratings.Set(Rating.SPD, spd));
                for (int i = 0; i < 12; i++)
                {
                    bool ran = false, threw = false;
                    Snap(m, Passes[(int)((i * 7 + s) % (uint)Passes.Length)], Calls[(int)((i * 5 + s) % (uint)Calls.Length)], () => { ran |= m.Scramble; threw |= m.Thrown; });
                    n++; if (ran) runs++; else if (!threw) sacked++;
                }
            }
            sacks = sacked / (double)n;
            return runs / (double)n;
        }

        [Test]
        public void AFastPasserRunsWhenItIsThereAndASlowOneStaysAPasser()
        {
            double fast = ScrambleShare(88, out double fs), slow = ScrambleShare(62, out double ss);
            TestContext.WriteLine($"scrambles: fast {fast:P1} (sacked {fs:P1}), slow {slow:P1} (sacked {ss:P1})");
            Assert.That(fast, Is.InRange(0.015, 0.09)); Assert.Less(slow, 0.01);
            Assert.Less(fs, ss + 0.04, "his legs don't get him sacked");
        }

        [Test]
        public void BehindALineThatHoldsHeStaysAndThrows()
        {
            // the lane is open whenever nobody gets loose, so a passer who only looked at the lane left on a quarter of these
            int ran = 0, n = 0;
            for (uint s = 1; s <= 40; s++)
            {
                var m = Drill(s, false, (h, a) =>
                {
                    for (int i = 0; i < 3; i++) foreach (var r in new[] { Rating.PBK, Rating.STR }) h.Offense[i].Athlete.Ratings.Set(r, 92);
                    for (int i = 0; i < 4; i++) foreach (var r in new[] { Rating.PRS, Rating.BSH, Rating.STR }) a.Defense[i].Athlete.Ratings.Set(r, 65);
                });
                for (int i = 0; i < 10; i++)
                {
                    bool run = false;
                    Snap(m, Passes[(int)((i * 7 + s) % (uint)Passes.Length)], Calls[(int)((i * 5 + s) % (uint)Calls.Length)], () => run |= m.Scramble);
                    n++; if (run) ran++;
                }
            }
            TestContext.WriteLine($"strong line v weak rush: scrambles {100.0 * ran / n:0.0}% of {n}");
            Assert.Less(ran, n * 0.15);
        }

        /// <summary>Yards a passer of this speed has moved a tenth of a second after a free rusher gets close, and four tenths after.</summary>
        static (double Soon, double Later) MovesUnderPressure(double spd)
        {
            var soon = new List<double>(); var later = new List<double>();
            for (uint s = 1; s <= 40; s++)
            {
                var m = Drill(s, false, (h, a) => { for (int i = 0; i < 3; i++) h.Offense[i].Athlete.Ratings.Set(Rating.PBK, 45); h.Offense[(int)OffRole.QB].Athlete.Ratings.Set(Rating.SPD, spd); });
                foreach (var call in new[] { "cover1", "lbblitz", "sfire" })
                {
                    int k = 0; double x = 0, z = 0;
                    Snap(m, "verts", call, () =>
                    {
                        if (m.Ball.Holder != m.QB || m.PlayT < 1.2 || !m.Def.Any(d => !d.B.Down && d.Eng == null && D(d, m.QB) < 4.2)) return;
                        if (k++ == 0) { x = m.QB.B.X; z = m.QB.B.Z; }
                        double moved = SimMath.Hypot(m.QB.B.X - x, m.QB.B.Z - z);
                        if (k == 6) soon.Add(moved); else if (k == 25) later.Add(moved);
                    });
                }
            }
            TestContext.WriteLine($"speed {spd}: moved {soon.Average():0.00} yd after 0.1 s ({soon.Count}), {later.Average():0.00} yd after 0.4 s ({later.Count})");
            Assert.Greater(later.Count, 10);
            return (soon.Average(), later.Average());
        }

        [Test]
        public void APasserUnderPressureMovesAndNotAtOnce()
        {
            // a passer without legs, because a fast one starts away while the man is still farther off (Match.Early)
            var slow = MovesUnderPressure(58); var fast = MovesUnderPressure(90);
            Assert.Less(slow.Soon, 0.08, "he has to feel it first"); Assert.Greater(slow.Later, 0.35);
            Assert.Greater(fast.Later, slow.Later * 1.2, "legs get him farther from the man");
        }

        [Test]
        public void AQuarterbackWhoAlwaysRunsIsContained()
        {
            // a person who takes the snap and runs wide with a very fast passer, every play
            var g = new List<double>();
            for (uint s = 1; s <= 30; s++)
            {
                var m = Drill(s, false, (h, a) => h.Offense[(int)OffRole.QB].Athlete.Ratings.Set(Rating.SPD, 90));
                foreach (var call in new[] { "zone", "man", "cover1" })
                {
                    double side = s % 2 == 0 ? 1 : -1;
                    Snap(m, "curl", call, () => { }, () => m.PlayT < 0.9 ? new MatchInput() : m.Scramble ? new MatchInput { MoveZ = 1 } : new MatchInput { MoveX = side, MoveZ = 0.7 });
                    g.Add(m.Drill.LastGain);
                }
            }
            TestContext.WriteLine($"always running: avg {g.Average():0.0}, median {g.OrderBy(v => v).ElementAt(g.Count / 2):0.0}");
            Assert.Less(g.Average(), 7);
        }

        [Test]
        public void ASlideEndsTheChase()
        {
            // a person scrambles and slides with the defense closing in: they pull up, and nobody shoves him along the turf
            int slides = 0, close = 0, bent = 0;
            for (uint s = 1; s <= 40; s++)
            {
                var m = Drill(s, false, (h, a) => h.Offense[(int)OffRole.QB].Athlete.Ratings.Set(Rating.SPD, 88));
                foreach (var call in new[] { "zone", "cover1" })
                {
                    double side = s % 2 == 0 ? 1 : -1, x = 0, z = 0, dir = 0; bool seen = false, over = false, turned = false;
                    Snap(m, "curl", call, () =>
                    {
                        var q = m.QB;
                        if (q.SlideT < 0 || q.SlideLate) return;
                        if (!seen) { seen = true; x = q.B.X; z = q.B.Z; dir = Math.Atan2(q.B.Vx, q.B.Vz); return; }
                        double off = Math.Abs((q.B.X - x) * Math.Cos(dir) - (q.B.Z - z) * Math.Sin(dir));
                        if (off > 0.25) turned = true;
                        if (q.SlideT > 0.45 && m.Def.Any(d => !d.B.Down && D(d, q) < 1.5 && d.B.Speed > 4)) over = true;
                    }, () => m.PlayT < 0.9 ? new MatchInput() : m.Scramble && m.QB.B.Z > m.Los + 1 && m.Def.Any(d => !d.B.Down && d.Eng == null && D(d, m.QB) < 4)
                        ? new MatchInput { MoveZ = 1, Slide = true } : new MatchInput { MoveX = side, MoveZ = 0.7 });
                    if (seen) { slides++; if (over) close++; if (turned) bent++; }
                }
            }
            TestContext.WriteLine($"{slides} slides: a defender still running over him {close}, pushed off his line {bent}");
            Assert.Greater(slides, 15); Assert.LessOrEqual(bent, slides / 20); Assert.LessOrEqual(close, slides / 10);
        }

        [Test]
        public void DivingFromBehindGainsGround()
        {
            // Chris's playtest, Dec 25: a dive from behind never got there. A person chases a back who is running flat out, both
            // equally fast, and lays out from three yards back
            int dives = 0, reached = 0, slower = 0;
            for (uint s = 1; s <= 30; s++)
            {
                var h = League.Build((int)(s % 10), s); var a = League.Build((int)((s + 3) % 10), s + 5);
                foreach (var p in h.Defense) p.Athlete.Ratings.Set(Rating.SPD, 82);
                foreach (var p in a.Offense) p.Athlete.Ratings.Set(Rating.SPD, 82);
                var m = new Match(h, a, s, human: 0);
                Player r = null, me = null; bool dived = false, tried = false, done = false; double from = 0, best = 0;
                m.OnTackleTry = t => { if (t.Human && dived) tried = true; };
                for (int i = 0; i < 60 * 60 * 8 && !done; i++)
                {
                    if (m.Phase == Phase.PlayCall) { if (m.NeedConvChoice) m.ChooseConversion(false); if (m.NeedOffenseCall) m.ChooseOffense("dive"); if (m.NeedDefenseCall) m.ChooseDefense("cover1"); }
                    var inp = new MatchInput { Snap = true, Auto = true };
                    if (m.Phase == Phase.Live && m.Kick == KickKind.None && m.DefHuman && !m.OffHuman && m.Los < 60)
                    {
                        if (r == null && m.Handed && m.Ball.Holder != null && m.Ball.Holder.Offense)
                        {
                            r = m.Ball.Holder; me = m.CtrlOf(0);
                            foreach (var p in m.All) if (p != r && p != me) { p.B.X = p.B.X < 0 ? -24 : 24; p.B.Z = m.Los - 14; p.B.Vx = p.B.Vz = 0; p.Eng = null; p.BlockOn = null; }
                            me.Eng = null; me.BlockOn = null; me.B.Down = false;
                            r.B.X = 0; r.B.Z = m.Los + 4; r.B.Vx = 0; r.B.Vz = r.B.Caps.Top; me.B.X = 0; me.B.Z = r.B.Z - 2.9; me.B.Vx = 0; me.B.Vz = r.B.Vz;
                        }
                        if (r != null)
                        {
                            inp = new MatchInput { MoveZ = 1, Turbo = true };
                            if (!dived && D(r, me) <= 3) { inp.Dive = true; dived = true; from = me.B.Speed; dives++; }
                            else if (dived) best = Math.Max(best, me.B.Speed);
                        }
                    }
                    bool live = m.Phase == Phase.Live;
                    m.Tick(inp, Dt); m.Events.Clear();
                    if (r != null && (dived && !me.Lunge || live && m.Phase != Phase.Live)) done = true;
                }
                if (dived) { if (tried) reached++; if (best <= from) slower++; }
            }
            TestContext.WriteLine($"{dives} dives from up to three yards behind: {reached} reached him, {slower} were no faster than running");
            Assert.Greater(dives, 15); Assert.AreEqual(0, slower); Assert.Greater(reached / (double)dives, 0.6);
        }

        [Test]
        public void TheLastManTakesAnAngleThatGetsHimThere()
        {
            // a runner loose down one sideline, the safety in the middle of the field and as fast as he is
            int n = 0, met = 0;
            for (uint s = 1; s <= 20; s++)
            {
                var m = Drill(s, true); bool set = false, there = false; Player r = null, f = null;
                Snap(m, "toss", "cover1", () =>
                {
                    if (!set && m.Handed && m.Ball.Holder != null && m.Ball.Holder.Offense)
                    {
                        set = true; r = m.Ball.Holder; f = m.D(DefRole.S);
                        foreach (var d in m.Def) if (d != f) { d.B.X = 20; d.B.Z = m.Los - 12; d.B.Vx = d.B.Vz = 0; }
                        r.B.X = -17; r.B.Z = m.Los + 2; r.B.Vx = 0; r.B.Vz = r.B.Caps.Top; f.B.X = -2; f.B.Z = m.Los + 17; f.B.Vx = f.B.Vz = 0;
                    }
                    if (set && r != null && f.B.Z > r.B.Z - 0.5 && D(r, f) < 2.5) there = true;
                });
                if (set) { n++; if (there) met++; }
            }
            TestContext.WriteLine($"safety in front of the runner {met} of {n}");
            Assert.Greater(n, 15); Assert.Greater(met / (double)n, 0.7);
        }
    }
}
