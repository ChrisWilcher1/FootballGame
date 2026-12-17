using System.IO;
using System.Linq;
using FootballGame.Game;
using FootballGame.Presentation.CameraRig;
using UnityEditor;
using MenuItem = UnityEditor.MenuItem;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootballGame.EditorTools
{
    /// <summary>Builds the playable Match scene (first in the build) with its materials. Re-run safely from Setup Project.</summary>
    public static class MatchSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Stadiums/Match.unity";

        [MenuItem("FootballGame/Build Match Scene")]
        public static void Build()
        {
            var M = (System.Func<string, Color, float, bool, Material>)((n, c, s, u) => ProjectBootstrap.Mat(n, c, s, u));
            var turf = M("FieldPaint", Color.white, 0.08f, false);
            var line = M("Line", new Color(0.95f, 0.95f, 0.95f), 0.2f, false);
            var endZone = M("EndZone", new Color(0.10f, 0.22f, 0.45f), 0.15f, false);
            var home = M("TeamHome", new Color(0.12f, 0.31f, 0.63f), 0.45f, false);
            var away = M("TeamAway", new Color(0.70f, 0.15f, 0.17f), 0.45f, false);
            var ball = M("Football", new Color(0.45f, 0.24f, 0.12f), 0.35f, false);
            var los = M("LineOfScrimmage", new Color(0.25f, 0.55f, 1f), 0f, true);
            var fd = M("FirstDownLine", new Color(1f, 0.85f, 0.1f), 0f, true);
            var ring = M("YouRing", new Color(1f, 0.9f, 0.2f), 0f, true);
            var stands = M("Stands", new Color(0.22f, 0.24f, 0.28f), 0.1f, false);
            var wall = M("Wall", new Color(0.06f, 0.08f, 0.12f), 0.2f, false);
            var glow = M("Glow", new Color(1f, 0.98f, 0.9f), 0f, true);
            var post = M("GoalPost", new Color(1f, 0.82f, 0.1f), 0.5f, false);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Stadium Key Light");
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.5f;
            l.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.38f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.16f, 0.12f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.36f, 0.5f, 0.68f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            camGo.AddComponent<AudioListener>();
            var bc = camGo.AddComponent<BroadcastCamera>();
            bc.Height = 11f; bc.Back = 14f; bc.FieldOfView = 50f;

            var runner = new GameObject("Match").AddComponent<MatchRunner>();
            runner.FieldMaterial = turf; runner.LineMaterial = line; runner.EndZoneMaterial = endZone;
            runner.HomeMaterial = home; runner.AwayMaterial = away; runner.BallMaterial = ball;
            runner.LosMaterial = los; runner.FirstDownMaterial = fd; runner.RingMaterial = ring;
            runner.StandsMaterial = stands; runner.WallMaterial = wall; runner.GlowMaterial = glow; runner.PostMaterial = post;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[FootballGame] Match scene saved: " + ScenePath);
        }
    }
}
