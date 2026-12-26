using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

/// <summary>
/// Difficulty probe (Dec 26). Plays whole games against the CPU opponent at each level with the same person every time:
///   auto   the CPU moves the person's players too (only the opponent's level differs)
///   good   throws to the open man, uses his moves, times his tackles like a practiced player
///   poor   throws to anybody after a random wait, runs straight ahead, never presses TACKLE
/// Usage and results: README.md
/// </summary>
static class Probe
{
    const double Dt = 1.0 / 60;
    static readonly string[] Levels = { "Rookie", "Pro", "AllPro" };

    sealed class Game
    {
        public int H, A;
        public readonly StatLine Us = new StatLine(), Cpu = new StatLine();
        public readonly double[] Snaps = new double[2];
    }

    static string Pick(Match m, Random r, string only)
    {
        var s = m.CallSit(); var k = m.OffTeam.Style?.OffScheme ?? OffScheme.Balanced;
        if (only != null && s.Down < 4)
        {
            var l = Playbook.Plays.Where(p => p.Cat.ToString() == only && PlayCaller.Fits(p, s)).ToList();
            if (l.Count > 0) return l[r.Next(l.Count)].Id;
        }
        if (s.Down == 4 && s.FourthKick == FakeKind.Punt) return "punt";
        if (s.Down == 4 && s.FourthKick == FakeKind.FieldGoal) return "fg";
        return PlayCaller.CpuCall(s, k, r.NextDouble());
    }

    static string PickD(Match m, Random r)
    {
        var s = m.CallSit(); var k = m.DefTeam.Style?.DefScheme ?? DefScheme.Balanced;
        double t = PlayCaller.AllDef().Sum(c => PlayCaller.DefWeight(c, s, k)), x = r.NextDouble() * t;
        foreach (var c in PlayCaller.AllDef()) { x -= PlayCaller.DefWeight(c, s, k); if (x < 0) return c.Id; }
        return DefenseCalls.Calls[0].Id;
    }

