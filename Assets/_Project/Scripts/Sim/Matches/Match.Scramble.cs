using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// Phase 2, milestone 3: a CPU passer under pressure. He feels the rush (Awareness), then steps up inside an edge
    /// rusher or gets out away from an inside one, still looking to throw, and runs when that is the better play.
    /// </summary>
    public sealed partial class Match
    {
        enum PocketMove { Set, StepUp, Escape }

        bool _qbTuck;
        PocketMove _pocket; double _pocketT, _felt, _escSide, _tuckAsk, _laneT, _laneX;

        /// <summary>Yards to spare (see PathRoom) the slowest and the fastest passers want before they run.</summary>
        public double TuckRoomSlow = 2, TuckRoomFast = 0.6;
        /// <summary>Chance a passer with no legs, and one with the best, takes the room each time he looks.</summary>
        public double TuckMin = 0.3, TuckMax = 1;

        /// <summary>Yards to spare below which he gives up a run that hasn't reached the line.</summary>
        public double PullUp = 0;

        /// <summary>Seconds a passer with 50 and with 99 Awareness needs to feel the rush, and the share of his speed a pocket
        /// passer and a runner get out with.</summary>
        public double FeelSlow = 0.1, FeelSharp = 0.05, EscapeSlow = 0.8, EscapeFast = 1;

        /// <summary>Share of his top speed a free defender is counted on to close at when the passer judges a lane. At 0.5 he
        /// believed in lanes that shut on him: fewer than half his runs made 4 yards.</summary>
        public double CloseK = 0.75;

        /// <summary>Yards sooner than a pocket passer that the fastest one starts away from a free rusher.</summary>
        public double Early = 3;

        void ResetPocket() { _pocket = PocketMove.Set; _pocketT = -9; _felt = 0; _escSide = 0; _tuckAsk = -9; _laneT = -9; }

        /// <summary>How long the rush is on him before he does something about it (Awareness).</summary>
        double FeelTime(Player qb) => Level(qb).Feel * SimMath.Lerp(FeelSlow, FeelSharp, SimMath.Clamp((Eff(qb, Rating.AWR) - 50) / 49, 0, 1));

        /// <summary>A rusher has nearly beaten his block right in front of him.</summary>
        bool Collapsing(Player qb)
        {
            foreach (var d in Def) if (d.Eng != null && !d.B.Down && d.BlkWin > 0.55 && Dist(d, qb) < 2.8) return true;
            return false;
        }

        double Legs(Player qb) => SimMath.Clamp((Eff(qb, Rating.SPD) - 58) / 22, 0, 1);

        /// <summary>The nearest free defender to a spot, in yards.</summary>
        double RoomAt(double x, double z)
        {
            double m = 99;
            foreach (var d in Def) if (!d.B.Down && d.Eng == null) m = Math.Min(m, SimMath.Hypot(d.B.X - x, d.B.Z - z));
            return m;
        }

        /// <summary>Moves him away from the rush once he has felt it. False: he stays where he is.</summary>
        bool PocketStep(Player qb, Player pr, double pres, double dt)
        {
            var b = qb.B;
            // a passer with legs gets going while the free man is still a step farther off
            if (pr == null)
            {
                double near = 5 + Early * Legs(qb);
                foreach (var d in Def) { if (d.B.Down || d.Eng != null || d.Job.Type != JobType.Rush) continue; double k = Dist(d, qb); if (k < near) { near = k; pr = d; } }
                if (pr != null) pres = 0.3;
            }
            _felt = pres > 0.2 || Collapsing(qb) ? _felt + dt : Math.Max(0, _felt - dt * 2);
            if (Play.Screen || Play.Fake != FakeKind.None) return false;
            if (pr != null && _felt > FeelTime(qb) && PlayT - _pocketT > 0.4)
            {
                _pocketT = PlayT;
                double dx = pr.B.X - b.X, dz = pr.B.Z - b.Z;
                bool edge = Math.Abs(dx) > dz * 0.9;
                if (_pocket != PocketMove.Escape && edge && b.Z < Los - 3 && RoomAt(b.X, b.Z + 2.5) > 2) _pocket = PocketMove.StepUp;
                else
                {
                    double side = dx > 0 ? -1 : 1;
                    if (Math.Abs(b.X + side * 4) > Field.HalfWidth - 1 || RoomAt(b.X + side * 4, b.Z) < 2.2) side = -side;
                    if (Math.Abs(b.X + side * 4) < Field.HalfWidth - 1 && RoomAt(b.X + side * 4, b.Z) > 2.2) { _pocket = PocketMove.Escape; _escSide = side; }
                }
            }
            if (_pocket == PocketMove.Set) return false;
            if (_pocket == PocketMove.StepUp)
            {
                if (PlayT - _pocketT > 0.6) { _pocket = PocketMove.Set; return false; }
                Move.MoveToward(b, b.X, Math.Min(Los - 1.8, b.Z + 2), 5.2 * Rules.ArcadeRules.SpeedScale, dt);
                return true;
            }
            // out of the pocket: away from the man first, then drifting toward the line, eyes downfield
            double edgeX = Field.HalfWidth - 2;
            Move.MoveToward(b, SimMath.Clamp(b.X + _escSide * 5, -edgeX, edgeX), Math.Min(Los - 1.5, b.Z + (_felt > 0 ? 0 : 1.5)), b.Caps.Top * SimMath.Lerp(EscapeSlow, EscapeFast, Legs(qb)), dt, 9);
            return true;
        }

        /// <summary>A throw this much better than his usual minimum keeps him from running (out of the pocket he is already moving).</summary>
        double RunOver(double pres) => _pocket == PocketMove.Escape ? EscapeRun : pres * 0.5;
        public double EscapeRun = 5;

        /// <summary>Yards past the line the run has to be worth before he takes it over staying a passer: with the rush on
        /// him, and with time to throw.</summary>
        public double RunWorthHot = 5, RunWorthCalm = 4;

        /// <summary>
        /// He takes off when the rush has reached him, or when he has looked and nobody is worth the throw, and
        /// the room in front of him is worth the run. His speed counts through the room (PathRoom), not as a wish to run, so a
        /// fast passer gets away more often and farther but still throws to an open man.
        /// </summary>
        bool WantsToRun(Player qb, double t)
        {
            if (_passT0 >= 0 && t < _passT0 + 1.3) return false;   // a trick pass: he looks for the throw first
            if (PlayT - _tuckAsk < 0.4) return false;
            double k = Legs(qb);
            bool hot = _pocket == PocketMove.Escape || t > 1.2 && _felt > FeelTime(qb);
            double need = SimMath.Lerp(TuckRoomSlow, TuckRoomFast, k);
            if (BestLane(qb, out double x) < need || RunYards(qb, x) < (hot ? RunWorthHot : RunWorthCalm)) return false;
            _tuckAsk = PlayT;
            return Rng.Next() < SimMath.Lerp(TuckMin, TuckMax, k);
        }

        /// <summary>Yards past the line he can count on along this lane before somebody free gets to him.</summary>
        double RunYards(Player qb, double x)
        {
            double yards = 0;
            for (int i = 2; i <= 12 && PathRoom(qb, x, Los + i) > 0; i += 2) yards = i;
            return yards;
        }

        /// <summary>How far off its straight line the closest defender is when a passer runs to this spot: free men close in on
        /// it while he runs, blocked ones and their blockers only fill the space they stand in.</summary>
        double PathRoom(Player qb, double x, double z)
        {
            double dx = x - qb.B.X, dz = z - qb.B.Z, len = SimMath.Hypot(dx, dz); bool te = Playbook.NeedsTe(Play); double v = qb.B.Caps.Top * 0.85, m = 99;
            double going = len < 1e-6 ? v : (qb.B.Vx * dx + qb.B.Vz * dz) / len, start = SimMath.Clamp((v - going) / v, 0, 1.6) * 0.3;   // a standing start costs him
            for (int i = 1; i <= 4; i++)
            {
                double px = qb.B.X + dx * i / 4, pz = qb.B.Z + dz * i / 4, t = len * i / 4 / v + start;
                foreach (var d in Def)
                {
                    if (d.B.Down) continue;
                    double k = SimMath.Hypot(d.B.X + d.B.Vx * 0.15 - px, d.B.Z + d.B.Vz * 0.15 - pz);
                    // a blocked man starts when he gets loose, a man in coverage once he has seen it; against a tight end the man
                    // who keeps the edge is looking at him already
                    double late = d.Eng != null ? 0.15 + (1 - d.BlkWin) * d.BlkHold * 0.7 : d.Job.Type == JobType.Rush ? 0 : te && d.B.Z < Los + 7 ? 0.15 : 0.7;
                    m = Math.Min(m, k - (d.Eng != null ? 0.4 : 0) - SimMath.Clamp(t - late, 0, 1.2) * d.B.Caps.Top * CloseK);
                }
            }
            return m;
        }

        /// <summary>The way past the line with the most to spare: up the middle, through either gap or around either end.</summary>
        double BestLane(Player qb, out double laneX, double keep = 99)
        {
            double best = -99; laneX = qb.B.X;
            if (keep < 99) { best = PathRoom(qb, keep, Los + 1.5) + 0.7; laneX = keep; }   // he doesn't change his mind for nothing
            for (int i = -4; i <= 4; i++)
            {
                double x = SimMath.Clamp(qb.B.X + i * 2.5, -Field.HalfWidth + 1, Field.HalfWidth - 1), m = PathRoom(qb, x, Los + 1.5) - Math.Abs(i) * 0.15;   // straight ahead is quicker
                if (m > best) { best = m; laneX = x; }
            }
            return best;
        }

        /// <summary>Runs for the best way past the line, looking again a few times a second; once he crosses it he is a ball
        /// carrier (SCRAMBLE).</summary>
        void QbTakeOff(Player qb, double dt)
        {
            if (PlayT - _laneT > 0.2)
            {
                double room = BestLane(qb, out _laneX, _laneT < 0 ? 99 : _laneX);
                _laneT = PlayT;
                // it has closed on him with the line still a way off: he pulls up and is a passer on the move again
                if (room < PullUp && Play.Id != "qbdraw" && qb.B.Z < Los - 1.5)
                {
                    _qbTuck = false; _laneT = -9; _tuckAsk = PlayT; _pocket = PocketMove.Escape; _pocketT = PlayT;
                    _escSide = Math.Abs(_laneX - qb.B.X) > 1 ? Math.Sign(_laneX - qb.B.X) : _escSide == 0 ? (qb.B.X > 0 ? -1 : 1) : _escSide;
                }
            }
            Move.MoveToward(qb.B, _laneX, Los + 3, qb.B.Caps.Top, dt, 9);
        }
    }
}
