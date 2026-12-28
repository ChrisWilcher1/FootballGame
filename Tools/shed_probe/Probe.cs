using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

/// <summary>What the SHED flick (Dec 28) is worth: a bot plays one lineman every snap and only his way off a block differs. See README.md.</summary>
static class Probe
{
    const double Dt = 1.0 / 60;

    sealed class Tally { public int Plays, Blocks, Shed, Held, Sacks, Points, HisTackles; public double OnBlock, Yards; }

    static Tally Game(uint seed, string pol, int bsh)
    {
        var g = new Tally();
        var m = new Match(League.Build((int)(seed % 10), seed), League.Build((int)((seed + 3) % 10), seed + 5), seed, Difficulty.Pro, human: 0);
        if (bsh > 0) m.Teams[0].Defense[(int)DefRole.DL].Athlete.Ratings.Set(Rating.BSH, bsh);
        var rng = new Random((int)seed); var hands = new Random((int)seed ^ 0x5bd1);
        double los = 0, block = 0, flickAt = 0; bool was = false, armed = false, press = true; int tick = 0;
        m.OnTackleTry = t => { if (t.Human && t.Made) g.HisTackles++; };
        for (int i = 0; i < 60 * 60 * 40 && m.Phase != Phase.Final; i++)
        {
            tick++;
            if (m.Phase == Phase.PlayCall)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) m.ChooseOffense(new[] { "curl", "dive", "sweep", "slants" }[rng.Next(4)]);
                if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[rng.Next(DefenseCalls.Calls.Length)].Id);
            }
            var me = m.CtrlOf(0); var h = m.Ball.Holder; int line = (int)DefRole.DL;
            var inp = new MatchInput { Snap = true, Auto = true };
            bool mine = m.Kick == KickKind.None && m.DefHuman && !m.OffHuman;
            if (mine && m.Phase == Phase.PreSnap && me != m.Def[line]) inp = new MatchInput { Select = line + 1 };
            bool live = mine && m.Phase == Phase.Live;
            if (live && !was) { was = true; los = m.Los; g.Plays++; block = 0; armed = false; press = true; }
            if (live && me != null && h != null && h.Offense)
            {
                double dx = h.B.X - me.B.X, dz = h.B.Z - me.B.Z, d = Math.Max(1e-6, Math.Sqrt(dx * dx + dz * dz));
                inp = new MatchInput { MoveX = dx / d, MoveZ = dz / d, Turbo = d > 3 };
                if (Match.IsBlocked(me))
                {
                    if (block == 0) { g.Blocks++; armed = true; flickAt = pol == "late" ? 1 : Math.Max(0, 0.3 + 0.1 * Math.Sqrt(-2 * Math.Log(1 - hands.NextDouble())) * Math.Cos(2 * Math.PI * hands.NextDouble())); }
                    block += Dt; g.OnBlock += Dt;
                    bool go = pol == "spam" ? tick % 12 == 0 : pol != "push" && armed && block >= flickAt;
                    if (go) { inp.Flick = inp.Pick = true; inp.JukeDir = (dx < 0 ? -1 : 1) * (pol == "wrong" ? -1 : 1); armed = false; }
                }
                else { block = 0; if (press && d < 2 && !me.B.Down && !me.Lunge) { inp.Action = true; press = false; } if (d > 3) press = true; }
            }
            m.Tick(inp, Dt);
            foreach (var e in m.Events)
            {
                if (e.Text == "SHED!") g.Shed++;
                if (e.Text == "HE HELD ON") g.Held++;
                if (was && (e.Text == "SACKED!" || e.Text == "STRIP SACK!")) g.Sacks++;
            }
            m.Events.Clear();
            if (was && m.Phase != Phase.Live) { was = false; if (m.LastEnd != End.Incomplete) g.Yards += Math.Max(-20, Math.Min(100, m.Ball.Z) - los); }
        }
        g.Points = m.Score.A;
        return g;
    }

    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        int n = int.Parse(a[0]);
        var rated = a.Length > 2 ? a[2].Split(',').Select(int.Parse).ToArray() : new[] { 0 };
        foreach (var pol in a[1].Split(',')) foreach (int bsh in rated)
        {
            var r = new Tally[n];
            Parallel.For(0, n, i => r[i] = Game((uint)(1000 + i * 37), pol, bsh));
            double S(Func<Tally, double> f) => r.Sum(f);
            double tries = S(x => x.Shed + x.Held);
            Console.WriteLine($"{pol,-6} {(bsh > 0 ? "BSH " + bsh : "own BSH")}  games {n}  blocks {S(x => x.Blocks):0}  seconds on each {S(x => x.OnBlock) / S(x => x.Blocks):0.00}  sheds {S(x => x.Shed):0} of {tries:0} = {100 * S(x => x.Shed) / Math.Max(1, tries):0}%" +
                $"  sacks/g {S(x => x.Sacks) / n:0.00}  his tackles/g {S(x => x.HisTackles) / n:0.00}  yd/play {S(x => x.Yards) / S(x => x.Plays):0.00}  allowed {S(x => x.Points) / n:0.00}");
        }
    }
}
