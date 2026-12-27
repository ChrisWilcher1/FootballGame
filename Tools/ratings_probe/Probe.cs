using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

/// <summary>
/// Ratings probe (Dec 26): what one rating changes on the field when everything else is held still.
/// Every player starts from the same 78 template without luck, then only the rating under test moves. README.md.
/// </summary>
static partial class Probe
{
    const double Dt = 1.0 / 60;
    static readonly List<(string, double)> Tuning = new List<(string, double)>();

    // ---------------------------------------------------------------- rosters

    static TeamInfo Even(uint seed)
    {
        var t = RosterFactory.Make("A", "A", "AAA", 1, 2, 78, seed, noise: 0);
        // body ratings keep their own luck, so take them from one fixed roster: every match-up starts identical
        var u = RosterFactory.Make("A", "A", "AAA", 1, 2, 78, 1, noise: 0);
        for (int i = 0; i < 7; i++) { t.Offense[i].Athlete.Ratings = u.Offense[i].Athlete.Ratings.Clone(); t.Defense[i].Athlete.Ratings = u.Defense[i].Athlete.Ratings.Clone(); }
        return t;
    }

    /// <summary>"QB.ACC" or "CB+S.MCV+ZCV": sets those ratings of those positions to v.</summary>
    static TeamInfo Set(TeamInfo t, string what, double v)
    {
        var p = what.Split('.'); var g = p[0].Split('+'); var r = p[1].Split('+').Select(x => (Rating)Enum.Parse(typeof(Rating), x)).ToArray();
        foreach (var s in t.Offense.Concat(t.Defense)) if (g.Contains(s.Group.ToString())) foreach (var k in r) s.Athlete.Ratings.Set(k, v);
        return t;
    }

    static void Tune(Match m)
    {
        foreach (var (k, v) in Tuning)
        {
            var f = typeof(Match).GetField(k); if (f != null) { f.SetValue(m, v); continue; }
            f = typeof(PassMath).GetField(k); if (f != null) { f.SetValue(null, v); continue; }
            f = typeof(PlayCaller).GetField(k); if (f != null) { f.SetValue(null, v); continue; }
            var c = typeof(AttributeConfig).GetField(k) ?? throw new Exception("no such number: " + k); c.SetValue(m.Attr.Config, v);
        }
    }

    // ---------------------------------------------------------------- staged plays

    sealed class Tally
    {
        public int Good, First, Sacked2, Clear, Away, Lost, N, Thrown, Comp, Drop, Int, Pbu, Sack, Pressure, Stuff, Ten, Fum, Td, Tries, Made, Scramble;
        public double[] Air = new double[Bands], Got = new double[Bands], Miss = new double[Bands], Reach = new double[Bands], Hands = new double[Bands], Cost = new double[Bands], Press = new double[Bands];
        public double Yds, ScrYds, SepThrow, ThrowT, Net, Net2;
        public void Add(Tally o) { foreach (var f in typeof(Tally).GetFields()) if (f.FieldType == typeof(double[])) { var x = (double[])f.GetValue(this); var y = (double[])f.GetValue(o); for (int i = 0; i < x.Length; i++) x[i] += y[i]; } else f.SetValue(this, f.FieldType == typeof(int) ? (object)((int)f.GetValue(this) + (int)f.GetValue(o)) : (double)f.GetValue(this) + (double)f.GetValue(o)); }
        public double NetAvg => Net / N; public double Se => Math.Sqrt((Net2 / N - NetAvg * NetAvg) / N);
        public string Line(bool run) => run
            ? $"net {NetAvg,6:0.00} +/-{Se:0.00} | yds {Yds / N,5:0.00} stuffed {P(Stuff, N)} 10+ {P(Ten, N)} fumble {P(Fum, N)} tackles made {P(Made, Tries)}"
            : $"net {NetAvg,6:0.00} +/-{Se:0.00} | yds {Yds / N,5:0.00} comp {P(Comp, Thrown)} drop {P(Drop, Thrown)} broken up {P(Pbu, Thrown)} int {P(Int, Thrown)} sack {P(Sack, N)} pressured {P(Pressure, N)} scramble {P(Scramble, N)} x {ScrYds / Math.Max(1, Scramble):0.0}yd open {SepThrow / Math.Max(1, Thrown):0.00}yd throws at {ThrowT / Math.Max(1, Thrown):0.00}s";
        static string P(double a, double b) => $"{100 * a / Math.Max(1, b),4:0.0}%";
    }

