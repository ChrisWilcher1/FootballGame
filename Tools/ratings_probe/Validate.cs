using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

/// <summary>
/// The rating validation (Dec 27): the same staged plays as Probe, but measuring what a coach would: separation, contested
/// catches, how long blocks last, broken tackles, yards after contact. It changes nothing in the match. README.md.
/// </summary>
static partial class Probe
{
    /// <summary>Named averages with their error: every number is counted once a play (or once a throw, block, tackle).</summary>
    sealed class Book
    {
        public readonly Dictionary<string, (double N, double S, double Q)> D = new Dictionary<string, (double, double, double)>();
        public void Obs(string k, double v, double n = 1) { D.TryGetValue(k, out var x); D[k] = (x.N + n, x.S + v, x.Q + v * v); }
        public void Yes(string k, bool v) => Obs(k, v ? 100 : 0);
        public void Add(Book o) { foreach (var q in o.D) { D.TryGetValue(q.Key, out var x); D[q.Key] = (x.N + q.Value.N, x.S + q.Value.S, x.Q + q.Value.Q); } }
        public double Avg(string k) => D.TryGetValue(k, out var x) && x.N > 0 ? x.S / x.N : double.NaN;
        public double Err(string k) => D.TryGetValue(k, out var x) && x.N > 1 ? Math.Sqrt(Math.Max(0, x.Q / x.N - x.S / x.N * (x.S / x.N)) / x.N) : double.NaN;
        public double Count(string k) => D.TryGetValue(k, out var x) ? x.N : 0;
    }

    static bool OnMan(DefCall c) => c.Jobs[(int)DefRole.CBX].Type == JobType.Man;

    /// <summary>
    /// how: "pass" (the CPU passer), "person" (the stand-in passer), "run", or "hold" (the passer keeps the ball, so routes and
    /// blocks are seen to their end). calls: "all", "man", "zone" or ids; plays: "all" or ids.
    /// </summary>
    static Book Watch(string how, string calls, string playIds, int n, Action<TeamInfo, TeamInfo> rate, int games = 40)
    {
        var r = new Book[games]; Parallel.For(0, games, g => r[g] = WatchOne(how, calls, playIds, n / games, g, rate));
        var t = new Book(); foreach (var x in r) t.Add(x); return t;
    }

