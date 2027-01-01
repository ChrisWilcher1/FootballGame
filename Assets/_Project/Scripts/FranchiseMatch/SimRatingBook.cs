using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.FranchiseMatch
{
    /// <summary>Answers the franchise's rating questions with the match engine's own formula and rating names.</summary>
    public sealed class SimRatingBook : IRatingBook
    {
        public static PositionGroup GroupOf(Position p) => p switch
        {
            Position.QB => PositionGroup.QB, Position.RB => PositionGroup.RB, Position.WR => PositionGroup.WR,
            Position.C => PositionGroup.OL, Position.G => PositionGroup.OL, Position.DT => PositionGroup.DL,
            Position.OLB => PositionGroup.LB, Position.MLB => PositionGroup.LB, Position.CB => PositionGroup.CB, Position.S => PositionGroup.S, Position.TE => PositionGroup.TE,
            _ => throw new ArgumentOutOfRangeException(nameof(p))
        };

        public bool Knows(string rating) => Enum.IsDefined(typeof(Rating), rating);

        public string[] KeyRatings(Position job) { var w = Weights(job); var k = new string[w.Count]; for (int i = 0; i < k.Length; i++) k[i] = w[i].Rating; return k; }

        public IReadOnlyList<(string Rating, int Percent)> Weights(Position job)
        {
            var w = new List<(string Rating, int Percent)>();
            foreach (var (r, percent) in RosterFactory.OverallWeights(GroupOf(job))) w.Add((r.ToString(), percent));
            w.Sort((a, b) => a.Percent != b.Percent ? b.Percent - a.Percent : string.CompareOrdinal(a.Rating, b.Rating));
            return w;
        }

        public int Overall(IReadOnlyDictionary<string, int> ratings, Position job) => RosterFactory.PositionOverall(ToSim(ratings), GroupOf(job));

        public static PlayerRatings ToSim(IReadOnlyDictionary<string, int> ratings)
        {
            var r = new PlayerRatings();
            foreach (var kv in ratings) r.Set((Rating)Enum.Parse(typeof(Rating), kv.Key), kv.Value);
            return r;
        }
    }
}