    /// <summary>The person: throws once somebody is clearly open where the ball comes down, sooner or later forces it.</summary>
    static MatchInput Person(Match m)
    {
        var inp = new MatchInput(); double t = m.PlayT; int to = -1;
        if (t < 1) inp.MoveZ = -0.6;
        if (t > 1.1)
        {
            double best = 4.2 - Math.Max(0, t - 1.6) * 1.6; var roles = new[] { OffRole.X, OffRole.Z, OffRole.RB };
            for (int i = 0; i < 3; i++)
            {
                var w = m.O(roles[i]); if (w.B.Down || w.Route.Count == 0) continue;
                double air = D(w, m.QB) / 22 + 0.25, x = w.B.X + w.B.Vx * air, z = w.B.Z + w.B.Vz * air;
                double sep = m.Def.Where(d => !d.B.Down).Min(d => SimMath.Hypot(d.B.X + d.B.Vx * air * 0.7 - x, d.B.Z + d.B.Vz * air * 0.7 - z));
                double sc = Math.Min(sep, 6) + Math.Max(-3, Math.Min(20, z - m.Los)) * 0.05;
                if (sc > best) { best = sc; to = i; }
            }
        }
        inp.PassX = to == 0; inp.PassZ = to == 1; inp.PassRB = to == 2;
        return inp;
    }
    static double D(Player a, Player b) => SimMath.Hypot(a.B.X - b.B.X, a.B.Z - b.B.Z);

    static string Call;   // Call=cover2: this defense every time
    static double Line;   // Line=60: the line in front of the passer (legs)
    static string Only;   // Play=qbdraw: this play every time
    const int Bands = 4;
    static readonly string[] BandName = { "under 8", "8 to 15", "15 to 25", "25 and up" };
    static int Band(double air) => air < 8 ? 0 : air < 15 ? 1 : air < 25 ? 2 : 3;