    static Book WatchOne(string how, string callIds, string playIds, int snaps, int g, Action<TeamInfo, TeamInfo> rate)
    {
        bool run = how == "run", person = how == "person" || how == "high", hold = how == "hold"; var a = new Book();
        uint seed = (uint)(1000 + g * 37); var h = Even(seed); var w = Even(seed + 5); rate(h, w);
        var m = new Match(h, w, seed, new DrillMode { Kind = run ? DrillKind.Run : DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0); Tune(m);
        var plays = playIds != "all" ? playIds.Split('+') : Playbook.Plays.Where(p => (p.Type == PlayType.Run) == run && p.Id != "qbdraw" && p.Id != "fades").Select(p => p.Id).ToArray();
        var normal = DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").ToArray();
        var calls = callIds == "all" ? normal.Take(11).Select(c => c.Id).ToArray() : callIds == "man" ? normal.Where(OnMan).Select(c => c.Id).ToArray() : callIds == "zone" ? normal.Where(c => !OnMan(c)).Select(c => c.Id).ToArray() : callIds.Split('+');
        var rng = new Random((int)seed); int done = 0; bool open = false, turn = false, press = false, sacked = false, threw = false, caught = false;
        double hit = double.NaN, catchZ = 0, arr0 = 0, thr0 = 0, spot = 0; int arrN = 0, broken = 0; string kind = "", to = ""; double nextSep = 1.5;
        var since = new Dictionary<Player, (double T, string By)>();
        m.OnTackleTry = t =>
        {
            if (!open) return; var car = m.Ball.Holder; if (car == null || !car.Offense) return;
            a.Yes("tackle made", t.Made); if (!t.Made) broken++;
            if (double.IsNaN(hit)) hit = car.B.Z;
        };
        m.OnCatchTry = c =>
        {
            if (!open) return; kind = c.Contested ? "contested" : "open"; a.Yes("contested share", c.Contested); a.Obs("ball off target", c.Miss); a.Obs("reach", c.Reach);
        };
        void EndThrow(string what)
        {
            if (!threw) return; threw = false; bool c = what == "catch";
            a.Yes("comp", c); a.Yes("drop", what == "drop"); a.Yes("broken up", what == "pbu"); a.Yes("int", what == "int");
            a.Yes("comp " + spotBand, c); a.Yes("comp " + calm, c); a.Yes("comp " + moving, c); a.Yes("comp to " + to, c);
            if (kind != "") { a.Yes(kind + " catch", c); if (kind == "open") a.Yes("open drop", !c); }
        }
        for (int i = 0; i < 60 * 60 * 90 && done < snaps; i++)
        {
            if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(plays[rng.Next(plays.Length)]); m.ChooseDefense(calls[rng.Next(calls.Length)]); }
            var was = m.Phase; var inp = new MatchInput { Snap = true, Auto = true };
            if (was == Phase.Live && m.Ball.Holder == m.QB && !m.Scramble && (person || hold)) inp = hold ? new MatchInput { MoveZ = m.PlayT < 1 ? -0.6 : 0 } : Person(m);
            if (how == "high" && was == Phase.Live && m.Ball.Fl != null) inp = new MatchInput { Catch = 1 };
            m.Tick(inp, Dt);
            if (m.Phase == Phase.Live && was != Phase.Live)
            {
                open = true; turn = press = sacked = threw = caught = false; hit = double.NaN; broken = 0; since.Clear(); nextSep = 1.5; arr0 = m.Sep.SumArrival; arrN = m.Sep.Arrivals; thr0 = m.Sep.SumThrow;
            }
            if (open && m.Phase == Phase.Live)
            {
                bool gone = run ? m.Ball.Holder != null && m.Ball.Holder.B.Z > m.Los + 5 : m.Thrown || m.Scramble;
                // the blocks: from the first hand on him until he is loose, or until the ball is gone
                foreach (var d in m.Def)
                {
                    bool on = d.Eng != null && d.Eng.Offense, had = since.TryGetValue(d, out var s);
                    if (on && !had && !gone) since[d] = (m.PlayT, d.Eng.Group.ToString());
                    if (!on && had) { EndBlock(d, s, d.BlkWin >= 1); since.Remove(d); }
                }
                if (gone && since.Count > 0) { foreach (var q in since) EndBlock(q.Key, q.Value, false); since.Clear(); }
                // how open the outside receivers are, whoever the ball goes to
                if (!run && !m.Thrown && !m.Scramble && m.PlayT >= nextSep && nextSep < 3.1)
                {
                    foreach (var role in new[] { OffRole.X, OffRole.Z, OffRole.RB })
                    {
                        var e = m.O(role); if (e.B.Down || e.Route.Count == 0 || e.BlockOn != null) continue;
                        double k = Math.Min(10, m.Def.Where(d => !d.B.Down).Min(d => D(d, e))); string who = role == OffRole.RB ? "RB" : "WR";
                        a.Obs($"sep {who} {nextSep:0.0}s", k); if (role != OffRole.RB) a.Obs($"sep {role}", k); if (role != OffRole.RB) a.Yes("WR open by 2+", k >= 2);
                    }
                    nextSep += 0.5;
                }
            }
            foreach (var e in m.Events)
            {
                if (!open) continue;
                if (e.Text == "SACKED!" || e.Text == "STRIP SACK!") sacked = true;
                if (e.Text == "BROKE FREE!") broken++;
                if (e.Kind == EvKind.Throw && m.Ball.Fl != null)
                {
                    var f = m.Ball.Fl; threw = true; kind = ""; double air = SimMath.Hypot(f.Ex - f.Sx, f.Ez - f.Sz);
                    spotBand = air < 8 ? "short (under 8)" : air < 20 ? "medium (8-20)" : "deep (20+)"; calm = f.Pressure > .3 ? "under pressure" : "calm"; moving = m.QB.B.Speed > 2.5 ? "on the move" : "set"; to = f.Tgt.ORole.ToString();
                    a.Obs("sep at throw", m.Sep.SumThrow - thr0); thr0 = m.Sep.SumThrow; a.Obs("time to throw", m.PlayT); a.Obs("air yards", air); a.Yes("deep share", air >= 20); a.Yes("to WR", f.Tgt.ORole != OffRole.RB); a.Yes("to Z", f.Tgt.ORole == OffRole.Z); a.Obs("miss " + spotBand, SimMath.Hypot(f.Ex - f.Ix, f.Ez - f.Iz));
                }
                if (m.Sep.Arrivals > arrN) { a.Obs("sep at catch", m.Sep.SumArrival - arr0); arr0 = m.Sep.SumArrival; arrN = m.Sep.Arrivals; }
                if (e.Kind == EvKind.Catch) { EndThrow("catch"); caught = true; catchZ = m.Ball.Holder != null ? m.Ball.Holder.B.Z : m.Los; }
                if (e.Text == "DROPPED!") EndThrow("drop");
                if (e.Text == "BROKEN UP") EndThrow("pbu");
                if (e.Text == "PICKED OFF!") { EndThrow("int"); turn = true; }
                if (e.Text == "INCOMPLETE" || e.Text == "OUT OF BOUNDS") EndThrow("miss");
                if (e.Text == "DEFENSE RECOVERS!") turn = true;
                if (e.Text == "FUMBLE!" || e.Text == "STRIP SACK!") a.Obs("fumbles", 100, 0);
                if (e.Text == "SCRAMBLE!") a.Obs("scrambles", 100, 0);
            }
            m.Events.Clear();
            if (open && m.Phase == Phase.Live && !m.Thrown && m.Ball.Holder == m.QB && !press) foreach (var d in m.Def) if (!d.B.Down && d.Eng == null && D(d, m.QB) < 2.5) { press = true; break; }
            if (open && m.Phase != Phase.Live)
            {
                foreach (var q in since) EndBlock(q.Key, q.Value, false); since.Clear();
                open = false; bool td = m.LastEnd == End.Touchdown, inc = m.LastEnd == End.Incomplete; done++;
                double gain = turn || inc ? 0 : td ? 100 - m.Los : m.Drill.LastGain, net = gain - (turn ? 45 : 0); spot = m.Los + gain;
                a.Obs("net", net); a.Obs("yards", gain); a.Obs("fumbles", 0); a.Obs("scrambles", 0);
                if (run) { a.Yes("stuffed", gain <= .5); a.Yes("10+", gain >= 10 || td); }
                else { a.Yes("sack", sacked); a.Yes("pressured", press); if (caught && !turn) a.Obs("yards after catch", Math.Max(0, spot - catchZ)); }
                if ((run || caught) && !turn)
                {
                    a.Obs("broken tackles", broken);
                    if (!double.IsNaN(hit)) { a.Obs("yards after contact", spot - hit); if (run) a.Obs("yards before contact", hit - m.Los); }
                }
            }
        }
        foreach (var t in new[] { h, w }) foreach (var q in t.Defense.GroupBy(x => x.Group))
        {
            var s = new StatLine(); foreach (var x in q) s.Add(m.Stats.For(x)); double tries = s.Tkl + s.Miss, all = done; string p = q.Key.ToString();
            if (t == h) continue;   // only the team under test plays defense here
            if (tries > 0) a.Add(One("tackles completed " + p, tries, 100 * s.Tkl, 1e4 * s.Tkl));
            a.Add(One("tackles " + p, all, 100 * s.Tkl, 1e4 * s.Tkl)); a.Add(One("sacks " + p, all, 100 * s.Sack, 1e4 * s.Sack)); a.Add(One("picks " + p, all, 100 * s.DefInt, 1e4 * s.DefInt));
        }
        return a;

        void EndBlock(Player d, (double T, string By) s, bool won)
        {
            double t = m.PlayT - s.T;
            string by = s.By;
            a.Obs($"{by} block seconds", t); a.Yes($"{by} blocks held", !(won && t < 2.5)); if (d.Job.Type == JobType.Rush || run) a.Yes($"{by} beaten in 1.5 s", won && t < 1.5);
        }
    }
    static Book One(string k, double n, double s, double q) { var b = new Book(); b.D[k] = (n, s, q); return b; }
    [ThreadStatic] static string spotBand, calm, moving;

