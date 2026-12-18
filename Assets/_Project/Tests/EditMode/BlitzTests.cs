using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 18 (Chris: "when I'm looking at the blitzes, it looks like they're all trying to blitz right in the middle"):
    /// the blitz calls send their rushers through different lanes. Each call is played on autopilot for a few dozen
    /// snaps, and the test checks where every blitzer actually crosses the line and how often each call gets home.
    /// Writes Logs/blitz_report.txt.
    /// </summary>
    public class BlitzTests
    {
        const double Dt = 1.0 / 60;
        static readonly string[] Passes = { "slant", "curl", "mesh", "post", "verts", "spacing", "smash7" };

        public sealed class CallReport
        {
            public string Id;
            public int Snaps, Sacks, Pressures;
            public readonly Dictionary<DefRole, List<double>> CrossX = new Dictionary<DefRole, List<double>>();   // x from the ball where he crossed the line
        }

        static int Sacked(Match m) { int n = 0; foreach (var kv in m.Stats.All) n += kv.Value.Sacked; return n; }

        public static CallReport Run(string callId, uint seed, int snaps)
        {
            var m = new Match(League.Build(1, seed), League.Build(6, seed + 5), seed, human: 0);
            var rep = new CallReport { Id = callId };
            int pi = 0;
            var crossed = new HashSet<int>();
            bool pressured = false; int sacks0 = 0;
            bool live = false;
            for (int i = 0; i < 60 * 60 * 40 && rep.Snaps < snaps && m.Phase != Phase.Final; i++)
            {
                if (m.Phase == Phase.PlayCall)
                {
                    if (m.NeedConvChoice) m.ChooseConversion(false);
                    if (m.NeedOffenseCall) m.ChooseOffense(Passes[pi++ % Passes.Length]);
                    if (m.NeedDefenseCall) m.ChooseDefense(m.DefHuman ? callId : DefenseCalls.Calls[0].Id);
                }
                bool ours = m.DefHuman && m.Kick == KickKind.None && m.Call != null && m.Call.Id == callId;
                m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
                m.Events.Clear();
                if (m.Phase == Phase.Live && ours && !live)
                {
                    live = true; crossed.Clear(); pressured = false; sacks0 = Sacked(m); rep.Snaps++;
                }
                if (live && m.Phase == Phase.Live)
                {
                    for (int r = 0; r < Roles.Count; r++)
                    {
                        var d = m.Def[r];
                        if (!d.Job.Blitz) continue;
                        if (!m.Thrown && m.Ball.Holder == m.QB && Math.Sqrt(Math.Pow(d.B.X - m.QB.B.X, 2) + Math.Pow(d.B.Z - m.QB.B.Z, 2)) < 2.5) pressured = true;
                        if (crossed.Contains(r)) continue;
                        if (d.B.Z <= m.Los)
                        {
                            crossed.Add(r);
                            if (!rep.CrossX.TryGetValue((DefRole)r, out var l)) rep.CrossX[(DefRole)r] = l = new List<double>();
                            // + = toward the X receiver's side at the snap
                            double sg = d.Job.Side == ZoneSide.M ? 0 : Math.Sign(d.LaneX - m.Bx);
                            l.Add(sg == 0 ? Math.Abs(d.B.X - m.Bx) : (d.B.X - m.Bx) * sg);
                        }
                    }
                }
                if (live && m.Phase != Phase.Live)
                {
                    live = false;
                    if (Sacked(m) > sacks0) rep.Sacks++;
                    if (pressured) rep.Pressures++;
                }
            }
            return rep;
        }

        static readonly string[] Blitzes = DefenseCalls.Calls.Where(c => c.Cat == "BLITZ").Select(c => c.Id).ToArray();

        [Test]
        public void BookHasSixBlitzesFromDifferentPlaces()
        {
            Assert.GreaterOrEqual(Blitzes.Length, 6);
            int edges = 0, middle = 0;
            foreach (var id in Blitzes)
            {
                var c = DefenseCalls.ById(id);
                bool edge = false, mid = false;
                foreach (var j in c.Jobs)
                {
                    if (j.Type != JobType.Rush || !j.Blitz) continue;
                    if (j.Lane == RushLane.Edge) edge = true;
                    if (j.Lane == RushLane.Gap && j.Side == ZoneSide.M) mid = true;
                }
                if (edge) edges++;
                if (mid) middle++;
            }
            Assert.GreaterOrEqual(edges, 4, "most blitzes bring someone off the edge");
            Assert.LessOrEqual(middle, 1, "only one blitz goes up the middle");
        }

        [Test]
        public void BlitzersCrossTheLineInTheirLanes()
        {
            var lines = new List<string> { "Blitz lanes (Dec 18): where each blitzer crosses the line, yards outside the ball (median), and how often the call gets home", "" };
            foreach (var id in Blitzes)
            {
                var rep = Run(id, 300u + (uint)Array.IndexOf(Blitzes, id), 30);
                var call = DefenseCalls.ById(id);
                Assert.Greater(rep.Snaps, 5, id + ": the call was played");
                lines.Add($"{call.Name,-14} snaps {rep.Snaps,3}  sacks {rep.Sacks * 100.0 / rep.Snaps,5:0}%  pressure {rep.Pressures * 100.0 / rep.Snaps,5:0}%");
                for (int r = 0; r < Roles.Count; r++)
                {
                    var job = call.Jobs[r];
                    if (job.Type != JobType.Rush || !job.Blitz) continue;
                    Assert.IsTrue(rep.CrossX.TryGetValue((DefRole)r, out var xs) && xs.Count > 0, id + " " + (DefRole)r + " got through the line at least once");
                    xs.Sort();
                    double med = xs[xs.Count / 2];
                    lines.Add($"    {(DefRole)r,-5} {job.Lane,-5} {(job.Delay ? "delay" : ""),-5} crosses {med,5:0.0} yd out  (n={xs.Count})");
                    if (job.Lane == RushLane.Edge) Assert.Greater(med, 3.0, id + " " + (DefRole)r + ": the edge man comes around the corner, not up the middle");
                    else if (job.Lane == RushLane.Gap && job.Side != ZoneSide.M) Assert.That(med, Is.InRange(0.8, 3.6), id + " " + (DefRole)r + ": the gap man hits his gap");
                    else Assert.Less(med, 1.6, id + " " + (DefRole)r + ": the A-gap man comes up the middle");
                }
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines(Path.Combine("Logs", "blitz_report.txt"), lines);
            foreach (var l in lines) Console.WriteLine(l);
        }
    }
}
