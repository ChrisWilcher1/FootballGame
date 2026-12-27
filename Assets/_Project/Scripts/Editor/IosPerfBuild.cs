#if UNITY_IOS
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace FootballGame.EditorTools
{
    /// <summary>
    /// Exports the phone speed test (<c>PerfRun</c>) to Builds/iOSPerf. It is its own app on the phone, next to the
    /// game, so it never replaces the build being played. Menu: FootballGame > Build iOS speed test.
    /// Command line: Unity -batchmode -projectPath . -buildTarget iOS -executeMethod FootballGame.EditorTools.IosPerfBuild.Run -quit
    /// The project's own settings are put back afterwards.
    /// </summary>
    public static class IosPerfBuild
    {
        public const string OutDir = "Builds/iOSPerf";
        const string StampPath = "Assets/_Project/Resources/build_stamp.txt";

        [MenuItem("FootballGame/Build iOS speed test")]
        public static void Run()
        {
            string id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            string name = PlayerSettings.productName;
            bool timing = PlayerSettings.enableFrameTimingStats, signing = PlayerSettings.iOS.appleEnableAutomaticSigning;
            var device = PlayerSettings.iOS.targetDevice;
            string minOs = PlayerSettings.iOS.targetOSVersionString;
            string oldStamp = File.Exists(StampPath) ? File.ReadAllText(StampPath) : null;
            bool ok = false;
            try
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, id + ".perf");
                PlayerSettings.productName = "FG Speed Test";
                PlayerSettings.enableFrameTimingStats = true;   // CPU and GPU time per frame
                PlayerSettings.iOS.appleEnableAutomaticSigning = true;
                PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
                PlayerSettings.iOS.targetOSVersionString = "15.0";
                // the same shader variants as the real build
                CoverageMaterial.Ensure(); PlayerMaterial.Ensure(); PlayerMaterial.EnsureNumber();
                File.WriteAllText(StampPath, "speed test " + System.DateTime.Now.ToString("MMdd.HHmm"));
                AssetDatabase.ImportAsset(StampPath);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = OutDir,
                    target = BuildTarget.iOS,
                    targetGroup = BuildTargetGroup.iOS,
                    options = BuildOptions.None,   // a release build: development builds run slower
                    extraScriptingDefines = new[] { "FG_PERF" }
                });
                ok = report.summary.result == BuildResult.Succeeded;
                if (ok) AddThermalState();
                Debug.Log($"[FootballGame] iOS speed test build: {report.summary.result}, {report.summary.totalErrors} errors, {OutDir}");
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, id);
                PlayerSettings.productName = name;
                PlayerSettings.enableFrameTimingStats = timing;
                PlayerSettings.iOS.appleEnableAutomaticSigning = signing;
                PlayerSettings.iOS.targetDevice = device;
                PlayerSettings.iOS.targetOSVersionString = minOs;
                if (oldStamp != null) { File.WriteAllText(StampPath, oldStamp); AssetDatabase.ImportAsset(StampPath); }
                else AssetDatabase.DeleteAsset(StampPath);
                AssetDatabase.SaveAssets();
            }
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        /// <summary>The phone's heat level, which Unity doesn't report. Added to this Xcode project only.</summary>
        static void AddThermalState()
        {
            const string file = "FGPerfThermal.m";
            File.WriteAllText(Path.Combine(OutDir, file),
                "#import <Foundation/Foundation.h>\nint FGPerfThermalState(void) { return (int)NSProcessInfo.processInfo.thermalState; }\n");
            string path = PBXProject.GetPBXProjectPath(OutDir);
            var proj = new PBXProject();
            proj.ReadFromFile(path);
            proj.AddFileToBuild(proj.GetUnityFrameworkTargetGuid(), proj.AddFile(file, file));
            proj.WriteToFile(path);
        }
    }
}
#endif
