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
    /// Renders two-man contact (Logs/contact_sheet.png): an engaged block, the three block sheds, a wrap tackle and a
    /// broken tackle, each row sampled over time from a 3/4 camera, with the animator posing both bodies and the
    /// <see cref="ContactDirector"/> fitting them together, the same calls the match makes every frame.
    /// Batchmode: -executeMethod FootballGame.EditorTools.ContactSnapshots.Run (needs graphics).
    /// </summary>
    public static class ContactSnapshots
    {
        const int Cell = 260, Cols = 8;

        sealed class Man
        {
            public GameObject Go; public MatchPlayerView View; public PlayerAnimator Anim; public PlayerRig Rig;
        }

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 6f;
            ground.GetComponent<Renderer>().sharedMaterial = new Material(shader) { color = new Color(0.2f, 0.42f, 0.2f) };
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.4f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(70f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.56f);

            Man Make(int team, int number)
            {
                var u = Uniform.ForTeam(mat, League.Teams[team], team == 0);
                var go = PlayerModelBuilder.Create("Man" + number, u, number, 1f, number);
                var m = new Man { Go = go, Rig = go.GetComponent<PlayerRig>() };
                m.View = go.GetComponent<MatchPlayerView>();
                if (m.View == null) m.View = go.AddComponent<MatchPlayerView>();
                m.View.Rig = m.Rig;
                m.Anim = new PlayerAnimator(m.Rig);
                return m;
            }
            var a = Make(0, 72);   // offense: blocker / ball carrier
            var b = Make(1, 91);   // defense: rusher / tackler

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.36f, 0.5f, 0.68f);
            cam.fieldOfView = 34f;
            var rt = new RenderTexture(Cell, Cell, 24);
            cam.targetTexture = rt;
            cam.transform.position = new Vector3(5f, 2f, 3f); cam.transform.LookAt(Vector3.up);
            cam.Render(); cam.Render();

            var rows = new List<string> { "block engaged", "shed: swim", "shed: rip", "shed: bull rush", "wrap tackle", "broken tackle", "TD floss", "TD c-walk", "wrap and drive", "press: hand fight", "press: jammed, rerouted", "press: corner whiffs" };
            var sheet = new Texture2D(Cell * Cols, Cell * rows.Count, TextureFormat.RGB24, false);
            var read = new Texture2D(Cell, Cell, TextureFormat.RGB24, false);
            const float dt = 1f / 60f;
            var ctx = new AnimCtx { Variation = 0.4f };
            var carry = new AnimCtx { Variation = 0.6f, Carrying = true };
            var director = new ContactDirector();

            for (int ri = 0; ri < rows.Count; ri++)
            {
                a.Anim = new PlayerAnimator(a.Rig); b.Anim = new PlayerAnimator(b.Rig);
                bool tackle = ri == 4 || ri == 5 || ri == 8;
                float dur = ri == 0 ? 1.6f : ri <= 2 ? 0.8f : ri == 3 ? 1.1f : ri == 4 ? 1.4f : ri == 5 ? 0.9f : ri == 6 ? 1.6f : ri == 7 ? 5.0f
                          : ri == 8 ? 0.6f : ri == 9 ? 0.5f : ri == 10 ? 0.6f : 0.3f;
                bool dance = ri == 6 || ri == 7;
                // settle into the starting pose
                for (int i = 0; i < 60; i++)
                {
                    if (tackle) { a.Anim.Tick(dt, new Vector3(0, 0, 6f), Pose.Normal, 0, 0, carry); b.Anim.Tick(dt, new Vector3(0, 0, 6f), Pose.Lunge, 0.5f, 0, ctx); }
                    else { a.Anim.Tick(dt, Vector3.zero, Pose.Block, 0, 0, ctx); b.Anim.Tick(dt, Vector3.zero, Pose.Block, 0, 0, ctx); }
                }
                float tt = 0f;
                for (int col = 0; col < Cols; col++)
                {
                    float target = dur * col / (Cols - 1);
                    while (tt < target - 1e-4f || col == 0 && tt == 0f)
                    {
                        tt += dt;
                        Step(ri, tt, a, b, dt, ctx, carry);
                        if (col == 0) break;
                    }
                    Place(ri, tt, a, b);
                    switch (ri)
                    {
                        case 0: ContactDirector.PoseBlock(a.View, b.View, tt + 0.5f); break;
                        case 1: case 2: case 3: ContactDirector.PoseShed(b.View, a.View, ri - 1, -1f, tt); break;
                        case 4: director.PoseTackle(b.View, a.View, tt); break;
                        case 5: ContactDirector.PoseBroken(b.View, a.View, tt); break;
                        case 8: ContactDirector.PoseWrapPair(b.View, a.View, Mathf.Clamp01(tt / dur)); break;
                        case 9: case 10: case 11: ContactDirector.PoseJam(a.View, b.View, ri == 9 ? 2 : ri == 10 ? 3 : 1, 1, Mathf.Clamp01(tt / dur)); break;
                        default: Dances.Apply(a.Rig, ri == 6 ? Dances.Kind.Floss : Dances.Kind.CWalk, tt, 1f); break;
                    }
                    a.View.ApplySkin(); b.View.ApplySkin();
                    Vector3 mid = (a.Go.transform.position + b.Go.transform.position) * 0.5f;
                    cam.transform.position = mid + new Vector3(4.6f, 2.0f, 2.6f);
                    cam.transform.LookAt(mid + Vector3.up * 0.8f);
                    if (dance) { cam.transform.position = new Vector3(-1.6f, 1.4f, 3.4f); cam.transform.LookAt(Vector3.up * 0.95f); }
                    Bake(a.Go); Bake(b.Go);
                    cam.Render();
                    RenderTexture.active = rt;
                    read.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0); read.Apply();
                    RenderTexture.active = null;
                    sheet.SetPixels(col * Cell, (rows.Count - 1 - ri) * Cell, Cell, Cell, read.GetPixels());
                }
                Debug.Log($"[ContactSnapshots] row {ri}: {rows[ri]}");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/contact_sheet.png", sheet.EncodeToPNG());
            File.WriteAllText("Logs/contact_sheet.txt", "rows top to bottom: " + string.Join(", ", rows) + "\ncolumns: time across each move\nblue-ish home team = blocker / carrier, other team = rusher / tackler\n");
            Debug.Log("[ContactSnapshots] wrote Logs/contact_sheet.png");
        }

        // where the two men stand at time t of each row (the sim would supply this in a match)
        static void Place(int row, float t, Man a, Man b)
        {
            switch (row)
            {
                case 0:
                    a.Go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    b.Go.transform.SetPositionAndRotation(new Vector3(0, 0, 1.0f), Quaternion.Euler(0, 180f, 0));
                    break;
                case 1: case 2: case 3:
                {
                    // the rusher goes by on the blocker's left (-x), turning upfield past him (a bull rush comes
                    // straight on and only slips off at the end; the director drives the pair back)
                    float s = Mathf.Clamp01(t / (row == 3 ? 1.1f : 0.8f));
                    var p = row == 3
                        ? new Vector3(-1.0f * s * s * s, 0, 0.9f - 0.9f * s * s * s)
                        : new Vector3(-1.0f * Mathf.Sin(s * Mathf.PI * 0.6f), 0, 1.0f - 2.2f * s * s);
                    a.Go.transform.SetPositionAndRotation(new Vector3(0, 0, -0.1f * s), Quaternion.Euler(0, -60f * s, 0));
                    b.Go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, 180f + 40f * Mathf.Sin(s * Mathf.PI), 0));
                    break;
                }
                case 6: case 7:
                    a.Go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    b.Go.transform.SetPositionAndRotation(new Vector3(0, 0, 60f), Quaternion.identity);
                    break;
                case 8:
                {
                    // the runner drags the tackler, who hangs on from his left side
                    var c = new Vector3(0, 0, 1.6f * t);
                    a.Go.transform.SetPositionAndRotation(c, Quaternion.identity);
                    b.Go.transform.SetPositionAndRotation(c + new Vector3(-0.5f, 0, 0.15f), Quaternion.Euler(0, 110f, 0));
                    break;
                }
                case 9: case 10: case 11:
                {
                    // receiver at the line facing +z, the press corner a yard in front facing him; he releases to his right (+x)
                    float u = row == 9 ? t / 0.5f : row == 10 ? t / 0.6f : t / 0.3f;
                    Vector3 w = row == 9 ? new Vector3(0.35f * u, 0, 0.15f * u)
                              : row == 10 ? (u < 0.32f ? new Vector3(0, 0, -0.25f * u / 0.32f) : new Vector3(0.9f * (u - 0.32f) / 0.68f, 0, -0.25f + 0.5f * (u - 0.32f) / 0.68f))
                              : new Vector3(0.7f * Mathf.Sin(Mathf.PI * u), 0, 0.9f * u);
                    Vector3 cb = row == 11 ? new Vector3(-0.35f * u, 0, 1.0f) : w + new Vector3(0.05f, 0, 0.85f);
                    a.Go.transform.SetPositionAndRotation(w, Quaternion.identity);
                    b.Go.transform.SetPositionAndRotation(cb, Quaternion.Euler(0, 180f, 0));
                    break;
                }
                default:
                {
                    // carrier runs +z; the tackler arrives from his front-left
                    var c = new Vector3(0, 0, row == 5 ? 4.5f * t : 1.2f * (1f - Mathf.Exp(-4f * t)));
                    a.Go.transform.SetPositionAndRotation(c, Quaternion.identity);
                    var k = row == 5 && t > 0.2f ? c + new Vector3(-0.9f - 1.2f * (t - 0.2f), 0, 0.6f - 2.5f * (t - 0.2f)) : c + new Vector3(-0.7f, 0, 0.7f);
                    b.Go.transform.SetPositionAndRotation(k, Quaternion.Euler(0, 135f, 0));
                    break;
                }
            }
        }

        static void Step(int row, float t, Man a, Man b, float dt, AnimCtx ctx, AnimCtx carry)
        {
            switch (row)
            {
                case 0: a.Anim.Tick(dt, Vector3.zero, Pose.Block, 0, 0, ctx); b.Anim.Tick(dt, Vector3.zero, Pose.Block, 0, 0, ctx); break;
                case 1: case 2: case 3:
                    a.Anim.Tick(dt, new Vector3(-1f, 0, -0.5f), t < 0.2f ? Pose.Block : Pose.Normal, 0, 0, ctx);
                    b.Anim.Tick(dt, new Vector3(0, 0, 4f), Pose.Normal, 0, 0, ctx);
                    break;
                case 4:
                    a.Anim.Tick(dt, new Vector3(0.6f, 0, -0.8f) * 5f, Pose.Down, 0, 0, carry);
                    b.Anim.Tick(dt, new Vector3(0, 0, 5f), t < 0.06f ? Pose.Lunge : Pose.Down, 0.6f, 0, ctx);
                    break;
                case 6: case 7:
                    a.Anim.Tick(dt, Vector3.zero, Pose.Normal, 0, 0, ctx); b.Anim.Tick(dt, Vector3.zero, Pose.Normal, 0, 0, ctx);
                    break;
                case 8:
                    a.Anim.Tick(dt, new Vector3(0, 0, 1.6f), Pose.Normal, 0, 0, carry);
                    b.Anim.Tick(dt, Vector3.zero, Pose.Block, 0.6f, 0, ctx);   // as in game (MatchRunner.PoseOf: a wrapping tackler drives upright)
                    break;
                case 9: case 10: case 11:
                    a.Anim.Tick(dt, new Vector3(0.5f, 0, 1.2f), Pose.Normal, 0, 0, ctx);
                    b.Anim.Tick(dt, new Vector3(0, 0, -0.5f), Pose.Normal, 0, 0, ctx);
                    break;
                default:
                    a.Anim.Tick(dt, new Vector3(0, 0, 4.5f), Pose.Normal, 0, 0, carry);
                    b.Anim.Tick(dt, new Vector3(0, 0, 4f), t < 0.15f ? Pose.Lunge : Pose.Down, 0.6f, 0, ctx);
                    break;
            }
        }

        static readonly Dictionary<GameObject, (GameObject go, Mesh mesh)> _baked = new Dictionary<GameObject, (GameObject, Mesh)>();
        static void Bake(GameObject go)
        {
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null) return;
            if (!_baked.TryGetValue(go, out var bk) || bk.go == null)
            {
                var mesh = new Mesh();
                var g = new GameObject("Baked" + go.name);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = smr.sharedMaterial;
                bk = (g, mesh); _baked[go] = bk;
            }
            smr.forceRenderingOff = true;
            smr.BakeMesh(bk.mesh, true);
            bk.go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
        }
    }
}
