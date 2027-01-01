using System;
using System.Collections.Generic;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Coach tips (O3). Dec 28 (Chris): never in the middle of a game. A game gets one tip on its loading screen
    /// (<see cref="NextForLoading"/>, <see cref="LoadingScreen"/>); the little pop-ups only come up in practice drills,
    /// the first couple of times each situation does. A setting turns both off; turning it back on starts them over.
    /// </summary>
    public static class Tips
    {
        const string OnKey = "fg.tips", Prefix = "fg.tip.", LoadingKey = "fg.loadtip.";
        public const int TimesEach = 2;

        public static bool On { get => PlayerPrefs.GetInt(OnKey, 1) == 1; set { PlayerPrefs.SetInt(OnKey, value ? 1 : 0); PlayerPrefs.Save(); } }

        static readonly string[] All = { "playcall", "defcall", "audible", "offaudible", "snap", "defense4", "kick", "tackle", "divetackle", "route", "slide", "catch", "pick", "dive", "fair", "cover", "takeball" };

        public static void Reset()
        {
            foreach (var k in All) PlayerPrefs.DeleteKey(Prefix + k);
            foreach (Who w in Enum.GetValues(typeof(Who))) PlayerPrefs.DeleteKey(LoadingKey + (int)w);
            PlayerPrefs.Save();
        }

        /// <summary>No pop-ups: a real game is on, or the tutorial's coach card is doing the talking.</summary>
        public static bool Suppressed;

        /// <summary>Shows the pop-up if it hasn't been shown <see cref="TimesEach"/> times. Returns true when it showed.</summary>
        public static bool Show(MatchHud hud, string id, string text)
        {
            if (Suppressed || !On || hud == null || hud.TipShowing) return false;
            int n = PlayerPrefs.GetInt(Prefix + id, 0);
            if (n >= TimesEach) return false;
            PlayerPrefs.SetInt(Prefix + id, n + 1);
            PlayerPrefs.Save();
            hud.Tip("COACH TIP", text);
            return true;
        }

        // ------------------------------------------------------------ the loading screen

        /// <summary>What you play in the game that's loading: both sides, or your own spot in a career.</summary>
        [Flags]
        public enum Who { Everyone = 1, Quarterback = 2, Runner = 4, Defender = 8 }

        const Who Offense = Who.Everyone | Who.Quarterback, Ball = Offense | Who.Runner, Tackler = Who.Everyone | Who.Defender;

        static readonly (Who Who, string Text)[] Loading =
        {
            (Offense, "Tap a receiver's button for a lob, or hold it for a bullet. The longer you hold, the harder it's thrown."),
            (Tackler, "Get close and tap TACKLE. Flick up on TACKLE for a big hit."),
            (Ball, null),   // turbo: the words depend on the button layout
            (Who.Everyone, "Pull back on KICK the way the arrow points to set the power, slide to aim, then let go."),
            (Offense, "Slide your thumb before you let go of a pass to put the ball away from the defender."),
            (Tackler, "Hold ZOOM OUT before the snap to see every defender's job."),
            (Who.Runner, "Your route runs on its own, and the stick adjusts it. Tap BALL! when you're open."),
            (Ball, "DIVE stretches for the goal line or the first down. You go down where you land."),
            (Tackler, "Settings has Defense flicks: flick TACKLE to dive, STRIP the ball or SHED a blocker."),
            (Tackler, "DIVE at a runner from a few yards away to bring him down. Miss and you're on the turf."),
            (Offense, "COACH'S PICKS fit the down and distance. FLIP runs a play to the other side."),
            (Tackler, "Ball in the air: SWAT knocks it down. PICK goes for the interception, but it's riskier."),
            (Ball, "Ball coming to you? HIGH POINT over a defender, SECURE to hold on, or IN STRIDE to keep running."),
            (Tackler, "STRIP is a gamble: the ball can pop loose, but you'll probably miss the tackle."),
            (Offense, "Out of the pocket, SLIDE gives yourself up safely. Slide late and you still take the hit."),
            (Who.Everyone, "Catch a kick in your end zone and you can run it out, or stand still to take a knee."),
        };

        /// <summary>Every loading tip for this kind of player, in the order they come up.</summary>
        public static List<string> LoadingFor(Who who)
        {
            var list = new List<string>();
            foreach (var t in Loading) if ((t.Who & who) != 0) list.Add(t.Text ?? TurboTip);
            return list;
        }

        static string TurboTip => (Controls.ControlSettings.Scheme == Controls.ControlScheme.Arcade
            ? "For turbo, push the stick past the ring." : "For turbo, hold the TURBO button.") + " It runs out, so save it for open field.";

        /// <summary>The next loading tip, a different one each game, or null with coach tips off.</summary>
        public static string NextForLoading(Who who)
        {
            if (!On) return null;
            var list = LoadingFor(who);
            int n = PlayerPrefs.GetInt(LoadingKey + (int)who, 0);
            PlayerPrefs.SetInt(LoadingKey + (int)who, (n + 1) % list.Count);
            PlayerPrefs.Save();
            return list[n % list.Count];
        }
    }
}
