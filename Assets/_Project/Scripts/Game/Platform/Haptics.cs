using System.Runtime.InteropServices;

namespace FootballGame.Game
{
    /// <summary>
    /// Taptic feedback on iPhone (UIImpact/UISelectionFeedbackGenerator through a tiny native plugin); does nothing elsewhere.
    /// Styles: 0 light (catch, juke, throw), 1 medium (tackle), 2 heavy (big hit, touchdown). Selection: every button press.
    /// Respects the Haptics setting (pause > Controls).
    /// </summary>
    public static class Haptics
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void FG_HapticImpact(int style);
        [DllImport("__Internal")] static extern void FG_HapticSelection();
        [DllImport("__Internal")] static extern void FG_HapticPrepare();
        public static void Impact(int style) { if (!Controls.ControlSettings.HapticsOn) return; try { FG_HapticImpact(style); } catch { } }
        public static void Selection() { if (!Controls.ControlSettings.HapticsOn) return; try { FG_HapticSelection(); } catch { } }
        public static void Prepare() { if (!Controls.ControlSettings.HapticsOn) return; try { FG_HapticPrepare(); } catch { } }
#else
        public static void Impact(int style) { }
        public static void Selection() { }
        public static void Prepare() { }
#endif
        public static void Light() => Impact(0);
        public static void Medium() => Impact(1);
        public static void Heavy() => Impact(2);
    }
}
