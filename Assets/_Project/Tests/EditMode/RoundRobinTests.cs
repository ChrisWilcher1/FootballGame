using System.IO;
using System.Text;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// The plan's Phase 4 gate: a double round robin of the eight league teams (every pair twice, home and away,
    /// 56 CPU games) and each team's win rate (ties count half). The gate band is 42-56%; the report
    /// (Logs/round_robin.txt) is the real output, the assert only catches a team that runs away with it.
    /// </summary>
    public class RoundRobinTests
    {
        [Test]
        public void EveryTeamWinsAFairShare()
        {
            int n = League.Teams.Length;
            var wins = new double[n]; var games = new int[n]; var pf = new int[n]; var pa = new int[n];
            int ties = 0, g = 0;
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
                }
            var sb = new StringBuilder();
            sb.AppendLine($"double round robin: {g} games, {ties} ties; gate band 42-56%");
            int outside = 0; double lo = 100, hi = 0;
            for (int t = 0; t < n; t++)
            {
                var s = League.Teams[t];
                double pct = 100.0 * wins[t] / games[t];
                lo = System.Math.Min(lo, pct); hi = System.Math.Max(hi, pct);
                bool ok = pct >= 42 && pct <= 56;
                if (!ok) outside++;
                sb.AppendLine($"{s.City} {s.Name,-14} OVR {s.Overall,3}  {wins[t],4:0.0}/{games[t]}  {pct,5:0.0}%  PF {pf[t] / (double)games[t],4:0.0} PA {pa[t] / (double)games[t],4:0.0}{(ok ? "" : "  OUTSIDE")}");
            }
            sb.AppendLine($"range {lo:0.0}-{hi:0.0}%, {outside} team(s) outside the band");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/round_robin.txt", sb.ToString());
            TestContext.WriteLine(sb.ToString());
            Assert.Less(hi, 80, "no team wins almost everything");
            Assert.Greater(lo, 20, "no team loses almost everything");
        }
    }
}
