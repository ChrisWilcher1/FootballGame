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
        /// <summary>Is this one of the engine's ratings?</summary>
        bool Knows(string rating);
    }

    /// <summary>
    /// The strength of a team: its starters' overalls, each weighed by how much his position helps to win.
    /// PROVISIONAL weights: points a game from raising one position group by 8, computer against computer on the ratings
    /// build ef243ed, shared between the players in the group (TEAM_DESIGN_SPEC.md, section 6). Measure again when that
    /// build is approved.
    /// </summary>
    public static class TeamPower
    {
        static double Weight(Position p) => p switch
        {
            Position.RB => 4.4, Position.WR => 4.8 / 2, Position.QB => 1.3,
            Position.C => 1.0 / 3, Position.G => 1.0 / 3,
            Position.DT => 1.3 / 2, Position.OLB => 1.2 / 2, Position.MLB => 1.2 / 2, Position.CB => 1.5 / 2, Position.S => 1.5,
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
