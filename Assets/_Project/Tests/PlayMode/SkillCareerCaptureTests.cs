using System.Collections;
using System.IO;
using System.Reflection;
using FootballGame.Game;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// A WR career game played by a human who gives no input: the player is the receiver, not the quarterback.
    /// Films one frame at the line and three after the snap of a pass play (Logs/skill_career/*.png) and logs who the
    /// human controls and which control set is up (it should be Route, with the gold BALL! button). Runs silent.
    /// </summary>
    public class SkillCareerCaptureTests
    {
        const int W = 960, H = 540;
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnityTest, Timeout(600000)]
        public IEnumerator WideReceiverCareerPassPlay()
        {
            Directory.CreateDirectory("Logs/skill_career");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            FootballGame.Game.Menu.MenuPages.Moving = false;   // only finished pages
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "skill_career_capture_test.json");
            CareerSession.Delete(); ResumeStore.Clear();
            var log = new System.Text.StringBuilder();
            try
            {
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false;
                MatchRunner.SeedOverride = 2468;
                CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var screen = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(screen);
                screen.PickPosition(CareerPos.WR);
                yield return Wait(0.2f);
                screen.StartCareer();
                Assert.AreEqual(CareerPos.WR, CareerSession.Save.Player.Pos);
                yield return Wait(0.3f);

                MatchRunner.Autoplay = false;
                screen.PlayGame();
                yield return null;
                yield return Wait(6.0f);
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                typeof(MatchRunner).GetField("_tape", NP).SetValue(runner, null);
                var m = (Match)typeof(MatchRunner).GetField("_m", NP).GetValue(runner);
                log.AppendLine($"OffStartRole {m.OffStartRole} ({(OffRole)Mathf.Max(0, m.OffStartRole)}), Human {m.Human}, HumanUnit {m.HumanUnit}");

                // get to our own offensive play call, then call the WR's featured pass play
                var kick = new MatchInput { KickGo = true };
                for (int i = 0; i < 60 * 60 * 20 && !m.NeedOffenseCall; i++) { m.Tick(kick, 1.0 / 60); m.Events.Clear(); }
                Assert.IsTrue(m.NeedOffenseCall, "the WR's offense gets to call a play");
                var play = CareerStar.For(CareerPos.WR)[0].Id;
                m.ChooseOffense(play);
                for (int i = 0; i < 600 && m.Phase != Phase.PreSnap; i++) { m.Tick(default, 1.0 / 60); m.Events.Clear(); }
                typeof(MatchRunner).GetField("_menuShown", NP)?.SetValue(runner, false);
                yield return Wait(1.0f);
                var ctl = Object.FindFirstObjectByType<MatchControls>();
                var me = m.CtrlOf(m.Human);
                log.AppendLine($"presnap: play {play} ({m.Play.Type}), phase {m.Phase}, controls {ctl?.Mode}, human controls {me?.ORole} (QB? {me == m.QB})");
                Shot("0_presnap");

                // snap it; from here the runner ticks the play with the (empty) touch input
                m.Tick(new MatchInput { Snap = true }, 1.0 / 60); m.Events.Clear();
                float[] at = { 0.45f, 0.5f, 0.5f };
                for (int k = 0; k < at.Length; k++)
                {
                    yield return Wait(at[k]);
                    me = m.CtrlOf(m.Human);
                    log.AppendLine($"frame {k + 1}: phase {m.Phase}, t {m.PlayT:0.00}, controls {ctl?.Mode}, human controls {me?.ORole} (QB? {me == m.QB}), thrown {m.Thrown}");
                    Shot($"{k + 1}_after_snap");
                }
            }
            finally
            {
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0; Time.timeScale = 1f;
                GameSetup.Started = false; GameSetup.Career = false; CareerSession.OpenHub = false;
                CareerSession.Delete(); ResumeStore.Clear();
                CareerSession.PathOverride = null;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                File.WriteAllText("Logs/skill_career/report.txt", log.ToString());
            }
        }

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
        }

        /// <summary>Renders the main camera with every overlay canvas drawn into it.</summary>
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
                canvases[i].planeDistance = cam.nearClipPlane + 0.1f;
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
            File.WriteAllBytes("Logs/skill_career/" + name + ".png", tex.EncodeToPNG());
        }
    }
}
