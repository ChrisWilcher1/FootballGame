using System.Collections;
using System.IO;
using System.Text;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 21 graphics pass (player models and lighting): plays a real match at six venues (night, day, dusk, dome,
    /// overcast, translucent roof) and films the broadcast view, a wider view of the players, a full-body shot and a
    /// helmet-and-shoulders close-up of a player, into Logs/look/look_sheet.png (one row per venue). The report
    /// (Logs/look/look_report.txt) has the render settings the match ran with and the editor frame time. Runs silent.
    /// </summary>
    public class LookCaptureTests
    {
        const int W = 768, H = 432;
        static readonly int[] VenueIdx = { 0, 1, 3, 4, 5, 6 };
        static readonly string[] Cols = { "broadcast", "players", "full body", "close" };

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmPlayersAndLight()
        {
            Directory.CreateDirectory("Logs/look");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            MatchRunner.Autoplay = true;
            int oldHome = GameSetup.Home, oldAway = GameSetup.Away;
            var sheet = new Texture2D(W * Cols.Length, H * VenueIdx.Length, TextureFormat.RGB24, false);
            var report = new StringBuilder();
            try
            {
                for (int row = 0; row < VenueIdx.Length; row++)
                {
                    int v = VenueIdx[row];
                    GameSetup.Home = v; GameSetup.Away = (v + 3) % League.Teams.Length;
                    MatchRunner.SeedOverride = (uint)(4242 + v * 17);
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return null;
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    Assert.IsNotNull(runner);
                    var main = Camera.main;
                    float t = 0f, frameSum = 0f; int frames = 0;
                    while (t < 9f)
                    {
                        yield return null;
                        t += Time.deltaTime;
                        if (t > 5f) { frameSum += Time.unscaledDeltaTime; frames++; }
                    }
                    var shots = new Texture2D[Cols.Length];
                    shots[0] = Render(main);
                    // the player nearest the ball's area: the first active model closest to the camera's focus
                    MatchPlayerView pick = null; float best = float.MaxValue;
                    var focus = main.transform.position + main.transform.forward * 30f;
                    foreach (var pv in Object.FindObjectsByType<MatchPlayerView>(FindObjectsSortMode.None))
                    {
                        if (!pv.gameObject.activeInHierarchy) continue;
                        float d = (pv.transform.position - focus).sqrMagnitude;
                        if (d < best) { best = d; pick = pv; }
                    }
                    Assert.IsNotNull(pick, "no players on the field");
                    var at = pick.transform.position;
                    var fwd = pick.transform.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
                    var right = Vector3.Cross(Vector3.up, fwd);
                    var probe = new GameObject("LookCam").AddComponent<Camera>();
                    probe.CopyFrom(main);
                    probe.enabled = false;
                    probe.fieldOfView = 40f;
                    probe.transform.position = at + fwd * 9f + right * 6f + Vector3.up * 5f;
                    probe.transform.LookAt(at + Vector3.up * 0.8f);
                    shots[1] = Render(probe);
                    probe.fieldOfView = 35f;
                    probe.transform.position = at + fwd * 3.6f + right * 1.8f + Vector3.up * 1.3f;
                    probe.transform.LookAt(at + Vector3.up * 1.0f);
                    shots[2] = Render(probe);
                    probe.fieldOfView = 30f;
                    probe.transform.position = at + fwd * 1.6f + right * 0.9f + Vector3.up * 1.8f;
                    probe.transform.LookAt(at + Vector3.up * 1.55f);
                    shots[3] = Render(probe);
                    Object.Destroy(probe.gameObject);
                    for (int c = 0; c < shots.Length; c++)
                    {
                        sheet.SetPixels(c * W, (VenueIdx.Length - 1 - row) * H, W, H, shots[c].GetPixels());
                        File.WriteAllBytes($"Logs/look/{v}_{Cols[c].Replace(' ', '_')}.png", shots[c].EncodeToPNG());
                    }
                    report.AppendLine($"{v} {runner.Venue.Name} (sky {runner.Venue.Sky}, roof {runner.Venue.Roof}): avg frame {(frames > 0 ? frameSum / frames * 1000f : 0f):0.0} ms (editor), quality level {Quality("Level")}, player {pick.name}");
                }
            }
            finally
            {
                MatchRunner.Autoplay = false;
                MatchRunner.SeedOverride = 0;
                GameSetup.Home = oldHome; GameSetup.Away = oldAway;
                AudioListener.volume = oldVolume;
            }
            sheet.Apply();
            File.WriteAllBytes("Logs/look/look_sheet.png", sheet.EncodeToPNG());
            File.WriteAllText("Logs/look/look_report.txt", "columns: " + string.Join(" | ", Cols) + "\n" + Quality("Report") + "\n" + report);
        }

        // read by name so the same test can film a build from before RenderQuality existed (the "before" sheet)
        static string Quality(string member)
        {
            var t = typeof(MatchRunner).Assembly.GetType("FootballGame.Game.RenderQuality");
            if (t == null) return "(no RenderQuality)";
            var p = t.GetProperty(member);
            if (p != null) return p.GetValue(null)?.ToString();
            var f = t.GetField(member);
            return f != null ? f.GetValue(null)?.ToString() : "?";
        }

        static Texture2D Render(Camera cam)
        {
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);   // 4x MSAA like the game
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.aspect = W / (float)H;
            cam.Render();
            cam.targetTexture = old; cam.ResetAspect();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }
    }
}
