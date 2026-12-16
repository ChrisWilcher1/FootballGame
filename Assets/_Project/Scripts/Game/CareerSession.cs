using System.IO;
using FootballGame.Sim.Career;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The career in progress: loaded from and saved to the device (JSON in persistentDataPath), and carried across
    /// the scene reloads between the career hub and a game. One save slot.
    /// </summary>
    public static class CareerSession
    {
        public static CareerSave Save;
        /// <summary>The game just played, shown on the hub when it opens again.</summary>
        public static GameOutcome LastOutcome;
        public static string LastScore;
        /// <summary>The drill just done, for the hub.</summary>
        public static string LastDrill;
        /// <summary>Open the career hub instead of the title screen on the next reload.</summary>
        public static bool OpenHub;

        /// <summary>Today as yyyymmdd (the daily challenge); tests can pin it.</summary>
        public static int TodayOverride;
        public static int Today { get { if (TodayOverride > 0) return TodayOverride; var d = System.DateTime.Now; return d.Year * 10000 + d.Month * 100 + d.Day; } }

        /// <summary>Tests point this somewhere disposable.</summary>
        public static string PathOverride;
        static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, "career.json");

        public static bool HasSave => Save != null || File.Exists(FilePath);

        public static CareerSave Load()
        {
            if (Save != null) return Save;
            try
            {
                if (!File.Exists(FilePath)) return null;
                var s = JsonUtility.FromJson<CareerSave>(File.ReadAllText(FilePath));
                if (!CareerRules.Upgrade(s)) { Debug.LogWarning("Career save is from a newer version; not loaded."); return null; }
                Save = s;
            }
            catch (System.Exception e) { Debug.LogWarning("Career save could not be read: " + e.Message); Save = null; }
            return Save;
        }

        public static void Write()
        {
            if (Save == null) return;
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(Save));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }

        public static void Delete()
        {
            Save = null; LastOutcome = null; LastScore = null; LastDrill = null;
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
    }
}
