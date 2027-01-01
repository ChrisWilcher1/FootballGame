using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

/// <summary>
/// Phase 2 probe: what blocking, the pass rush, coverage and contact actually do, over many staged snaps with the
/// simulation playing both sides. Uses only what the simulation had before Phase 2, so the same file measures any
/// version (point -p:Sim at the other one's Scripts/Sim). How to run it: README.md.
/// </summary>
static class Probe
{
    const double Dt = 1.0 / 60;

    /// <summary>One snap, as numbers.</summary>
    sealed class Snap
    {
        public string Play, Call, Result = "";
        public bool Run, Sack, Pressure, Thrown, Complete, Int, Pbu, Drop, Td, Scramble, Fumble;
        public int Rushers, Tries, Made, FreeAtLine = -1, BlockedAtLine, LinemenIdle, Blocks, BlocksWonByRush, GhostPass, ThroughDefender, ThroughReady, FlightN;
        public double Gain, BeforeContact = double.NaN, PressureT = double.NaN, ThrowT = double.NaN, SepThrow = double.NaN, SepCatch = double.NaN, Air;
        public double BlockTime, BlockPush, BlockInside, BlockTicks;
        public string By = "";   // the man who got there first (pressure on a pass, the first try at a tackle on a run): never blocked, off a block, or not a rusher
        public string At5; public int Overlap, Jumps; public double MaxJump;
    }

    sealed class Try { public double Approach, Closing, Tak, Btk, TWt, CWt, P; public bool Made, Move, Dive; public int Near; }

    static readonly List<(string, double)> Set1 = new List<(string, double)>();
    static void Tune(Match m) { foreach (var (k, v) in Set1) typeof(Match).GetField(k)?.SetValue(m, v); }

    static double D(Player a, Player b) => SimMath.Hypot(a.B.X - b.B.X, a.B.Z - b.B.Z);

