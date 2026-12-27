using FootballGame.Sim.Matches;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Practice drills from the menu: ten reps on the real field with the picked team, against the other team as the scout
    /// team. Nothing is at stake; each drill keeps your best score on this phone.
    /// </summary>
    public static class Practice
    {
        public const int Reps = 10;
        public static readonly DrillKind[] Drills = { DrillKind.Pass, DrillKind.Run, DrillKind.Tackle };

        static string Key(DrillKind k) => "fg.practice.best." + (int)k;
        /// <summary>Your best number of good reps in this drill (-1 if never run).</summary>
        public static int Best(DrillKind k) => PlayerPrefs.GetInt(Key(k), -1);
        /// <summary>Keeps a finished practice's score; true when it is a new best.</summary>
        public static bool Record(DrillKind k, int good)
        {
            if (good <= Best(k)) return false;
            PlayerPrefs.SetInt(Key(k), good); PlayerPrefs.Save();
            return true;
        }

        /// <summary>Starts a drill: the scene reloads into it (MatchRunner reads <see cref="GameSetup.Practice"/>).</summary>
        public static void Begin(DrillKind kind)
        {
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false;
            GameSetup.Tutorial = -1; GameSetup.Resume = false;
            GameSetup.Practice = (int)kind;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
    }
}
