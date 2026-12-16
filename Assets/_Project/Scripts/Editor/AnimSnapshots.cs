using System;
using System.Collections.Generic;
using System.IO;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Teams;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Pose = FootballGame.Presentation.Players.Pose;

namespace FootballGame.EditorTools
{
    /// <summary>
    /// Renders the procedural animations to a contact sheet (Logs/anim_sheet.png) so motion can be reviewed
    /// without playing: each row is one move sampled over time, seen side-on, plus a 3/4 row for the run.
    /// Batchmode: -executeMethod FootballGame.EditorTools.AnimSnapshots.Run (needs graphics, not -nographics).
    /// </summary>
    public static class AnimSnapshots
    {
        const int Cell = 220, Cols = 8;

        struct Clip
        {
            public string Name; public Pose Pose; public Vector3 Vel; public float Dur; public bool Carry, Passer;
            public int Stance; public float Yaw; public Pose Before; public float BeforeT; public int Dir;
        }

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 4f;
            ground.GetComponent<Renderer>().sharedMaterial = new Material(shader) { color = new Color(0.2f, 0.42f, 0.2f) };
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.4f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(78f, -20f, 0f);   // high sun: shadows under the feet
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.56f);

            var u = Uniform.ForTeam(mat, League.Teams[0], true);
            var go = PlayerModelBuilder.Create("Model", u, 22, 1f, 3);
            var rig = go.GetComponent<PlayerRig>();

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.36f, 0.5f, 0.68f);
            cam.fieldOfView = 30f;
            var rt = new RenderTexture(Cell, Cell, 24);
            cam.targetTexture = rt;

            var clips = new List<Clip>
            {
                new Clip { Name = "run side (ball tucked)", Pose = Pose.Normal, Vel = new Vector3(0, 0, 8f), Dur = 0.5f, Carry = true },
                new Clip { Name = "sprint no ball 3/4", Pose = Pose.Normal, Vel = new Vector3(0, 0, 8f), Dur = 0.5f, Yaw = 45f },
                new Clip { Name = "jog", Pose = Pose.Normal, Vel = new Vector3(0, 0, 3.5f), Dur = 0.6f },
                new Clip { Name = "backpedal", Pose = Pose.Normal, Vel = new Vector3(0, 0, -3.5f), Dur = 0.5f },
                new Clip { Name = "tackled fwd", Pose = Pose.Down, Vel = new Vector3(0, 0, 6f), Dur = 0.9f, Carry = true },
                new Clip { Name = "hit back", Pose = Pose.Down, Vel = new Vector3(0, 0, -3f), Dur = 0.9f },
                new Clip { Name = "get up", Pose = Pose.Normal, Vel = Vector3.zero, Dur = 0.9f, Before = Pose.Down, BeforeT = 1.2f },
                new Clip { Name = "throw", Pose = Pose.Throw, Vel = Vector3.zero, Dur = 0.42f, Passer = true },
                new Clip { Name = "catch", Pose = Pose.Catch, Vel = new Vector3(0, 0, 5f), Dur = 0.5f },
                new Clip { Name = "tackle", Pose = Pose.Lunge, Vel = new Vector3(0, 0, 5f), Dur = 0.42f },
                new Clip { Name = "juke", Pose = Pose.Juke, Vel = new Vector3(2f, 0, 5f), Dur = 0.35f, Carry = true, Dir = 1, Yaw = 90f },
                new Clip { Name = "stance 3pt", Pose = Pose.Stance, Vel = Vector3.zero, Dur = 0.4f, Stance = 0 },
                new Clip { Name = "QB slide", Pose = Pose.Slide, Vel = new Vector3(0, 0, 3f), Dur = 0.55f, Carry = true },
            };

            // warm-up render so the first cell isn't drawn before the materials are ready
            cam.transform.position = new Vector3(6.2f, 1.1f, 0.4f); cam.transform.LookAt(new Vector3(0, 0.85f, 0.4f));
            cam.Render(); cam.Render();
            int rows = clips.Count;
            var sheet = new Texture2D(Cell * Cols, Cell * rows, TextureFormat.RGB24, false);
            var read = new Texture2D(Cell, Cell, TextureFormat.RGB24, false);
            for (int ri = 0; ri < rows; ri++)
            {
                var c = clips[ri];
                var anim = new PlayerAnimator(rig);
                const float dt = 1f / 60f;
                // settle, and play whatever came before (a fall before the get-up)
                for (int i = 0; i < 40; i++) anim.Tick(dt, Vector3.zero, Pose.Normal, 0, 0, Ctx(c, 0));
                if (c.BeforeT > 0) for (float t = 0; t < c.BeforeT; t += dt) anim.Tick(dt, new Vector3(0, 0, 5f), c.Before, 0, 0, Ctx(c, 0));
                if (c.Pose == Pose.Normal && c.Vel.sqrMagnitude > 0) for (int i = 0; i < 60; i++) anim.Tick(dt, c.Vel, c.Pose, 0, c.Dir, Ctx(c, 0));
                float tt = 0f;
                for (int col = 0; col < Cols; col++)
                {
                    float target = c.Dur * col / (Cols - 1);
                    while (tt < target - 1e-4f) { tt += dt; anim.Tick(dt, c.Vel, c.Pose, Mathf.Clamp01(tt / c.Dur), c.Dir, Ctx(c, 0)); }
                    if (col == 0) anim.Tick(dt, c.Vel, c.Pose, 0, c.Dir, Ctx(c, 0));
                    go.transform.rotation = Quaternion.Euler(0, c.Yaw, 0);
                    // camera side-on (from the player's right), framing the whole body
                    cam.transform.position = new Vector3(6.2f, 1.1f, 0.4f);
                    cam.transform.LookAt(new Vector3(0, 0.85f, 0.4f));
                    BakeSkin(go);
                    cam.Render();
                    RenderTexture.active = rt;
                    read.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0); read.Apply();
                    RenderTexture.active = null;
                    sheet.SetPixels(col * Cell, (rows - 1 - ri) * Cell, Cell, Cell, read.GetPixels());
                }
                Debug.Log($"[AnimSnapshots] row {ri}: {c.Name}");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/anim_sheet.png", sheet.EncodeToPNG());
            var names = new List<string>(); foreach (var c in clips) names.Add(c.Name);
            File.WriteAllText("Logs/anim_sheet.txt", "rows top to bottom: " + string.Join(", ", names) + "\ncolumns: time across each move\n");
            Debug.Log("[AnimSnapshots] wrote Logs/anim_sheet.png");
        }

        // Skinned meshes only re-skin in the player loop, which a batchmode render loop never runs: the rigged body
        // would show its first pose moved around by the root bone. Bake the current pose to a plain mesh instead.
        static GameObject _baked; static Mesh _bakedMesh;
        static void BakeSkin(GameObject go)
        {
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null) return;
            if (_baked == null)
            {
                _bakedMesh = new Mesh();
                _baked = new GameObject("BakedBody");
                _baked.AddComponent<MeshFilter>().sharedMesh = _bakedMesh;
                _baked.AddComponent<MeshRenderer>().sharedMaterial = smr.sharedMaterial;
            }
            smr.forceRenderingOff = true;
            smr.BakeMesh(_bakedMesh, true);
            _baked.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
        }

        static AnimCtx Ctx(in Clip c, float t) => new AnimCtx { Carrying = c.Carry || c.Passer, Passer = c.Passer, Stance = c.Stance, Variation = 0.4f };
    }
}
