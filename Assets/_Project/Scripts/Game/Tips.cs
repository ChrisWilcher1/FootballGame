using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Coach tips (O3): one line the first couple of times each situation comes up, then never again. A setting turns
    /// them off; RESET TIPS brings them back.
    /// </summary>
    public static class Tips
    {
        const string OnKey = "fg.tips", Prefix = "fg.tip.";
        public const int TimesEach = 2;

        public static bool On { get => PlayerPrefs.GetInt(OnKey, 1) == 1; set { PlayerPrefs.SetInt(OnKey, value ? 1 : 0); PlayerPrefs.Save(); } }

        static readonly string[] All = { "playcall", "defcall", "snap", "throw", "carrier", "defense", "tackle", "kick", "catch", "pick", "replay", "tracker", "nohuddle", "flip", "snap_skill", "route", "slide", "defense2", "defense3", "coachcam", "divetackle" };

        public static void Reset()
        {
            foreach (var k in All) PlayerPrefs.DeleteKey(Prefix + k);
            PlayerPrefs.Save();
        }

        /// <summary>Shows the tip if it hasn't been shown <see cref="TimesEach"/> times. Returns true when it showed.</summary>
        /// <summary>The tutorial is teaching: its coach card does the talking, so the tips wait (and aren't used up).</summary>
        public static bool Suppressed;

        public static bool Show(MatchHud hud, string id, string text, bool side = false)
        {
            if (Suppressed || !On || hud == null || hud.TipShowing) return false;
            int n = PlayerPrefs.GetInt(Prefix + id, 0);
            if (n >= TimesEach) return false;
            PlayerPrefs.SetInt(Prefix + id, n + 1);
            PlayerPrefs.Save();
            hud.Tip("COACH TIP", text, side: side);
            return true;
        }
    }
}
