using System.Runtime.InteropServices;

namespace FootballGame.Game
{
    /// <summary>
    /// Taptic feedback on iPhone (UIImpactFeedbackGenerator through a tiny native plugin); does nothing elsewhere.
    /// Styles: 0 light (catch, juke), 1 medium (tackle), 2 heavy (big hit, touchdown).
    /// </summary>
    public static class Haptics
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void FG_HapticImpact(int style);
        public static void Impact(int style) { try { FG_HapticImpact(style); } catch { } }
#else
        public static void Impact(int style) { }
#endif
        public static void Light() => Impact(0);
        public static void Medium() => Impact(1);
        public static void Heavy() => Impact(2);
    }
}
