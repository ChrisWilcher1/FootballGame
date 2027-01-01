using System;

namespace FootballGame.Franchise
{
    /// <summary>
    /// How the match engine rates a player. The franchise code never sees the engine, so the overall and the ratings
    /// behind it come through here (FranchiseMatch answers with the engine's own formula; there is no second one).
    /// </summary>
    public interface IRatingBook
    {
        int Overall(System.Collections.Generic.IReadOnlyDictionary<string, int> ratings, Position job);
        /// <summary>The ratings that make up the overall for this job.</summary>
        string[] KeyRatings(Position job);
        /// <summary>Each rating's share of the overall for this job, in percent, the biggest first.</summary>
        System.Collections.Generic.IReadOnlyList<(string Rating, int Percent)> Weights(Position job);
        /// <summary>Is this one of the engine's ratings?</summary>
        bool Knows(string rating);
    }

    /// <summary>
    /// The strength of a team: its starters' overalls, each weighed by how much his position helps to win.
    /// Points a game from raising every rating of one position group by 10, computer against computer on rules 34 (Dec 29,
    /// 31,000 games), shared between the players in the group. The tight end was measured on rules 37 (6,000 games) and scaled
    /// by what backs and receivers were worth there. Measure again after every change in play.
    /// </summary>
    public static class TeamPower
    {
        /// <summary>How much one player at this job counts.</summary>
        internal static double Weight(Position p) => p switch
        {
            Position.QB => 0.7, Position.RB => 1.6, Position.WR => 2.3 / 2, Position.C => 0.7 / 3, Position.G => 0.7 / 3,
            Position.DT => 0.9 / 2, Position.OLB => 1.4 / 2, Position.MLB => 1.4 / 2, Position.CB => 1.8 / 2, Position.S => 0.8, Position.TE => 0.33,
            _ => throw new ArgumentOutOfRangeException(nameof(p))
        };

        /// <summary>overalls: one per starting spot, each at that spot's job.</summary>
        public static double Of(int[] overalls)
        {
            double sum = 0, w = 0;
            for (int i = 0; i < Lineup.Starters; i++)
            {
                double k = Weight(Lineup.PositionAt(i));
                sum += k * overalls[i]; w += k;
            }
            return sum / w;
        }
    }
}
