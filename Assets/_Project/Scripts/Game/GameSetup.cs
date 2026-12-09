using FootballGame.Sim.Players;

namespace FootballGame.Game
{
    /// <summary>What the front end chose, carried across the scene reload that starts a game.</summary>
    public static class GameSetup
    {
        public static bool Started;
        public static int Home = 0, Away = 7;
        public static Difficulty Difficulty = Difficulty.Pro;
    }
}
