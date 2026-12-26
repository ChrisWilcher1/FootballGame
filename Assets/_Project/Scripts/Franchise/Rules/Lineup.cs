using System;

namespace FootballGame.Franchise
{
    /// <summary>How well a player knows a job.</summary>
    public enum Fit { NotEligible, Trained, Natural }

    /// <summary>
    /// The 14 starting spots: seven on offense, then seven on defense, in the match engine's own order. Who may stand
    /// in each spot is decided here and nowhere else.
    /// </summary>
    public static class Lineup
    {
        public const int PerSide = 7, Starters = 14, Reserves = 6, Roster = Starters + Reserves;

        static readonly Position[] Spots =
        {
            Position.C, Position.G, Position.G, Position.QB, Position.RB, Position.WR, Position.WR,
            Position.DT, Position.DT, Position.OLB, Position.MLB, Position.CB, Position.CB, Position.S
        };

        static readonly string[] Names = { "C", "LG", "RG", "QB", "RB", "WR", "WR", "DT", "DT", "OLB", "MLB", "CB", "CB", "S" };

        public static Position PositionAt(int spot) => Spots[spot];
        public static string NameOf(int spot) => Names[spot];
        public static bool IsDefense(Position p) => p >= Position.DT;

        public static Fit FitAt(PlayerTemplate p, Position job) =>
            p.Pos == job ? Fit.Natural : Array.IndexOf(p.Also, job) >= 0 ? Fit.Trained : Fit.NotEligible;
    }
}
