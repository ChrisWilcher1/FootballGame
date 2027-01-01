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
            Sim.Net.MatchSetup.ReadTeam = RosterWire.Read;
        }

        /// <summary>The menu's line about the team. Only reads: a player who has never opened My Team gets no file from looking at the menu.</summary>
        static string Status()
        {
            if (!File.Exists(FilePath)) return null;
            try { var t = Open(); return t.HasTeam && t.Setup != SetupStep.Done ? "Finish setting up your team" : $"Team OVR {t.Power:0.0}"; }
            catch (Exception e) { Debug.LogWarning("Team OVR for the menu: " + e.Message); return null; }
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

        // ------------------------------------------------------------------ the team online

        /// <summary>The way to the server. The online code puts it here (this assembly can't see that one); without it the team stays on this phone.</summary>
        public static ITeamServer OnlineServer;
        /// <summary>Tests put a pretend server here. A test's team never goes to the real one.</summary>
        public static ITeamServer ServerOverride;
        static ITeamServer Server => ServerOverride ?? (PathOverride == null ? OnlineServer : null);
        static TeamSync _sync; static string _syncPath; static ITeamServer _syncServer;

        /// <summary>Keeps this phone's team and the server's the same; null when there is no server.</summary>
        public static TeamSync Sync
        {
            get
            {
                if (Server == null) return null;
                if (_sync == null || _syncPath != FilePath || _syncServer != Server)
                {
                    _syncPath = FilePath; _syncServer = Server;
                    _sync = new TeamSync(Open, new SyncNotesFile(FilePath + ".online"), Server, new MatchListFile(FilePath + ".matches"));
                }
                return _sync;
            }
        }

        /// <summary>Who is signed in, for an online match; throws <see cref="ServerUnreachable"/>.</summary>
        public static System.Threading.Tasks.Task<string> Account() => Server != null ? Server.Account() : throw new ServerUnreachable("no server");

        /// <summary>Starts bringing both sides together; the screen hears how it went from <see cref="Sync"/>.</summary>
        public static async void SaveOnline()
        {
            try { if (Sync != null) await Sync.Run(); }
            catch (Exception e) { Debug.LogWarning("Team online: " + e); }
        }

        /// <summary>An online match began or ended: it is written down here at once and told to the server when that is possible.</summary>
        public static async void Report(MatchNote note)
        {
            try { if (Sync != null) await Sync.Report(note); }
            catch (Exception e) { Debug.LogWarning("Team online: " + e); }
        }

        /// <summary>The owner picked one of two teams.</summary>
        public static async void KeepTeam(bool mine)
        {
            try { if (Sync != null) await Sync.Keep(mine); }
            catch (Exception e) { Debug.LogWarning("Team online: " + e); }
        }
    }
}
