using System;
using System.Text;
using System.Threading.Tasks;
using FootballGame.Franchise;
using FootballGame.FranchiseUI;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

namespace FootballGame.Online
{
    /// <summary>
    /// My Team's way to its server: the TeamAccount module in Unity Cloud Code (Server/TeamAccount), called as the player
    /// who is signed in. The guest every player starts as counts too.
    /// </summary>
    public sealed class TeamServerLink : ITeamServer
    {
        const string Url = "https://cloud-code.services.api.unity.com/v1/projects/{0}/modules/TeamAccount/Sync";
        const int SecondsToWait = 25;   // the first save after a quiet spell also starts the server

        [Serializable] sealed class Call { public Params @params = new Params(); }
        [Serializable] sealed class Params { public string request; }
        [Serializable] sealed class Answer { public string output; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => TeamSession.OnlineServer = new TeamServerLink();

        public async Task<string> Account()
        {
            if (Application.internetReachability == NetworkReachability.NotReachable) throw new ServerUnreachable("no connection");
            try { await AccountService.EnsureSignedIn(); }
            catch (Exception e) { throw new ServerUnreachable("not signed in", e); }
            return AuthenticationService.Instance.PlayerId;
        }

        public async Task<SyncReply> Send(SyncRequest request)
        {
            string body = JsonUtility.ToJson(new Call { @params = { request = JsonUtility.ToJson(request) } });
            using (var web = new UnityWebRequest(string.Format(Url, Application.cloudProjectId), UnityWebRequest.kHttpVerbPOST))
            {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) { contentType = "application/json" };
                web.downloadHandler = new DownloadHandlerBuffer();
                web.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
                web.timeout = SecondsToWait;
                var sent = web.SendWebRequest();
                while (!sent.isDone) await Task.Yield();
                if (web.result != UnityWebRequest.Result.Success) throw new ServerUnreachable($"{web.responseCode} {web.error}");
                try { return JsonUtility.FromJson<SyncReply>(JsonUtility.FromJson<Answer>(web.downloadHandler.text).output) ?? throw new ServerUnreachable("an empty answer"); }
                catch (ArgumentException e) { throw new ServerUnreachable("an answer that can't be read", e); }
            }
        }
    }
}
