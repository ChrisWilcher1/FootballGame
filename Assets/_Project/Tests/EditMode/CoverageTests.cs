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
    /// Phase 2, milestone 4: zone defenders play the receivers in their area, a ball that passes within reach can be touched,
    /// and nobody moves on a throw before he could have seen it. Fixed seeds.
    /// </summary>
    public class CoverageTests
    {
        const double Dt = 1.0 / 60;
        static readonly string[] Calls = DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").Select(c => c.Id).ToArray();
        static readonly string[] Passes = Playbook.Plays.Where(p => p.Type == PlayType.Pass && p.Fake == FakeKind.None && p.Id != "qbdraw" && !p.Screen).Select(p => p.Id).ToArray();

        static Match Drill(uint seed, Action<TeamInfo, TeamInfo> rate = null)
        {
            var h = League.Build((int)(seed % 10), seed); var a = League.Build((int)((seed + 3) % 10), seed + 5);
            rate?.Invoke(h, a);
            return new Match(h, a, seed, new DrillMode { Kind = DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
        }

        static void Snap(Match m, string play, string call, Action<List<MatchEvent>> each)
        {
            for (int i = 0; i < 60 * 60 && m.Phase != Phase.PlayCall; i++) { m.Tick(new MatchInput { Auto = true }, Dt); m.Events.Clear(); }
            if (m.NeedOffenseCall) m.ChooseOffense(play);
            m.ChooseDefense(call);
            bool on = false;
            for (int i = 0; i < 60 * 40; i++)
            {
                m.Tick(new MatchInput { Snap = m.Phase == Phase.PreSnap, Auto = true }, Dt);
                if (m.Phase == Phase.Live) on = true;
                if (on) each(m.Events);
                m.Events.Clear();
                if (on && m.Phase != Phase.Live) return;
            }
        }

        static double D(Player a, Player b) => SimMath.Hypot(a.B.X - b.B.X, a.B.Z - b.B.Z);
        static double Near(Match m, Player r) => m.Def.Where(d => !d.B.Down).Min(d => D(d, r));

        [Test]
        public void ZonesPlayTheReceiversNotTheirSpots()
        {
            // how far the nearest defender is from a wide receiver when the ball is thrown to him against the zone calls
            var gap = new List<double>();
            for (uint s = 1; s <= 40; s++)
            {
                var m = Drill(s);
                foreach (var call in new[] { "zone", "cover2", "rush3", "firezone" })
                {
                    bool seen = false;
                    Snap(m, Passes[(int)(s % (uint)Passes.Length)], call, _ =>
                    {
                        var f = m.Ball.Fl;
                        if (seen || f == null || f.Tgt == null || f.Tgt == m.O(OffRole.RB)) return;
                        seen = true; gap.Add(Near(m, f.Tgt));
                    });
                }
            }
            TestContext.WriteLine($"{gap.Count} throws to a wide receiver against zones: nearest defender {gap.Average():0.0} yd");
            Assert.Greater(gap.Count, 60);
            Assert.Less(gap.Average(), 5, "it was over 6 when the corners ran to a spot 15 yards deep");
            Assert.Greater(gap.Average(), 2, "there is still room between the zones");
        }

        [Test]
        public void SomebodyStaysOverTheTop()
        {
            int n = 0, over = 0;
            for (uint s = 1; s <= 40; s++)
            {
                var m = Drill(s);
                foreach (var play in new[] { "verts", "post" })
                {
                    bool done = false;
                    Snap(m, play, "zone", _ =>
                    {
                        if (done || m.Phase != Phase.Live || m.PlayT < 1.4) return;
                        done = true; n++;
                        double deepest = new[] { OffRole.X, OffRole.Z }.Max(r => m.O(r).B.Z);
                        if (m.Def.Any(d => d.B.Z > deepest)) over++;
                    });
                }
            }
            TestContext.WriteLine($"a defender deeper than the deepest receiver at 1.4 s: {over} of {n}");
            Assert.Greater(n, 60); Assert.Greater(over / (double)n, 0.95);
        }

        [Test]
        public void NobodyRunsFreeBehindTheSafety()
        {
            // Chris's playtest, Dec 25: receivers kept getting behind the safeties. Deep routes against the calls with a deep defender:
            // how often a receiver is past everyone, with nobody within two yards of him, as the ball gets there
            int thrown = 0, free = 0;
            for (uint s = 1; s <= 40; s++)
            {
                var m = Drill(s);
                foreach (var play in new[] { "verts", "post", "flood7", "dagger" })
                {
                    Flight f = null; bool counted = false;
                    Snap(m, play, new[] { "zone", "cover1", "cover2", "rush3", "man" }[(int)(s % 5)], _ =>
                    {
                        if (f == null && m.Ball.Fl != null && m.Ball.Fl.Tgt != null && !m.Ball.Fl.Away) f = m.Ball.Fl;
                        if (f == null || counted || m.Ball.Fl == f) return;
                        counted = true; thrown++;
                        var w = f.Tgt;
                        if (w.B.Z > m.Los + 8 && Near(m, w) > 2 && !m.Def.Any(d => !d.B.Down && d.B.Z > w.B.Z && Math.Abs(d.B.X - w.B.X) < 9)) free++;
                    });
                }
            }
            TestContext.WriteLine($"{thrown} throws on deep plays, {free} to a man running free behind everyone");
            Assert.Greater(thrown, 100); Assert.LessOrEqual(free, thrown * 0.05);
        }

        [Test]
        public void AnOffCornerBacksUpBeforeHeIsRunPast()
        {
            // man coverage with room: 1.5 s into a go route most corners are still level with their man (when they stood still until he was level, 53 of 60 were beaten)
            int n = 0, beaten = 0; double sum = 0;
            for (uint s = 1; s <= 30; s++)
            {
                var m = Drill(s); bool seen = false;
                Snap(m, "verts", "man", _ =>
                {
                    if (seen || m.PlayT < 1.5) return;
                    seen = true;
                    foreach (var d in m.Def)
                        if (d.Job.Type == JobType.Man && (d.Job.On == OffRole.X || d.Job.On == OffRole.Z)) { double over = d.B.Z - m.O(d.Job.On).B.Z; n++; sum += over; if (over < -0.5) beaten++; }
                });
            }
            TestContext.WriteLine($"corner deeper than his man by {sum / n:0.0} yd at 1.5 s, beaten {beaten} of {n}");
            Assert.Greater(n, 40); Assert.Less(beaten, n * 0.45);
        }

        [Test]
        public void PassingIsNeitherAutomaticNorHopeless()
        {
            (double Comp, double Int) Run(double rating)
            {
                int thrown = 0, caught = 0, picked = 0;
                for (uint s = 1; s <= 120; s++)   // Dec 28: 24 games put the gap between weak and strong anywhere from 5 to 13 points by luck
                {
                    var m = Drill(s, (h, a) => { if (rating > 0) foreach (var p in a.Defense) foreach (var r in new[] { Rating.MCV, Rating.ZCV, Rating.RCT, Rating.AWR }) p.Athlete.Ratings.Set(r, rating); });
                    for (int k = 0; k < 24; k++)
                        Snap(m, Passes[(k * 5 + (int)s) % Passes.Length], Calls[(k * 7 + (int)s) % Calls.Length], ev =>
                        {
                            foreach (var e in ev) { if (e.Kind == EvKind.Throw) thrown++; else if (e.Kind == EvKind.Catch) caught++; else if (e.Kind == EvKind.Turnover && e.Text == "PICKED OFF!") picked++; }
                        });
                }
                return (100.0 * caught / thrown, 100.0 * picked / thrown);
            }
            var all = Run(0); var weak = Run(60); var strong = Run(97);
            TestContext.WriteLine($"completed {all.Comp:0.0} % (picked {all.Int:0.0} %); weak coverage {weak.Comp:0.0} ({weak.Int:0.0}), strong {strong.Comp:0.0} ({strong.Int:0.0})");
            Assert.Less(all.Comp, 80); Assert.Greater(all.Comp, 65);
            Assert.Less(all.Int, 6.5);
            Assert.Greater(weak.Comp, strong.Comp + 6, "better coverage gives up fewer completions");
            Assert.Greater(strong.Int, weak.Int, "and picks off more");
        }

        [Test]
        public void ABallInTheLaneNeedsReachAndTime()
        {
            // a linebacker put in the throwing lane at the moment of the throw, far enough off to see it come or right on top of it
            double soonest = 9;
            (int N, int Touch) Run(double share)
            {
                int n = 0, touch = 0;
                for (uint s = 1; s <= 120; s++)
                {
                    var m = Drill(s); Player lb = null; bool set = false, hit = false; Flight f = null;
                    Snap(m, "outs", "cover2", ev =>
                    {
                        if (!set && m.Ball.Fl != null && m.Ball.Fl.Tgt != null)
                        {
                            f = m.Ball.Fl; double len = SimMath.Hypot(f.Ex - f.Sx, f.Ez - f.Sz);
                            set = true;
                            if (len < 12 || f.T < 0.5) { f = null; return; }
                            foreach (var d in m.Def) if (d.Eng == null) { d.B.X = 24; d.B.Z = m.Los - 14; }
                            lb = m.D(DefRole.LB); lb.B.X = SimMath.Lerp(f.Sx, f.Ex, share); lb.B.Z = SimMath.Lerp(f.Sz, f.Ez, share); lb.B.Vx = lb.B.Vz = 0;
                            lb.B.Face = Math.Atan2(f.Sx - lb.B.X, f.Sz - lb.B.Z); n++;
                            f.H = 0;   // on a line
                        }
                        if (f != null && f.t < f.T * 0.9) foreach (var e in ev) if (e.Kind == EvKind.Turnover || e.Kind == EvKind.Big) { hit = true; soonest = Math.Min(soonest, f.t + f.Wind); }
                    });
                    if (f != null && hit) touch++;
                }
                return (n, touch);
            }
            var far = Run(0.75); var near = Run(0.1);
            TestContext.WriteLine($"touched: three quarters of the way {far.Touch} of {far.N}, right in front of the passer {near.Touch} of {near.N}; soonest {soonest:0.00} s after the arm came up");
            Assert.Greater(far.N, 15);
            Assert.Greater(far.Touch / (double)far.N, 0.2, "a man in the lane who saw it coming gets a hand on some");
            Assert.Less(far.Touch / (double)far.N, 0.9, "but not on all");
            Assert.Less(near.Touch, near.N / 5, "right on top of it he rarely has the time");
            Assert.Greater(soonest, 0.25, "and nobody reacts at once");
        }
    }
}
