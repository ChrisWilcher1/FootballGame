using UnityEngine;
using FootballGame.Sim.Matches;

namespace FootballGame.Game.Controls
{
    public enum ControlScheme { Arcade, Classic }
    /// <summary>Settings > Control help. How much the game helps the thumbs; nothing to do with the opponent's level (Difficulty).</summary>
    public enum AssistLevel { High, Medium, Low }

    /// <summary>
    /// Player control preferences (pause > Controls), kept in PlayerPrefs and applied live.
    /// Arcade: push the stick past its ring to sprint, swipes on. Classic: a held TURBO button, Blitz style.
    /// </summary>
    public static class ControlSettings
    {
        const string K = "fg.controls.";

        public static ControlScheme Scheme = ControlScheme.Arcade;
        public static AssistLevel Assist = AssistLevel.Medium;
        /// <summary>Button size multiplier, 0.8 to 1.3.</summary>
        public static float ButtonScale = 1f;
        /// <summary>Resting button opacity, 0.4 to 1.</summary>
        public static float Opacity = 0.7f;
        public static bool LeftHanded;
        public static bool HapticsOn = true;
        public static bool Gestures = true;
        /// <summary>Dec 28 (Chris): defense on one button. TACKLE takes flicks (up big hit, down dive, sideways STRIP or SHED) and the
        /// STRIP and DIVE buttons go. Off: the buttons as they were.</summary>
        public static bool DefenseFlicks;

        static bool _loaded;

        public static void Load()
        {
            _loaded = true;
            Scheme = (ControlScheme)PlayerPrefs.GetInt(K + "scheme", (int)ControlScheme.Arcade);
            Assist = (AssistLevel)PlayerPrefs.GetInt(K + "assist", (int)AssistLevel.Medium);
            ButtonScale = Mathf.Clamp(PlayerPrefs.GetFloat(K + "size", 1f), 0.8f, 1.3f);
            Opacity = Mathf.Clamp(PlayerPrefs.GetFloat(K + "opacity", 0.7f), 0.4f, 1f);
            LeftHanded = PlayerPrefs.GetInt(K + "lefty", 0) == 1;
            HapticsOn = PlayerPrefs.GetInt(K + "haptics", 1) == 1;
            Gestures = PlayerPrefs.GetInt(K + "gestures", 1) == 1;
            DefenseFlicks = PlayerPrefs.GetInt(K + "defenseflicks", 0) == 1;
        }

        public static void EnsureLoaded() { if (!_loaded) Load(); }

        public static void Save()
        {
            PlayerPrefs.SetInt(K + "scheme", (int)Scheme);
            PlayerPrefs.SetInt(K + "assist", (int)Assist);
            PlayerPrefs.SetFloat(K + "size", ButtonScale);
            PlayerPrefs.SetFloat(K + "opacity", Opacity);
            PlayerPrefs.SetInt(K + "lefty", LeftHanded ? 1 : 0);
            PlayerPrefs.SetInt(K + "haptics", HapticsOn ? 1 : 0);
            PlayerPrefs.SetInt(K + "gestures", Gestures ? 1 : 0);
            PlayerPrefs.SetInt(K + "defenseflicks", DefenseFlicks ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Stick snap toward straight upfield / straight to the sideline, in degrees.</summary>
        public static float NorthSouthSnapDeg => Assist == AssistLevel.High ? 10f : Assist == AssistLevel.Medium ? 6f : 0f;

        /// <summary>Pushes the assist level into the sim. Call after creating a Match and whenever the setting changes.</summary>
        public static void ApplyTo(Match m)
        {
            EnsureLoaded();
            if (m == null) return;
            switch (Assist)
            {
                case AssistLevel.High: m.AssistStrength = 0.55; m.HumanWrapReach = 2.9; m.InputBuffer = 0.20; m.AutoSwitchOnThrow = false; break;
                case AssistLevel.Medium: m.AssistStrength = 0.40; m.HumanWrapReach = 2.6; m.InputBuffer = 0.15; m.AutoSwitchOnThrow = false; break;
                default: m.AssistStrength = 0.15; m.HumanWrapReach = 2.0; m.InputBuffer = 0.10; m.AutoSwitchOnThrow = false; break;
            }
        }
    }
}
