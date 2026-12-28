using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Apis.Extensions;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;

namespace FootballGame.Server
{
    public sealed class ModuleConfig : ICloudCodeSetup
    {
        public void Setup(ICloudCodeConfig config) => config.AddGameApiClient();
    }

    /// <summary>
    /// The one way to a team account. The team is private player data in Cloud Save: a phone can't read or write it
    /// except through here, and only for the player it is signed in as.
    /// </summary>
    public sealed class TeamModule
    {
        const string Key = "team";
        const int LongestRequest = 64 * 1024, Tries = 4;

        static readonly Lazy<AccountRules> Rules = new Lazy<AccountRules>(() =>
        {
            using var r = new StreamReader(typeof(TeamModule).Assembly.GetManifestResourceStream("players.json")!);
            var book = new SimRatingBook();
            return new AccountRules(new Catalog(JsonConvert.DeserializeObject<CatalogFile>(r.ReadToEnd()), book), book, new ClubBook());
        });

        readonly ILogger<TeamModule> _log;
        readonly IGameApiClient _api;
        public TeamModule(ILogger<TeamModule> log, IGameApiClient api) { _log = log; _api = api; }

        /// <summary>A <see cref="SyncRequest"/> as JSON, answered with a <see cref="SyncReply"/> as JSON.</summary>
        [CloudCodeFunction("Sync")]
        public async Task<string> Sync(IExecutionContext context, string request)
        {
            if (string.IsNullOrEmpty(context.PlayerId)) throw new InvalidOperationException("Only a signed-in player has a team.");
            return JsonConvert.SerializeObject(await Answer(context, request));
        }

        async Task<SyncReply> Answer(IExecutionContext context, string request)
        {
            SyncRequest ask;
            try { ask = request?.Length <= LongestRequest ? JsonConvert.DeserializeObject<SyncRequest>(request) : null; }
            catch (JsonException) { ask = null; }

            for (int i = 0; i < Tries; i++)
            {
                var (now, writeLock) = await Load(context);
                SyncReply reply; AccountRecord store;
                try { reply = Rules.Value.Handle(now, ask, out store); }
                catch (Exception e) when (e is NullReferenceException || e is ArgumentException)
                {
                    _log.LogWarning(e, "A team that can't be read");
                    return new SyncReply { Result = SyncResult.Refused, Problem = "parts are missing" };
                }
                if (store == null) return reply;
                if (!await Save(context, store, writeLock)) continue;   // another phone was faster: look again
                // Cloud Save has no lock on something new, so two phones could both have made the first one
                if (now == null && (await Load(context)).Record?.LastRequest != store.LastRequest) continue;
                return reply;
            }
            throw new InvalidOperationException("The team is being changed somewhere else right now.");
        }

        async Task<(AccountRecord Record, string WriteLock)> Load(IExecutionContext c)
        {
            var answer = await _api.CloudSaveData.GetPrivateItemsAsync(c, c.ServiceToken, c.ProjectId, c.PlayerId, new List<string> { Key });
            var item = answer.Data.Results.FirstOrDefault();
            return item == null ? (null, null) : (JsonConvert.DeserializeObject<AccountRecord>(item.Value.ToString()!), item.WriteLock);
        }

        /// <summary>False when the team changed since it was loaded; then nothing is written.</summary>
        async Task<bool> Save(IExecutionContext c, AccountRecord record, string writeLock)
        {
            try
            {
                await _api.CloudSaveData.SetPrivateItemAsync(c, c.ServiceToken, c.ProjectId, c.PlayerId, new SetItemBody(Key, JsonConvert.SerializeObject(record), writeLock));
                return true;
            }
            catch (ApiException e) when (e.Response?.StatusCode == HttpStatusCode.Conflict) { return false; }
        }
    }
}