    static Tally Stage(int g, bool run, bool person, int snaps, Action<TeamInfo, TeamInfo> rate)
    {
        uint seed = (uint)(1000 + g * 37); var h = Even(seed); var w = Even(seed + 5); rate(h, w);
        var m = new Match(h, w, seed, new DrillMode { Kind = run ? DrillKind.Run : DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0); Tune(m);
        var plays = Playbook.Plays.Where(p => (p.Type == PlayType.Run) == run && p.Id != "qbdraw" && p.Id != "fades").Select(p => p.Id).ToArray(); if (Only != null) plays = new[] { Only };
        var calls = DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").Take(11).Select(c => c.Id).ToArray(); if (Call != null) calls = new[] { Call };
        var rng = new Random((int)seed); var a = new Tally(); bool open = false, turn = false, press = false, ran = false, sacked = false, clear = false;
        m.OnTackleTry = t => { if (open) { a.Tries++; if (t.Made) a.Made++; } };
        int band = 0;
        m.OnCatchTry = c => { if (!open) return; int b = Band(c.Air); a.Hands[b]++; a.Miss[b] += c.Miss; a.Reach[b] += c.Reach; a.Cost[b] += c.Cost; };
        for (int i = 0; i < 60 * 60 * 90 && a.N < snaps; i++)
        {
            if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(plays[rng.Next(plays.Length)]); m.ChooseDefense(calls[rng.Next(calls.Length)]); }
            var was = m.Phase; var inp = new MatchInput { Snap = true, Auto = true };
            if (person && was == Phase.Live && m.Ball.Holder == m.QB && !m.Scramble) inp = Person(m);
            m.Tick(inp, Dt);
            if (m.Phase == Phase.Live && was != Phase.Live) { open = true; turn = press = ran = sacked = clear = false; }
            foreach (var e in m.Events)
            {
                if (!open) continue;
                if (e.Text == "SACKED!" || e.Text == "STRIP SACK!") { a.Sack++; sacked = true; }
                if (e.Text == "THROWN AWAY") a.Away++;
                if (e.Text == "BROKEN UP") a.Pbu++;
                if (e.Text == "DROPPED!") a.Drop++;
                if (e.Text == "SCRAMBLE!") { a.Scramble++; ran = true; }
                if (e.Text == "PICKED OFF!") { a.Int++; turn = true; }
                if (e.Text == "DEFENSE RECOVERS!") turn = true;
                if (e.Text == "FUMBLE!" || e.Text == "STRIP SACK!") a.Fum++;
                if (e.Kind == EvKind.Catch) { a.Comp++; a.Got[band]++; }
                if (e.Kind == EvKind.Throw) { a.Thrown++; var fl = m.Ball.Fl; band = Band(SimMath.Hypot(fl.Ex - fl.Sx, fl.Ez - fl.Sz)); a.Air[band]++; a.Press[band] += fl.Pressure; a.ThrowT += m.PlayT; a.SepThrow += Math.Min(10, m.Def.Where(d => !d.B.Down).Min(d => D(d, m.Target))); }
            }
            m.Events.Clear();
            if (open && m.Phase == Phase.Live && !m.Thrown && m.Ball.Holder == m.QB && !press) foreach (var d in m.Def) if (!d.B.Down && d.Eng == null && D(d, m.QB) < 2.5) { press = true; break; }
            // out of trouble: he still has the ball and no free man is within 4 yards any more
            if (open && press && !clear && m.Phase == Phase.Live && !m.Thrown && m.Ball.Holder == m.QB && !m.Def.Any(d => !d.B.Down && d.Eng == null && D(d, m.QB) < 4)) clear = true;
            if (open && m.Phase != Phase.Live)
            {
                open = false; bool td = m.LastEnd == End.Touchdown;
                double gain = turn || m.LastEnd == End.Incomplete ? 0 : td ? 100 - m.Los : m.Drill.LastGain, net = gain - (turn ? 45 : 0);
                a.N++; a.Yds += gain; if (ran) { a.ScrYds += gain; if (gain >= 4) a.Good++; if (gain >= 10 || td) a.First++; if (turn) a.Lost++; } if (press && sacked) a.Sacked2++; if (press && !sacked && (ran || clear)) a.Clear++; a.Net += net; a.Net2 += net * net; if (gain <= .5) a.Stuff++; if (gain >= 10) a.Ten++; if (td) a.Td++; if (press && !run) a.Pressure++;
            }
        }
        return a;
    }

    static Tally Plays(bool run, bool person, int n, Action<TeamInfo, TeamInfo> rate)
    {
        int games = 40; var r = new Tally[games]; Parallel.For(0, games, g => r[g] = Stage(g, run, person, n / games, rate));
        var t = new Tally(); foreach (var x in r) t.Add(x); return t;
    }

    // ---------------------------------------------------------------- whole games: team A has the rating high, team B low

    static string Duel(string what, double hi, double lo, int n)
    {
        double win = 0, m1 = 0, m2 = 0; object gate = new object();
        Parallel.For(0, n, g =>
        {
            uint s = (uint)(1000 + g * 37); var a = Set(Even(s), what, hi); var b = Set(Even(s + 1), what, lo); bool h = g % 2 == 0;
            var m = new Match(h ? a : b, h ? b : a, s, Difficulty.Pro, -1); Tune(m);
            for (int k = 0; k < 400000 && m.Phase != Phase.Final; k++) { m.Tick(default, Dt); m.Events.Clear(); }
            double d = (m.Score.H - m.Score.A) * (h ? 1 : -1);
            lock (gate) { win += d > 0 ? 1 : d == 0 ? .5 : 0; m1 += d; m2 += d * d; }
        });
        return $"{what,-24} {hi} v {lo} | {n} games | win {100 * win / n,5:0.0}% +/-{50 / Math.Sqrt(n):0.0} | margin {m1 / n,6:0.00} +/-{Math.Sqrt((m2 / n - m1 / n * m1 / n) / n):0.00}";
    }

    // ---------------------------------------------------------------- the ten league teams against each other

