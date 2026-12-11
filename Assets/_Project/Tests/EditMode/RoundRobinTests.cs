using System.IO;
using System.Text;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// The plan's Phase 4 gate: a round robin of the eight league teams (every pair home and away, eight times over:
    /// 448 CPU games, 112 a team; rosters are rolled fresh each game, as in real play) and each team's win rate (ties
    /// count half). The gate band is 42-56%. Luck alone moves a fair team about 4.7 points (one standard deviation)
    /// at 112 games, so the assert allows 38-62% and the report (Logs/round_robin.txt) flags anything outside the band.
    /// </summary>
    public class RoundRobinTests
    {
        const int Rounds = 8;

        [Test]
        public void EveryTeamWinsAFairShare()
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
                }
            var sb = new StringBuilder();
            sb.AppendLine($"round robin x{Rounds}: {g} games, {ties} ties; gate band 42-56%");
            int outside = 0; double lo = 100, hi = 0;
            for (int t = 0; t < n; t++)
            {
                var s = League.Teams[t];
                double pct = 100.0 * wins[t] / games[t];
                lo = System.Math.Min(lo, pct); hi = System.Math.Max(hi, pct);
                bool ok = pct >= 42 && pct <= 56;
                if (!ok) outside++;
                sb.AppendLine($"{s.City + " " + s.Name,-26} OVR {s.Overall,3}  {wins[t],4:0.0}/{games[t]}  {pct,5:0.0}%  PF {pf[t] / (double)games[t],4:0.0} PA {pa[t] / (double)games[t],4:0.0}{(ok ? "" : "  OUTSIDE")}");
            }
            sb.AppendLine($"range {lo:0.0}-{hi:0.0}%, {outside} team(s) outside the band");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/round_robin.txt", sb.ToString());
            TestContext.WriteLine(sb.ToString());
            Assert.LessOrEqual(hi, 62, "no team runs away with the league");
            Assert.GreaterOrEqual(lo, 38, "no team is hopeless");
        }
    }
}
