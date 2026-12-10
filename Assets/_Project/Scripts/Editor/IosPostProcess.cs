#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace FootballGame.EditorTools
{
    /// <summary>Info.plist tweaks after the Xcode export: allow 120 Hz on ProMotion iPhones, and say why the game uses the local network.</summary>
    public static class IosPostProcess
    {
        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("CADisableMinimumFrameDurationOnPhone", true);
            // head-to-head on the same Wi-Fi: iOS asks once before the game may talk to the other phone
            plist.root.SetString("NSLocalNetworkUsageDescription", "Play head-to-head against a friend's phone on the same Wi-Fi.");
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
