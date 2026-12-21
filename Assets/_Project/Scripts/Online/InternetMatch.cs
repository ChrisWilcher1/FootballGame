using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FootballGame.Game;
using FootballGame.Sim.Net;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace FootballGame.Online
{
    /// <summary>
    /// Head-to-head over the internet: the host asks Unity Relay for a spot and a 6-character join code, the guest
    /// joins with the code, and once the two phones are connected through the relay the same handshake and lockstep
    /// game as on the same Wi-Fi run over a <see cref="RelayLink"/>. Players sign in anonymously; no account.
    /// </summary>
    public static class InternetMatch
    {
        const float ConnectSeconds = 15f;
        const string NoGame = "No game found at that code · Ask your friend for a new one";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            OnlineSession.InternetHost = Host;
            OnlineSession.InternetJoin = Join;
            OnlineSession.InternetMeet = Meet;
        }

        static Task SignIn() => AccountService.EnsureSignedIn();   // the player's account, or a guest

        public static LanMatch Host(MatchSetup setup)
        {
            var lan = LanMatch.Pending(true, setup, "GETTING AN INVITE CODE");
            Wire(lan, async () =>
            {
                await SignIn();
                var a = await RelayService.Instance.CreateAllocationAsync(1);
                var code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
                return (new RelayLink(a.ToRelayServerData("dtls"), true), code);
            }, "WAITING FOR YOUR OPPONENT", false);
            return lan;
        }

        public static LanMatch Join(string code)
        {
            var lan = LanMatch.Pending(false, default, "FINDING THE GAME");
            Wire(lan, async () =>
            {
                await SignIn();
                JoinAllocation j;
                try { j = await RelayService.Instance.JoinAllocationAsync(code); }
                catch (RelayServiceException e) when (e.Reason == RelayExceptionReason.JoinCodeNotFound || e.Reason == RelayExceptionReason.InvalidRequest)
                { throw new Exception(NoGame); }
                return (new RelayLink(j.ToRelayServerData("dtls"), false), (string)null);
            }, "CONNECTING", true);
            return lan;
        }

        /// <summary>Runs the relay setup in the background; the LanMatch's Poll drives the link and attaches it once connected.</summary>
        static void Wire(LanMatch lan, Func<Task<(RelayLink, string)>> setUp, string waiting, bool timeout)
        {
            RelayLink link = null;
            bool gone = false;
            float since = 0;
            lan.OnDispose = () => { gone = true; link?.Dispose(); };
            lan.Driver = () =>
            {
                if (link == null || lan.Link != null) return;
                link.Update();
                if (link.Closed) { lan.FailWith(link.Error); return; }
                if (link.Connected) { lan.Attach(link); return; }
                since += Time.unscaledDeltaTime;
                if (timeout && since > ConnectSeconds) lan.FailWith(NoGame);
            };
            Go();

            async void Go()
            {
                try
                {
                    var (l, code) = await setUp();
                    if (gone) { l.Dispose(); return; }
                    link = l;
                    if (code != null) lan.SetCode(code);
                    lan.SetStatus(waiting);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Head-to-head (internet): " + e);
                    if (!gone) lan.FailWith(Friendly(e));
                }
            }
        }

        // ------------------------------------------------------------------ meeting without a code

        const float HeartbeatSeconds = 10f, LookSeconds = 5f, GuestSeconds = 8f;
        const string CodeKey = "code", PlaceKey = "place";

        /// <summary>
        /// Two phones that name the same place find each other through a Unity lobby. The first one there hosts: it
        /// opens a relay spot and a two-player lobby labelled with the place, whose relay code only the player who
        /// joins the lobby can read. The next one finds that lobby and joins. When both arrive in the same moment and
        /// both host, the one with the newer lobby gives it up and joins the older.
        /// </summary>
        public static LanMatch Meet(string place, MatchSetup setup)
        {
            var lan = LanMatch.Pending(true, setup, "CONNECTING");
            bool gone = false;
            RelayLink link = null;
            string mine = null;   // the lobby this phone opened
            Lobby older = null;   // one that was there before it
            var skipped = new HashSet<string>();   // lobbies already tried
            lan.OnDispose = () => { gone = true; link?.Dispose(); CloseLobby(mine); mine = null; };
            Go();
            return lan;

            async void Go()
            {
                int trouble = 0;
                Lobby found = null;
                while (!gone)
                {
                    try
                    {
                        await SignIn();
                        if (gone) return;
                        found = found ?? await Oldest(place, skipped);
                        if (gone) return;
                        bool done = found != null ? await JoinThem(found) : await WaitForThem();
                        found = done ? null : older;
                        older = null;
                        if (done) return;
                        trouble = 0;
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("Head-to-head (meeting): " + e);
                        found = null;
                        Drop();
                        if (gone) return;
                        if (++trouble >= 3) { lan.FailWith(Friendly(e)); return; }
                        await Task.Delay(1500 * trouble);
                    }
                }
            }

            void Drop() { link?.Dispose(); link = null; CloseLobby(mine); mine = null; }

            async Task<bool> JoinThem(Lobby lobby)
            {
                skipped.Add(lobby.Id);
                lan.SetRole(false, setup); lan.SetCode(null); lan.SetStatus("FOUND SOMEONE  ·  CONNECTING");
                Lobby inside;
                JoinAllocation j;
                try
                {
                    inside = await LobbyService.Instance.JoinLobbyByIdAsync(lobby.Id);
                    if (gone) { LeaveLobby(lobby.Id); return true; }
                    j = await RelayService.Instance.JoinAllocationAsync(inside.Data[CodeKey].Value);
                }
                catch (Exception e) when (e is LobbyServiceException || e is RelayServiceException || e is KeyNotFoundException)
                {
                    // someone else got there first, or its host is gone: look again
                    Debug.Log("Head-to-head (meeting): that game was taken: " + e.Message);
                    LeaveLobby(lobby.Id);
                    await Task.Delay(1100);   // the lobby search allows one a second
                    return false;
                }
                if (gone) { LeaveLobby(lobby.Id); return true; }
                link = new RelayLink(j.ToRelayServerData("dtls"), false);
                float until = Time.realtimeSinceStartup + GuestSeconds;
                while (!gone && !link.Connected && !link.Closed && Time.realtimeSinceStartup < until) await Task.Delay(50);
                LeaveLobby(lobby.Id);
                if (gone) return true;
                if (link.Connected && !link.Closed) { lan.Attach(link); return true; }
                Drop();
                return false;
            }

            async Task<bool> WaitForThem()
            {
                lan.SetRole(true, setup);
                var a = await RelayService.Instance.CreateAllocationAsync(1);
                var code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
                if (gone) return true;
                link = new RelayLink(a.ToRelayServerData("dtls"), true);
                var lobby = await LobbyService.Instance.CreateLobbyAsync("game", 2, new CreateLobbyOptions
                {
                    Data = new Dictionary<string, DataObject>
                    {
                        [PlaceKey] = new DataObject(DataObject.VisibilityOptions.Public, place, DataObject.IndexOptions.S1),
                        [CodeKey] = new DataObject(DataObject.VisibilityOptions.Member, code),
                    },
                });
                mine = lobby.Id;
                if (gone) { CloseLobby(mine); mine = null; return true; }
                lan.SetCode(code); lan.SetStatus("LOOKING FOR YOUR OPPONENT");
                float beat = Time.realtimeSinceStartup + HeartbeatSeconds, look = Time.realtimeSinceStartup + UnityEngine.Random.Range(1.5f, 3f);
                float forget = Time.realtimeSinceStartup + 20f;
                int missed = 0;
                while (!gone)
                {
                    await Task.Delay(50);
                    if (gone) return true;
                    if (link.Connected && !link.Closed) { CloseLobby(mine); mine = null; lan.Attach(link); return true; }
                    if (link.Closed) { Drop(); return false; }   // the relay let the spot go (the app was in the background): start over
                    float now = Time.realtimeSinceStartup;
                    try
                    {
                        if (now >= beat) { beat = now + HeartbeatSeconds; await LobbyService.Instance.SendHeartbeatPingAsync(mine); }
                        else if (now >= look)
                        {
                            look = now + LookSeconds + UnityEngine.Random.value;
                            // a host that didn't answer once may be back; a dead one's lobby is gone by now
                            if (now >= forget) { forget = now + 20f; skipped.Clear(); }
                            var o = await Oldest(place, skipped);
                            // the other phone may have come in during the search
                            if (o != null && o.Id != mine && !link.Connected && Before(o, lobby)) { Drop(); older = o; return false; }
                        }
                        missed = 0;
                    }
                    catch (LobbyServiceException e)
                    {
                        Debug.Log("Head-to-head (meeting): " + e.Reason);
                        if (e.Reason == LobbyExceptionReason.LobbyNotFound || ++missed >= 4) { Drop(); return false; }
                    }
                }
                return true;
            }
        }

        static bool Before(Lobby a, Lobby b) => a.Created != b.Created ? a.Created < b.Created : string.CompareOrdinal(a.Id, b.Id) < 0;

        static async Task<Lobby> Oldest(string place, HashSet<string> skip)
        {
            var q = await LobbyService.Instance.QueryLobbiesAsync(new QueryLobbiesOptions
            {
                Count = 25,
                Filters = new List<QueryFilter>
                {
                    new QueryFilter(QueryFilter.FieldOptions.S1, place, QueryFilter.OpOptions.EQ),
                    new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT),
                },
                Order = new List<QueryOrder> { new QueryOrder(true, QueryOrder.FieldOptions.Created) },
            });
            Lobby best = null;
            string me = AuthenticationService.Instance.PlayerId;
            foreach (var l in q.Results) if (l.HostId != me && !skip.Contains(l.Id) && (best == null || Before(l, best))) best = l;
            return best;
        }

        static async void CloseLobby(string id)
        {
            if (id == null) return;
            try { await LobbyService.Instance.DeleteLobbyAsync(id); }
            catch (Exception e) { Debug.Log("Head-to-head (meeting): lobby close: " + e.Message); }   // it lapses by itself in half a minute
        }

        static async void LeaveLobby(string id)
        {
            try { await LobbyService.Instance.RemovePlayerAsync(id, AuthenticationService.Instance.PlayerId); }
            catch (Exception e) { Debug.Log("Head-to-head (meeting): lobby leave: " + e.Message); }
        }

        static string Friendly(Exception e)
        {
            if (e.Message == NoGame) return e.Message;
            if (Application.internetReachability == NetworkReachability.NotReachable) return "This phone is offline · Check Wi-Fi or cellular and try again";
            if (e is InvalidOperationException && e.Message.Contains("set up")) return "Internet play isn't set up in this build yet. Use HOST ON THIS WI-FI for now";
            for (var x = e; x != null; x = x.InnerException)
                if (x.GetType().Name == "UnityProjectNotLinkedException") return "Internet play isn't set up in this build yet. Use HOST ON THIS WI-FI for now";
            if (e is ServicesInitializationException || e.Message.IndexOf("project", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Internet play isn't set up in this build yet: " + e.Message;
            if (e is RequestFailedException) return "Couldn't reach the game servers · Try again";
            return "Something went wrong · Try again";
        }
    }
}
