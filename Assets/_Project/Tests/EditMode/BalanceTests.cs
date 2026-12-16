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
            var sep = new Match.SepStats();
            int runs = 0, runs20 = 0, runs40 = 0, scr = 0, scrGain = 0; double runYds = 0;
            for (int g = 0; g < games; g++)
            {
                int hi = g % League.Teams.Length, ai = (g * 3 + 1) % League.Teams.Length;
                if (ai == hi) ai = (ai + 1) % League.Teams.Length;
                var m = new Match(League.Build(hi, (uint)(g * 7 + 1)), League.Build(ai, (uint)(g * 13 + 5)), (uint)(1000 + g * 77), human: -1);
                double curMax = -99; bool curRun = false, curScr = false, curHad = false;
                for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++)
                {
                    bool wasLive = m.Phase == Phase.Live;
                    m.Tick(default, 1.0 / 60);
                    if (m.Phase == Phase.Live)
                    {
                        var h = m.Ball.Holder;
                        if (h != null && h.Offense && (h != m.QB || m.Scramble)) { double gn = h.B.Z - m.Los; if (gn > curMax) curMax = gn; curRun = curRun || m.Play.Type == PlayType.Run || m.Scramble && h == m.QB; curScr = curScr || m.Scramble; curHad = true; }
                    }
                    else if (wasLive)
                    {
                        if (curHad && curRun)
                        {
                            runs++; runYds += curMax;
                            if (curMax >= 20) runs20++;
                            if (curMax >= 40) runs40++;
                            if (curScr) { scr++; scrGain += (int)curMax; }
                        }
                        curMax = -99; curRun = false; curScr = false; curHad = false;
                    }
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
                sep.Throws += m.Sep.Throws; sep.Arrivals += m.Sep.Arrivals; sep.OpenAtThrow += m.Sep.OpenAtThrow; sep.OpenAtArrival += m.Sep.OpenAtArrival;
                sep.WideOpen += m.Sep.WideOpen; sep.SumThrow += m.Sep.SumThrow; sep.SumArrival += m.Sep.SumArrival;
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
            sb.AppendLine(sep.ToString());
            sb.AppendLine($"tackles missed: broken {Get("Toast:BROKEN TACKLE")}  juked {Get("Toast:JUKED!")}  spun {Get("Toast:SPUN AWAY!")}  stiff arm {Get("Toast:STIFF ARM!")}  per game {(Get("Toast:BROKEN TACKLE") + Get("Toast:JUKED!") + Get("Toast:SPUN AWAY!") + Get("Toast:STIFF ARM!")) / (float)games:0.0}");
            sb.AppendLine($"runs {runs}  avg {(runs > 0 ? runYds / runs : 0):0.0} yd  20+ yd {runs20}  40+ yd {runs40}  scrambles {scr} avg {(scr > 0 ? scrGain / (float)scr : 0):0.0}");
            int fumbles = Get("Turnover:FUMBLE!") + Get("Turnover:STRIP SACK!") + Get("Turnover:STRIPPED!") + Get("Toast:FUMBLE... HE FELL ON IT");
            int lost = Get("Turnover:DEFENSE RECOVERS!");
            sb.AppendLine($"fumbles {fumbles} ({fumbles / (float)games:0.00}/game)  lost {lost} ({lost / (float)games:0.00}/game)  strip sacks {Get("Turnover:STRIP SACK!")}");
            sb.AppendLine($"wraps broken free {Get("Toast:BROKE FREE!")}  gang tackles {Get("Toast:GANG TACKLE")}  QB slides {Get("Toast:QB SLIDES") + Get("Toast:LATE SLIDE!")} (late {Get("Toast:LATE SLIDE!")})");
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
            Assert.That(fumbles / (float)games, Is.InRange(0.2f, 1.8f), "fumbles happen, but not every drive");
        }
    }
}