    // ---------------------------------------------------------------- who has what

    static IEnumerable<RosterSpot> Spots(TeamInfo t, string who)
    {
        foreach (var w in who.Split('+'))
        {
            if (Enum.TryParse<OffRole>(w, out var o) && w != "QB" && w != "RB") { yield return t.Offense[(int)o]; continue; }
            if (w == "MLB") { yield return t.Defense[(int)DefRole.LB]; continue; }
            if (w != "LB" && w != "S" && Enum.TryParse<DefRole>(w, out var d) && w != "DL") { yield return t.Defense[(int)d]; continue; }
            foreach (var s in t.Offense.Concat(t.Defense)) if (s.Group.ToString() == w) yield return s;
        }
    }

    /// <summary>"WR.SPD+ACL=90,CB.MCV=60": ratings by position or slot (X, Z, CBX, MLB). "W" stands for weight in hundredths.</summary>
    static void Give(TeamInfo t, string spec, double v = 0)
    {
        foreach (var part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var q = part.Split('=') ; var p = q[0].Split('.'); double x = q.Length > 1 ? double.Parse(q[1]) : v;
            foreach (var s in Spots(t, p[0])) foreach (var k in p[1].Split('+')) if (k == "W") s.Athlete.Weight = x / 100; else s.Athlete.Ratings.Set((Rating)Enum.Parse(typeof(Rating), k), x);
        }
    }

