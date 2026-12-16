using System;
using System.IO;
using FootballGame.Sim.Net;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>What a saved game needs to be built again exactly as it was.</summary>
    [Serializable]
    public sealed class ResumeInfo
    {
        public int V = 1;
        public uint Seed;
        public bool Career;
        public int Home, Away, Difficulty, HalfSec = 120;
        public int Season, TierNo, Games;
        public int BigPlays, ClutchPoss = -1;
        public bool ClutchOffered;
        public string Line;      // "HCH 14 - MRR 10 · 2ND 1:12" for the RESUME card
        public int Ticks;
    }

    /// <summary>
    /// Resume after the app closes (O2): the game's tape and setup, written at every play call and when the app goes
    /// to the background, removed at the final whistle or when you quit the game from the pause menu.
    /// </summary>
    public static class ResumeStore
    {
        public static string PathOverride;
        static string Dir => PathOverride ?? Application.persistentDataPath;
        static string InfoPath => Path.Combine(Dir, "resume.json");
        static string TapePath => Path.Combine(Dir, "resume.tape");

        public static bool Has => File.Exists(InfoPath) && File.Exists(TapePath);

        public static void Save(ResumeInfo info, MatchTape tape)
        {
            try
            {
                var bytes = tape.ToBytes();
                File.WriteAllBytes(TapePath + ".tmp", bytes);
                File.WriteAllText(InfoPath + ".tmp", JsonUtility.ToJson(info));
                if (File.Exists(TapePath)) File.Delete(TapePath);
                if (File.Exists(InfoPath)) File.Delete(InfoPath);
                File.Move(TapePath + ".tmp", TapePath);
                File.Move(InfoPath + ".tmp", InfoPath);
            }
            catch (Exception e) { Debug.LogWarning("Resume save failed: " + e.Message); }
        }

        public static ResumeInfo Peek()
        {
            try { return Has ? JsonUtility.FromJson<ResumeInfo>(File.ReadAllText(InfoPath)) : null; }
            catch { return null; }
        }

        public static bool Load(out ResumeInfo info, out MatchTape tape)
        {
            info = null; tape = null;
            try
            {
                if (!Has) return false;
                info = JsonUtility.FromJson<ResumeInfo>(File.ReadAllText(InfoPath));
                tape = MatchTape.FromBytes(File.ReadAllBytes(TapePath));
                return info != null && tape != null;
            }
            catch (Exception e) { Debug.LogWarning("Resume load failed: " + e.Message); return false; }
        }

        public static void Clear()
        {
            try { if (File.Exists(InfoPath)) File.Delete(InfoPath); if (File.Exists(TapePath)) File.Delete(TapePath); }
            catch (Exception e) { Debug.LogWarning("Resume clear failed: " + e.Message); }
        }

        /// <summary>Sets up the front end to start the saved game; the scene reload then resumes it.</summary>
        public static bool Arm()
        {
            var i = Peek();
            if (i == null) return false;
            GameSetup.Started = true; GameSetup.Resume = true; GameSetup.Online = false; GameSetup.Drill = false; GameSetup.Practice = -1;
            GameSetup.Career = i.Career;
            GameSetup.Home = i.Home; GameSetup.Away = i.Away; GameSetup.Difficulty = (FootballGame.Sim.Players.Difficulty)i.Difficulty; GameSetup.HalfSec = i.HalfSec;
            MatchRunner.SeedOverride = i.Seed;
            return true;
        }
    }
}
