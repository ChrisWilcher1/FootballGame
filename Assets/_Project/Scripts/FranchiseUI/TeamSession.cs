using System;
using System.IO;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using UnityEngine;

[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]   // nothing references this assembly; the title screen reaches it through TeamMode

namespace FootballGame.FranchiseUI
{
    /// <summary>Puts MY TEAM on the title screen and opens the owner's team.</summary>
    public static class TeamSession
    {
        /// <summary>Tests point this somewhere disposable.</summary>
        public static string PathOverride;
        public static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, "team.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            TeamMode.Open = (host, onClose) => host.AddComponent<MyTeamScreen>().OnClose = onClose;
            TeamMode.Status = Status;
            TeamMode.Build = TeamGames.Build;
            TeamMode.Finished = TeamGames.Finish;
        }

        /// <summary>The menu's line about the team. Only reads: a player who has never opened My Team gets no file from looking at the menu.</summary>
        static string Status()
        {
            if (!File.Exists(FilePath)) return null;
            try { var t = Open(); return t.HasTeam && t.Setup != SetupStep.Done ? "Finish setting up your team" : $"Team Power {t.Power:0.0}"; }
            catch (Exception e) { Debug.LogWarning("Team Power for the menu: " + e.Message); return null; }
        }

        public static Catalog LoadCatalog()
        {
            var text = Resources.Load<TextAsset>("Franchise/players");
            if (text == null) throw new FormatException("Resources/Franchise/players.json is missing.");
            return new Catalog(JsonUtility.FromJson<CatalogFile>(text.text), new SimRatingBook());
        }

        public static TeamService Open()
        {
            var service = new TeamService(LoadCatalog(), new SimRatingBook(), new TeamStore(FilePath), new ClubBook());
            service.Open();
            return service;
        }
    }
}
