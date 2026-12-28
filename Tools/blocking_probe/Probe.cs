using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;

/// <summary>What each play in the book does with the computer on both sides, whether its blockers get where the play needs
/// them, and the paths of all fourteen men for drawing. How to run it: README.md.</summary>
static class Probe
{
    const double Dt = 1.0 / 60;
    static readonly string[] Calls = DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").Select(c => c.Id).ToArray();

    sealed class Snap
    {
        public string Play, Call; public double Gain, FirstTry = double.NaN, HoleT = double.NaN, ThrowT = double.NaN, CatchT = double.NaN, HandT = double.NaN;
        public bool Sack, Int, Fumble, Thrown, Comp, Td, Kept, ToBack; public int Lead, FrontAtCatch, Rushers, FreeRush, LeadBlocks, Gives; public string Receiver = "";
    }

    static double D(Player a, Player b) => SimMath.Hypot(a.B.X - b.B.X, a.B.Z - b.B.Z);

    static Match Drill(uint seed, bool pass) =>
        new Match(League.Build((int)(seed % 10), seed), League.Build((int)((seed + 3) % 10), seed + 5), seed, new DrillMode { Kind = pass ? DrillKind.Pass : DrillKind.Run, Reps = DrillMode.NoLimit }, human: 0);

    static List<Snap> Stage(string play, uint seed, int snaps, string only)
    {
        var p = Playbook.ById(play); var m = Drill(seed, p.Type == PlayType.Pass); var all = new List<Snap>(); Snap s = null; int k = (int)seed; Player last = null;
        var led = new HashSet<Player>(); var touched = new HashSet<Player>();
        m.OnTackleTry = _ => { if (s != null && double.IsNaN(s.FirstTry) && m.Ball.Holder != null) s.FirstTry = m.Ball.Holder.B.Z - m.Los; };
        for (int i = 0; i < 60 * 60 * 60 && all.Count < snaps; i++)
        {
            if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(play); m.ChooseDefense(only ?? Calls[k++ % Calls.Length]); }
            var was = m.Phase; m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
            if (m.Phase == Phase.Live && was != Phase.Live) { s = new Snap { Play = play, Call = m.Call.Id, Rushers = m.Def.Count(d => d.Job.Type == JobType.Rush) }; last = m.QB; led.Clear(); touched.Clear(); }
            if (s != null)
                foreach (var e in m.Events)
                {
                    if (e.Text == "SACKED!" || e.Text == "STRIP SACK!") s.Sack = true;
                    if (e.Text == "PICKED OFF!") s.Int = true;
                    if (e.Text == "FUMBLE!" || e.Text == "STRIPPED!" || e.Text == "STRIP SACK!") s.Fumble = true;
                    if (e.Text == "SCRAMBLE!" || e.Text == "KEEPS IT!") s.Kept = true;
                    if (e.Kind == EvKind.Throw) { s.Thrown = true; s.ThrowT = m.PlayT; s.Receiver = m.Target.ORole.ToString(); s.ToBack = m.Target.ORole == OffRole.RB; }
                    if (e.Kind == EvKind.Catch) { s.Comp = true; s.CatchT = m.PlayT; if (m.Ball.Holder != null) { var r = m.Ball.Holder; s.FrontAtCatch = m.Off.Take(3).Count(o => !o.B.Down && o.B.Z > r.B.Z - 1 && D(o, r) < 7); } }
                }
            m.Events.Clear(); if (s == null) continue;
            if (m.Phase == Phase.Live)
            {
                var h = m.Ball.Holder;
                foreach (var d in m.Def) if (d.Eng != null) touched.Add(d);
                if (h != null && h.Offense && h != last) { s.Gives++; if (p.Type == PlayType.Run) s.HandT = m.PlayT; last = h; }
                if (h != null && h.Offense && h != m.QB && double.IsNaN(s.HoleT) && h.B.Z >= m.Los)
                {
                    s.HoleT = m.PlayT;
                    s.Lead = m.Off.Count(o => o != h && !o.B.Down && Math.Abs(o.B.X - h.B.X) < 5 && o.B.Z > h.B.Z - 0.5 && o.B.Z < h.B.Z + 9);
                }
                if (h != null && h.Offense && h != m.QB && (p.Type == PlayType.Run || s.Comp))
                    foreach (var d in m.Def) if (d.Eng != null && d.Eng.BlockOn == d && D(d, h) < 7 && d.B.Z > h.B.Z - 0.5) led.Add(d);
                if (!s.Thrown && h == m.QB) foreach (var d in m.Def) if (d.Job.Type == JobType.Rush && !touched.Contains(d) && D(d, h) < 2.3) s.FreeRush = 1;
            }
            else if (was == Phase.Live)
            {
                s.LeadBlocks = led.Count; s.Td = m.LastEnd == End.Touchdown;
                s.Gain = s.Int || m.LastEnd == End.Incomplete ? 0 : s.Td ? 100 - m.Los : m.Drill.LastGain; all.Add(s); s = null;
            }
        }
        return all;
    }

    static double Avg(IEnumerable<double> v) { var q = v.Where(x => !double.IsNaN(x)).ToList(); return q.Count == 0 ? double.NaN : q.Average(); }
    static double Pct(List<Snap> l, Func<Snap, bool> f) => l.Count == 0 ? 0 : 100.0 * l.Count(f) / l.Count;

    static string Line(string name, List<Snap> s, bool pass)
    {
        var g = s.Select(x => x.Gain).OrderBy(x => x).ToList(); var t = s.Where(x => x.Thrown).ToList();
        var o = $"{name,-24} n {s.Count,5} | yds {s.Average(x => x.Gain),5:0.00} | median {g[g.Count / 2],5:0.0} | <=0 {Pct(s, x => x.Gain <= 0.5),4:0}% | 10+ {Pct(s, x => x.Gain >= 10),4:0.0}% | 25+ {Pct(s, x => x.Gain >= 25),4:0.0}% | loss 4+ {Pct(s, x => x.Gain <= -4),4:0.0}% | fum {Pct(s, x => x.Fumble),3:0.0}%";
        o += pass ? $" | comp {Pct(t, x => x.Comp),3:0}% int {Pct(t, x => x.Int):0.0}% sack {Pct(s, x => x.Sack):0.0}% keeps {Pct(s, x => x.Kept):0.0}% | throw {Avg(t.Select(x => x.ThrowT)):0.00}s catch {Avg(t.Select(x => x.CatchT)):0.00}s | to back {Pct(t, x => x.ToBack):0}% | never-blocked rusher on him {Pct(s, x => x.FreeRush > 0):0.0}%"
                  : $" | last handoff {Avg(s.Select(x => x.HandT)):0.00}s, at the line {Avg(s.Select(x => x.HoleT)):0.00}s | first try at {Avg(s.Select(x => x.FirstTry)):0.0} yd | blockers in front at the line {Avg(s.Where(x => !double.IsNaN(x.HoleT)).Select(x => (double)x.Lead)):0.00}";
        var back = s.Where(x => x.ToBack && x.Comp).ToList();
        if (pass && back.Count > 20) o += $" | back's catches: {Avg(back.Select(x => (double)x.FrontAtCatch)):0.00} linemen in front, {Avg(back.Select(x => (double)x.LeadBlocks)):0.00} blocks near him after, {back.Average(x => x.Gain):0.0} yd";
        return o + $" | men blocked near the runner {Avg(s.Where(x => !pass || x.Comp).Select(x => (double)x.LeadBlocks)):0.00}";
    }

    static List<Snap> Many(string play, int n, string call = null)
    {
        int games = Math.Max(8, n / 60); var r = new List<Snap>[games];
        Parallel.For(0, games, g => r[g] = Stage(play, (uint)(3000 + g * 41), n / games, call));
        return r.SelectMany(x => x).ToList();
    }

    /// <summary>One snap as JSON: every man's spot ten times a second.</summary>
    static string Film(string play, string call, uint seed)
    {
        var m = Drill(seed, Playbook.ById(play).Type == PlayType.Pass); var sb = new StringBuilder(); bool live = false; int f = 0; var ev = new List<string>();
        for (int i = 0; i < 6000; i++)
        {
            if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(play); m.ChooseDefense(call); }
            m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
            foreach (var e in m.Events) if (live && !string.IsNullOrEmpty(e.Text)) ev.Add($"{m.PlayT:0.0} {e.Text}"); m.Events.Clear();
            if (m.Phase == Phase.Live) live = true; else if (live) break; else continue;
            if (f++ % 3 != 0) continue;
            string P(Player p) => $"[{p.B.X - m.Bx:0.00},{p.B.Z - m.Los:0.00},{(p.B.Down ? 2 : p.Eng != null ? 1 : 0)},{(p.BlockOn != null ? p.BlockOn.Slot : -1)}]";
            sb.Append(sb.Length > 0 ? "," : "").Append($"{{\"t\":{m.PlayT:0.00},\"ball\":[{m.Ball.X - m.Bx:0.00},{m.Ball.Z - m.Los:0.00}],\"off\":[{string.Join(",", m.Off.Select(P))}],\"def\":[{string.Join(",", m.Def.Select(P))}]}}");
        }
        return $"{{\"play\":\"{m.Play.Name}\",\"call\":\"{m.Call.Name}\",\"result\":\"{m.ResultText}\",\"events\":[{string.Join(",", ev.Select(e => "\"" + e.Replace("\"", "") + "\""))}],\"frames\":[{sb}]}}";
    }

    /// <summary>Whole games between computer teams: the score, the calls, and what each play gained when the computer chose it.</summary>
    static void Games(int games)
    {
        var pts = new int[games]; double[] att = new double[games], comp = new double[games], ints = new double[games], sacks = new double[games], car = new double[games], yds = new double[games];
        var calls = new Dictionary<string, (int N, double Yds, int First)>[games];
        Parallel.For(0, games, i =>
        {
            uint sd = (uint)(1000 + i * 37); var m = new Match(League.Build((int)(sd % 10), sd), League.Build((int)((sd + 3) % 10), sd + 5), sd, human: -1);
            var by = calls[i] = new Dictionary<string, (int, double, int)>(); double los = 0; int down = 0; Phase was = m.Phase;
            for (int k = 0; k < 60 * 60 * 40 && m.Phase != Phase.Final; k++)
            {
                m.Tick(default, Dt); m.Events.Clear();
                if (m.Phase == Phase.Live && was != Phase.Live) { los = m.Los; down = m.Down; }
                if (m.Phase != Phase.Live && was == Phase.Live && m.Kick == KickKind.None && m.Play != null)
                {
                    by.TryGetValue(m.Play.Id, out var c); bool inc = m.LastEnd == End.Incomplete || m.Ball.Holder != null && !m.Ball.Holder.Offense;
                    double g = inc || m.Ball.Holder == null ? 0 : Math.Min(m.Ball.Holder.B.Z, 100) - los; by[m.Play.Id] = (c.N + 1, c.Yds + g, c.First + (down == 1 ? 1 : 0));
                }
                was = m.Phase;
            }
            pts[i] = m.Score.H + m.Score.A;
            foreach (var kv in m.Stats.All) { var l = kv.Value; sacks[i] += l.Sacked; att[i] += l.Att; comp[i] += l.Comp; ints[i] += l.Int; car[i] += l.Car; yds[i] += l.RushYd; }
        });
        var all = calls.SelectMany(c => c).GroupBy(c => c.Key).Where(g => Playbook.Has(g.Key)).ToDictionary(g => g.Key, g => (N: g.Sum(x => x.Value.N), Yds: g.Sum(x => x.Value.Yds), First: g.Sum(x => x.Value.First)));
        double n = all.Sum(x => x.Value.N), first = all.Sum(x => x.Value.First); var runs = all.Where(x => Playbook.ById(x.Key).Type == PlayType.Run).ToList(); double s = Math.Sqrt(games);
        double Err(double[] v) { double a = v.Average(); return Math.Sqrt(v.Average(x => (x - a) * (x - a))) / s; }
        Console.WriteLine($"{games} games | points {pts.Average():0.0} (+/-{Err(pts.Select(x => (double)x).ToArray()):0.0}) | attempts {att.Average():0.0} comp {100 * comp.Sum() / att.Sum():0.0}% int {ints.Average():0.00} sacks {sacks.Average():0.00} (+/-{Err(sacks):0.00}) | carries {car.Average():0.0} at {yds.Sum() / car.Sum():0.00} | called runs {100 * runs.Sum(x => x.Value.N) / n:0.0}%, on 1st down {100 * runs.Sum(x => x.Value.First) / first:0.0}%");
        Console.WriteLine(string.Join("  ", all.OrderByDescending(x => x.Value.N).Select(x => $"{x.Key} {(double)x.Value.N / games:0.00}/g {x.Value.Yds / x.Value.N:0.0}yd")));
    }

    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string what = a.Length > 0 ? a[0] : "plays";
        if (what == "film") { Console.WriteLine(Film(a[1], a[2], uint.Parse(a[3]))); return; }
        if (what == "games") { Games(a.Length > 1 ? int.Parse(a[1]) : 200); return; }
        int n = a.Length > 1 ? int.Parse(a[1]) : 1500; var only = a.Length > 2 ? a[2].Split(',') : null;
        foreach (var p in Playbook.Plays.OrderBy(p => p.Type == PlayType.Pass))
        {
            if (only != null ? !only.Contains(p.Id) : p.Id == "fades" || p.Id == "qbdraw") continue;
            var s = Many(p.Id, n); Console.WriteLine(Line(p.Id, s, p.Type == PlayType.Pass));
            if (what == "calls") foreach (var g in s.GroupBy(x => x.Call)) Console.WriteLine(Line("   v " + g.Key, g.ToList(), p.Type == PlayType.Pass));
        }
    }
}