    static string LeagueRun(int rounds)
    {
        var games = new List<(int H, int A, uint S)>();
        for (int r = 0; r < rounds; r++) for (int i = 0; i < 10; i++) for (int j = i + 1; j < 10; j++) games.Add(r % 2 == 0 ? (i, j, (uint)(100 + games.Count * 31)) : (j, i, (uint)(100 + games.Count * 31)));
        var win = new double[10]; double pts = 0, margin = 0; var t = new StatLine(); object gate = new object();
        Parallel.ForEach(games, g =>
        {
            var m = new Match(League.Build(g.H, g.S), League.Build(g.A, g.S + 5), g.S, Difficulty.Pro, -1); Tune(m);
            for (int k = 0; k < 400000 && m.Phase != Phase.Final; k++) { m.Tick(default, Dt); m.Events.Clear(); }
            int d = m.Score.H - m.Score.A; double w = d > 0 ? 1 : d == 0 ? .5 : 0;
            lock (gate) { win[g.H] += w; win[g.A] += 1 - w; pts += m.Score.H + m.Score.A; margin += Math.Abs(d); foreach (var q in m.Stats.All) t.Add(q.Value); }
        });
        double n = games.Count, each = n / 5;
        return $"{n} games | points {pts / n:0.0} margin {margin / n:0.0} | comp {100.0 * t.Comp / t.Att:0.0}% int {100.0 * t.Int / t.Att:0.0}% yds/att {(double)t.PassYd / t.Att:0.0} drops {t.Drop / n:0.0} sacks {t.Sacked / n:0.00} rush {t.RushYd / (double)t.Car:0.0} yd x {t.Car / n:0.0}\n   wins: "
            + string.Join(", ", Enumerable.Range(0, 10).OrderByDescending(i => win[i]).Select(i => $"{League.Teams[i].Abbr} {100 * win[i] / each:0}%")) + $" (+/-{50 / Math.Sqrt(each):0})";
    }

    /// <summary>Whole games of a team whose passer has this speed against the same team at 78: how often QB DRAW comes up and what it gains.</summary>
    static void Draws(int n, double spd)
    {
        double win = 0, draws = 0, yds = 0, stuffed = 0, ten = 0, plays = 0, pts = 0; object gate = new object();
        Parallel.For(0, n, g =>
        {
            uint s = (uint)(1000 + g * 37); var a = Set(Even(s), "QB.SPD", spd); var b = Even(s + 1); int me = g % 2; var m = new Match(me == 0 ? a : b, me == 0 ? b : a, s, Difficulty.Pro, -1); Tune(m);
            double c = 0, y = 0, st = 0, t = 0, pl = 0, los = 0; bool open = false, draw = false;
            for (int k = 0; k < 400000 && m.Phase != Phase.Final; k++)
            {
                var was = m.Phase; m.Tick(default, Dt); m.Events.Clear();
                if (m.Phase == Phase.Live && was != Phase.Live && m.Poss == me && m.Kick == KickKind.None) { open = true; pl++; draw = m.Play.Id == "qbdraw"; los = m.Los; }
                if (open && m.Phase != Phase.Live) { open = false; if (draw) { double q = Math.Min(100, m.Ball.Z) - los; c++; y += q; if (q <= .5) st++; if (q >= 10) t++; } }
            }
            int d = (m.Score.H - m.Score.A) * (me == 0 ? 1 : -1);
            lock (gate) { win += d > 0 ? 1 : d == 0 ? .5 : 0; draws += c; yds += y; stuffed += st; ten += t; plays += pl; pts += d; }
        });
        Console.WriteLine($"QB speed {spd} v 78 | {n} games | win {100 * win / n:0.0}% +/-{50 / Math.Sqrt(n):0.0} margin {pts / n:0.00} | QB DRAW {draws / n:0.00} a game, {100 * draws / plays:0.0}% of plays | {yds / Math.Max(1, draws):0.0} yd, stopped for nothing {100 * stuffed / Math.Max(1, draws):0}%, 10+ {100 * ten / Math.Max(1, draws):0}%");
    }

