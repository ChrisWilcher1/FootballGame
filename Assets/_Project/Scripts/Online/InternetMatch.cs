using System;
using System.Threading.Tasks;
using FootballGame.Game;
using FootballGame.Sim.Net;
using Unity.Services.Authentication;
using Unity.Services.Core;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            OnlineSession.InternetHost = Host;
            OnlineSession.InternetJoin = Join;
        }

        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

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
                catch (RelayServiceException e) { throw new Exception("No game found at that code (" + e.Reason + ")"); }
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
                if (timeout && since > ConnectSeconds) lan.FailWith("No game found at that code");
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

        static string Friendly(Exception e)
        {
            if (e.Message.StartsWith("No game found")) return e.Message;
            for (var x = e; x != null; x = x.InnerException)
                if (x.GetType().Name == "UnityProjectNotLinkedException") return "Internet play isn't set up in this build yet. Use HOST ON THIS WI-FI for now";
            if (e is ServicesInitializationException || e.Message.IndexOf("project", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Internet play isn't set up in this build yet: " + e.Message;
            if (e is RequestFailedException) return "Couldn't reach the game servers: " + e.Message;
            return "Internet game failed: " + e.Message;
        }
    }
}
