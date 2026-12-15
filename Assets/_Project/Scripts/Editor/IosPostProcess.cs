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
            // tester reports (pause > REPORT A PROBLEM) land in the app's Documents folder: show it in the Files app
            plist.root.SetBoolean("UIFileSharingEnabled", true);
            plist.root.SetBoolean("LSSupportsOpeningDocumentsInPlace", true);
            // head-to-head on the same Wi-Fi: iOS asks once before the game may talk to the other phone
            plist.root.SetString("NSLocalNetworkUsageDescription", "Play head-to-head against a friend's phone on the same Wi-Fi.");
            plist.WriteToFile(plistPath);

            // sign-in: Game Center and Sign in with Apple (Plugins/iOS/FGAccounts.mm)
            string projPath = PBXProject.GetPBXProjectPath(path);
            var proj = new PBXProject();
            proj.ReadFromFile(projPath);
            string fw = proj.GetUnityFrameworkTargetGuid();
            proj.AddFrameworkToProject(fw, "GameKit.framework", false);
            proj.AddFrameworkToProject(fw, "AuthenticationServices.framework", false);
            proj.WriteToFile(projPath);

            // the capabilities need a paid Apple developer team: only when Resources/accounts.json turns them on
            var cfg = AccountsConfig();
            if (cfg.gameCenterCapability || cfg.appleSignInCapability)
            {
                var caps = new ProjectCapabilityManager(projPath, "Unity-iPhone/FootballGame.entitlements", null, proj.GetUnityMainTargetGuid());
                if (cfg.gameCenterCapability) caps.AddGameCenter();
                if (cfg.appleSignInCapability) caps.AddSignInWithApple();
                caps.WriteToFile();
            }
        }

        [System.Serializable]
        sealed class Cfg { public bool gameCenterCapability, appleSignInCapability; }

        static Cfg AccountsConfig()
        {
            var p = "Assets/_Project/Resources/accounts.json";
            try { return File.Exists(p) ? UnityEngine.JsonUtility.FromJson<Cfg>(File.ReadAllText(p)) ?? new Cfg() : new Cfg(); }
            catch { return new Cfg(); }
        }
    }
}
#endif