    /// <summary>How every throw of the league's games ends, by distance, by pressure and by who is on the receiver.</summary>
    static void Where(int rounds)
    {
        var games = new List<(int H, int A, uint S)>();
        for (int r = 0; r < rounds; r++) for (int i = 0; i < 10; i++) for (int j = i + 1; j < 10; j++) games.Add(r % 2 == 0 ? (i, j, (uint)(100 + games.Count * 31)) : (j, i, (uint)(100 + games.Count * 31)));
        string[] ends = { "caught", "dropped", "broken up", "picked", "out of reach", "out of bounds" }; var c = new Dictionary<string, double[]>(); object gate = new object();
        Parallel.ForEach(games, g =>
        {
            var m = new Match(League.Build(g.H, g.S), League.Build(g.A, g.S + 5), g.S, Difficulty.Pro, -1); Tune(m); var mine = new List<(string[] K, int E, double Cost)>(); string[] key = null; bool open = false; double cost = 0; string hands = "nobody there";
            m.OnCatchTry = t => { cost = t.Cost; hands = t.Contested ? "defender on him" : "open"; };
            for (int k = 0; k < 400000 && m.Phase != Phase.Final; k++)
            {
                m.Tick(default, Dt);
                foreach (var e in m.Events)
                {
                    if (e.Kind == EvKind.Throw && m.Kick == KickKind.None && m.Ball.Fl != null)
                    {
                        var f = m.Ball.Fl; double pr = 0; foreach (var d in m.Def) if (!d.B.Down) pr = Math.Max(pr, PassMath.Pressure(D(d, m.QB), d.Eng == null, d.BlkWin));
                        key = new[] { "all", "length " + BandName[Band(SimMath.Hypot(f.Ex - f.Sx, f.Ez - f.Sz))], pr < .1 ? "calm" : pr < .6 ? "some pressure" : "heavy pressure", m.QB.B.Speed > 2.5 ? "on the move" : "set" }; open = true; cost = 0; hands = "nobody there";
                    }
                    int x = !open ? -1 : e.Kind == EvKind.Catch ? 0 : e.Text == "DROPPED!" ? 1 : e.Text == "BROKEN UP" ? 2 : e.Text == "PICKED OFF!" ? 3 : e.Text == "INCOMPLETE" ? 4 : e.Text == "OUT OF BOUNDS" ? 5 : -1;
                    if (x >= 0) { open = false; mine.Add((key.Append(hands).ToArray(), x, cost)); }
                }
                m.Events.Clear();
            }
            lock (gate) foreach (var (K, E, C) in mine) foreach (var q in K) { if (!c.TryGetValue(q, out var v)) c[q] = v = new double[8]; v[E]++; v[6]++; v[7] += C; }
        });
        double all = c["all"][6];
        foreach (var q in c.OrderBy(x => x.Key)) Console.WriteLine($"{q.Key,-20} {100 * q.Value[6] / all,5:0.0}% of throws | " + string.Join(" ", ends.Select((e, i) => $"{e} {100 * q.Value[i] / q.Value[6]:0.0}")) + $" | catch chance lost {100 * q.Value[7] / q.Value[6]:0.0}");
    }

    /// <summary>The games of RoundRobinTests (24 rounds there), on every core.</summary>
    static string Robin(int rounds)
    {
        var games = new List<(int H, int A)>(); for (int r = 0; r < rounds; r++) for (int h = 0; h < 10; h++) for (int a = 0; a < 10; a++) if (h != a) games.Add((h, a));
        var win = new double[10]; double pts = 0; object gate = new object();
        Parallel.For(0, games.Count, i =>
        {
            var (h, a) = games[i]; int g = i + 1; var m = new Match(League.Build(h, (uint)(g * 11 + 3)), League.Build(a, (uint)(g * 17 + 9)), (uint)(5000 + g * 101), human: -1); Tune(m);
            for (int k = 0; k < 60 * 60 * 30 && m.Phase != Phase.Final; k++) { m.Tick(default, Dt); m.Events.Clear(); }
            double w = m.Score.H > m.Score.A ? 1 : m.Score.H == m.Score.A ? .5 : 0; lock (gate) { win[h] += w; win[a] += 1 - w; pts += m.Score.H + m.Score.A; }
        });
        double each = games.Count / 5.0;
        return $"{games.Count} games, {pts / games.Count:0.0} points | " + string.Join(", ", Enumerable.Range(0, 10).OrderByDescending(i => win[i]).Select(i => $"{League.Teams[i].Abbr} {100 * win[i] / each:0.0}%"));
    }

    // ---------------------------------------------------------------- the rating by itself, no opponent

