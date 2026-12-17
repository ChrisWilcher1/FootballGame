using System.IO;
using System.Linq;
using FootballGame.Game;
using FootballGame.Presentation.CameraRig;
using UnityEditor;
using MenuItem = UnityEditor.MenuItem;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FootballGame.EditorTools
{
    /// <summary>
    /// One-time project setup, safe to run again: render pipeline, iPhone/iPad player settings, lab materials
    /// and the Movement Lab scene. Menu: FootballGame > Setup Project. Command line:
    /// Unity -batchmode -projectPath . -executeMethod FootballGame.EditorTools.ProjectBootstrap.Run -quit
    /// </summary>
    public static class ProjectBootstrap
    {
        private const string Root = "Assets/_Project";
        private const string UrpFolder = Root + "/Settings/URP";
        private const string MatFolder = Root + "/Art/Materials/Lab";
        private const string LabScene = Root + "/Scenes/Labs/MovementLab.unity";

        [MenuItem("FootballGame/Setup Project")]
        public static void Run()
        {
            ConfigureRenderPipeline();
            ConfigurePlayer();
            BuildMovementLab();
            MatchSceneBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[FootballGame] Setup complete.");
        }

        private static void ConfigureRenderPipeline()
        {
            var guids = AssetDatabase.FindAssets("t:RenderPipelineAsset", new[] { UrpFolder });
            var path = guids.Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.Contains("Mobile")) ??
                       guids.Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            if (path == null) { Debug.LogWarning("[FootballGame] No URP asset found in " + UrpFolder); return; }
            var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(path);
            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
                QualitySettings.vSyncCount = 0;
            }
            QualitySettings.SetQualityLevel(current, false);
            Debug.Log("[FootballGame] Render pipeline: " + path);
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "FootballGame";
            PlayerSettings.productName = "FootballGame";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.wilcher.footballgame");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.statusBarHidden = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // Input System only (the old Input Manager is off)
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (settings != null)
            {
                var so = new SerializedObject(settings);
                var p = so.FindProperty("activeInputHandler");
                if (p != null && p.intValue != 1) { p.intValue = 1; so.ApplyModifiedProperties(); }
            }
        }

        internal static Material Mat(string name, Color color, float smoothness, bool unlit = false)
        {
            Directory.CreateDirectory(MatFolder);
            string path = $"{MatFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = (unlit ? Shader.Find("Universal Render Pipeline/Unlit") : Shader.Find("Universal Render Pipeline/Lit")) ?? Shader.Find("Standard");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void BuildMovementLab()
        {
            var turf = Mat("Turf", new Color(0.16f, 0.42f, 0.18f), 0.15f);
            var line = Mat("Line", new Color(0.95f, 0.95f, 0.95f), 0.2f);
            var endZone = Mat("EndZone", new Color(0.10f, 0.22f, 0.45f), 0.15f);
            var offense = Mat("Offense", new Color(0.75f, 0.12f, 0.12f), 0.4f);
            var defense = Mat("Defense", new Color(0.92f, 0.92f, 0.92f), 0.4f);

            Directory.CreateDirectory(Path.GetDirectoryName(LabScene));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Stadium Key Light");
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.6f;
            l.shadows = LightShadows.Hard;
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.38f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.16f, 0.12f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.07f, 0.1f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 250f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<BroadcastCamera>();

            var lab = new GameObject("MovementLab").AddComponent<MovementLab>();
            lab.FieldMaterial = turf;
            lab.LineMaterial = line;
            lab.EndZoneMaterial = endZone;
            lab.OffenseMaterial = offense;
            lab.DefenseMaterial = defense;

            EditorSceneManager.SaveScene(scene, LabScene);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != LabScene).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(LabScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[FootballGame] Movement Lab scene saved: " + LabScene);
        }
    }
}
