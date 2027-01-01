using System;

namespace FootballGame.Franchise
{
    /// <summary>One game on the schedule. Teams are numbered as in <see cref="SeasonState"/>.</summary>
    [Serializable]
    public sealed class SeasonGame
    {
        /// <summary>1 to 7 in the regular season, then 8 for the semifinals and 9 for the final.</summary>
        public int Round;
        public int Home, Away, HomeScore, AwayScore;
        public bool Played;

        public bool Has(int team) => Home == team || Away == team;
        public SeasonGame Copy() => (SeasonGame)MemberwiseClone();
    }

    /// <summary>
    /// A season as saved: who is in it, the schedule and the scores. Records and the table are worked out from the
    /// scores (<see cref="SeasonRules"/>), so they can never disagree. Team 0 is the owner's; team n is Clubs[n - 1].
    /// </summary>
    [Serializable]
    public sealed class SeasonState
    {
        /// <summary>1 for the first season; 0 when there is none.</summary>
        public int Number;
        /// <summary>Decides the scores of the games between other clubs.</summary>
        public int Seed;
        public string[] Clubs = new string[0];
        public SeasonGame[] Games = new SeasonGame[0];

        public SeasonState Copy()
        {
            var c = (SeasonState)MemberwiseClone();
            c.Clubs = (string[])Clubs.Clone();
            c.Games = Array.ConvertAll(Games, g => g.Copy());
            return c;
        }
    }
}