    static double Sprint(double spd, double acl, bool turbo, double yards, double stop = 0)
    {
        var m = new Match(Even(1), Even(2), 1, Difficulty.Pro, -1); var b = m.Off[5].B; var mv = m.Move;
        b.Athlete = new Athlete { Weight = .9 }; b.Athlete.Ratings.Set(Rating.SPD, spd).Set(Rating.ACL, acl).Set(Rating.AGI, 80);
        mv.RefreshCaps(b); mv.ResetForSnap(b); b.X = 0; b.Z = 0; b.Vx = b.Vz = 0; b.Down = false; b.InContact = false; b.Pedal = false; b.Carrying = false; double t = 0;
        var one = new List<Body> { b };
        while (stop > 0 ? t < stop : b.Z < yards) { mv.UpdateTurbo(b, turbo, true, Dt); mv.Drive(b, 0, b.Caps.Top, Dt, 9); mv.Integrate(one, Dt); t += Dt; if (t > 30) break; }
        return stop > 0 ? b.Z : t;
    }

    static void Curves()
    {
        var A = new Match(Even(1), Even(2), 1, Difficulty.Pro, -1).Attr; double[] v = { 50, 60, 70, 80, 90, 99 };
        Athlete P(Rating r, double x) { var a = new Athlete { Weight = 1 }; foreach (Rating k in Enum.GetValues(typeof(Rating))) a.Ratings.Set(k, 78); a.Ratings.Set(r, x); return a; }
        var even = P(Rating.SPD, 78);
        void Row(string n, Func<double, double> f, string fmt = "0.00") => Console.WriteLine($"{n,-58}" + string.Concat(v.Select(x => f(x).ToString(fmt).PadLeft(8))));
        Console.WriteLine($"{"rating",-58}" + string.Concat(v.Select(x => x.ToString().PadLeft(8))));
        Row("SPD: 40 yards, seconds (ACL 80)", x => Sprint(x, 80, false, 40)); Row("SPD: 40 yards with turbo", x => Sprint(x, 80, true, 40));
        Row("SPD: yards covered in 3 s with turbo", x => Sprint(x, 80, true, 0, 3)); Row("ACL: yards covered in the first second (SPD 80)", x => Sprint(80, x, false, 0, 1)); Row("ACL: 40 yards, seconds (SPD 80)", x => Sprint(80, x, false, 40));
        Row("AGI: speed kept through a 90 degree cut", x => A.CutKeep(P(Rating.AGI, x), Math.PI / 2)); 
        foreach (double d in new[] { 10.0, 20, 35 })
        {
            Row($"ACC: average miss, calm, {d} yd throw", x => 0.7 * .765 * A.ThrowError(P(Rating.ACC, x), d, AttributeModel.ThrowType.Touch, 0, 0));
            Row($"ACC: average miss, rusher in his face, {d} yd", x => 0.7 * .765 * A.ThrowError(P(Rating.ACC, x), d, AttributeModel.ThrowType.Touch, 1, 0));
            Row($"ACC: throws that miss the receiver's reach (1.75 yd), {d} yd", x => 100 * Out(A.ThrowError(P(Rating.ACC, x), d, AttributeModel.ThrowType.Touch, 1, 0) * .7), "0.0");
        }
        Row("PWR: ball speed, yd/s", x => A.ThrowVelocity(P(Rating.PWR, x))); Row("PWR: longest comfortable throw, yd", x => A.MaxThrowDistance(P(Rating.PWR, x)), "0");
        Row("CMP: extra miss from pressure, yd", x => 0.7 * .765 * A.Config.PressureErr * SimMath.Lin(x, A.Config.Composure, true));
        Row("CTH: open catch %", x => 100 * A.CatchChance(P(Rating.CTH, x), AttributeModel.CatchMode.Normal, false, null), "0.0");
        Row("CTH: contested catch % (even defender, before position)", x => { double pc = A.CatchChance(P(Rating.CTH, x), AttributeModel.CatchMode.Normal, false, even), e = pc - A.CatchChance(P(Rating.CTH, x), AttributeModel.CatchMode.Normal, false, null); double pi = A.InterceptionChance(even, AttributeModel.CatchMode.Normal); return 100 * (1 - SimMath.Clamp(pi + .47 - (x - 72) / 180 - e, 0, 1)); }, "0.0");
        Row("PBK+STR: seconds an even rusher (80) is held", x => BlockMath.Hold(BlockMath.Edge(80, x, 88, x + 8), false, .5)); Row("RBK+STR: seconds held on a run", x => BlockMath.Hold(BlockMath.Edge(80, x, 88, x + 8), true, .5));
        Row("TAK: wrap, side on, CPU, BTK 80, %", x => 100 * Tk(x, 80), "0.0"); Row("BTK: the same against TAK 80, %", x => 100 * Tk(80, x), "0.0");
        Row("CAR: fumble multiplier", x => A.FumbleMult(P(Rating.CAR, x))); Row("AWR: seconds to recognize a run", x => A.Recognize(P(Rating.AWR, x))); Row("ZCV: seconds to pick up a man in his zone", x => A.ZoneReact(P(Rating.ZCV, x)));
        Row("JMP: open high catch (person only), %", x => 100 * A.CatchChance(P(Rating.JMP, x), AttributeModel.CatchMode.High, false, null), "0.0");
    }
    static double Tk(double tak, double btk) => Math.Min(ContactMath.TackleCeiling(btk, false), ArcadeRules.TackleMult * ContactMath.TackleContest(new TackleInput { Qt = .85, Approach = 0, Tak = tak, Btk = btk, TWt = 1, CWt = 1, TSpd = 5, CSpd = 5, CAgi = 80, CStr = 75, TStr = 75, Smooth = true }).P);
    static double Out(double half) { int n = 0, o = 0; for (double x = -1; x <= 1; x += .02) for (double z = -1; z <= 1; z += .02) { n++; if (SimMath.Hypot(x * half, z * half) > 1.75) o++; } return (double)o / n; }

    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (a[0].StartsWith("v:")) { Validate(a, int.Parse(a[1])); return; }
        foreach (var x in a.Where(x => x.Contains('='))) { var kv = x.Split('='); if (kv[0] == "Play") { Only = kv[1]; continue; } if (kv[0] == "Call") { Call = kv[1]; continue; } if (kv[0] == "Line") { Line = double.Parse(kv[1]); continue; } Tuning.Add((kv[0], double.Parse(kv[1]))); }
        a = a.Where(x => !x.Contains('=')).ToArray(); var sw = System.Diagnostics.Stopwatch.StartNew();
        if (a[0] == "curves") { Curves(); return; }
        int n = int.Parse(a[1]);
        if (a[0] == "robin") { Console.WriteLine(Robin(n)); return; }
        if (a[0] == "league") { Console.WriteLine(LeagueRun(n)); return; }
        if (a[0] == "throws" || a[0] == "cputhrows")
        {
            // throws 8000 QB.ACC 60 70 80 90 95: completions by how far the ball travels, the stand-in throwing (cputhrows: the CPU)
            foreach (var v in a.Skip(3).Select(double.Parse))
            {
                var t = Plays(false, a[0] == "throws", n, (o, d) => { Set(o, a[2], v); Set(d, a[2], v); });
                Console.WriteLine($"{a[2]} {v} | {t.Line(false)}");
                for (int b = 0; b < Bands; b++) Console.WriteLine($"   {BandName[b],-10} {t.Air[b],5} throws | caught {100 * t.Got[b] / Math.Max(1, t.Air[b]),5:0.0}% +/-{50 / Math.Sqrt(Math.Max(1, t.Air[b])):0.0} | within reach {100 * t.Hands[b] / Math.Max(1, t.Air[b]),5:0.0}% | miss {t.Miss[b] / Math.Max(1, t.Hands[b]):0.00} yd, reach {t.Reach[b] / Math.Max(1, t.Hands[b]):0.00} yd, catch chance lost {100 * t.Cost[b] / Math.Max(1, t.Hands[b]):0.0} | pressure {t.Press[b] / Math.Max(1, t.Air[b]):0.00}");
            }
            return;
        }
        if (a[0] == "legs")
        {
            // legs 8000 QB.SPD 60 70 80 90 95: what the CPU passer's legs get him on pass plays (Play=qbdraw: on that play)
            foreach (var v in a.Skip(3).Select(double.Parse))
            {
                var t = Plays(false, false, n, (o, d) => { Set(o, a[2], v); Set(d, a[2], v); if (Line > 0) Set(o, "OL.PBK+RBK+STR", Line); }); double q = Math.Max(1, t.Pressure), c = Math.Max(1, t.Scramble);
                Console.WriteLine($"{a[2]} {v} | net {t.NetAvg:0.00} +/-{t.Se:0.00} | runs on {100.0 * t.Scramble / t.N:0.0}%: {t.ScrYds / c:0.0} yd, 4+ {100 * t.Good / c:0}%, 10+ {100 * t.First / c:0}%, ball lost {100 * t.Lost / c:0.0}% (+/-{50 / Math.Sqrt(c):0}) | free man on him {100.0 * t.Pressure / t.N:0.0}%: got away {100 * t.Clear / q:0.0}%, not sacked {100 * (1 - t.Sacked2 / q):0.0}% (+/-{50 / Math.Sqrt(q):0.0}) | sack {100.0 * t.Sack / t.N:0.0}% thrown away {100.0 * t.Away / t.N:0.0}% comp {100.0 * t.Comp / Math.Max(1, t.Thrown):0.0}% | all runs: stuffed {100.0 * t.Stuff / t.N:0.0}% 10+ {100.0 * t.Ten / t.N:0.0}%");
            }
            return;
        }
        if (a[0] == "draws") { Draws(n, double.Parse(a[2])); return; }
        if (a[0] == "calls") { Console.WriteLine(string.Join(" ", DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").Take(11).Select(c => c.Id))); return; }
        if (a[0] == "where") { Where(n); return; }
        if (a[0] == "sweep")
        {
            // sweep 8000 pass QB.ACC DL.PRS+STR: yards a play at 60, 70, 80, 90 and 95 (pass, person or run plays)
            foreach (var what in a.Skip(3))
                Console.WriteLine($"{a[2]} {what,-16}" + string.Concat(new[] { 60.0, 70, 80, 90, 95 }.Select(v =>
                { var t = Plays(a[2] == "run", a[2] == "person", n, (o, d) => { Set(o, what, v); Set(d, what, v); }); return $" | {v}: {t.NetAvg:0.00} comp {100.0 * t.Comp / Math.Max(1, t.Thrown):0.0} sack {100.0 * t.Sack / t.N:0.0} scr {100.0 * t.Scramble / t.N:0.0}"; })) + " | net +/-" + (18 / Math.Sqrt(n)).ToString("0.00"));
            return;
        }
        if (a[0] == "lines")
        {
            // lines 8000: every offensive line against every defensive line, both at 60, 78 and 95
            foreach (var kind in new[] { "pass", "run" }) foreach (var ol in new[] { 60.0, 78, 95 }) foreach (var dl in new[] { 60.0, 78, 95 })
            {
                var t = Plays(kind == "run", false, n, (o, d) => { Set(o, "OL.PBK+RBK+STR", ol); Set(d, "DL.PRS+BSH+STR", dl); });
                Console.WriteLine($"{kind} OL {ol} v DL {dl} | {t.Line(kind == "run")}");
            }
            return;
        }
        double lo = double.Parse(a[2]), hi = double.Parse(a[3]);
        foreach (var what in a.Skip(4))
        {
            if (a[0] == "duel") { Console.WriteLine(Duel(what, hi, lo, n)); continue; }
            bool run = a[0] == "run", person = a[0] == "person"; Tally l = null, h = null;
            foreach (var v in new[] { lo, hi })
            {
                var t = Plays(run, person, n, (o, d) => { Set(o, what, v); Set(d, what, v); });
                Console.WriteLine($"{a[0]} {what,-20} {v,3} | {t.Line(run)}"); if (v == lo) l = t; else h = t;
            }
            Console.WriteLine($"  => {what} {lo} to {hi} on {a[0]} plays: {h.NetAvg - l.NetAvg:+0.00;-0.00} yards a play +/-{Math.Sqrt(l.Se * l.Se + h.Se * h.Se):0.00}");
        }
        Console.Error.WriteLine($"{sw.Elapsed.TotalSeconds:F0}s");
    }
}
