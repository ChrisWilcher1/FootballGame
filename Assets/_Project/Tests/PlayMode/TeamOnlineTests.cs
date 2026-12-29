using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.FranchiseUI;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FootballGame.Tests
{
    /// <summary>The team online on the My Team screen, with a pretend server. Pictures in Logs/team_online.</summary>
    public class TeamOnlineCaptureTests : TeamCapture
    {
        protected override string Dir => "Logs/team_online";

        sealed class Pretend : ITeamServer
        {
            readonly AccountRules _rules = new AccountRules(TeamSession.LoadCatalog(), new SimRatingBook(), new ClubBook());
            public AccountRecord Record; public bool Down;
            public Task<string> Account() => Down ? throw new ServerUnreachable("no signal") : Task.FromResult("me");
            public Task<SyncReply> Send(SyncRequest ask)
            {
                var reply = _rules.Handle(Record, ask, out var store);
                if (store != null) Record = JsonUtility.FromJson<AccountRecord>(JsonUtility.ToJson(store));
                return Task.FromResult(reply);
            }
            /// <summary>Another phone changes the team.</summary>
            public void Elsewhere(FranchiseState team) => Send(new SyncRequest { Id = Guid.NewGuid().ToString(), BaseRevision = Record.Revision, Team = team });
        }

        [TearDown] public void NoServer() { TeamSession.ServerOverride = null; }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheScreenSavesOnlineAndAsksWhichTeam()
        {
            foreach (var d in Devices)
            {
                string notes = TeamSession.FilePath + ".online"; if (File.Exists(notes)) File.Delete(notes);
                var server = new Pretend(); TeamSession.ServerOverride = server;
                yield return Title(d, true);
                Press("MyTeam"); yield return Portraits();
                Assert.IsNotNull(server.Record, "saved as soon as the screen opens"); Assert.IsTrue(Shows("Saved online")); Shot("1_saved");

                server.Down = true;
                Rename("Meteors"); yield return Until(() => Shows("Saved on this device, not online yet")); Shot("2_offline");
                Assert.AreNotEqual("Meteors", server.Record.Team.Identity.Name);

                // meanwhile another phone changed it
                var other = JsonUtility.FromJson<FranchiseState>(JsonUtility.ToJson(server.Record.Team)); other.Identity.Name = "Comets"; other.Identity.Primary = 0x0B6E4F;
                server.Down = false; server.Elsewhere(other);
                Rename("Rockets"); yield return Until(() => Find("Btn USE THIS TEAM") != null); yield return Wait(1f); Shot("3_which_team");
                Assert.AreEqual("Rockets", TeamSession.Open().Identity.Name);
                Press("Btn USE THIS TEAM"); yield return Until(() => Screen.Team.Identity.Name == "Comets"); yield return Portraits(); Shot("4_taken");
                Assert.AreEqual("Comets", TeamSession.Open().Identity.Name);
                TeamSession.ServerOverride = null;
            }
        }

        static void Rename(string name) { var id = Screen.Team.Identity.Copy(); id.Name = name; Assert.IsNull(Screen.Team.SetIdentity(id)); }
        static bool Shows(string words) => Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).Any(t => t.text == words);
        IEnumerator Until(Func<bool> done) { float t0 = Time.realtimeSinceStartup; while (!done()) { Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 20f, "it happens"); } }
    }

    /// <summary>
    /// The real server, in a test environment: start the editor with "-cloudEnvironment test". Without that it is skipped,
    /// so no test ever writes where players are. Makes one new guest player for each run.
    /// </summary>
    public class TeamServerTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator TheRealServerKeepsATeam()
        {
            if (!Environment.GetCommandLineArgs().Contains("-cloudEnvironment")) Assert.Ignore("needs -cloudEnvironment");
            string dir = Path.Combine(Application.temporaryCachePath, "team_server_test"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            var server = TeamSession.OnlineServer; Assert.IsNotNull(server);
            try
            {
                yield return Done(server.Account());
                var auth = AuthenticationService.Instance; auth.SignOut(true);
                yield return Done(auth.SignInAnonymouslyAsync());

                var a = Phone(dir, "a", server); var team = Open(dir, "a"); Assert.IsNull(team.GoToStep(SetupStep.Done));
                yield return Timed(a.Run(), "first save (cold start)", log); Assert.AreEqual(SyncState.Saved, a.State, a.Problem);
                Assert.IsNull(team.StartSeason(3)); Assert.IsNull(team.RecordGame(1, 1, 21, 14));
                yield return Timed(a.Run(), "a season game", log); Assert.AreEqual(SyncState.Saved, a.State, a.Problem);

                var b = Phone(dir, "b", server); Open(dir, "b");
                yield return Timed(b.Run(), "a new phone", log); Assert.AreEqual(SyncState.Saved, b.State, b.Problem);
                Assert.IsTrue(AccountRules.Same(team.Saved(), Open(dir, "b").Saved()), "the same team, season and all");

                Rename(Open(dir, "b"), "Comets"); yield return Timed(b.Run(), "changed there", log); Assert.AreEqual(SyncState.Saved, b.State, b.Problem);
                Rename(Open(dir, "a"), "Rockets"); yield return Timed(a.Run(), "changed here too", log); Assert.AreEqual(SyncState.Choose, a.State, a.Problem);
                Assert.AreEqual("Comets", a.Theirs.Identity.Name);
                yield return Timed(a.Keep(true), "kept this one", log); Assert.AreEqual(SyncState.Saved, a.State, a.Problem);

                // what a changed game could try
                var cheat = Open(dir, "a").Saved(); cheat.Players[0].Level = 40; cheat.Identity.Name = "Cheats";
                var send = server.Send(new SyncRequest { Id = Guid.NewGuid().ToString("N"), Replace = true, Team = cheat }); yield return Done(send);
                Assert.IsTrue(send.Result.Team.Players.All(p => p.Level == 1), "levels are the server's");
                cheat.Starters[0] = cheat.Starters[1];
                send = server.Send(new SyncRequest { Id = Guid.NewGuid().ToString("N"), Replace = true, Team = cheat }); yield return Done(send);
                Assert.AreEqual(SyncResult.Refused, send.Result.Result);
                log.AppendLine("made-up level ignored, impossible lineup refused: " + send.Result.Problem);
            }
            finally { Directory.CreateDirectory("Logs/team_online"); File.WriteAllText("Logs/team_online/server_report.txt", log.ToString()); }
        }

        static TeamService Open(string dir, string phone) { var t = new TeamService(TeamSession.LoadCatalog(), new SimRatingBook(), new TeamStore(Path.Combine(dir, phone + ".json")), new ClubBook()); t.Open(); return t; }
        static TeamSync Phone(string dir, string phone, ITeamServer server) => new TeamSync(() => Open(dir, phone), new SyncNotesFile(Path.Combine(dir, phone + ".notes")), server);
        static void Rename(TeamService t, string name) { var id = t.Identity.Copy(); id.Name = name; Assert.IsNull(t.SetIdentity(id)); }
        static IEnumerator Done(Task t) { while (!t.IsCompleted) yield return null; Assert.IsNull(t.Exception, t.Exception?.ToString()); }
        static IEnumerator Timed(Task t, string what, System.Text.StringBuilder log) { float t0 = Time.realtimeSinceStartup; yield return Done(t); log.AppendLine($"{what}: {Time.realtimeSinceStartup - t0:0.00} s"); }
    }
}
