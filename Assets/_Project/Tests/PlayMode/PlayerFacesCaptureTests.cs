using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Films the three touchdown celebrations in a real game through the game's own camera, 30 frames a second at an iPhone
    /// 16 Pro's screen size, into Logs/faces/: one each of the floss, the C-walk and the rally, started after ordinary plays so
    /// it needs no lucky drive. Also close stills of players on both teams, calm. report.txt: who showed what, and frame times
    /// calm and celebrating. Runs silent.
    /// </summary>
    public class PlayerFacesCaptureTests
    {
        const int W = 2622, H = 1206;

        [UnityTest, Timeout(1200000)]
        public IEnumerator FilmTheCelebrations()
        {
            const string dir = "Logs/faces";
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
            float volume = AudioListener.volume; int capture = Time.captureFramerate;
            var report = new StringBuilder();
            int filmed = 0; bool yelled = false, grinned = false;
            try
            {
                AudioListener.volume = 0f;
                MatchRunner.Autoplay = true; MatchRunner.SeedOverride = 4242;
                Time.captureFramerate = 60;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                FieldInfo F(string n) { var f = typeof(MatchRunner).GetField(n, Hidden); Assert.IsNotNull(f, n); return f; }
                var td = (TouchdownDirector)F("_td").GetValue(runner);
                bool stills = false; Phase last = Phase.PlayCall;
                float wall = Time.realtimeSinceStartup;
                while (filmed < 3 && Time.realtimeSinceStartup - wall < 900f)
                {
                    yield return null;
                    var m = (Match)F("_m").GetValue(runner);
                    if (m == null || m.Phase == Phase.Final) continue;
                    if (!stills && m.Phase == Phase.PreSnap && m.PhaseT > 0.9) { stills = true; Stills(dir); }
                    bool whistle = m.Phase == Phase.Dead && last == Phase.Live;
                    last = m.Phase;
                    if (!whistle || td.Active) continue;
                    var views = (MatchPlayerView[])F("_views").GetValue(runner);
                    F("_celeTeam").SetValue(runner, m.Poss); F("_celeT").SetValue(runner, 3.2f);
                    int drawn = Bodies(views);
                    td.Begin(m, views, m.Poss, m.Ball.X, m.Ball.Z, null);
                    // the pause after a score is long enough for the dance; after an ordinary play it isn't, so give this one the same
                    var pause = typeof(Match).GetField("_deadDur", Hidden); Assert.IsNotNull(pause, "_deadDur");
                    object was = pause.GetValue(m); pause.SetValue(m, 2.8);
                    filmed++;
                    string clip = $"{dir}/{filmed}"; Directory.CreateDirectory(clip);
                    var watch = new Stopwatch(); double ms = 0; int frames = 0, shot = 0;
                    while (td.Active && frames < 900)
                    {
                        watch.Restart();
                        yield return null;
                        ms += watch.Elapsed.TotalMilliseconds;
                        foreach (var v in views)
                            if (v != null && v.Rig != null && v.Rig.Face != null) { yelled |= v.Rig.Face.Showing == Expression.Yell; grinned |= v.Rig.Face.Showing == Expression.Smile; }
                        if (frames++ % 2 == 0) Shot(Camera.main, $"{clip}/{shot++:0000}.jpg");
                    }
                    pause.SetValue(m, was);
                    int shown = Bodies(views); td.Clear();
                    Assert.AreEqual(drawn, Bodies(views), "everyone left out of the close-up is back");
                    report.AppendLine($"celebration {filmed}: {frames} frames, {ms / Mathf.Max(1, frames):0.0} ms a frame (editor, filming included), {drawn - shown} body parts left out of the picture at the end");
                }
                int faces = Object.FindObjectsByType<PlayerFace>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                report.AppendLine($"{faces} players have a face");
                Assert.Greater(faces, 13, "the players have no faces");
            }
            finally
            {
                AudioListener.volume = volume; Time.captureFramerate = capture;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                File.WriteAllText(dir + "/report.txt", report.ToString());
            }
            Assert.AreEqual(3, filmed, "every celebration was filmed");
            Assert.IsTrue(yelled && grinned, "they yell and they grin");
        }

        static int Bodies(MatchPlayerView[] views) =>
            views.Where(v => v != null && v.Rig != null).Sum(v => v.Rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).Count(r => r.enabled));

        static void Stills(string dir)
        {
            var cam = new GameObject("FaceCam").AddComponent<Camera>();
            int n = 0;
            foreach (var v in Object.FindObjectsByType<MatchPlayerView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).OrderBy(v => v.name))
            {
                if (v.Rig == null || v.Rig.Face == null) continue;
                var head = v.Rig.Head;
                cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 24f; cam.nearClipPlane = 0.05f;
                Vector3 eyes = head.position + head.up * 0.13f;
                cam.transform.position = eyes + head.forward * 1.3f + head.right * 0.3f;
                cam.transform.LookAt(eyes);
                Shot(cam, $"{dir}/calm_{n++:00}.jpg");
            }
            Object.Destroy(cam.gameObject);
        }

        static void Shot(Camera cam, string path)
        {
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);
            var old = cam.targetTexture; var was = RenderTexture.active;
            cam.targetTexture = rt; cam.aspect = W / (float)H; cam.Render(); cam.targetTexture = old; cam.ResetAspect();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            Object.Destroy(tex);
        }
    }
}
