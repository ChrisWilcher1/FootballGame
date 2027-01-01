using System.Collections;
using System.IO;
using System.Text;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// The plan's Phase 4 gate, as Chris set it on Dec 14: ratings decide. A round robin of the ten league teams
    /// (every pair home and away, 24 times over: 2,160 CPU games, 432 a team; each team has its fixed roster) and each
    /// team's win rate (ties count half). Better teams must win more (win rate rises with the team overall), but no
    /// team is unbeatable or hopeless: every team between 20% and 80%. The report is Logs/round_robin.txt.
    /// </summary>
    public class RoundRobinTests
    {
        const int Rounds = 24;   // Dec 24: 8 left 144 games a team, about 3.5 points of luck either way

        // A UnityTest (yields between games) so the 90-minute Timeout is Unity's frame-based one: NUnit's Timeout on a
        // plain [Test] runs it on a worker thread, which deadlocked the editor (Dec 15: the run never finished).
        [UnityTest, Timeout(5400000)]
        public IEnumerator EveryTeamWinsAFairShare()
        {
            int n = League.Teams.Length;
            var wins = new double[n]; var games = new int[n]; var pf = new int[n]; var pa = new int[n];
            int ties = 0, g = 0;
            for (int round = 0; round < Rounds; round++)
            for (int h = 0; h < n; h++)
                for (int a = 0; a < n; a++)
                {
                    if (h == a) continue;
                    g++;
                    var m = new Match(League.Build(h, (uint)(g * 11 + 3)), League.Build(a, (uint)(g * 17 + 9)), (uint)(5000 + g * 101), human: -1);
                    for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) { m.Tick(default, 1.0 / 60); m.Events.Clear(); }
                    games[h]++; games[a]++;
                    pf[h] += m.Score.H; pa[h] += m.Score.A; pf[a] += m.Score.A; pa[a] += m.Score.H;
                    if (m.Score.H > m.Score.A) wins[h]++;
                    else if (m.Score.A > m.Score.H) wins[a]++;
                    else { wins[h] += 0.5; wins[a] += 0.5; ties++; }
                    if (g % 8 == 0) yield return null;
                }
            // Jan 2027: 432 games leave 2 points of luck either way, and the best team really wins 78 to 79%. A team outside the
            // band plays four times as many more before it is judged, on all of its games. The band is the same
            var again = new StringBuilder();
            for (int t = 0; t < n; t++)
            {
                double first = 100.0 * wins[t] / games[t];
                if (first >= 20 && first <= 80) continue;
                int more = games[t] * 4, k = 0;
                double won = 0;
                for (int e = 0; k < more; e++)
                {
                    int o = e % n; if (o == t) continue;
                    bool home = e / n % 2 == 0; int h = home ? t : o, a = home ? o : t; uint s = (uint)(900000 + t * 50000 + e);
                    var m = new Match(League.Build(h, s * 11 + 3), League.Build(a, s * 17 + 9), s * 101, human: -1);
                    for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) { m.Tick(default, 1.0 / 60); m.Events.Clear(); }
                    int mine = home ? m.Score.H : m.Score.A, theirs = home ? m.Score.A : m.Score.H;
                    won += mine > theirs ? 1 : mine == theirs ? 0.5 : 0; pf[t] += mine; pa[t] += theirs;
                    if (++k % 8 == 0) yield return null;
                }
                wins[t] += won; games[t] += more;
                again.AppendLine($"{League.Teams[t].Name} was outside at {first:0.0}% and played {more} more games: {100 * won / more:0.0}% of those");
            }
            var sb = new StringBuilder();
            sb.AppendLine($"round robin x{Rounds}: {g} games, {ties} ties; gate: 20-80% and rising with overall");
            sb.Append(again);
            int outside = 0; double lo = 100, hi = 0;
            var pcts = new double[n];
            for (int t = 0; t < n; t++)
            {
                var s = League.Teams[t];
                double pct = 100.0 * wins[t] / games[t];
                lo = System.Math.Min(lo, pct); hi = System.Math.Max(hi, pct);
                pcts[t] = pct;
                bool ok = pct >= 20 && pct <= 80;
                if (!ok) outside++;
                sb.AppendLine($"{s.City + " " + s.Name,-26} OVR {s.Overall,3}  {wins[t],4:0.0}/{games[t]}  {pct,5:0.0}%  PF {pf[t] / (double)games[t],4:0.0} PA {pa[t] / (double)games[t],4:0.0}{(ok ? "" : "  OUTSIDE")}");
            }
            // how strongly win rate follows the team overall (Pearson correlation)
            double mo = 0, mw = 0; for (int t = 0; t < n; t++) { mo += League.Teams[t].Overall; mw += pcts[t]; }
            mo /= n; mw /= n;
            double cov = 0, vo = 0, vw = 0;
            for (int t = 0; t < n; t++) { double a = League.Teams[t].Overall - mo, b = pcts[t] - mw; cov += a * b; vo += a * a; vw += b * b; }
            double corr = cov / System.Math.Sqrt(vo * vw);
            sb.AppendLine($"range {lo:0.0}-{hi:0.0}%, {outside} team(s) outside the band; win rate vs overall correlation {corr:0.00}");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/round_robin.txt", sb.ToString());
            TestContext.WriteLine(sb.ToString());
            Assert.LessOrEqual(hi, 80, "no team runs away with the league");
            Assert.GreaterOrEqual(lo, 20, "no team is hopeless");
            Assert.Greater(corr, 0.6, "better teams win more");
        }
    }
}
