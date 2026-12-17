using FootballGame.Sim.Net;

namespace FootballGame.Game
{
    /// <summary>The head-to-head connection, carried across the scene reload that starts the online game.</summary>
    public static class OnlineSession
    {
        public static LanMatch Lan;
        public static System.Func<string, System.Threading.Tasks.Task<bool>> SendReport;

        /// <summary>
        /// Internet play through Unity Relay, registered by the Online code when its packages are in the build: host
        /// gets a relay invite code, join takes one. Null means only same-Wi-Fi games are possible.
        /// </summary>
        public static System.Func<MatchSetup, LanMatch> InternetHost;
        public static System.Func<string, LanMatch> InternetJoin;
        public static bool Internet => InternetHost != null && InternetJoin != null;

        /// <summary>A relay join code is 6 letters and digits; a same-Wi-Fi code is 7 (shown ABCD-EFG).</summary>
        public static bool IsInternetCode(string code)
        {
            var c = Clean(code);
            return c.Length == 6;
        }

        public static string Clean(string code)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var ch in code ?? "") if (char.IsLetterOrDigit(ch)) sb.Append(char.ToUpperInvariant(ch));
            return sb.ToString();
        }
        public static LockstepPeer Peer => Lan != null && Lan.Now == LanMatch.State.Ready ? Lan.Peer : null;

        public static void End()
        {
            Lan?.Dispose();
            Lan = null;
            GameSetup.Online = false;
        }
    }
}
