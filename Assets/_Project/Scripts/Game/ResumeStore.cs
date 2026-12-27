using System;
using System.IO;
using FootballGame.Sim.Career;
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
        // Dec 22: the tape only plays the same game in the same build, with the same help settings and the same players
        public string Build;
        public double Assist, Reach, Buffer; public bool AutoSwitch;   // as they were at the opening kickoff (later changes are on the tape)
        public CareerSave Squad;   // career: your player and league as they were at kickoff (points spent since wait for the next game)
        public string TeamGame;    // a game with the owner's own team: what it was built from (empty otherwise)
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

        /// <summary>This build of the game: a tape from another build would play out as a different game.</summary>
        public static string BuildId => Application.version + " " + Application.buildGUID;

        /// <summary>What the two teams are built from in a career game, without the logs and the history.</summary>
        public static CareerSave SquadOf(CareerSave s) => JsonUtility.FromJson<CareerSave>(JsonUtility.ToJson(new CareerSave
        {
            V = s.V, Seed = s.Seed, Player = s.Player, Pts = s.Pts, ProTeam = s.ProTeam, TierNo = s.TierNo, Season = s.Season, League = s.League,
            Games = s.Games, Trust = s.Trust, Club = s.Club, Cast = s.Cast, Ability = s.Ability, Unlocked = s.Unlocked,
        }));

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
            try
            {
                var i = Has ? JsonUtility.FromJson<ResumeInfo>(File.ReadAllText(InfoPath)) : null;
                return i != null && i.Build == BuildId ? i : null;
            }
            catch { return null; }
        }

        public static bool Load(out ResumeInfo info, out MatchTape tape)
        {
            info = null; tape = null;
            try
            {
                if (!Has) return false;
                info = Peek();
                if (info == null) return false;
                tape = MatchTape.FromBytes(File.ReadAllBytes(TapePath));
                // the build check above already covers this; it keeps a tape from other rules out whatever the build says
                if (!tape.Playable) { tape = null; Clear(); return false; }
                return true;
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
            GameSetup.TeamGame = string.IsNullOrEmpty(i.TeamGame) ? null : i.TeamGame;
            GameSetup.Home = i.Home; GameSetup.Away = i.Away; GameSetup.Difficulty = (FootballGame.Sim.Players.Difficulty)i.Difficulty; 
            if (string.IsNullOrEmpty(i.TeamGame)) GameSetup.HalfSec = i.HalfSec;   // a team game carries its own
            MatchRunner.SeedOverride = i.Seed;
            return true;
        }
    }
}
