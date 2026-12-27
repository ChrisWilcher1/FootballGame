using FootballGame.Sim.Players;

namespace FootballGame.Game
{
    /// <summary>What the front end chose, carried across the scene reload that starts a game.</summary>
    public static class GameSetup
    {
        public static bool Started;
        public static int Home = 0, Away = 7;
        public static Difficulty Difficulty = Difficulty.Pro;
        /// <summary>The game is the career's next game (teams, venue and your player come from <see cref="CareerSession"/>).</summary>
        public static bool Career;
        /// <summary>With <see cref="Career"/>: this week's practice drill instead of the game.</summary>
        public static bool Drill;
        /// <summary>A game with the owner's own team (<see cref="TeamMode.Build"/> reads it), or null.</summary>
        public static string TeamGame;
        /// <summary>A head-to-head game against another phone (<see cref="OnlineSession"/>).</summary>
        public static bool Online;
        /// <summary>A practice drill from the title screen (a <see cref="FootballGame.Sim.Matches.DrillKind"/>), or -1.</summary>
        public static int Practice = -1;
        /// <summary>A tutorial lesson (<see cref="FootballGame.Game.Tutorial.Get"/>), or -1.</summary>
        public static int Tutorial = -1;
        /// <summary>The title screen opens the tutorial's lesson list (ALL LESSONS after a lesson).</summary>
        public static bool OpenTutorial;
        /// <summary>Game clock seconds per half for quick games (O5): 120, 180 or 300.</summary>
        public static int HalfSec = 120;
        /// <summary>Pick up the saved game where it left off (O2); set with <see cref="MatchRunner.SeedOverride"/>.</summary>
        public static bool Resume;
    }
}
