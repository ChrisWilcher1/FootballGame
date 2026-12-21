using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Films the sideline (Dec 21) in real CPU games at four venues, in phone shape: the broadcast view before the snap
    /// and during plays, then each bench, the chain crew and officials, the end-zone cameras, and both benches reacting
    /// to a touchdown. Logs/sideline/*.png and a report with what the sideline costs: people, triangles, and the time
    /// to render the broadcast view with it and without it. Runs silent.
    /// </summary>
    public class SidelineCaptureTests
    {
        const int W = 1560, H = 720;
        const float Y = 0.9144f;
        static readonly int[] VenueIdx = { 0, 1, 4, 6 };

        [UnityTest, Timeout(1200000)]
        public IEnumerator FilmSideline()
        {
            Directory.CreateDirectory("Logs/sideline");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            MatchRunner.Autoplay = true;
            int oldHome = GameSetup.Home, oldAway = GameSetup.Away;
            var report = new StringBuilder();
            try
            {
                foreach (int v in VenueIdx)
                {
                    GameSetup.Home = v; GameSetup.Away = (v + 3) % League.Teams.Length;
                    MatchRunner.SeedOverride = (uint)(5150 + v * 13);
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return null;
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    var life = Object.FindFirstObjectByType<SidelineLife>();
                    Assert.IsNotNull(runner); Assert.IsNotNull(life);
                    Assert.Greater(life.Count, 60, "the sideline is empty: is Resources/Sideline/sideline.bytes there?");
                    var main = Camera.main;
                    float t = 0f; int shot = 0;
                    float[] at = { 3.9f, 9f, 14f, 19f, 24f };
                    while (shot < at.Length)
                    {
                        yield return null;
                        t += Time.deltaTime;
                        if (t >= at[shot]) { Save(main, $"{v}_game{shot}"); shot++; }
                    }
                    var probe = new GameObject("SidelineCam").AddComponent<Camera>();
                    probe.CopyFrom(main); probe.enabled = false;
                    void Look(Vector3 fromYd, Vector3 toYd, float fov) { probe.fieldOfView = fov; probe.transform.position = fromYd * Y; probe.transform.LookAt(toYd * Y); }
                    void Shot(string name, Vector3 fromYd, Vector3 toYd, float fov)
                    {
                        probe.fieldOfView = fov; probe.transform.position = fromYd * Y; probe.transform.LookAt(toYd * Y);
                        Save(probe, $"{v}_{name}");
                    }
                    var box = GameObject.Find("DownMarker").transform.position / Y;
                    Shot("home_bench", new Vector3(-17f, 3.2f, 41f), new Vector3(-32f, 0.8f, 50f), 45f);
                    Shot("away_bench", new Vector3(17f, 3.2f, 59f), new Vector3(32f, 0.8f, 50f), 45f);
                    Shot("chain", new Vector3(box.x - 7f, 2.2f, box.z - 5f), new Vector3(box.x + 1f, 1.2f, box.z + 1f), 45f);
                    Shot("endzone", new Vector3(6f, 3f, 101f), new Vector3(16f, 0.6f, 114f), 55f);
                    Shot("cart", new Vector3(-20f, 3f, 15f), new Vector3(-33f, 1.4f, 24f), 45f);
                    // cost: the same picture with and without the sideline (a one-pixel read makes the GPU finish)
                    double with = RenderMs(main), without;
                    life.gameObject.SetActive(false);
                    without = RenderMs(main);
                    life.gameObject.SetActive(true);
                    life.React(0, 1f); life.SignalScore();
                    float w = 0f; bool cheered = false;
                    // draw both benches every frame: people nobody sees don't bother to pose
                    while (w < 2.2f)
                    {
                        yield return null; w += Time.deltaTime;
                        Look(new Vector3(-17f, 3.2f, 41f), new Vector3(-32f, 0.8f, 50f), 60f); Draw(probe);
                        Look(new Vector3(17f, 3.2f, 59f), new Vector3(32f, 0.8f, 50f), 60f); Draw(probe);
                        if (!cheered && w > 1.1f) { cheered = true; Shot("cheer_home", new Vector3(-17f, 3.2f, 41f), new Vector3(-32f, 0.8f, 50f), 45f); }
                    }
                    if (!cheered) Shot("cheer_home", new Vector3(-17f, 3.2f, 41f), new Vector3(-32f, 0.8f, 50f), 45f);
                    Shot("slump_away", new Vector3(17f, 3.2f, 59f), new Vector3(32f, 0.8f, 50f), 45f);
                    Object.Destroy(probe.gameObject);
                    long tris = 0; int visible = 0;
                    foreach (var r in life.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { tris += r.sharedMesh.GetIndexCount(0) / 3; if (r.isVisible) visible++; }
                    long prop = 0; foreach (var f in life.GetComponentsInChildren<MeshFilter>(true)) prop += f.sharedMesh.GetIndexCount(0) / 3;
                    report.AppendLine($"{v} {runner.Venue.Name}: {life.Count} people ({visible} drawn in the last frame), {tris} person triangles, {prop} prop triangles, broadcast render {with:0.00} ms with / {without:0.00} ms without");
                }
            }
            finally
            {
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Home = oldHome; GameSetup.Away = oldAway;
                AudioListener.volume = oldVolume;
            }
            File.WriteAllText("Logs/sideline/report.txt", report.ToString());
            UnityEngine.Debug.Log("[Sideline] " + report);
        }

        static void Draw(Camera cam)
        {
            var rt = RenderTexture.GetTemporary(320, 160, 24);
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            RenderTexture.ReleaseTemporary(rt);
        }

        static double RenderMs(Camera cam)
        {
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);
            var old = cam.targetTexture; cam.targetTexture = rt;
            var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var sw = new Stopwatch();
            for (int i = 0; i < 70; i++)
            {
                if (i == 10) sw.Start();
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = prev;
            }
            sw.Stop();
            cam.targetTexture = old; RenderTexture.ReleaseTemporary(rt); Object.Destroy(px);
            return sw.Elapsed.TotalMilliseconds / 60.0;
        }

        static void Save(Camera cam, string name)
        {
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.aspect = W / (float)H;
            cam.Render();
            cam.targetTexture = old; cam.ResetAspect();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes($"Logs/sideline/{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
