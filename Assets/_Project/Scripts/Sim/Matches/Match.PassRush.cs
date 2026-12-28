using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>How a pass rusher means to beat the man blocking him.</summary>
    public enum RushMove { None, Outside, Inside, Power }

    /// <summary>
    /// Phase 2, milestone 3: the pass rush. A blocked rusher picks a way past from his strengths and where the blocker
    /// stands; a free one keeps the passer inside him, or takes the side nobody else is on. How long a block lasts is
    /// still BlockMath's business: this only decides where the men go.
    /// </summary>
    public sealed partial class Match
    {
        /// <summary>Yards a second a power rusher pushes harder than usual, and the share of the sideways work he does.</summary>
        public double PowerDrive = 0.35, PowerWork = 0.4;
        /// <summary>Yards beside the passer a rusher aims for with outside contain, or with a teammate already on his side.</summary>
        public double ContainWide = 1.2, SplitWide = 1.3;
        public bool RushMoves = true;

        bool PassRushing(Player d) => !d.Offense && d.Job.Type == JobType.Rush && Kick == KickKind.None && Play.Fake == FakeKind.None && Play.Type == PlayType.Pass && !Thrown && Ball.Holder == Passer && !Scramble;

        /// <summary>He makes up his mind as the block starts: strength and weight for power, otherwise around the side that
        /// is open. A contain man never goes inside. His own dice, so nothing else in the match changes.</summary>
        void PickMove(Player d, Player bl)
        {
            d.Move = RushMove.None; d.MoveSide = 0;
            if (!RushMoves || !PassRushing(d) || IsHuman(d)) return;
            double off = d.B.X - bl.B.X, outside = Math.Abs(d.B.X - Passer.B.X) < 0.4 ? (off < 0 ? -1 : 1) : Math.Sign(d.B.X - Passer.B.X);
            double power = (Eff(d, Rating.STR) - Eff(bl, Rating.STR)) + (d.A.Weight - bl.A.Weight) * 40, quick = Eff(d, Rating.AGI) - Eff(bl, Rating.AGI) + 4;
            if (_blockRng.Next() < SimMath.Clamp(0.3 + (power - quick) / 60, 0.08, 0.7)) { d.Move = RushMove.Power; return; }
            // the shoulder he is already on is the short way; from square he mostly goes outside
            bool inside = !d.Job.Contain && _blockRng.Next() < SimMath.Clamp(0.4 - off * outside * 1.2, 0.1, 0.85);
            d.Move = inside ? RushMove.Inside : RushMove.Outside; d.MoveSide = inside ? -outside : outside;
        }

        /// <summary>Points his sideways work at the side he chose, until he is close to the passer.</summary>
        void MoveAim(Player d, Player bl, double far, ref double ux, ref double uz)
        {
            if (d.MoveSide == 0 || far < 2.5 || !PassRushing(d)) return;
            ux += d.MoveSide * 0.45;
            double m = SimMath.Hypot(ux, uz); ux /= m; uz /= m;
        }

        /// <summary>
        /// Where a free rusher runs: at the passer, and once he has seen him leave, at where he is going. A contain man
        /// keeps outside him; another who has a teammate nearer on his side takes the other shoulder.
        /// </summary>
        void RushAim(Player d, Player qb, out double tx, out double tz)
        {
            double k = Dist(d, qb), top = Math.Max(1, d.B.Caps.Top);
            tx = qb.B.X; tz = qb.B.Z;
            if (Play.Fake != FakeKind.None) { if (d.Job.Contain && k > 2.5) tx += Math.Sign(d.B.X - tx) * ContainWide; return; }   // the fakes keep the rush they were balanced with
            if (_qbRunT > SpyRead(d)) { double lead = SimMath.Clamp(k / top * 0.6, 0, 0.5); tx += qb.B.Vx * lead; tz += qb.B.Vz * lead; }
            if (k <= 2.5) return;
            double side = Math.Sign(d.B.X - qb.B.X);
            if (d.Job.Contain) { tx += side * ContainWide; return; }
            foreach (var o in Def)
                if (o != d && !o.B.Down && o.Job.Type == JobType.Rush && o.Eng == null && Dist(o, qb) < k - 0.3 && (o.B.X - qb.B.X) * side > 0) { tx -= side * SplitWide; return; }
        }
    }
}
