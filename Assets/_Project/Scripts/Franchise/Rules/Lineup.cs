using System;

namespace FootballGame.Franchise
{
    /// <summary>How well a player knows a job.</summary>
    public enum Fit { NotEligible, Trained, Natural }

    /// <summary>
    /// The 15 starting spots: seven on offense, then seven on defense, in the match engine's own order, and last the tight
    /// end, who comes in for a receiver in his own formation. Who may stand in each spot is decided here and nowhere else.
    /// </summary>
    public static class Lineup
    {
        public const int PerSide = 7, TightEnd = 2 * PerSide, Starters = TightEnd + 1, Reserves = 6, Roster = Starters + Reserves;

        static readonly Position[] Spots =
        {
            Position.C, Position.G, Position.G, Position.QB, Position.RB, Position.WR, Position.WR,
            Position.DT, Position.DT, Position.OLB, Position.MLB, Position.CB, Position.CB, Position.S,
            Position.TE
        };

        static readonly string[] Names = { "C", "LG", "RG", "QB", "RB", "WR", "WR", "DT", "DT", "OLB", "MLB", "CB", "CB", "S", "TE" };

        public static Position PositionAt(int spot) => Spots[spot];
        public static string NameOf(int spot) => Names[spot];
        /// <summary>His unit: 0 the offense, 1 the defense.</summary>
        public static int UnitOf(int spot) => spot >= PerSide && spot < TightEnd ? 1 : 0;
        public static bool IsDefense(Position p) => p >= Position.DT && p != Position.TE;

        public static Fit FitAt(PlayerTemplate p, Position job) =>
            p.Pos == job ? Fit.Natural : Array.IndexOf(p.Also, job) >= 0 ? Fit.Trained : Fit.NotEligible;
    }
}
