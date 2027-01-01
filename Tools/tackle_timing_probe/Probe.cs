using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

/// <summary>
/// Tackle timing probe (Dec 23). A bot plays every defensive snap of whole games: it chases the ball carrier the same
/// way every time and only its TACKLE button differs. Uses nothing the simulation before the timing change didn't have,
/// so the same file measures both versions (point -p:Sim at the other one's Scripts/Sim).
/// </summary>
static class Probe
{
    const double Dt = 1.0 / 60;

    sealed class Try { public bool Made, Out, Capped, Move; public double Tak, Btk, Approach; public double Age;
        // raw odds, the ceiling, and what was rolled against; Flat: a hard limit or the cap itself decided it
        public double Raw, Ceiling, Final; public bool Over, Flat, Max; public string Type, Kind; }
    sealed class Kinds { public int Tries, Made, Loose, FellOn, Recovered, YacN; public double Yac; }
    sealed class Tally
    {
        public readonly List<Try> Tries = new List<Try>();
        public int Plays, Points, YacN, Made, Big, Fumbles, Recovered, FellOn;
        public double Yards, Yac;
        public ulong Hash;
        public readonly SortedDictionary<string, Kinds> ByType = new SortedDictionary<string, Kinds>();
        public Kinds Of(string t) { if (!ByType.TryGetValue(t, out var k)) ByType[t] = k = new Kinds(); return k; }
    }

    /// <summary>What the bot decided, waiting for the simulated input delay.</summary>
    struct Sent { public int At; public MatchInput In; }

    static (double assist, double reach, double buffer) Level(string l) =>
        l == "Rookie" ? (0.55, 2.9, 0.20) : l == "AllPro" ? (0.15, 2.0, 0.10) : (0.40, 2.6, 0.15);   // ControlSettings.ApplyTo

