using System.Collections.Generic;
using System.IO;
using System.Text;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Plays a batch of CPU-vs-CPU games between league teams and writes a balance report (scoring, completion
    /// rate, sacks, turnovers, plays per game) to Logs/balance_report.txt, so tuning is driven by numbers.
    /// Asserts only wide sanity bands; the report is the real output.
    /// </summary>
    public class BalanceTests
    {
        [Test]
        public void LeagueGames_StayInArcadeBands()
        {
            const int games = 24;
            var tot = new Dictionary<string, int>();
            var tryEv = new Dictionary<string, int>();
            int points = 0, snaps = 0, finals = 0, tds = 0;
            for (int g = 0; g < games; g++)
            {
                int hi = g % League.Teams.Length, ai = (g * 3 + 1) % League.Teams.Length;
                if (ai == hi) ai = (ai + 1) % League.Teams.Length;
                var m = new Match(League.Build(hi, (uint)(g * 7 + 1)), League.Build(ai, (uint)(g * 13 + 5)), (uint)(1000 + g * 77), human: -1);
                for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++)
                {
                    m.Tick(default, 1.0 / 60);
                    foreach (var e in m.Events)
                    {
                        string k = e.Kind + ":" + e.Text;
                        tot[k] = tot.TryGetValue(k, out int n) ? n + 1 : 1;
                        if (m.Conv != FootballGame.Sim.Rules.ConvType.None && e.Kind != EvKind.Hit)
                        {
                            string tk = m.Conv + " " + k;
                            tryEv[tk] = tryEv.TryGetValue(tk, out int tn) ? tn + 1 : 1;
                        }
                    }
                    m.Events.Clear();
                }
                if (m.Phase == Phase.Final) finals++;
                points += m.Score.H + m.Score.A;
            }
            int Get(string k) => tot.TryGetValue(k, out int v) ? v : 0;
            snaps = Get("Snap:HIKE");
            tds = Get("Score:TOUCHDOWN!");
            int caught = Get("Catch:CAUGHT") + Get("Catch:CONTESTED CATCH!");
            int inc = Get("Big:INCOMPLETE") + Get("Big:BROKEN UP") + Get("Big:DROPPED!") + Get("Toast:THROWN AWAY");
            int picks = Get("Turnover:PICKED OFF!");
            int sacks = Get("Big:SACKED!");
            float attempts = caught + inc + picks;
            var sb = new StringBuilder();
            sb.AppendLine($"games {games}, finished {finals}");
            sb.AppendLine($"points/game {points / (float)games:0.0}  TD/game {tds / (float)games:0.00}  snaps/game {snaps / (float)games:0.0}");
            sb.AppendLine($"completion {(attempts > 0 ? caught / attempts * 100 : 0):0.0}%  attempts/game {attempts / games:0.0}");
            sb.AppendLine($"sack rate {(snaps > 0 ? sacks / (float)snaps * 100 : 0):0.0}% of snaps  INT/game {picks / (float)games:0.00}");
            int good = Get("Big:GOOD!"), bad = Get("Big:NO GOOD");
            sb.AppendLine($"tries {good + bad}, good {(good + bad > 0 ? good * 100f / (good + bad) : 0):0.0}%");
            sb.AppendLine("-- events during tries --");
            var tkeys = new List<string>(tryEv.Keys); tkeys.Sort();
            foreach (var k in tkeys) sb.AppendLine($"{k} {tryEv[k]}");
            sb.AppendLine("-- all events --");
            var keys = new List<string>(tot.Keys); keys.Sort();
            foreach (var k in keys) sb.AppendLine($"{k} {tot[k]}");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/balance_report.txt", sb.ToString());
            TestContext.WriteLine(sb.ToString());

            Assert.AreEqual(games, finals, "every game should finish");
            Assert.Greater(points / (float)games, 6f, "games should not be shutouts");
            Assert.Less(sacks / (float)snaps, 0.25f, "sacks should not dominate");
        }
    }
}
