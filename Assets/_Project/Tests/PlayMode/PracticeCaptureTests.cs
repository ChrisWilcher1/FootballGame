using System.Collections;
using System.IO;
using System.Reflection;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Practice from the title screen, filmed (Logs/practice/*.png): the PRACTICE button, the drill picker, each
    /// drill on the real field (the CPU runs the reps) and its finish card with the best score kept. Runs silent and
    /// puts back any best scores it found.
    /// </summary>
    public class PracticeCaptureTests
    {
        const int W = 960, H = 540;

        [UnityTest, Timeout(900000)]
        public IEnumerator PickADrillAndRunIt()
        {
            Directory.CreateDirectory("Logs/practice");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            var kinds = new[] { DrillKind.Pass, DrillKind.Run, DrillKind.Tackle };
            var saved = new int[3];
            for (int i = 0; i < 3; i++) { saved[i] = PracticeScreen.Best(kinds[i]); PlayerPrefs.DeleteKey("fg.practice.best." + (int)kinds[i]); }
            var log = new System.Text.StringBuilder();
            try
            {
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Practice = -1;
                MatchRunner.SeedOverride = 2468;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var fe = Object.FindFirstObjectByType<FrontEnd>();
                Assert.IsNotNull(fe);
                Shot("1_title");
                typeof(FrontEnd).GetMethod("OpenPractice", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(fe, null);
                yield return Wait(0.3f);
                var ps = Object.FindFirstObjectByType<PracticeScreen>();
                Assert.IsNotNull(ps, "PRACTICE opens the drill picker");
                Shot("2_picker");

                for (int k = 0; k < 3; k++)
                {
                    MatchRunner.Autoplay = true;
                    ps.Begin(kinds[k]);
                    yield return null;
                    yield return Wait(6.0f);
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    var m = (Match)typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runner);
                    Assert.IsNotNull(m.Drill, "a practice runs a drill");
                    Assert.AreEqual(kinds[k], m.Drill.Kind);
                    Assert.AreEqual(PracticeScreen.Reps, m.Drill.Reps);
                    Shot($"{3 + k}a_{m.Drill.Name.ToLowerInvariant()}");
                    for (int i = 0; i < 60 * 60 * 15 && m.Phase != Phase.Final; i++) { m.Tick(default, 1.0 / 60); m.Events.Clear(); }
                    Assert.AreEqual(Phase.Final, m.Phase, "the reps finish");
                    yield return Wait(1.5f);
                    Shot($"{3 + k}b_{m.Drill.Name.ToLowerInvariant()}_done");
                    Assert.AreEqual(m.Drill.Good, PracticeScreen.Best(kinds[k]), "the score is kept as the best");
                    log.AppendLine($"{m.Drill.Name}: {m.Drill.Good}/{m.Drill.Reps} good reps");

                    // back to the title, then the picker again (the best now shows)
                    MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Practice = -1;
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return Wait(1.0f);
                    fe = Object.FindFirstObjectByType<FrontEnd>();
                    typeof(FrontEnd).GetMethod("OpenPractice", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(fe, null);
                    yield return Wait(0.3f);
                    ps = Object.FindFirstObjectByType<PracticeScreen>();
                }
                Shot("6_picker_with_bests");
            }
            finally
            {
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Practice = -1;
                for (int i = 0; i < 3; i++)
                {
                    var key = "fg.practice.best." + (int)kinds[i];
                    if (saved[i] >= 0) PlayerPrefs.SetInt(key, saved[i]); else PlayerPrefs.DeleteKey(key);
                }
                PlayerPrefs.Save();
                AudioListener.volume = oldVolume;
                File.WriteAllText("Logs/practice/practice_report.txt", log.ToString());
            }
        }

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
        }

        /// <summary>Renders the main camera with every overlay canvas drawn into it (overlay UI isn't part of a camera render).</summary>
        static void Shot(string name)
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam);
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                if (!canvases[i].isRootCanvas || modes[i] != RenderMode.ScreenSpaceOverlay) continue;
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = cam;
                canvases[i].planeDistance = cam.nearClipPlane + 0.1f;   // in front of the whole scene; canvases still sort by order
            }
            var rt = RenderTexture.GetTemporary(W, H, 24);
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.aspect = W / (float)H;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = old; cam.ResetAspect();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i].isRootCanvas && modes[i] == RenderMode.ScreenSpaceOverlay) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = null; }
            File.WriteAllBytes("Logs/practice/" + name + ".png", tex.EncodeToPNG());
        }
    }
}
