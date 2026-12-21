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

        /// <summary>The failure status of a hosted game whose internet code ran out before anyone joined.</summary>
        public const string InviteExpired = "THE INVITE EXPIRED";

        /// <summary>Games won by the home and away side since these two phones connected (rematches keep the sides).</summary>
        public static readonly int[] Series = new int[2];

        /// <summary>
        /// The text a host sends: what to tap, and the code after the word CODE, which PASTE CODE on the friend's
        /// phone finds (<see cref="InviteCode.Find"/>).
        /// </summary>
        public static string InviteText(string code, bool internet) =>
            "Play me head-to-head in 7 on 7 football! Open the game, tap HEAD-TO-HEAD, then PASTE CODE."
            + (internet ? "" : " We both need to be on the same Wi-Fi.") + "\nCODE: " + code;

        /// <summary>A connected game is about to start.</summary>
        public static void Start(LanMatch lan)
        {
            Lan = lan;
            Series[0] = Series[1] = 0;
            KeepAwake(true);
        }

        /// <summary>
        /// While a code is out or a game is on, the phone must not lock itself: that cuts the connection, and a
        /// host waiting for a friend touches nothing.
        /// </summary>
        public static void KeepAwake(bool on) =>
            UnityEngine.Screen.sleepTimeout = on ? UnityEngine.SleepTimeout.NeverSleep : UnityEngine.SleepTimeout.SystemSetting;

        /// <summary>This build, for the handshake: the same on every phone it's installed on (FNV-1a of the build stamp).</summary>
        public static int BuildId()
        {
            var stamp = UnityEngine.Resources.Load<UnityEngine.TextAsset>("build_stamp");
            if (stamp == null) return 0;
            uint h = 2166136261u;
            foreach (char c in stamp.text.Trim()) h = (h ^ c) * 16777619u;
            return (int)h;
        }

        public static void End()
        {
            KeepAwake(false);
            Lan?.Dispose();
            Lan = null;
            GameSetup.Online = false;
        }
    }
}
