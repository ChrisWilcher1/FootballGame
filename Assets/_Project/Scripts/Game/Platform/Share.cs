using System.Runtime.InteropServices;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Sending a line of text to a friend: the iPhone share sheet (Messages, AirDrop...), opened over the game.
    /// Everywhere else the text goes on the clipboard.
    /// </summary>
    public static class Share
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void FG_ShareText(string text);
#endif
        /// <summary>True when a share sheet opened; false when the text was copied instead.</summary>
        public static bool Text(string text)
        {
#if UNITY_IOS && !UNITY_EDITOR
            try { FG_ShareText(text); return true; } catch { }
#endif
            Copy(text);
            return false;
        }

        public static void Copy(string text) => GUIUtility.systemCopyBuffer = text;
        public static string Pasted => GUIUtility.systemCopyBuffer ?? "";
    }
}
