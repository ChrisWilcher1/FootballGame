using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

/// <summary>
/// Pass probe: a person's throw, made many times over. Every snap is played the same way up to the throw (same seed, same
/// play, same receiver, same moment), then thrown in a different way: tapped, held, or placed in some direction, with the
/// left thumb at rest or still pushing. Uses only the public input, so the same file measures any version. See README.md.
/// </summary>
static class Probe
{
    const double Dt = 1.0 / 60;
    enum Lay { Trail, Top, Side }

    sealed class Way
    {
        public string Name; public bool Hold; public int Power; public double Ax, Az;      // Az + = downfield
        public bool Away;          // placed Ax yards to the side away from the nearest defender
        public double Stick = 0;   // left thumb: 0 at rest, +1 pushed up the field from before the throw until the catch
        public double StickX = 0;
        public bool Turbo;
    }

    sealed class Res
    {
        public bool Thrown, Caught, Int, Pbu, Drop, InReach; public double Air, T, Off, OffZ, Sep, SepSpot, Gain, After, High, Top; public Lay Lay; public double From, Lane = 9, Room = 99, Near = 99; public double SpeedAtCatch;
    }

    static double Near(Match m, double x, double z, out Player who)
    {
        who = null; double b = 99; foreach (var d in m.Def) { if (d.B.Down) continue; double k = SimMath.Hypot(d.B.X - x, d.B.Z - z); if (k < b) { b = k; who = d; } }
        return b;
    }

    // looked up by name, so that versions without them still build
    static readonly MethodInfo SpotOf = typeof(Match).GetMethod("PredictPass"), RoomOf = typeof(Match).GetMethod("SpotRoom");

    static readonly string[] Plays = Playbook.Plays.Where(p => p.Type == PlayType.Pass && !p.Screen && !p.PlayAction && p.Id != "qbdraw" && p.Id != "fades" && p.Cat.ToString() != "Trick").Select(p => p.Id).ToArray();
    static readonly string[] Calls = DefenseCalls.Calls.Where(c => !c.Goal && c.Id != "prevent").Select(c => c.Id).ToArray();

