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
        const string NoGame = "No game found at that code · Ask your friend for a new one";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            OnlineSession.InternetHost = Host;
            OnlineSession.InternetJoin = Join;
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