    static (List<Snap>, List<Try>) Stage(uint seed, bool run, int snaps, string play, string call, Action<TeamInfo, TeamInfo> rate)
    {
        var home = League.Build((int)(seed % 10), seed); var away = League.Build((int)((seed + 3) % 10), seed + 5);
        rate?.Invoke(home, away);
        var m = new Match(home, away, seed, new DrillMode { Kind = run ? DrillKind.Run : DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
        Tune(m);
        var plays = Playbook.Plays.Where(p => (p.Type == PlayType.Run) == run && p.Id != "qbdraw" && p.Id != "fades").Select(p => p.Id).ToArray();
        var rng = new Random((int)seed); var all = new List<Snap>(); var tries = new List<Try>(); Snap s = null;
        var px = new double[14]; var pz = new double[14]; var wasDown = new bool[14];
        Player holder0 = null; double lastZ = 0; var ghost = new HashSet<Player>(); var through = new HashSet<Player>(); var idle = new int[3]; var blocked = new HashSet<Player>();
        var start = new Dictionary<Player, (double x, double z)>();
        m.OnTackleTry = t =>
        {
            if (s == null) return;
            var c = m.Ball.Holder; s.Tries++; if (t.Made) s.Made++;
            var d = (c.Offense ? m.Def : m.Off).Where(x => !x.B.Down && x.Eng == null).OrderBy(x => D(x, c)).First();
            if (double.IsNaN(s.BeforeContact)) { s.BeforeContact = c.B.Z - m.Los; if (s.Run) s.By = How(d, blocked); }
            double ux = c.B.X - d.B.X, uz = c.B.Z - d.B.Z, u = Math.Max(1e-6, SimMath.Hypot(ux, uz));
            tries.Add(new Try { Approach = Math.Cos(Math.Atan2(-ux, -uz) - c.B.Face), Closing = (ux * (d.B.Vx - c.B.Vx) + uz * (d.B.Vz - c.B.Vz)) / u, Tak = t.Tak, Btk = t.Btk, TWt = d.A.Weight, CWt = c.A.Weight,
                P = Math.Max(.05, Math.Min(t.Cap > 0 ? t.Cap : 1, t.P)), Made = t.Made, Move = t.Move != 0, Dive = t.Diving, Near = m.Def.Count(x => x != d && !x.B.Down && D(x, c) < 1.7) });
        };
        for (int i = 0; i < 60 * 60 * 60 && all.Count < snaps; i++)
        {
            if (m.Phase == Phase.PlayCall)
            {
                if (m.NeedOffenseCall) m.ChooseOffense(play ?? plays[rng.Next(plays.Length)]);
                m.ChooseDefense(call ?? DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").ElementAt(rng.Next(11)).Id);
            }
            var before = m.Phase;
            m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
            if (m.Phase == Phase.Live && before != Phase.Live)
            {
                s = new Snap { Play = m.Play.Id, Call = m.Call.Id, Run = run, Rushers = m.Def.Count(d => d.Job.Type == JobType.Rush) };
                ghost.Clear(); blocked.Clear(); through.Clear(); start.Clear(); Array.Clear(idle, 0, 3);
                for (int k = 0; k < 14; k++) { px[k] = m.All[k].B.X; pz[k] = m.All[k].B.Z; wasDown[k] = false; }
            }
            if (s == null) { m.Events.Clear(); continue; }
            foreach (var e in m.Events)
            {
                if (e.Text == "SACKED!" || e.Text == "STRIP SACK!") s.Sack = true;
                if (e.Text == "BROKEN UP" || e.Text == "SWATTED!") s.Pbu = true;
                if (e.Text == "PICKED OFF!") s.Int = true;
                if (e.Text == "DROPPED!") s.Drop = true;
                if (e.Text == "SCRAMBLE!") s.Scramble = true;
                if (e.Text == "FUMBLE!" || e.Text == "STRIPPED!") s.Fumble = true;
                if (e.Kind == EvKind.Catch) { s.Complete = true; }
                if (e.Kind == EvKind.Throw) { s.Thrown = true; s.ThrowT = m.PlayT; s.SepThrow = Near(m, m.Target.B.X, m.Target.B.Z); s.Air = m.Ball.Fl != null ? m.Ball.Fl.Ez - m.Los : 0; }
            }
            if (s.Complete && double.IsNaN(s.SepCatch) && m.Ball.Holder != null) s.SepCatch = Near(m, m.Ball.Holder.B.X, m.Ball.Holder.B.Z);
            m.Events.Clear();
            if (m.Phase == Phase.Live) Watch(m, s, px, pz, wasDown, blocked, ghost, through, start, idle, ref holder0, ref lastZ);
            else if (before == Phase.Live)
            {
                foreach (var kv in start) End(m, s, kv.Key, kv.Value);
                s.Td = m.LastEnd == FootballGame.Sim.Matches.End.Touchdown;
                s.Gain = s.Int || m.LastEnd == FootballGame.Sim.Matches.End.Incomplete ? 0 : (s.Td ? 100 : Math.Min(100, m.Drill.LastGain + m.Los)) - m.Los;
                s.LinemenIdle = idle.Count(x => x > 30);
                all.Add(s); s = null;
            }
        }
        return (all, tries);
    }

    static string How(Player d, HashSet<Player> blocked) => blocked.Contains(d) ? "off a block" : d.Job.Type == JobType.Rush ? "rusher never blocked" : "not a rusher, never blocked";
    static string Who(List<Snap> s) { var q = s.Where(x => x.By != "").ToList(); return string.Join(", ", q.GroupBy(x => x.By).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {100.0 * x.Count() / q.Count:0}%")); }

    static double Near(Match m, double x, double z) => m.Def.Where(d => !d.B.Down).Select(d => SimMath.Hypot(d.B.X - x, d.B.Z - z)).DefaultIfEmpty(10).Min();

    static void End(Match m, Snap s, Player man, (double x, double z) at) { s.Blocks++; s.BlockPush += man.B.Z - at.z; }

    static void Watch(Match m, Snap s, double[] px, double[] pz, bool[] wasDown, HashSet<Player> blocked, HashSet<Player> ghost, HashSet<Player> through, Dictionary<Player, (double, double)> start, int[] idle, ref Player holder0, ref double lastZ)
    {
        var h = m.Ball.Holder;
        // blocks: how long, which way the man was moved (+ = away from the passer / down the field), and whether the blocker
        // is between his man and the ball
        foreach (var man in m.Def)
        {
            bool on = man.Eng != null && man.Eng.BlockOn == man;
            if (on)
            {
                blocked.Add(man);
                if (!start.ContainsKey(man)) start[man] = (man.B.X, man.B.Z);
                s.BlockTime += Dt;
                var r = h != null && h.Offense ? h : null;
                if (r != null)
                {
                    double ax = r.B.X - man.B.X, az = r.B.Z - man.B.Z, bx = man.Eng.B.X - man.B.X, bz = man.Eng.B.Z - man.B.Z;
                    double c = (ax * bx + az * bz) / Math.Max(1e-6, SimMath.Hypot(ax, az) * SimMath.Hypot(bx, bz));
                    s.BlockTicks++; if (c > 0.7) s.BlockInside++;
                }
                // the runner goes by within arm's length of a man on a block and nobody tries a tackle
                if (r != null && r != m.QB && D(r, man) < 1.0) ghost.Add(man);
            }
            else if (start.TryGetValue(man, out var at)) { End(m, s, man, at); start.Remove(man); }
        }
        s.GhostPass = ghost.Count;
        if (s.Run && s.At5 == null && h != null && h.Offense && m.Handed && h.B.Z > m.Los + 5)
        {
            var f5 = m.Def.Where(d => !d.B.Down && d.Eng == null && d.B.Z > h.B.Z).ToList();
            s.At5 = $"{Math.Min(3, f5.Count)} ahead, tries so far {Math.Min(2, s.Tries)}, {(Math.Abs(h.B.X - m.Bx) > 8 ? "wide" : "inside")}";
        }
        if (m.Handed && h != null && h.Offense)
            for (int k = 0; k < 3; k++) if (!m.Off[k].B.Down && m.Off[k].Eng == null && m.Off[k].BlockOn == null && h.B.Z <= m.Off[k].B.Z + 1) idle[k]++;   // once the runner is past him there is nobody left to block
        if (s.Run && s.FreeAtLine < 0 && h != null && h != m.QB && h.Offense && h.B.Z >= m.Los)
        {
            s.FreeAtLine = m.Def.Count(d => !d.B.Down && d.Eng == null && D(d, h) < 7 && d.B.Z > h.B.Z - 0.5);
            s.BlockedAtLine = m.Def.Count(d => d.Eng != null);
        }
        if (!s.Run && !m.Thrown && h == m.QB)
            foreach (var d in m.Def) if (!d.B.Down && d.Eng == null && D(d, h) < 2.5 && double.IsNaN(s.PressureT)) { s.Pressure = true; s.PressureT = m.PlayT; s.By = How(d, blocked); }
        // the ball goes through a defender's reach on its way (not at the catch) and nothing happens
        var f = m.Ball.Fl;
        if (f != null && !f.Away && m.Ball.Y < 2.7 && f.t / f.T > 0.12 && SimMath.Hypot(m.Ball.X - f.Ex, m.Ball.Z - f.Ez) > 1.8)
            foreach (var d in m.Def) if (!d.B.Down && SimMath.Hypot(d.B.X - m.Ball.X, d.B.Z - m.Ball.Z) < 0.6) { through.Add(d); if (d.Eng == null && m.PlayT - f.T0 > 0.35) s.ThroughReady = 1; }
        s.ThroughDefender = through.Count;
        for (int i = 0; i < 14; i++)
        {
            var a = m.All[i]; double j = SimMath.Hypot(a.B.X - px[i], a.B.Z - pz[i]) - a.B.Speed * Dt;
            if (j > 0.2) { s.Jumps++; s.MaxJump = Math.Max(s.MaxJump, j); }
            px[i] = a.B.X; pz[i] = a.B.Z;
            if (a.B.Down) continue;
            for (int k = i + 1; k < 14; k++) if (!m.All[k].B.Down && D(a, m.All[k]) < 0.5) s.Overlap++;
        }
    }

    /// <summary>
    /// Why a lineman is blocking nobody after the handoff on a run (a snap counts when one of them has 0.5 s of it, and goes
    /// to what he was doing for most of that time), and why a rusher nobody blocked got to the passer.
    /// </summary>
    static string Why(int snaps, bool run)
    {
        string[] idleWhy = { "runner already past him", "just beaten, getting his balance back", "every defender ahead has a blocker", "free defender ahead, 4+ yd away", "free defender ahead within 4 yd" };
        string[] rushWhy = { "a blocker was going for him but didn't get there", "no blocker sent, all three linemen had other men", "no blocker sent, a lineman had nobody" };
        int games = Math.Max(10, snaps / 100), total = 0; var count = new int[run ? idleWhy.Length : rushWhy.Length]; double moving = 0, ticks = 0; var rushers = new int[8]; int byBack = 0; object gate = new object();
        Parallel.For(0, games, g =>
        {
            uint seed = (uint)(1000 + g * 37); var m = new Match(League.Build((int)(seed % 10), seed), League.Build((int)((seed + 3) % 10), seed + 5), seed, new DrillMode { Kind = run ? DrillKind.Run : DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
            Tune(m); var plays = Playbook.Plays.Where(p => (p.Type == PlayType.Run) == run && p.Id != "qbdraw" && p.Id != "fades").Select(p => p.Id).ToArray(); var rng = new Random((int)seed);
            var why = new int[3, idleWhy.Length]; var lost = new double[3]; var was = new bool[3]; var blocked = new HashSet<Player>(); var sent = new HashSet<Player>(); int k0 = -1; bool hit = false; int done = 0;
            for (int i = 0; i < 60 * 60 * 60 && done < snaps / games; i++)
            {
                if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(plays[rng.Next(plays.Length)]); m.ChooseDefense(DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").ElementAt(rng.Next(11)).Id); }
                var before = m.Phase; m.Tick(new MatchInput { Snap = true, Auto = true }, Dt); m.Events.Clear();
                if (m.Phase == Phase.Live && before != Phase.Live) { Array.Clear(why, 0, why.Length); blocked.Clear(); sent.Clear(); hit = false; k0 = 0; for (int k = 0; k < 3; k++) { lost[k] = -9; was[k] = false; } }
                if (k0 < 0) continue;
                if (m.Phase != Phase.Live)
                {
                    done++; k0 = -1;
                    lock (gate)
                    {
                        total++;
                        if (run)
                        {
                            int worst = Enumerable.Range(0, 3).OrderByDescending(k => Enumerable.Range(0, idleWhy.Length).Sum(c => why[k, c])).First();
                            if (Enumerable.Range(0, idleWhy.Length).Sum(c => why[worst, c]) > 30) count[Enumerable.Range(0, idleWhy.Length).OrderByDescending(c => why[worst, c]).First()]++;
                        }
                    }
                    continue;
                }
                var h = m.Ball.Holder;
                foreach (var o in m.Off) if (o.BlockOn != null) { sent.Add(o.BlockOn); if (o.Eng != null) blocked.Add(o.BlockOn); }
                for (int k = 0; k < 3; k++) { var o = m.Off[k]; if (was[k] && o.Eng == null) lost[k] = m.PlayT; was[k] = o.Eng != null; }
                if (run && m.Handed && h != null && h.Offense)
                    for (int k = 0; k < 3; k++)
                    {
                        var o = m.Off[k]; if (o.B.Down || o.Eng != null || o.BlockOn != null) continue;
                        var free = m.Def.Where(d => !d.B.Down && d.Eng == null && d.B.Z > h.B.Z - 0.5 && !m.Off.Any(b => b.BlockOn == d)).ToList();
                        int c = h.B.Z > o.B.Z + 1 ? 0 : m.PlayT - lost[k] < 0.7 ? 1 : free.Count == 0 ? 2 : free.Min(d => D(d, o)) > 4 ? 3 : 4;
                        why[k, c]++; lock (gate) { ticks++; if (o.B.Speed > 2) moving++; }
                    }
                if (!run && !hit && !m.Thrown && h == m.QB)
                    foreach (var d in m.Def)
                    {
                        if (d.B.Down || d.Eng != null || D(d, h) >= 2.5) continue;
                        hit = true; if (blocked.Contains(d) || d.Job.Type != JobType.Rush) break;
                        bool spare = Enumerable.Range(0, 3).Any(k => m.Off[k].Eng == null && m.Off[k].BlockOn == null && !m.Off[k].B.Down && m.PlayT - lost[k] > 0.7);
                        lock (gate) { count[sent.Contains(d) ? 0 : spare ? 2 : 1]++; rushers[m.Def.Count(x => x.Job.Type == JobType.Rush)]++; if (m.Off[4].BlockOn != null) byBack++; }
                        break;
                    }
            }
        });
        int all = count.Sum(); var names = run ? idleWhy : rushWhy;
        return $"{(run ? "IDLE LINEMAN" : "NEVER-BLOCKED RUSHER ON THE PASSER")}|n {total}|{100.0 * all / total:0.0}% of snaps|" + string.Join("|", names.Select((x, c) => $"{x} {100.0 * count[c] / total:0.0}%")) +
            (run ? $"|running (over 2 yd/s) for {100 * moving / Math.Max(1, ticks):0}% of the idle time" : $"|rushers in those snaps: {string.Join(", ", rushers.Select((x, c) => (x, c)).Where(x => x.x > 0).Select(x => $"{x.c}: {100 * x.x / Math.Max(1, all)}%"))}|back was blocking somebody in {100 * byBack / Math.Max(1, all)}%");
    }

    static (List<Snap> S, List<Try> T) Many(int snaps, bool run, string play = null, string call = null, Action<TeamInfo, TeamInfo> rate = null)
    {
        int games = Math.Max(10, snaps / 100); var r = new (List<Snap>, List<Try>)[games];
        Parallel.For(0, games, i => r[i] = Stage((uint)(1000 + i * 37), run, snaps / games, play, call, rate));
        return (r.SelectMany(x => x.Item1).ToList(), r.SelectMany(x => x.Item2).ToList());
    }

    static double Avg(IEnumerable<double> v) { double t = 0; int n = 0; foreach (var x in v) if (!double.IsNaN(x)) { t += x; n++; } return n == 0 ? double.NaN : t / n; }
    static double Pct<T>(ICollection<T> l, Func<T, bool> f) => l.Count == 0 ? double.NaN : 100.0 * l.Count(f) / l.Count;

    static string RunLine(string name, List<Snap> s) =>
        $"{name,-22}|n {s.Count}|yds {s.Average(x => x.Gain):0.00}|median {s.Select(x => x.Gain).OrderBy(x => x).ElementAt(s.Count / 2):0.0}|stuffed {Pct(s, x => x.Gain <= 0.5):0.0}%|10+ {Pct(s, x => x.Gain >= 10):0.0}%|before contact {Avg(s.Select(x => x.BeforeContact)):0.00}" +
        $"|free defenders near at the line {Avg(s.Where(x => x.FreeAtLine >= 0).Select(x => (double)x.FreeAtLine)):0.00}|on blocks {Avg(s.Where(x => x.FreeAtLine >= 0).Select(x => (double)x.BlockedAtLine)):0.00}|snaps with a lineman blocking nobody 0.5s+ before the runner is past him {Pct(s, x => x.LinemenIdle > 0):0.0}%" +
        $"|block {s.Sum(x => x.BlockTime) / Math.Max(1, s.Sum(x => x.Blocks)):0.00}s, moved {s.Sum(x => x.BlockPush) / Math.Max(1, s.Sum(x => x.Blocks)):+0.00;-0.00}yd, between {100 * s.Sum(x => x.BlockInside) / Math.Max(1, s.Sum(x => x.BlockTicks)):0}%|runner past a blocked man untouched {Pct(s, x => x.GhostPass > 0):0}%|first try by: {Who(s)}|fumbles {Pct(s, x => x.Fumble):0.0}%";

    static string PassLine(string name, List<Snap> s)
    {
        var t = s.Where(x => x.Thrown).ToList();
        return $"{name,-22}|n {s.Count}|yds {s.Average(x => x.Gain):0.00}|comp {Pct(t, x => x.Complete):0.0}%|int {Pct(t, x => x.Int):0.0}%|broken up {Pct(t, x => x.Pbu):0.0}%|drop {Pct(t, x => x.Drop):0.0}%|sack {Pct(s, x => x.Sack):0.0}%|pressure {Pct(s, x => x.Pressure):0.0}% at {Avg(s.Select(x => x.PressureT)):0.00}s, by: {Who(s)}|throw at {Avg(t.Select(x => x.ThrowT)):0.00}s" +
        $"|sep throw {Avg(t.Select(x => x.SepThrow)):0.00}, catch {Avg(t.Select(x => x.SepCatch)):0.00}|air {t.Average(x => x.Air):0.0}|ball through a defender {Pct(t, x => x.ThroughDefender > 0):0.0}% (free and 0.35 s after the throw {Pct(t, x => x.ThroughReady > 0):0.0}%)|scramble {Pct(s, x => x.Scramble):0.0}%|block {s.Sum(x => x.BlockTime) / Math.Max(1, s.Sum(x => x.Blocks)):0.00}s, between {100 * s.Sum(x => x.BlockInside) / Math.Max(1, s.Sum(x => x.BlockTicks)):0}%";
    }

    static string Contact(List<Snap> s, List<Try> t)
    {
        string L(string n, Func<Try, bool> f) { var q = t.Where(x => f(x)).ToList(); return q.Count < 30 ? $"{n} -" : $"{n} {Pct(q, x => x.Made):0.0} ({q.Count})"; }
        double min = s.Count;
        return $"  tackles made%: {L("all", x => true)}|{L("front", x => x.Approach > .25)}|{L("side", x => x.Approach <= .25 && x.Approach >= -.3)}|{L("rear", x => x.Approach < -.3)}" +
            $"|{L("front closing<4", x => x.Approach > .25 && x.Closing < 4)}|{L("front 4-9", x => x.Approach > .25 && x.Closing >= 4 && x.Closing < 9)}|{L("front 9+", x => x.Approach > .25 && x.Closing >= 9)}" +
            $"|{L("tackler heavier 15%+", x => x.TWt > x.CWt * 1.15)}|{L("lighter 10%+", x => x.TWt < x.CWt * .95)}|{L("alone", x => x.Near == 0)}|{L("1+ helper", x => x.Near > 0)}|{L("tak-btk<-10", x => x.Tak - x.Btk < -10)}|{L("even", x => Math.Abs(x.Tak - x.Btk) <= 10)}|{L(">10", x => x.Tak - x.Btk > 10)}\n" +
            $"  bodies: overlap (<0.5 yd) {s.Sum(x => x.Overlap) * Dt / min * 1000:0.0} ms a snap|position jumps over 0.2 yd in one tick {s.Sum(x => x.Jumps) / min:0.000} a snap, largest {s.Max(x => x.MaxJump):0.00} yd";
    }

    static void Set(RosterSpot[] unit, int from, int to, double v, params Rating[] k) { for (int i = from; i <= to; i++) foreach (var r in k) unit[i].Athlete.Ratings.Set(r, v); }

    /// <summary>A passer who never throws (a person holding the ball, no stick): how long until a free man is on him.</summary>
    static string Pocket(string[] calls, int snaps, Action<TeamInfo, TeamInfo> rate)
    {
        int games = 16; var r = new List<double>[games]; var plays = new[] { "curl", "post", "verts", "dagger", "slant" };
        Parallel.For(0, games, g =>
        {
            uint sd = (uint)(500 + g * 37); var t = r[g] = new List<double>(); var h = League.Build((int)(sd % 10), sd); var w = League.Build((int)((sd + 3) % 10), sd + 5); rate(h, w);
            var m = new Match(h, w, sd, new DrillMode { Kind = DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0); Tune(m); bool open = false; int k = 0;
            for (int i = 0; i < 60 * 60 * 20 && t.Count < Math.Max(4, snaps / games); i++)
            {
                if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(plays[k++ % plays.Length]); m.ChooseDefense(calls[k % calls.Length]); }
                var b = m.Phase; m.Tick(new MatchInput { Snap = b == Phase.PreSnap }, Dt); m.Events.Clear();
                if (m.Phase == Phase.Live && b != Phase.Live) open = true;
                if (open && (m.Phase != Phase.Live || m.PlayT > 8 || m.Def.Any(d => !d.B.Down && d.Eng == null && D(d, m.QB) < 2))) { t.Add(m.PlayT); open = false; }
            }
        });
        var a = r.SelectMany(x => x).OrderBy(x => x).ToList();
        return $"n {a.Count}|clean pocket: median {a[a.Count / 2]:0.00}s, worst tenth {a[a.Count / 10]:0.00}s, best tenth {a[a.Count * 9 / 10]:0.00}s|still clean at 2 s {Pct(a, x => x > 2):0}%, 3 s {Pct(a, x => x > 3):0}%, 4 s {Pct(a, x => x > 4):0}%";
    }

    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        // trial values, for tuning: any public number of the match, or of BlockMath / ContactMath / ContactGeometry, as Name=value
        foreach (var x in a.Where(x => x.Contains('='))) { var kv = x.Split('='); Set1.Add((kv[0], double.Parse(kv[1]))); }
        foreach (var (k, v) in Set1) foreach (var t in typeof(Match).Assembly.GetTypes().Where(t => t.Name == "BlockMath" || t.Name == "ContactMath" || t.Name == "ContactGeometry" || t.Name == "DefenseCalls")) t.GetField(k, BindingFlags.Public | BindingFlags.Static)?.SetValue(null, v);
        a = a.Where(x => !x.Contains('=')).ToArray();
        string what = a.Length > 0 ? a[0] : "all"; int n = a.Length > 1 ? int.Parse(a[1]) : 4000;
        bool all = what == "all";
        if (all || what == "run")
        {
            var (s, t) = Many(n, true); Console.WriteLine(RunLine("RUN", s)); Console.WriteLine(Contact(s, t));
            var past = s.Where(x => x.At5 != null).ToList(); Console.WriteLine($"  got past 5 yards {Pct(s, x => x.At5 != null):0.0}%, of those 10+ {Pct(past, x => x.Gain >= 10):0}%, 25+ {Pct(past, x => x.Gain >= 25):0}%");
            foreach (var g in past.GroupBy(x => x.At5).OrderByDescending(x => x.Count())) Console.WriteLine($"    {g.Key}: {100.0 * g.Count() / past.Count:0}% of them, 10+ {Pct(g.ToList(), x => x.Gain >= 10):0}%, 25+ {Pct(g.ToList(), x => x.Gain >= 25):0}%");
            foreach (var g in s.GroupBy(x => x.Play).OrderBy(x => x.Key)) Console.WriteLine(RunLine("  " + g.Key, g.ToList()));
            foreach (var g in s.GroupBy(x => x.Rushers).OrderBy(x => x.Key)) Console.WriteLine(RunLine($"  {g.Key} rushers", g.ToList()));
            foreach (var g in s.GroupBy(x => x.Call).OrderBy(x => x.Key)) Console.WriteLine(RunLine("  v " + g.Key, g.ToList()));
        }
        if (what == "play")   // play 4000 teoff,power: each play by itself, against every call
            foreach (var id in a[2].Split(','))
            {
                bool run = Playbook.ById(id).Type == PlayType.Run; var s = Many(n, run, id).S; string Line(string nm, List<Snap> l) => run ? RunLine(nm, l) : PassLine(nm, l);
                Console.WriteLine(Line(id.ToUpperInvariant(), s)); foreach (var g in s.GroupBy(x => x.Call).OrderBy(x => x.Key)) Console.WriteLine(Line("  v " + g.Key, g.ToList()));
            }
        if (all || what == "pass")
        {
            var (s, t) = Many(n, false); Console.WriteLine(PassLine("PASS", s)); Console.WriteLine(Contact(s, t));
            foreach (var g in s.GroupBy(x => x.Rushers).OrderBy(x => x.Key)) Console.WriteLine(PassLine($"  {g.Key} rushers", g.ToList()));
            foreach (var g in s.GroupBy(x => x.Call).OrderBy(x => x.Key)) Console.WriteLine(PassLine("  " + g.Key, g.ToList()));
        }
        if (all || what == "ratings")
        {
            Rating[] ol = { Rating.PBK, Rating.RBK, Rating.STR }, dl = { Rating.PRS, Rating.BSH, Rating.STR };
            foreach (var (nm, o, d) in new[] { ("OL 65 v DL 92", 65.0, 92.0), ("OL 80 v DL 80", 80, 80), ("OL 92 v DL 65", 92, 65) })
            {
                void R(TeamInfo h, TeamInfo w) { Set(h.Offense, 0, 2, o, ol); Set(w.Defense, 0, 3, d, dl); }
                Console.WriteLine(RunLine("run  " + nm, Many(n / 2, true, rate: R).S)); Console.WriteLine(PassLine("pass " + nm, Many(n / 2, false, rate: R).S));
            }
            foreach (var v in new[] { 60.0, 80, 97 })
            {
                Rating[] cov = { Rating.MCV, Rating.ZCV, Rating.RCT, Rating.AWR };
                Console.WriteLine(PassLine($"coverage+react {v}", Many(n / 2, false, rate: (h, w) => Set(w.Defense, 2, 6, v, cov)).S));
                Console.WriteLine(RunLine($"tackling {v}", Many(n / 2, true, rate: (h, w) => Set(w.Defense, 0, 6, v, Rating.TAK)).S));
                Console.WriteLine(RunLine($"back BTK {v}", Many(n / 2, true, rate: (h, w) => Set(h.Offense, 4, 4, v, Rating.BTK)).S));
                Console.WriteLine(RunLine($"back STR {v}", Many(n / 2, true, rate: (h, w) => Set(h.Offense, 4, 4, v, Rating.STR)).S));
            }
        }
        if (all || what == "pocket")
        {
            Rating[] ol = { Rating.PBK, Rating.RBK, Rating.STR }, dl = { Rating.PRS, Rating.BSH, Rating.STR };
            foreach (var (nm, o, d) in new[] { ("OL 65 v DL 92", 65.0, 92.0), ("rosters as they are", 0, 0), ("OL 92 v DL 65", 92, 65) })
                foreach (var calls in new[] { new[] { "zone", "cover2" }, new[] { "cover1", "rush3" }, new[] { "blitz", "sfire", "overload" } })
                    Console.WriteLine($"POCKET {nm,-20} {string.Join("/", calls),-22}|{Pocket(calls, n / 20, (h, w) => { if (o > 0) { Set(h.Offense, 0, 2, o, ol); Set(w.Defense, 0, 3, d, dl); } })}");
        }
        if (all || what == "why") { Console.WriteLine(Why(n, true)); Console.WriteLine(Why(n, false)); }
        if (all || what == "games")
        {
            int gn = Math.Max(20, n / 20); var h = new ulong[gn]; var pts = new int[gn]; double[] sacks = new double[gn], att = new double[gn], comp = new double[gn], ints = new double[gn], car = new double[gn], ry = new double[gn];
            Parallel.For(0, gn, i =>
            {
                uint sd = (uint)(1000 + i * 37); var m = new Match(League.Build((int)(sd % 10), sd), League.Build((int)((sd + 3) % 10), sd + 5), sd, human: -1); Tune(m);
                for (int k = 0; k < 60 * 60 * 40 && m.Phase != Phase.Final; k++) { m.Tick(default, Dt); m.Events.Clear(); }
                h[i] = m.StateHash(); pts[i] = m.Score.H + m.Score.A;
                foreach (var kv in m.Stats.All) { var l = kv.Value; sacks[i] += l.Sacked; att[i] += l.Att; comp[i] += l.Comp; ints[i] += l.Int; car[i] += l.Car; ry[i] += l.RushYd; }
            });
            Console.WriteLine($"GAMES {gn}|points {pts.Average():0.0}|attempts {att.Average():0.0}|comp {100 * comp.Sum() / att.Sum():0.0}%|int {ints.Average():0.00}|sacks {sacks.Average():0.00}|carries {car.Average():0.0}|yds/carry {ry.Sum() / car.Sum():0.00}|hash {h.Aggregate(0UL, (x, y) => x * 31 + y):x}");
        }
    }
}