    static Res One(uint seed, Way w)
    {
        var rng = new Random((int)seed);
        var m = new Match(League.Build((int)(seed % 10), seed), League.Build((int)((seed + 3) % 10), seed + 5), seed, new DrillMode { Kind = DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
        string play = Plays[rng.Next(Plays.Length)], call = Calls[rng.Next(Calls.Length)];
        foreach (var (k, v) in Set) typeof(Match).GetField(k).SetValue(m, v);
        double minT = 1.1 + rng.NextDouble() * 0.9;
        var r = new Res(); Player to = null; Flight fl = null; double catchZ = 0;
        for (int i = 0; i < 60 * 40; i++)
        {
            if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(play); m.ChooseDefense(call); }
            var inp = new MatchInput { Snap = m.Phase == Phase.PreSnap };
            bool threw = to != null;
            if (m.Phase == Phase.Live && !threw && m.PlayT >= minT && m.Ball.Holder == m.Passer)
            {
                double best = -99; Player pick = null; int pi = 0; var c = new[] { m.Off[(int)OffRole.X], m.Off[(int)OffRole.Z], m.Off[(int)OffRole.RB] };
                for (int k = 0; k < 3; k++)
                {
                    var e = c[k]; if (e.Route.Count == 0 || e.B.Down || e.B.Z < m.Los + 3) continue;
                    double s = Math.Min(5, Near(m, e.B.X, e.B.Z, out _)); if (s > best) { best = s; pick = e; pi = k; }
                }
                if (pick != null && (best > 1.8 || m.PlayT > 2.6))
                {
                    to = pick; r.Near = best; r.From = SimMath.Hypot(to.B.X - m.Passer.B.X, to.B.Z - m.Passer.B.Z);
                    foreach (var d in m.Def)
                    {
                        double lx = to.B.X - m.Passer.B.X, lz = to.B.Z - m.Passer.B.Z, u = ((d.B.X - m.Passer.B.X) * lx + (d.B.Z - m.Passer.B.Z) * lz) / (lx * lx + lz * lz);
                        if (!d.B.Down && d.Eng == null && u > 0.2 && u < 0.85) r.Lane = Math.Min(r.Lane, SimMath.Hypot(m.Passer.B.X + lx * u - d.B.X, m.Passer.B.Z + lz * u - d.B.Z));
                    }
                    inp.PassX = pi == 0; inp.PassZ = pi == 1; inp.PassRB = pi == 2; inp.PassBullet = w.Hold; inp.BulletPower = w.Power;
                    Near(m, to.B.X, to.B.Z, out var dn);
                    inp.AimX = w.Away && dn != null ? (dn.B.X > to.B.X ? -1 : 1) * w.Ax : w.Ax; inp.AimZ = w.Az;
                    if (dn != null) { double dz = dn.B.Z - to.B.Z; r.Lay = dz < -0.7 ? Lay.Trail : dz > 0.7 ? Lay.Top : Lay.Side; }
                    if (RoomOf != null) r.Room = (double)RoomOf.Invoke(m, new[] { SpotOf.Invoke(m, SpotOf.GetParameters().Length == 5 ? new object[] { to, w.Hold, inp.AimX, inp.AimZ, w.Power / 100.0 } : new object[] { to, w.Hold, inp.AimX, inp.AimZ }), w.Hold });
                    threw = true;
                }
            }
            if (threw && m.Phase == Phase.Live && m.Ball.Holder == null | m.Ball.Holder == m.Passer) { inp.MoveZ = w.Stick; inp.MoveX = w.StickX; inp.Turbo = w.Turbo; }
            double pre = m.Ball.Fl != null && fl != null ? m.Ball.Fl.t : -1;
            double bx = to?.B.X ?? 0, bz = to?.B.Z ?? 0, bv = to?.B.Speed ?? 0;
            var was = m.Phase;
            m.Tick(inp, Dt);
            if (m.Ball.Fl != null && fl == null && to != null) { fl = m.Ball.Fl; r.Thrown = true; r.Air = SimMath.Hypot(fl.Ex - fl.Sx, fl.Ez - fl.Sz); r.T = fl.T; r.Top = fl.H; }
            if (pre >= 0 && m.Ball.Fl == null)
            {
                r.Off = SimMath.Hypot(fl.Ex - to.B.X, fl.Ez - to.B.Z); r.OffZ = fl.Ez - to.B.Z; r.InReach = r.Off < 1.75; r.SpeedAtCatch = bv;
                r.Sep = Near(m, to.B.X, to.B.Z, out _); r.SepSpot = Near(m, fl.Ex, fl.Ez, out _);
            }
            foreach (var e in m.Events)
            {
                if (e.Kind == EvKind.Catch) { r.Caught = true; catchZ = e.Z; }
                if (e.Text == "PICKED OFF!") r.Int = true;
                if (e.Text == "BROKEN UP" || e.Text == "SWATTED!") r.Pbu = true;
                if (e.Text == "DROPPED!") r.Drop = true;
            }
            m.Events.Clear();
            if (was == Phase.Live && m.Phase != Phase.Live)
            {
                if (r.Caught && !r.Int) { double g = m.LastEnd == End.Touchdown ? 100 - m.Drill.Los : m.Drill.LastGain; r.Gain = g; r.After = g + m.Drill.Los - catchZ; }
                return r;
            }
        }
        return r;
    }

    static readonly List<(string, double)> Set = new List<(string, double)>();   // Name=value on the command line: any public number of Match

    static void Row(string name, IReadOnlyList<Res> s)
    {
        if (s.Count == 0) return;
        double P(Func<Res, bool> f) => 100.0 * s.Count(f) / s.Count; double A(Func<Res, double> f) => s.Average(f);
        var c = s.Where(x => x.Caught && !x.Int).ToList();
        Console.WriteLine($"{name,-34}{s.Count,6}{P(x => x.InReach),8:0}%{P(x => x.Caught && !x.Int),7:0}%{P(x => x.Pbu),6:0}%{P(x => x.Int),6:0.0}%{P(x => x.Drop),6:0}%{A(x => x.OffZ),8:0.0}{A(x => x.Off),7:0.0}{A(x => x.Sep),7:0.0}{A(x => x.SepSpot),7:0.0}{A(x => x.Air),7:0.0}{A(x => x.T),7:0.00}{A(x => x.Top),6:0.0}{(c.Count > 0 ? c.Average(x => x.SpeedAtCatch) : 0),7:0.0}{(c.Count > 0 ? c.Average(x => x.After) : 0),7:0.0}{A(x => x.Gain),7:0.0}");
    }

    // the play calls the CPU would make in the person's place
    static readonly MethodInfo OffCall = typeof(Match).GetMethod("CpuOffCall", BindingFlags.NonPublic | BindingFlags.Instance), DefCall = typeof(Match).GetMethod("CpuDefCall", BindingFlags.NonPublic | BindingFlags.Instance);

    /// <summary>Whole games: the same person at the stick (throws to the most open man, runs and plays defense as the CPU does), against the CPU.</summary>
    static void Games(int n)
    {
        Console.WriteLine($"{"",-34}{"points",7}{"allowed",8}{"wins",6}{"att",6}{"comp",7}{"int",6}{"yd/att",8}{"  the CPU's own"}");
        foreach (var way in new[] { "cpu", "tap", "tap, thumb still pushing up", "hold", "hold half", "hold full", "right way", "always up" })
        {
            var o = new double[n][];
            Parallel.For(0, n, g =>
            {
                uint seed = (uint)(500 + g * 13); var m = new Match(League.Build(g % 10, seed), League.Build((g + 3) % 10, seed + 5), seed, human: 0);
                foreach (var (k, v) in Set) typeof(Match).GetField(k).SetValue(m, v);
                bool push = way.Contains("pushing"); int guard = 0; var men = new[] { new HashSet<RosterSpot>(), new HashSet<RosterSpot>() };
                while (m.Phase != Phase.Final && guard++ < 60 * 60 * 40)
                {
                    if (m.NeedConvChoice) m.ChooseConversion(false);
                    if (m.NeedOffenseCall) m.ChooseOffense((string)OffCall.Invoke(m, null));
                    if (m.NeedDefenseCall) m.ChooseDefense((string)DefCall.Invoke(m, null));
                    var inp = new MatchInput { Auto = true, Snap = m.Phase == Phase.PreSnap };
                    if (way != "cpu" && m.Phase == Phase.Live && m.HumanOnOffense && m.Kick == KickKind.None && m.Play != null && m.Play.Type == PlayType.Pass && !m.Play.TrickPass)
                    {
                        if (m.Ball.Holder == m.Passer && !m.Scramble && !m.Thrown && m.PlayT < 4)
                        {
                            inp.Auto = false;
                            double best = -99; Player pick = null; int pi = 0; var c = new[] { m.Off[(int)OffRole.X], m.Off[(int)OffRole.Z], m.Off[(int)OffRole.RB] };
                            for (int k = 0; k < 3; k++) { var e = c[k]; if (e.Route.Count == 0 || e.B.Down || e.B.Z < m.Los + 2 && m.PlayT < 2.6) continue; double s = Math.Min(5, Near(m, e.B.X, e.B.Z, out _)); if (s > best) { best = s; pick = e; pi = k; } }
                            double rush = m.Def.Where(d => !d.B.Down && d.Eng == null && d.Job.Type == JobType.Rush).Select(d => SimMath.Hypot(d.B.X - m.Passer.B.X, d.B.Z - m.Passer.B.Z)).DefaultIfEmpty(9).Min();
                            if (pick != null && m.PlayT > 1.2 && (best > 2.2 || m.PlayT > 2.6 || rush < 3.2))
                            {
                                inp.PassX = pi == 0; inp.PassZ = pi == 1; inp.PassRB = pi == 2; inp.PassBullet = way.StartsWith("hold"); inp.BulletPower = way == "hold full" ? 100 : way == "hold half" ? 50 : 0;
                                Near(m, pick.B.X, pick.B.Z, out var dn);
                                if (way == "always up") inp.AimZ = 5;
                                if (way == "right way" && dn != null)
                                {
                                    double dz = dn.B.Z - pick.B.Z, dx = dn.B.X - pick.B.X;
                                    if (dz < -0.7) inp.AimZ = 4; else if (dz > 0.7 && Math.Abs(dx) < dz) { inp.AimZ = -3.5; inp.PassBullet = true; } else { inp.AimX = dx > 0 ? -3.5 : 3.5; inp.PassBullet = true; }
                                }
                                if (push) inp.MoveZ = 1;
                            }
                        }
                        else if (m.Thrown && m.Ball.Fl != null) { inp.Auto = false; if (push) { inp.MoveZ = 1; inp.Turbo = true; } }
                    }
                    var was = m.Phase; m.Tick(inp, Dt); m.Events.Clear();
                    if (was != Phase.Live && m.Phase == Phase.Live) foreach (var p in m.All) if (p.Spot != null) men[p.TeamIdx].Add(p.Spot);
                }
                var a = Line(m, men[0]); var b = Line(m, men[1]);
                o[g] = new double[] { m.Score.H, m.Score.A, m.Score.H > m.Score.A ? 1 : 0, a.Att, a.Comp, a.Int, a.PassYd, b.Att, b.Comp, b.Int, b.PassYd };
            });
            double S(int i) => o.Sum(x => x[i]);
            Console.WriteLine($"{way,-34}{S(0) / n,7:0.0}{S(1) / n,8:0.0}{100 * S(2) / n,5:0}%{S(3) / n,6:0.0}{100 * S(4) / S(3),6:0}%{100 * S(5) / S(3),5:0.0}%{S(6) / S(3),8:0.0}   {100 * S(8) / S(7):0}%, {100 * S(9) / S(7):0.0}%, {S(10) / S(7):0.0} yd/att");
        }
    }

    static StatLine Line(Match m, HashSet<RosterSpot> men) { var t = new StatLine(); foreach (var kv in m.Stats.All) if (men.Contains(kv.Key)) t.Add(kv.Value); return t; }

    static void Main(string[] a)
    {
        foreach (var x in a.Where(x => x.Contains('='))) Set.Add((x.Split('=')[0], double.Parse(x.Split('=')[1])));
        a = a.Where(x => !x.Contains('=')).ToArray();
        int n = a.Length > 0 ? int.Parse(a[0]) : 2000; bool lay = a.Contains("lay"), far = a.Contains("far"), room = a.Contains("room"), near = a.Contains("near"); string only = a.Skip(1).FirstOrDefault(x => x != "lay" && x != "far" && x != "room" && x != "near");
        if (only == "games") { Games(n); return; }
        var ways = new List<Way>
        {
            new Way { Name = "tap" }, new Way { Name = "tap, stick up", Stick = 1 }, new Way { Name = "tap, stick up + turbo", Stick = 1, Turbo = true }, new Way { Name = "tap, stick right", StickX = 1 },
            new Way { Name = "hold", Hold = true }, new Way { Name = "hold, stick up", Hold = true, Stick = 1 },
            new Way { Name = "hold half", Hold = true, Power = 50 }, new Way { Name = "hold full", Hold = true, Power = 100 },
            new Way { Name = "full, swipe up 60 pt", Hold = true, Power = 100, Az = 5 }, new Way { Name = "full, swipe down 60 pt", Hold = true, Power = 100, Az = -5 },
            new Way { Name = "swipe up 30 pt", Hold = true, Az = 2.5 }, new Way { Name = "swipe up 60 pt", Hold = true, Az = 5 }, new Way { Name = "swipe up 60 pt, stick up", Hold = true, Az = 5, Stick = 1 },
            new Way { Name = "swipe down 30 pt", Hold = true, Az = -2.5 }, new Way { Name = "swipe down 60 pt", Hold = true, Az = -5 }, new Way { Name = "swipe down 60 pt, stick up", Hold = true, Az = -5, Stick = 1 },
            new Way { Name = "swipe away 30 pt", Hold = true, Ax = 2.5, Away = true }, new Way { Name = "swipe away 60 pt", Hold = true, Ax = 5, Away = true },
            new Way { Name = "lob up 30 pt", Az = 2.5 }, new Way { Name = "lob up 60 pt", Az = 5 }, new Way { Name = "lob down 30 pt", Az = -2.5 }, new Way { Name = "lob down 60 pt", Az = -5 },
            new Way { Name = "lob away 60 pt", Ax = 5, Away = true },
        };
        Console.WriteLine($"{"",-34}{"throws",6}{"reach",9}{"catch",8}{"pbu",7}{"int",7}{"drop",7}{"long by",8}{"off by",7}{"sep",7}{"spot",7}{"air",7}{"secs",7}{"high",6}{"speed",7}{"after",7}{"yards",7}");
        foreach (var w in ways)
        {
            if (only != null && w.Name != only) continue;
            var res = new Res[n]; Parallel.For(0, n, i => res[i] = One((uint)(1000 + i * 7), w));
            var t = res.Where(x => x.Thrown).ToList(); Row(w.Name, t);
            if (far) foreach (var (lo, hi) in new[] { (0, 14), (14, 20), (20, 99) }) Row($"   receiver {lo}-{hi} yd away", t.Where(x => x.From >= lo && x.From < hi).ToList());
            if (far) { Row("   a defender in the lane", t.Where(x => x.Lane < 1.5).ToList()); Row("   clear lane", t.Where(x => x.Lane >= 1.5).ToList()); }
            if (room) foreach (var (lo, hi) in new[] { (-99, -12), (-12, -9), (-9, -7), (-7, -5), (-5, -3), (-3, -1), (-1, 1), (1, 99) }) Row($"   room {lo} to {hi} yd", t.Where(x => x.Room >= lo && x.Room < hi).ToList());
            if (near) foreach (var (lo, hi) in new[] { (0.0, 2.0), (2.0, 3.0), (3.0, 4.5), (4.5, 9.0) }) Row($"   defender {lo}-{hi} yd from him", t.Where(x => x.Near >= lo && x.Near < hi).ToList());
            if (lay) foreach (Lay l in Enum.GetValues(typeof(Lay))) Row("   defender " + (l == Lay.Trail ? "trailing" : l == Lay.Top ? "over the top" : "level"), t.Where(x => x.Lay == l).ToList());
        }
    }
}