    static Tally Game(uint seed, string pol, string level, double delayMs, double jitterMs)
    {
        var g = new Tally();
        var m = new Match(League.Build((int)(seed % 10), seed), League.Build((int)((seed + 3) % 10), seed + 5), seed, Difficulty.Pro, human: 0);
        (m.AssistStrength, m.HumanWrapReach, m.InputBuffer) = Level(level);
        var rng = new Random((int)seed); var hands = new Random((int)seed ^ 0x5bd1);
        bool hs = pol.StartsWith("hit-"), strip = pol.StartsWith("strip-"), flickStrip = pol.StartsWith("flickstrip-"), flickDive = pol.StartsWith("flickdive-"), was = false, armed = true, mine = false;
        string b = pol.Substring(pol.IndexOf('-') + 1); int flickAt = -1;
        string type = "", firstType = ""; double cd = 0, los = 0, contactZ = -1, off = 0, pressT = -99; Player last = null; int tick = 0, pressLag = 0;
        var wire = new Queue<Sent>();
        m.OnTackleTry = t =>
        {
            if (!t.Human) { if (t.Made) mine = false; return; }
            var c = m.Ball.Holder; var d = m.CtrlOf(0);
            double a = Math.Cos(Math.Atan2(d.B.X - c.B.X, d.B.Z - c.B.Z) - c.B.Face);
            double cap = Num(t, "Cap", ContactMath.TackleCeiling(t.Btk, t.Diving)), final = Num(t, "Final", Math.Max(0.05, Math.Min(cap, t.P)));
            bool soft = Get(t, "Soft") is true;
            string kind = (Get(t, "Timing") ?? "-").ToString(); type = Get(t, "LayOut") is true ? "layout" : t.Diving ? "short dive" : Get(t, "HitStick") is true ? "hit stick" : Get(t, "Strip") is true ? "strip" : "wrap";
            var ty = g.Of(type); ty.Tries++; if (t.Made) ty.Made++;
            bool ripped = Get(t, "Stripped") is true;   // the ball came out before any tackle
            g.Tries.Add(new Try { Made = t.Made, Out = ripped, Raw = t.P, Ceiling = cap, Final = final, Over = t.P > cap, Max = final >= 0.9695, Flat = soft ? final >= cap - 0.0005 : t.P >= cap - 1e-12, Type = type, Kind = kind, Capped = t.P >= cap - 1e-12, Move = c.IsAct(Act.Juke) || c.IsAct(Act.Spin) || c.IsAct(Act.StiffArm), Tak = t.Tak, Btk = t.Btk, Approach = a, Age = m.PlayT - pressT });
            mine = t.Made || ripped; if (t.Made) g.Made++;
            armed = true;
            if (contactZ < 0 && c.Offense) { contactZ = c.B.Z; firstType = type; }
        };
        for (int i = 0; i < 60 * 60 * 40 && m.Phase != Phase.Final; i++)
        {
            tick++;
            if (m.Phase == Phase.PlayCall)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) m.ChooseOffense(new[] { "curl", "dive", "sweep", "slants" }[rng.Next(4)]);
                if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[rng.Next(DefenseCalls.Calls.Length)].Id);
            }
            var me = m.CtrlOf(0); var h = m.Ball.Holder;
            var inp = new MatchInput { Snap = true, Auto = true };
            bool live = m.Phase == Phase.Live && m.Kick == KickKind.None && m.DefHuman && !m.OffHuman;
            if (live && !was)
            {
                was = true; los = m.Los; contactZ = -1; g.Plays++; armed = true; cd = 0; off = Error(hands); pressT = -99; mine = false; wire.Clear();
                pressLag = 0;
            }
            if (live && h != null) last = h;
            if (live && me != null && h != null && h.Offense && !h.B.Down && (h != m.QB || m.Scramble || m.PlayT > 1.5))
            {
                double dx = h.B.X - me.B.X, dz = h.B.Z - me.B.Z, d = Math.Sqrt(dx * dx + dz * dz);
                double closing = -(dx * (h.B.Vx - me.B.Vx) + dz * (h.B.Vz - me.B.Vz)) / Math.Max(.1, d);
                double lead = Math.Min(.7, d / 12), ax = dx + h.B.Vx * lead, az = dz + h.B.Vz * lead, q = Math.Sqrt(ax * ax + az * az) + 1e-6;
                inp = new MatchInput { MoveX = ax / q, MoveZ = az / q, Turbo = d > 3 };
                cd -= Dt;
                // seconds to contact as a player judges it: the gap closes a little faster once he lunges
                double ttc = closing > 0.3 ? (d - 1.45) / (closing + 1.5) : 9;
                bool fire = false;
                if (!me.B.Down && !me.Lunge)
                {
                    switch (b)
                    {
                        case "timed": if (armed && ttc <= .22) { fire = true; armed = false; cd = 1; } break;
                        case "human": if (armed && ttc <= .22 + off) { fire = true; armed = false; cd = 1; off = Error(hands); } break;
                        case "early": if (armed && ttc <= .85) { fire = true; armed = false; cd = 1.3; } break;
                        case "late": if (armed && d < 1.42) { fire = true; armed = false; cd = 1; } break;
                        case "dive": if (d < 3.2 && cd <= 0) { inp.Dive = true; cd = .7; } break;
                    }
                    if (!armed && cd <= 0) armed = true;
                }
                if (b == "mash5" && d < 6 && tick % 12 == 0) fire = true;
                if (b == "mash8" && d < 6 && tick % 7 == 0) fire = true;
                if (b == "hold" && d < 6) fire = true;       // the button down the whole way: a press every tick
                if (fire)
                {
                    if (strip) inp.Pick = true;
                    else { inp.Action = true; inp.HitStick = hs; }
                    if (flickStrip || flickDive) flickAt = tick + 5;   // the touch, then the thumb takes about 80 ms to slide
                }
                if (tick == flickAt) { inp.Flick = true; if (flickStrip) { inp.Pick = true; inp.JukeDir = 1; } else inp.Dive = true; }
            }
            if (live && (delayMs > 0 || jitterMs > 0) && !inp.Auto)
            {
                // everything arrives late, in order; jitter moves the delay about from one press to the next
                if (inp.Action || inp.Pick || inp.Dive) pressLag = (int)Math.Round((hands.NextDouble() * 2 - 1) * jitterMs / 1000 * 60);
                int at = tick + Math.Max(0, (int)Math.Round(delayMs / 1000 * 60) + pressLag);
                wire.Enqueue(new Sent { At = at, In = inp });
                var now = new MatchInput { MoveX = inp.MoveX, MoveZ = inp.MoveZ, Turbo = inp.Turbo };
                bool any = false;
                while (wire.Count > 0 && wire.Peek().At <= tick)
                {
                    var w = wire.Dequeue().In;
                    if (!any) { now = w; any = true; }
                    else { w.Action |= now.Action; w.HitStick |= now.HitStick; w.Pick |= now.Pick; w.Dive |= now.Dive; if (now.Flick) { w.Flick = true; w.JukeDir = now.JukeDir; } now = w; }
                }
                inp = now;
            }
            if (inp.Action || inp.Pick) pressT = m.PlayT + Dt;
            m.Tick(inp, Dt);
            foreach (var e in m.Events)
            {
                if (!mine || !was) continue;
                if (e.Kind == EvKind.Hit && e.Text == "BIG HIT!") g.Big++;
                if (e.Text == "FUMBLE!" || e.Text == "STRIPPED!" || e.Text == "STRIP SACK!") { g.Fumbles++; g.Of(type).Loose++; }
                if (e.Text == "FUMBLE... HE FELL ON IT") { g.FellOn++; g.Of(type).FellOn++; }
                if (e.Text == "DEFENSE RECOVERS!") { g.Recovered++; g.Of(type).Recovered++; }
            }
            m.Events.Clear();
            if (was && m.Phase != Phase.Live)
            {
                was = false;
                if (last != null && last.Offense && m.LastEnd != End.Incomplete)
                {
                    double z = m.LastEnd == End.Touchdown ? 100 : last.B.Z;
                    g.Yards += z - los;
                    if (contactZ >= 0) { g.Yac += z - contactZ; g.YacN++; var ty = g.Of(firstType); ty.Yac += z - contactZ; ty.YacN++; }
                }
            }
        }
        g.Points = m.Score.A; g.Hash = m.StateHash();
        return g;

        double Error(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()) * 0.10;
    }

    // read by name, so versions without a field can be measured too
    static readonly Dictionary<string, System.Reflection.FieldInfo> Fields = typeof(Match.TackleTry).GetFields().ToDictionary(f => f.Name);
    static object Get(object t, string name) => Fields.TryGetValue(name, out var f) ? f.GetValue(t) : null;
    static double Num(object t, string name, double without) => Get(t, name) is double d ? d : without;

    static string Odds(List<Try> t) => t.Count < 30 ? "-" : $"{100 * t.Average(x => x.Final):0.0}";

    /// <summary>The odds behind the results: how often each limit was reached and what survives of ratings and angle.</summary>
    static void Details(string pol, List<Try> tries, Tally[] r)
    {
        foreach (var grp in tries.GroupBy(x => (x.Type, x.Kind)).OrderBy(x => x.Key.Type).ThenBy(x => x.Key.Kind))
        {
            var t = grp.ToList(); if (t.Count < 100) continue;
            double P(Func<Try, bool> f) => 100.0 * t.Count(f) / t.Count;
            var no = t.Where(x => !x.Move).ToList();
            Console.WriteLine($"  {pol}: {grp.Key.Type} {grp.Key.Kind}|n {t.Count}|made% {P(x => x.Made):0.0}|ball out% {P(x => x.Out):0.0}|over cap% {P(x => x.Over):0.0}|flat at a limit% {P(x => x.Flat):0.0}|at 97%% {P(x => x.Max):0.0}|96%+% {P(x => x.Final >= .96):0.0}" +
                $"|mean raw {100 * t.Average(x => x.Raw):0.0} cap {100 * t.Average(x => x.Ceiling):0.0} final {100 * t.Average(x => x.Final):0.0}" +
                $"|final by tak-btk <-10/even/>10 {Odds(t.Where(x => x.Tak - x.Btk < -10).ToList())}/{Odds(t.Where(x => Math.Abs(x.Tak - x.Btk) <= 10).ToList())}/{Odds(t.Where(x => x.Tak - x.Btk > 10).ToList())}" +
                $"|no move: final front/side/rear {Odds(no.Where(x => x.Approach > .25).ToList())}/{Odds(no.Where(x => x.Approach <= .25 && x.Approach >= -.3).ToList())}/{Odds(no.Where(x => x.Approach < -.3).ToList())}");
        }
        foreach (var ty in r.SelectMany(x => x.ByType.Keys).Distinct().OrderBy(x => x))
        {
            var k = r.Where(x => x.ByType.ContainsKey(ty)).Select(x => x.ByType[ty]).ToList(); int made = k.Sum(x => x.Made), loose = k.Sum(x => x.Loose), fell = k.Sum(x => x.FellOn), rec = k.Sum(x => x.Recovered);
            if (k.Sum(x => x.Tries) < 100) continue;
            Console.WriteLine($"  {pol}: {ty} results|tries {k.Sum(x => x.Tries)}|made {made}|missed {k.Sum(x => x.Tries) - made}|yac {k.Sum(x => x.Yac) / Math.Max(1, k.Sum(x => x.YacN)):0.00}" +
                $"|fumbles caused {loose + fell} = {100.0 * (loose + fell) / Math.Max(1, made):0.00}% of made|fell on it himself {fell}|loose {loose}|turnovers {rec} = {100.0 * rec / Math.Max(1, made):0.00}% of made|loose, offense kept it or out {loose - rec}");
        }
    }

    static string Pct(IEnumerable<Try> t) { int n = 0, k = 0; foreach (var x in t) { n++; if (x.Made) k++; } return n < 30 ? "-" : $"{100.0 * k / n:0.0} ({n})"; }

    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        int n = int.Parse(a[0]); string level = "Pro"; bool details = a.Contains("details"); double delay = 0, jitter = 0;
        foreach (var s in a.Skip(2)) { var kv = s.Split('='); if (kv[0] == "level") level = kv[1]; if (kv[0] == "delay") delay = double.Parse(kv[1]); if (kv[0] == "jitter") jitter = double.Parse(kv[1]); }
        foreach (var pol in a[1].Split(','))
        {
            var r = new Tally[n];
            Parallel.For(0, n, i => r[i] = Game((uint)(1000 + i * 37), pol, level, delay, jitter));
            var t = r.SelectMany(x => x.Tries).ToList(); double p = t.Count(x => x.Made) / (double)t.Count; int made = r.Sum(x => x.Made);
            var ages = t.Where(x => x.Age < 1.4).Select(x => x.Age).OrderBy(x => x).ToList(); string Q(double u) => ages.Count == 0 ? "-" : ages[(int)(u * (ages.Count - 1))].ToString("0.00");
            Console.WriteLine($"{pol}|level={level} delay={delay} jitter={jitter}|games {n}|tries {t.Count}|made% {100 * p:0.0}|±{196 * Math.Sqrt(p * (1 - p) / t.Count):0.0}|missed/g {t.Count(x => !x.Made && !x.Out) / (double)n:0.00}|ball out% {100.0 * t.Count(x => x.Out) / t.Count:0.0}|yac {r.Sum(x => x.Yac) / Math.Max(1, r.Sum(x => x.YacN)):0.00}|yd/play {r.Sum(x => x.Yards) / r.Sum(x => x.Plays):0.00}|allowed {r.Average(x => x.Points):0.00}" +
                $"|capped% {100.0 * t.Count(x => x.Capped) / t.Count:0.0}|front {Pct(t.Where(x => x.Approach > .25))}|side {Pct(t.Where(x => x.Approach <= .25 && x.Approach >= -.3))}|rear {Pct(t.Where(x => x.Approach < -.3))}" +
                $"|tak-btk<-10 {Pct(t.Where(x => x.Tak - x.Btk < -10))}|even {Pct(t.Where(x => Math.Abs(x.Tak - x.Btk) <= 10))}|>10 {Pct(t.Where(x => x.Tak - x.Btk > 10))}|vs move {Pct(t.Where(x => x.Move))}|no move {Pct(t.Where(x => !x.Move))}" +
                $"|big hits {100.0 * r.Sum(x => x.Big) / made:0.0}% of made|loose fumbles {r.Sum(x => x.Fumbles)} = {100.0 * r.Sum(x => x.Fumbles) / made:0.00}% of made|recovered by defense {r.Sum(x => x.Recovered)}|fell on it {r.Sum(x => x.FellOn)}" +
                $"|last press before contact p10/50/90 {Q(.1)}/{Q(.5)}/{Q(.9)}|hash {r.Aggregate(0UL, (h, x) => h * 31 + x.Hash):x}");
            if (details) Details(pol, t, r);
        }
    }
}
