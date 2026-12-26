using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 26: the same four snaps in the old single body and in the three new ones, with the same dice, into
    /// Logs/bodies/old and Logs/bodies/new: the broadcast view and a low camera that follows the ball (30 frames a second),
    /// plus close stills of a lineman, the quarterback and a receiver, front and back, before the snap. report.txt has the
    /// results of the snaps (they must match), scene load time, texture memory and the time a frame takes. Runs silent.
    /// </summary>
    public class PlayerBodiesCaptureTests
    {
        const int W = 1280, H = 720;
        static readonly (string Play, string Call)[] Clips = { ("power", "rush3"), ("curl", "cover1"), ("toss", "firezone"), ("zone", "cover1") };

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmOldAndNewBodies()
        {
            if (Directory.Exists("Logs/bodies")) Directory.Delete("Logs/bodies", true);
            var report = new StringBuilder();
            var results = new string[2];
            float volume = AudioListener.volume; int capture = Time.captureFramerate;
            AudioListener.volume = 0f;
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    PlayerMeshAsset.ClassicOnly = pass == 0;
                    yield return Film("Logs/bodies/" + (pass == 0 ? "old" : "new"), report, r => results[pass] = r);
                }
            }
            finally
            {
                PlayerMeshAsset.ClassicOnly = false;
                AudioListener.volume = volume; Time.captureFramerate = capture;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Practice = -1;
                if (Directory.Exists("Logs/bodies")) File.WriteAllText("Logs/bodies/report.txt", report.ToString());
            }
            Assert.AreEqual(results[0], results[1], "the bodies are for show: every snap ends the same way");
        }

        static IEnumerator Film(string dir, StringBuilder report, System.Action<string> result)
        {
            Directory.CreateDirectory(dir);
            const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
            MatchRunner.Autoplay = true; MatchRunner.SeedOverride = 4242;
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false;
            GameSetup.Practice = (int)DrillKind.Run;
            Time.captureFramerate = 60;
            var load = Stopwatch.StartNew();
            yield return SceneManager.LoadSceneAsync("Match");
            yield return null;
            report.AppendLine($"{dir}: match loaded in {load.ElapsedMilliseconds} ms, textures {Texture.currentTextureMemory / 1048576} MB");
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            var match = typeof(MatchRunner).GetField("_m", Hidden);
            var ball = ((Component)typeof(MatchRunner).GetField("_ball", Hidden).GetValue(runner)).transform;
            var low = new GameObject("BodiesCam").AddComponent<Camera>();
            low.enabled = false;
            var ends = new StringBuilder();
            var frameTime = Stopwatch.StartNew(); double ms = 0; int timed = 0;
            int clip = -1, done = 0, frame = 0, shot = 0; bool ended = false, posed = false;
            Vector3 at = Vector3.zero;
            float wall = Time.realtimeSinceStartup;
            while (done < Clips.Length && Time.realtimeSinceStartup - wall < 700f)
            {
                frameTime.Restart();
                yield return null;
                double took = frameTime.Elapsed.TotalMilliseconds;
                var m = (Match)match.GetValue(runner);
                if (m == null) continue;
                if (m.Phase == Phase.Final) break;
                if (m.Phase == Phase.PlayCall)
                {
                    if (clip >= 0 && !ended || clip + 1 >= Clips.Length) continue;
                    clip++; ended = false; frame = shot = 0;
                    m.Rng.Seed((uint)(9100 + clip * 37));
                    m.ChooseOffense(Clips[clip].Play); m.ChooseDefense(Clips[clip].Call);
                    Directory.CreateDirectory($"{dir}/{clip + 1}");
                    continue;
                }
                if (clip < 0 || ended) continue;
                if (m.Phase == Phase.Live) { ms += took; timed++; }
                if (!posed && m.Phase == Phase.PreSnap && m.PhaseT > 0.9) { posed = true; Stills(dir, low); }
                bool roll = m.Phase == Phase.PreSnap ? m.PhaseT > 0.7 : m.Phase == Phase.Live ? m.PlayT < 8 : m.PhaseT < 1.2;
                if (roll)
                {
                    at = frame == 0 ? ball.position : Vector3.Lerp(at, ball.position, 0.12f);
                    if (frame++ % 2 == 0)
                    {
                        Shot(Camera.main, $"{dir}/{clip + 1}/wide_{shot:0000}.jpg", W, H);
                        low.CopyFrom(Camera.main); low.enabled = false; low.fieldOfView = 34f;
                        low.transform.position = new Vector3(at.x, 0f, at.z) + new Vector3(8.5f, 2.1f, -4f);
                        low.transform.LookAt(new Vector3(at.x, 0.9f, at.z));
                        Shot(low, $"{dir}/{clip + 1}/low_{shot++:0000}.jpg", W, H);
                    }
                }
                if (m.Phase == Phase.Dead && m.PhaseT >= 1.2)
                {
                    ended = true; done++;
                    ends.AppendLine($"{clip + 1} {m.Play.Id} v {m.Call.Id}: {m.ResultText}; {m.PlayT:0.00} s");
                }
            }
            report.AppendLine($"{ms / Mathf.Max(1, timed):0.0} ms a frame over {timed} live frames (editor, filming included)").Append(ends);
            result(ends.ToString());
            Object.Destroy(low.gameObject);
            Assert.AreEqual(Clips.Length, done, "every snap was filmed");
        }

        // models are made team by team, offense then defense, seven to a unit, and only the units on the field are active
        static void Stills(string dir, Camera cam)
        {
            var men = Object.FindObjectsByType<MatchPlayerView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var home in new[] { true, false })
                foreach (var g in new[] { PositionGroup.OL, PositionGroup.DL, PositionGroup.QB, PositionGroup.LB, PositionGroup.WR, PositionGroup.CB })
                {
                    var team = FootballGame.Sim.Teams.League.Teams[home ? GameSetup.Home : GameSetup.Away];
                    foreach (var unit in new[] { team.Offense, team.Defense })
                        foreach (var spot in unit)
                        {
                            if (spot.Group != g) continue;
                            MatchPlayerView who = null;
                            foreach (var v in men) if (v.name == $"{team.Abbr} {spot.Number}") who = v;
                            if (who == null) continue;
                            foreach (int side in new[] { 1, -1 })
                            {
                                cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 34f; cam.nearClipPlane = 0.1f;
                                var p = who.transform.position;
                                cam.transform.position = p + who.transform.forward * (3.4f * side) + who.transform.right * 1.5f + Vector3.up * 1.5f;
                                cam.transform.LookAt(p + Vector3.up * 0.95f);
                                Shot(cam, $"{dir}/{g}_{(home ? "home" : "away")}_{(side > 0 ? "front" : "back")}.jpg", 720, 900);
                            }
                            goto next;
                        }
                    next:;
                }
        }

        static void Shot(Camera cam, string path, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);
            var old = cam.targetTexture; var was = RenderTexture.active;
            cam.targetTexture = rt; cam.aspect = w / (float)h; cam.Render(); cam.targetTexture = old; cam.ResetAspect();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, tex.EncodeToJPG(90));
            Object.Destroy(tex);
        }
    }
}