    static void Print(string head, IList<string> cols, IList<Book> b, string keys)
    {
        Console.WriteLine($"## {head}"); Console.WriteLine($"{"",-30}" + string.Concat(cols.Select(c => c.PadLeft(16))));
        foreach (var k in keys == "*" ? b.SelectMany(x => x.D.Keys).Distinct().OrderBy(x => x) : keys.Split(',').AsEnumerable())
            Console.WriteLine($"{k,-30}" + string.Concat(b.Select(x => $"{x.Avg(k):0.00} ±{x.Err(k):0.00}".PadLeft(16))));
        Console.Out.Flush();
    }

    /// <summary>
    /// v:sweep N how calls plays "what" "keys": one rating at 60, 70, 80, 90 and 95 ("line-up|what": with this around it).
    /// v:cases N how calls plays "keys" "name:spec" ...: named line-ups side by side.
    /// v:games N "spec A" "spec B": whole games, computer against computer.
    /// </summary>
    static void Validate(string[] a, int n)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        if (a[0] == "v:sweep")
        {
            var v = new[] { 60.0, 70, 80, 90, 95 }; string bas = a[5].Contains('|') ? a[5].Split('|')[0] : "", what = a[5].Split('|').Last();
            Print($"{a[5]} | {a[2]} plays, {a[3]} coverage, {a[4]}, {n} plays each", v.Select(x => x.ToString()).ToArray(), v.Select(x => Watch(a[2], a[3], a[4], n, (o, d) => { Give(o, bas); Give(d, bas); Give(o, what, x); Give(d, what, x); })).ToArray(), a[6]);
        }
        else if (a[0] == "v:cases")
        {
            var c = a.Skip(6).Select(x => x.Split(':')).ToArray();
            Print($"{a[2]} plays, {a[3]} coverage, {a[4]}, {n} plays each", c.Select(x => x[0]).ToArray(), c.Select(x => Watch(a[2], a[3], a[4], n, (o, d) => { Give(o, x[1]); Give(d, x[1]); })).ToArray(), a[5]);
            foreach (var x in c) Console.WriteLine($"   {x[0]}: {x[1]}");
        }
        else if (a[0] == "v:games") foreach (var pair in a.Skip(2)) { var p = pair.Split('|'); Console.WriteLine(Games(p[0], p[1], n)); Console.Out.Flush(); }
        Console.Error.WriteLine($"{sw.Elapsed.TotalSeconds:F0}s");
    }

    static string Games(string A, string B, int n)
    {
        double win = 0, m1 = 0, m2 = 0; object gate = new object();
        Parallel.For(0, n, g =>
        {
            uint s = (uint)(1000 + g * 37); var a = Even(s); Give(a, A); var b = Even(s + 1); Give(b, B); bool h = g % 2 == 0;
            var m = new Match(h ? a : b, h ? b : a, s, Difficulty.Pro, -1); Tune(m);
            for (int k = 0; k < 400000 && m.Phase != Phase.Final; k++) { m.Tick(default, Dt); m.Events.Clear(); }
            double d = (m.Score.H - m.Score.A) * (h ? 1 : -1); lock (gate) { win += d > 0 ? 1 : d == 0 ? .5 : 0; m1 += d; m2 += d * d; }
        });
        return $"{A} v {(B == "" ? "all 78" : B)} | {n} games | win {100 * win / n:0.0}% ±{50 / Math.Sqrt(n):0.0} | margin {m1 / n:+0.00;-0.00} ±{Math.Sqrt((m2 / n - m1 / n * m1 / n) / n):0.00}";
    }
}
