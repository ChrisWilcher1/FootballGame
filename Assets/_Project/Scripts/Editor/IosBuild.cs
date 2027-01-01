using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FootballGame.EditorTools
{
    /// <summary>
    /// Exports the Xcode project for iPhone/iPad to Builds/iOS. Menu: FootballGame > Build iOS (Xcode project).
    /// Command line: Unity -batchmode -projectPath . -buildTarget iOS -executeMethod FootballGame.EditorTools.IosBuild.Run -quit
    /// Signing is automatic; pick your team (a free Personal Team works) in Xcode before running on a phone.
    /// </summary>
    public static class IosBuild
    {
        public const string OutDir = "Builds/iOS";

        [MenuItem("FootballGame/Build iOS (Xcode project)")]
        public static void Run()
        {
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            // two phones must work out the same numbers: never let the compiler merge a multiply and an add, which rounds differently
            PlayerSettings.SetAdditionalIl2CppArgs("--compiler-flags=\"-ffp-contract=off\"");
            // every build gets its own number (date and time) so the phone shows which one is installed
            string stamp = System.DateTime.Now.ToString("MMdd.HHmm");
            PlayerSettings.iOS.buildNumber = System.DateTime.Now.ToString("yyMMddHHmm");
            PlayerSettings.bundleVersion = "0.1." + System.DateTime.Now.ToString("MMddHHmm");
            System.IO.Directory.CreateDirectory("Assets/_Project/Resources");
            CoverageMaterial.Ensure();   // the coach cam's transparent zones keep their shader variant
            PlayerMaterial.Ensure();     // the players' smoothness-from-alpha body material keeps its shader variant
            PlayerMaterial.EnsureFolds();   // and the Dec 26 bodies' normal-mapped one
            PlayerMaterial.EnsureNumber();   // alpha-blended jersey digits keep theirs
            System.IO.File.WriteAllText("Assets/_Project/Resources/build_stamp.txt", "build " + stamp);
            AssetDatabase.ImportAsset("Assets/_Project/Resources/build_stamp.txt");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutDir,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[FootballGame] iOS build: {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.outputPath}, scenes: {string.Join(", ", scenes)}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
