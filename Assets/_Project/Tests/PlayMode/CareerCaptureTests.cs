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
    /// Walks career mode through the real scenes and films each step (Logs/career/*.png): the create-a-player
    /// screen, the season hub, the career game at the club's home ground, the final card after the game (the result
    /// recorded and saved), and the hub again with the last game on it. Uses a throwaway save file. Runs silent.
    /// </summary>
    public class CareerCaptureTests
    {
        const int W = 960, H = 540;

        [UnityTest, Timeout(900000)]
        public IEnumerator WalkThroughACareerGame()
        {
            Directory.CreateDirectory("Logs/career");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "career_capture_test.json");
            CareerSession.Delete();
            var log = new System.Text.StringBuilder();
            try
            {
                // 1. title → career: no save yet, so the create-a-player page
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false;
                MatchRunner.SeedOverride = 4321;
                CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var screen = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(screen, "the career screen opens from the title");
                Shot("1_create");

                // 2. start the career → the season hub
                screen.StartCareer();
                Assert.IsNotNull(CareerSession.Save);
                Assert.IsTrue(File.Exists(CareerSession.PathOverride), "a new career is saved straight away");
                yield return Wait(0.3f);
                Shot("2_hub");

                // 2b. the weekly drill on the real field (the CPU runs the reps), then back to the hub
                Assert.IsTrue(FootballGame.Sim.Career.CareerRules.CanTrain(CareerSession.Save));
                MatchRunner.Autoplay = true;
                screen.PlayDrill();
                yield return null;
                yield return Wait(6.0f);
                var drillRunner = Object.FindFirstObjectByType<MatchRunner>();
                var dm = (Match)typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(drillRunner);
                Assert.IsNotNull(dm.Drill, "the drill scene runs a drill");
                Shot("2b_drill");
                for (int i = 0; i < 60 * 60 * 10 && dm.Phase != Phase.Final; i++) { dm.Tick(default, 1.0 / 60); dm.Events.Clear(); }
                Assert.AreEqual(Phase.Final, dm.Phase);
                yield return Wait(1.0f);
                Assert.IsFalse(FootballGame.Sim.Career.CareerRules.CanTrain(CareerSession.Save), "the drill counted for this week");
                Assert.IsNotNull(CareerSession.LastDrill);
                log.AppendLine($"drill: {dm.Drill.Name} {dm.Drill.Good}/{dm.Drill.Reps} -> {CareerSession.LastDrill}");
                Shot("2c_drill_done");
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Drill = false; CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                screen = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(screen);
                Shot("2d_hub_after_drill");

                // 3. play the week-one game (the CPU plays it for us)
                MatchRunner.Autoplay = true;
                screen.PlayGame();
                yield return null;
                yield return Wait(6.0f);
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                log.AppendLine("venue: " + runner.Venue.Name + " (" + runner.Venue.Roof + ", " + runner.Venue.Sky + ", " + runner.Venue.Backdrop + ")");
                StringAssert.Contains("Field", runner.Venue.Name, "a local-league game is at a local ground");
                Shot("3_game");

                // 4. run the game to the end in the sim, then let the runner show the final card and record it
                var m = (Match)typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runner);
                Assert.IsNotNull(m);
                for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) { m.Tick(default, 1.0 / 60); m.Events.Clear(); }
                Assert.AreEqual(Phase.Final, m.Phase);
                yield return Wait(1.0f);
                Assert.AreEqual(1, CareerSession.Save.Games, "the game went into the career");
                Assert.IsNotNull(CareerSession.LastOutcome);
                var saved = JsonUtility.FromJson<FootballGame.Sim.Career.CareerSave>(File.ReadAllText(CareerSession.PathOverride));
                Assert.AreEqual(1, saved.Games, "and was saved");
                log.AppendLine($"final {m.Score.H}-{m.Score.A}: {CareerSession.LastScore}, grade {CareerSession.LastOutcome.Letter}, dev +{CareerSession.LastOutcome.DevPoints}");
                Shot("4_final");

                // 5. CONTINUE → back to the hub, with the last game shown
                MatchRunner.Autoplay = false; GameSetup.Started = false; CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var hub = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(hub, "the hub opens again after the game");
                Shot("5_hub_after");
                hub.ShowStats();
                yield return Wait(0.3f);
                Shot("6_stats");
            }
            finally
            {
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Career = false; GameSetup.Drill = false; CareerSession.OpenHub = false;
                CareerSession.Delete();
                CareerSession.PathOverride = null;
                AudioListener.volume = oldVolume;
                File.WriteAllText("Logs/career/career_report.txt", log.ToString());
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
            File.WriteAllBytes("Logs/career/" + name + ".png", tex.EncodeToPNG());
        }
    }
}
