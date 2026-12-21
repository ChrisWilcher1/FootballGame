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
    /// Films the turf and the weather in real CPU games, in phone shape: dry grass by day and night, synthetic turf in a
    /// dome, rain and snow. Broadcast views before and during plays, a grass-level view, the numbers and midfield.
    /// Logs/weather/*.png and a report with render times. Runs silent.
    /// </summary>
    public class WeatherCaptureTests
    {
        const int W = 1560, H = 720;
        const float Y = 0.9144f;
        static readonly (int venue, WeatherKind kind)[] Games =
        {
            (1, WeatherKind.Clear), (2, WeatherKind.Clear), (4, WeatherKind.Clear),
            (0, WeatherKind.Rain), (8, WeatherKind.Rain), (2, WeatherKind.Snow), (5, WeatherKind.Snow),
        };

        [UnityTest, Timeout(1200000)]
        public IEnumerator FilmTurfAndWeather()
        {
            Directory.CreateDirectory("Logs/weather");
            foreach (var name in new[] { "Shaders/Turf", "Shaders/Precip" })
            {
                var sh = Resources.Load<Shader>(name);
                Assert.IsNotNull(sh, name + " is missing");
                Assert.IsTrue(sh.isSupported, name + " does not run here");
#if UNITY_EDITOR
                Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(sh), name + " has compile errors");
#endif
            }
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            MatchRunner.Autoplay = true;
            int oldHome = GameSetup.Home, oldAway = GameSetup.Away;
            var report = new StringBuilder();
            try
            {
                foreach (var (v, kind) in Games)
                {
                    GameSetup.Home = v; GameSetup.Away = (v + 3) % League.Teams.Length;
                    MatchRunner.SeedOverride = (uint)(6100 + v * 17);
                    MatchRunner.WeatherOverride = new Weather(kind, 0.85f);
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return null;
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    Assert.IsNotNull(runner);
                    Assert.AreEqual(kind, runner.Weather.Kind);
                    var fx = Object.FindFirstObjectByType<WeatherFx>();
                    Assert.AreEqual(kind != WeatherKind.Clear, fx != null, "falling weather");
                    Assert.AreEqual("FootballGame/Turf", GameObject.Find("PaintedField").GetComponent<MeshRenderer>().sharedMaterial.shader.name);
                    var main = Camera.main;
                    string tag = $"{v}_{kind}".ToLowerInvariant();
                    float t = 0f; int shot = 0;
                    float[] at = { 0.6f, 3.6f, 9f, 13f, 17f, 21f };
                    while (shot < at.Length)
                    {
                        yield return null;
                        t += Time.deltaTime;
                        if (t >= at[shot]) { Save(main, $"{tag}_game{shot}"); shot++; }
                    }
                    var probe = new GameObject("TurfCam").AddComponent<Camera>();
                    probe.CopyFrom(main); probe.enabled = false;
                    void Shot(string name, Vector3 fromYd, Vector3 toYd, float fov)
                    {
                        probe.fieldOfView = fov; probe.transform.position = fromYd * Y; probe.transform.LookAt(toYd * Y);
                        Save(probe, $"{tag}_{name}");
                    }
                    Shot("grass", new Vector3(-9f, 1.2f, 33f), new Vector3(-10f, 0.2f, 39f), 45f);
                    Shot("numbers", new Vector3(-12f, 4.5f, 34f), new Vector3(-16f, 0f, 41f), 50f);
                    Shot("midfield", new Vector3(0f, 10f, 33f), new Vector3(0f, 0f, 48f), 45f);
                    Shot("side", new Vector3(-33f, 12f, 50f), new Vector3(0f, 0f, 50f), 45f);
                    Object.Destroy(probe.gameObject);
                    double with = RenderMs(main), without = with;
                    if (fx != null) { fx.gameObject.SetActive(false); without = RenderMs(main); fx.gameObject.SetActive(true); }
                    report.AppendLine($"{tag} {runner.Venue.Name}: broadcast render {with:0.00} ms, {without:0.00} ms without what falls, {(fx != null ? fx.Layers : 0)} weather draw calls");
                }
            }
            finally
            {
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0; MatchRunner.WeatherOverride = null;
                GameSetup.Home = oldHome; GameSetup.Away = oldAway;
                AudioListener.volume = oldVolume;
            }
            File.WriteAllText("Logs/weather/report.txt", report.ToString());
            UnityEngine.Debug.Log("[Weather] " + report);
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
                px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);   // makes the GPU finish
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
            File.WriteAllBytes($"Logs/weather/{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
