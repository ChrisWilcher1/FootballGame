using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Phase 2: films ten fixed snaps (same calls, same seeds, CPU on both sides) from the broadcast camera, so the same
    /// clips can be made on two versions of the game and laid side by side. Silent. The first eight calls were picked before
    /// anything was filmed. Writes Logs/phase2/NN_play_v_call/0000.jpg at 30 frames a second and Logs/phase2/report.txt.
    /// </summary>
    public class Phase2FilmTests
    {
        const int W = 960, H = 540;
        const string Dir = "Logs/phase2";
        static readonly (string Play, string Call)[] Clips =
        {
            ("power", "rush3"), ("zone", "cover1"), ("counter", "cover2"), ("toss", "firezone"), ("power", "blitz"),
            ("curl", "rush3"), ("curl", "cover1"), ("curl", "overload"),
            // milestone 3 (the practice drill stops at ten): a passer with 88 speed on dice picked because he scrambles, and a toss chased by a zone
            ("outs", "rush3"), ("toss", "zone")
        };

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmTheSnaps()
        {
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            Directory.CreateDirectory(Dir);
            float volume = AudioListener.volume, wall = Time.realtimeSinceStartup;
            int capture = Time.captureFramerate, done = 0;
            var log = new StringBuilder();
            AudioListener.volume = 0f; Time.captureFramerate = 60;
            try
            {
                MatchRunner.Autoplay = true; MatchRunner.SeedOverride = 4242;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false;
                GameSetup.Practice = (int)DrillKind.Run;   // every snap from the same spot, no kickoffs
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                var field = typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance);
                int clip = -1, frame = 0, shot = 0; string dir = null; bool ended = false;
                while (done < Clips.Length && Time.realtimeSinceStartup - wall < 1200f)
                {
                    yield return null;
                    var m = (Match)field.GetValue(runner);
                    if (m == null) continue;
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.PlayCall)
                    {
                        if (clip + 1 >= Clips.Length) continue;
                        if (clip < 0 || ended)
                        {
                            clip++; ended = false; frame = shot = 0;
                            dir = $"{Dir}/{clip + 1:00}_{Clips[clip].Play}_v_{Clips[clip].Call}";
                            Directory.CreateDirectory(dir);
                        }
                        if (clip == 8) m.QB.A.Ratings.Set(FootballGame.Sim.Players.Rating.SPD, 88);
                        m.Rng.Seed((uint)(9100 + clip * 37 + (clip == 8 ? 1 : 0)));   // the same dice on both versions, whatever happened before
                        m.ChooseOffense(Clips[clip].Play); m.ChooseDefense(Clips[clip].Call);
                        continue;
                    }
                    if (clip < 0 || ended) continue;
                    bool roll = m.Phase == Phase.PreSnap ? m.PhaseT > 0.7 : m.Phase == Phase.Live ? m.PlayT < 8 : m.PhaseT < 0.8;
                    if (roll && frame++ % 2 == 0) Shot($"{dir}/{shot++:0000}.jpg");
                    if (m.Phase == Phase.Dead && m.PhaseT >= 0.8)
                    {
                        ended = true; done++;
                        log.AppendLine($"{clip + 1:00} {m.Play.Id} v {m.Call.Id}: {m.ResultText}; {m.PlayT:0.00} s, {shot} frames");
                    }
                }
            }
            finally
            {
                AudioListener.volume = volume; Time.captureFramerate = capture;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Practice = -1;
                File.WriteAllText(Dir + "/report.txt", $"rules {Match.RulesVersion}\n{log}");
            }
            Assert.AreEqual(Clips.Length, done, "every snap was filmed");
        }

        static void Shot(string path)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var rt = RenderTexture.GetTemporary(W, H, 24); var old = cam.targetTexture; var was = RenderTexture.active;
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