    static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    static Game Play(int i, string level, string bot, Dictionary<string, double> set)
    {
        uint seed = (uint)(7000 + i * 101); int home = i % 10, away = (home + 1 + i / 10 % 9) % 10;
        var m = new Match(League.Build(home, seed), League.Build(away, seed + 5), seed, (Difficulty)Array.IndexOf(Levels, level), human: 0);
        object lv = m.Attr.D; bool own = false;
        foreach (var kv in set)
        {
            var f = typeof(DifficultyTuning).GetField(kv.Key);
            if (f != null) { f.SetValue(lv, kv.Value); own = true; }
            else (typeof(Match).GetField(kv.Key) ?? throw new Exception("no such number: " + kv.Key)).SetValue(m, kv.Value);
        }
        if (own) typeof(AttributeConfig).GetField(level).SetValue(m.Attr.Config, lv);
        string[] b = bot.Split('-'); string only = b.Length > 1 ? b[1] : null;   // auto-Run: calls nothing but runs
        var rng = new Random((int)seed); var hands = new Random((int)seed ^ 0x5bd1); var g = new Game();
        bool was = false, armed = true; double throwAt = 0, off = 0, cd = 0, moveCd = 0; int wild = 0;
        for (int t = 0; t < 60 * 60 * 40 && m.Phase != Phase.Final; t++)
        {
            if (m.Phase == Phase.PlayCall)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) m.ChooseOffense(Pick(m, rng, only));
                if (m.NeedDefenseCall) m.ChooseDefense(PickD(m, rng));
            }
            var inp = new MatchInput { Snap = true, Auto = true };
            bool live = m.Phase == Phase.Live && m.Kick == KickKind.None;
            if (live && !was)
            {
                throwAt = 0.8 + hands.NextDouble() * 1.8; wild = hands.Next(3); off = 0.07 * Gauss(hands); armed = true; cd = moveCd = 0;
                if (m.Conv == ConvType.None) g.Snaps[m.Poss == 0 ? 0 : 1]++;
            }
            was = live;
            var me = m.CtrlOf(0); var h = m.Ball.Holder; cd -= Dt; moveCd -= Dt;
            if (live && b[0] != "auto" && me != null && h != null)
            {
                if (m.OffHuman && h == me && h.Offense)
                {
                    if (h == m.QB && !m.Scramble && m.Play.Type == PlayType.Pass && m.Play.Fake == FakeKind.None) inp = Pass(m, b[0], throwAt, wild);
                    else if (h != m.QB || m.Scramble) inp = Run(m, me, b[0], ref moveCd);
                }
                else if (m.DefHuman && !m.OffHuman && h.Offense && !h.B.Down && (h != m.QB || m.Scramble || m.PlayT > 1.5))
                    inp = Tackle(m, me, h, b[0], hands, ref armed, ref off, ref cd);
            }
            m.Tick(inp, Dt); m.Events.Clear();
        }
        g.H = m.Score.H; g.A = m.Score.A;
        foreach (var s in m.Teams[0].Offense.Concat(m.Teams[0].Defense)) g.Us.Add(m.Stats.For(s));
        foreach (var s in m.Teams[1].Offense.Concat(m.Teams[1].Defense)) g.Cpu.Add(m.Stats.For(s));
        return g;
    }

    /// <summary>The good one throws once somebody is clearly open where the ball will come down; the poor one doesn't look.</summary>
    static MatchInput Pass(Match m, string bot, double throwAt, int wild)
    {
        var inp = new MatchInput(); int to = -1; double t = m.PlayT;
        if (bot == "poor") { if (t > throwAt) to = wild; }
        else if (t > 1.1)
        {
            double best = 4.2 - Math.Max(0, t - 1.6) * 1.6;
            var roles = new[] { OffRole.X, OffRole.Z, OffRole.RB };
            for (int i = 0; i < 3; i++)
            {
                var w = m.O(roles[i]); if (w.B.Down || w.Route.Count == 0) continue;
                double air = Dist(w, m.QB) / 22 + 0.25, x = w.B.X + w.B.Vx * air, z = w.B.Z + w.B.Vz * air;
                double sep = m.Def.Where(d => !d.B.Down).Min(d => Math.Sqrt(Math.Pow(d.B.X + d.B.Vx * air * 0.7 - x, 2) + Math.Pow(d.B.Z + d.B.Vz * air * 0.7 - z, 2)));
                double sc = Math.Min(sep, 6) + Math.Max(-3, Math.Min(20, z - m.Los)) * 0.05;
                if (sc > best) { best = sc; to = i; }
            }
        }
        inp.PassX = to == 0; inp.PassZ = to == 1; inp.PassRB = to == 2;
        if (t < 1) inp.MoveZ = -0.6;
        return inp;
    }

    static MatchInput Run(Match m, Player me, string bot, ref double moveCd)
    {
        var inp = new MatchInput { MoveZ = 1, Turbo = me.B.Z > m.Los };
        if (bot == "poor") return inp;
        double best = -99, hx = 0, hz = 1;
        for (int k = -4; k <= 4; k++)
        {
            double a = k * 0.3, sx = Math.Sin(a), sz = Math.Cos(a), sc = sz * 1.1;
            foreach (var d in m.Def)
            {
                if (d.B.Down) continue;
                double rx = d.B.X - me.B.X, rz = d.B.Z - me.B.Z, along = rx * sx + rz * sz, r = Math.Sqrt(rx * rx + rz * rz);
                if (along < -0.5 || r > 10) continue;
                sc -= Math.Exp(-Math.Abs(rx * sz - rz * sx) / 1.6) * 6 / (r + 1.5) * (d.Eng != null ? 0.35 : 1);
            }
            if (Math.Abs(me.B.X + sx * 4) > FootballGame.Sim.Core.Field.HalfWidth - 1) sc -= 3;
            if (sc > best) { best = sc; hx = sx; hz = sz; }
        }
        inp.MoveX = hx; inp.MoveZ = hz;
        if (moveCd <= 0 && m.Def.Any(d => !d.B.Down && d.Eng == null && d.B.Z > me.B.Z + 0.4 && Dist(d, me) < 2.6)) { inp.Action = true; moveCd = 1.2; }
        return inp;
    }

    /// <summary>Chases on the same angle; the good one presses about as well as a practiced thumb (as in tackle_timing_probe).</summary>
    static MatchInput Tackle(Match m, Player me, Player h, string bot, Random hands, ref bool armed, ref double off, ref double cd)
    {
        double dx = h.B.X - me.B.X, dz = h.B.Z - me.B.Z, d = Math.Sqrt(dx * dx + dz * dz);
        double lead = bot == "poor" ? 0 : Math.Min(.7, d / 12), ax = dx + h.B.Vx * lead, az = dz + h.B.Vz * lead, q = Math.Sqrt(ax * ax + az * az) + 1e-6;
        var inp = new MatchInput { MoveX = ax / q, MoveZ = az / q, Turbo = d > 3 };
        if (bot == "poor" || me.B.Down || me.Lunge) return inp;
        double closing = -(dx * (h.B.Vx - me.B.Vx) + dz * (h.B.Vz - me.B.Vz)) / Math.Max(.1, d), ttc = closing > 0.3 ? (d - 1.45) / (closing + 1.5) : 9;
        if (armed && ttc <= .22 + off) { inp.Action = true; armed = false; cd = 1; off = 0.07 * Gauss(hands); }
        else if (!armed && cd <= 0) armed = true;
        return inp;
    }

    static double Dist(Player a, Player b) => Math.Sqrt((a.B.X - b.B.X) * (a.B.X - b.B.X) + (a.B.Z - b.B.Z) * (a.B.Z - b.B.Z));

    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string bot = args[0]; int n = int.Parse(args[1]);
        var levels = args.Length > 2 && !args[2].Contains('=') ? args[2].Split(',') : Levels;
        var set = args.Where(a => a.Contains('=')).ToDictionary(a => a.Split('=')[0], a => double.Parse(a.Split('=')[1]));
        int from = 0; if (set.TryGetValue("from", out var fr)) { from = (int)fr; set.Remove("from"); }   // other games than the ones the levels were tuned on
        foreach (var l in levels)
        {
            var g = new Game[n]; Parallel.For(0, n, i => g[i] = Play(from + i, l, bot, set));
            var d = g.Select(x => (double)x.H - x.A).ToArray(); double mean = d.Average();
            double ci = 1.96 * Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / (n - 1) / n);
            string Side(Func<Game, StatLine> f, int s)
            {
                double S(Func<StatLine, int> k) => g.Sum(x => k(f(x))); double att = S(x => x.Att), drop = att + S(x => x.Sacked);
                return $"comp {100 * S(x => x.Comp) / att:0.0}% int {100 * S(x => x.Int) / att:0.0}% sacked {100 * S(x => x.Sacked) / drop:0.0}% yd/att {S(x => x.PassYd) / att:0.0} yd/run {S(x => x.RushYd) / Math.Max(1, S(x => x.Car)):0.0}";
            }
            Console.WriteLine($"{bot,-9} {l,-7} you {g.Average(x => x.H):0.0} cpu {g.Average(x => x.A):0.0} margin {mean:+0.0;-0.0} +/-{ci:0.0} win {100 * d.Average(x => x > 0 ? 1 : x == 0 ? 0.5 : 0):0}%");
            if (Environment.GetEnvironmentVariable("BRIEF") == null) Console.WriteLine($"    you: {Side(x => x.Us, 0)}\n    cpu: {Side(x => x.Cpu, 1)}");
        }
    }
}
