using System.Collections;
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
    /// Opens a real match at every team's home venue and films it (Logs/venues/venue_sheet.png, one row per venue):
    /// the start and end of the opening flyover, the broadcast view after the kickoff, a blimp shot from outside, and
    /// a field-level view up into the stands, and a sideline riser shot across at the far stands. Logs/venues/venue_report.txt lists each venue's renderer and triangle
    /// counts and the frame time. Runs silent.
    /// </summary>
    public class VenueCaptureTests
    {
        const int W = 768, H = 432;
        static readonly string[] Cols = { "flyover start", "flyover end", "broadcast", "blimp", "field level", "stands close" };

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmEveryVenue()
        {
            Directory.CreateDirectory("Logs/venues");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            MatchRunner.Autoplay = true;
            int oldHome = GameSetup.Home, oldAway = GameSetup.Away;
            var sheet = new Texture2D(W * Cols.Length, H * Venues.All.Length, TextureFormat.RGB24, false);
            var report = new StringBuilder();
            try
            {
                for (int v = 0; v < Venues.All.Length; v++)
                {
                    GameSetup.Home = v; GameSetup.Away = (v + 3) % League.Teams.Length;
                    MatchRunner.SeedOverride = (uint)(777 + v * 31);
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return null;
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    Assert.IsNotNull(runner, "Match scene has no MatchRunner");
                    Assert.AreSame(Venues.ForTeam(v), runner.Venue, "match is not at the home team's venue");
                    var main = Camera.main;
                    Assert.IsNotNull(main);

                    float t = 0f;
                    var shots = new Texture2D[Cols.Length];
                    float[] at = { 0.5f, 3.9f, 8.5f };
                    int next = 0;
                    float frameSum = 0f; int frames = 0;
                    while (next < at.Length)
                    {
                        yield return null;
                        t += Time.deltaTime;
                        if (t > 5f) { frameSum += Time.unscaledDeltaTime; frames++; }
                        if (t >= at[next]) { shots[next] = Render(main); next++; }   // (WaitForEndOfFrame never fires in batchmode)
                    }
                    var probe = new GameObject("ProbeCam").AddComponent<Camera>();
                    probe.CopyFrom(main);
                    probe.enabled = false;
                    // blimp: high outside the far corner, looking down at midfield
                    probe.fieldOfView = 50f;
                    probe.transform.position = new Vector3(110f, 120f, -70f);
                    probe.transform.LookAt(new Vector3(0f, 0f, 46f));
                    shots[3] = Render(probe);
                    // field level: standing on the near sideline at midfield, looking up at the far stands
                    probe.fieldOfView = 70f;
                    probe.transform.position = new Vector3(-22f, 1.7f, 46f);
                    probe.transform.rotation = Quaternion.LookRotation(new Vector3(1f, 0.32f, 0.15f));
                    shots[4] = Render(probe);
                    // stands close: a sideline camera on a riser at the near 35, looking across at the far stands
                    probe.fieldOfView = 40f;
                    probe.transform.position = new Vector3(-12f, 7f, 32f);
                    probe.transform.rotation = Quaternion.LookRotation(new Vector3(1f, 0.12f, 0.35f));
                    shots[5] = Render(probe);
                    Object.Destroy(probe.gameObject);

                    for (int c = 0; c < shots.Length; c++)
                    {
                        sheet.SetPixels(c * W, (Venues.All.Length - 1 - v) * H, W, H, shots[c].GetPixels());
                        File.WriteAllBytes($"Logs/venues/{v}_{Cols[c].Replace(' ', '_')}.png", shots[c].EncodeToPNG());
                    }

                    var venue = runner.Venue;
                    int renderers = 0; long tris = 0;
                    foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    {
                        if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                        renderers++;
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                    }
                    report.AppendLine($"{v} {League.Teams[v].City} {League.Teams[v].Name}: {venue.Name} | roof {venue.Roof}, {venue.Bowl}, {venue.Decks} decks, sky {venue.Sky}, backdrop {venue.Backdrop}, {(venue.Turf ? "turf" : "grass")}, halo {venue.Halo}" +
                                      $" | renderers {renderers}, triangles {tris}, avg frame {(frames > 0 ? frameSum / frames * 1000f : 0f):0.0} ms (editor)");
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
            File.WriteAllBytes("Logs/venues/venue_sheet.png", sheet.EncodeToPNG());
            File.WriteAllText("Logs/venues/venue_report.txt", "columns: " + string.Join(" | ", Cols) + "\n" + report);
        }

        static Texture2D Render(Camera cam)
        {
            var rt = RenderTexture.GetTemporary(W, H, 24);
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
