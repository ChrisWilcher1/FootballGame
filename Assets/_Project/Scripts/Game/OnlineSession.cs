using FootballGame.Sim.Net;

namespace FootballGame.Game
{
    /// <summary>How an online game ended, as this phone saw it.</summary>
    public enum OnlineEnd { Played, Forfeit, Left, LostLine, OutOfStep }

    /// <summary>
    /// An online game between two players' own teams, filled in by the mode that owns them (this assembly can't see it).
    /// </summary>
    public sealed class OwnTeamsGame
    {
        public FootballGame.Sim.Teams.VenueStyle Venue;
        /// <summary>Skin tones, by team, unit (0 offense) and slot.</summary>
        public int[][,] Skin;
        /// <summary>How it ended and who won (1 this phone, 0 nobody, -1 the other), this phone's score and theirs, and the final state's fingerprint. Once a game.</summary>
        public System.Action<OnlineEnd, int, int, int, string> Ended;
        /// <summary>A rematch begins over the same connection.</summary>
        public System.Action<LockstepPeer> Again;
    }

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
        /// <summary>
        /// Two phones that go to the same place find each other with no code: one hosts, the other joins, whoever got
        /// there first. The place is a quick match (<see cref="QuickKey"/>) or two rivals (<see cref="Rivals.MeetKey"/>).
        /// </summary>
        public static System.Func<string, MatchSetup, LanMatch> InternetMeet;
        /// <summary>Everyone looking for a quick match on this build (two builds can't play each other).</summary>
        public static string QuickKey => "quick-" + BuildId().ToString("x8");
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
        public static string InviteText(string code, bool internet, bool rival = false) =>
            (rival ? "Rematch! I'm waiting for you in 7 on 7 football. Open the game, tap HEAD-TO-HEAD, RIVALS, then PLAY on my name. Or tap PASTE CODE."
                   : "Play me head-to-head in 7 on 7 football! Open the game, tap HEAD-TO-HEAD, then PASTE CODE.")
            + (internet ? "" : " We both need to be on the same Wi-Fi.") + "\nCODE: " + code;

        /// <summary>A connected game is about to start.</summary>
        public static void Start(LanMatch lan, bool quick = false)
        {
            Lan = lan; Quick = quick; _recorded = _told = false;
            Series[0] = Series[1] = 0;
            KeepAwake(true);
        }

        /// <summary>This game is a quick match against a stranger (no names, its own record).</summary>
        public static bool Quick { get; private set; }
        static bool _recorded, _told;
        /// <summary>The game between own teams being played, or null for League teams.</summary>
        public static OwnTeamsGame Own;

        /// <summary>The friend on the other phone, or null for a stranger or one who hasn't typed a name.</summary>
        public static string TheirName
        {
            get
            {
                if (Quick || Lan == null) return null;
                var n = Rivals.CleanName(Lan.TheirName);
                return n.Length > 0 ? n : null;
            }
        }
        /// <summary>The name for a sentence.</summary>
        public static string Them => TheirName ?? "YOUR OPPONENT";

        /// <summary>The lifetime record against the friend on the other phone (null before the first game, or a stranger).</summary>
        public static Rivals.Rival Rival => Quick || Lan == null ? null : Rivals.Find(Lan.TheirId);

        /// <summary>This game is decided: 1 won, -1 lost, 0 tied. Counted once, whichever way it ended.</summary>
        public static void Record(int result, int mine, int theirs)
        {
            if (_recorded || Lan == null) return;
            _recorded = true;
            if (Own != null) return;   // the server keeps that record
            if (Quick) Rivals.RecordQuick(result, mine, theirs);
            else Rivals.Record(Lan.TheirId, Lan.TheirName, result, mine, theirs);
        }

        /// <summary>The next game over the same connection counts on its own.</summary>
        public static void Again() { _recorded = _told = false; Own?.Again?.Invoke(Peer); }

        /// <summary>The game is over, whichever way. Only the first call for a game counts.</summary>
        public static void Ended(OnlineEnd how, int result, int mine, int theirs, string game = "")
        {
            if (_told) return;
            _told = true;
            Own?.Ended?.Invoke(how, result, mine, theirs, game);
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
            Lan = null; Own = null;
            GameSetup.Online = false;
        }
    }
}
