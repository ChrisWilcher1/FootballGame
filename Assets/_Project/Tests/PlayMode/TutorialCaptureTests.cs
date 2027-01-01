using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Game.Controls;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 21, silent: the tutorial end to end. The first-launch offer and the lesson list on the title screen, then
    /// each of the four lessons played through on the real field by a scripted thumb (presses go in where the touch
    /// code puts them), filming the coach card and the ringed button at every step and the lesson's finish cards.
    /// Checks every step is done without SKIP and each lesson ends and is kept as done. Writes Logs/tutorial/*.png
    /// and report.txt. Puts back the player's own tutorial progress.
    /// </summary>
    public class TutorialCaptureTests
    {
        const string Dir = "Logs/tutorial";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => o.GetType().GetMethod(m, NP | BindingFlags.Public).Invoke(o, a);
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        readonly StringBuilder _log = new StringBuilder();
        string _fail;

        /// <summary>Batchmode renders 640x480: ask the game view for an iPhone-shaped 1560x720 (editor only, by name).</summary>
        static void PhoneSize()
        {
#if UNITY_EDITOR
            var t = System.Type.GetType("UnityEditor.PlayModeWindow, UnityEditor");
            var mi = t?.GetMethod("SetCustomRenderingResolution", BindingFlags.Public | BindingFlags.Static);
            if (mi == null) return;
            var ps = mi.GetParameters();
            var args = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
                args[i] = i == 0 ? System.Convert.ChangeType(1560, ps[i].ParameterType) : i == 1 ? System.Convert.ChangeType(720, ps[i].ParameterType)
                        : ps[i].ParameterType == typeof(string) ? "Tutorial 1560x720" : ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
            try { mi.Invoke(null, args); } catch (System.Exception e) { Debug.Log("PhoneSize: " + e.Message); }
#endif
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator PlayEveryLesson()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f; FootballGame.Game.Menu.MenuPages.Moving = false;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            int n = Tutorial.Lessons.Length;
            var saved = new int[n];
            for (int i = 0; i < n; i++) { saved[i] = PlayerPrefs.GetInt("fg.tutorial.done." + i, 0); PlayerPrefs.DeleteKey("fg.tutorial.done." + i); }
            ControlSettings.EnsureLoaded();
            bool oldFlicks = ControlSettings.DefenseFlicks;
            ControlSettings.DefenseFlicks = false;
            int savedOffer = PlayerPrefs.GetInt("fg.tutorial.offered", 0);
            PlayerPrefs.DeleteKey("fg.tutorial.offered");
            float tAll = Time.realtimeSinceStartup;
            try
            {
                PhoneSize();
                // the title screen: the first-launch offer, then the TUTORIAL button and the lesson list
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Practice = -1; GameSetup.Tutorial = -1;
                MatchRunner.SeedOverride = 24680; FrontEnd.Opened = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.2f);
                _log.AppendLine($"screen {Screen.width}x{Screen.height}");
                var fe = Object.FindFirstObjectByType<FrontEnd>();
                Assert.IsNotNull(fe);
                var offer = GameObject.Find("TutorialOffer");
                Assert.IsNotNull(offer, "the first launch offers the tutorial");
                Shot("0a_first_launch_offer");
                Object.Destroy(offer);
                yield return Wait(0.3f);
                Shot("0b_title_with_tutorial_button");
                fe.OpenTraining();
                yield return Wait(1.2f);
                Assert.AreEqual("Training", fe.PageName, "TRAINING opens the lesson list");
                Shot("0c_lesson_list");

                for (int k = 0; k < n; k++)
                {
                    _fail = null;
                    yield return PlayLesson(k);   // no asserts inside (a throw there would skip this test's cleanup)
                    Assert.IsNull(_fail, _fail);
                    Assert.IsTrue(Tutorial.IsDone(k), $"lesson {k + 1} is kept as done");
                }

                // the defense lesson again, with Settings > Defense flicks on: the dive comes off TACKLE
                _fail = null;
                ControlSettings.DefenseFlicks = true;
                yield return PlayLesson(2, "_flicks");
                Assert.IsNull(_fail, _fail);
                ControlSettings.DefenseFlicks = false;

                // back to the list: every lesson ticked
                GameSetup.Started = false; GameSetup.OpenTutorial = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(2f);
                Shot("9_lesson_list_all_done");
                _log.AppendLine($"all lessons in {Time.realtimeSinceStartup - tAll:0}s");
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                MatchRunner.ReplaysOn = oldReplays;
                ControlSettings.DefenseFlicks = oldFlicks;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Tutorial = -1; GameSetup.OpenTutorial = false;
                for (int i = 0; i < n; i++) { if (saved[i] == 1) PlayerPrefs.SetInt("fg.tutorial.done." + i, 1); else PlayerPrefs.DeleteKey("fg.tutorial.done." + i); }
                if (savedOffer == 1) PlayerPrefs.SetInt("fg.tutorial.offered", 1); else PlayerPrefs.DeleteKey("fg.tutorial.offered");
                PlayerPrefs.Save();
                Tips.Suppressed = false;
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        IEnumerator PlayLesson(int k, string also = "")
        {
            var lesson = Tutorial.Lessons[k];
            string tag = $"{k + 1}_{lesson.Name.ToLowerInvariant()}{also}";
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
            GameSetup.Tutorial = k;
            MatchRunner.SeedOverride = (uint)(1357 + k * 11);
            yield return SceneManager.LoadSceneAsync("Match");
            yield return null; yield return null;
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            var hud = Get<MatchHud>(runner, "_hud");
            var ctl = Get<MatchControls>(runner, "_ctl");
            var coach = Object.FindFirstObjectByType<TutorialCoach>();
            var m = Get<Match>(runner, "_m");
            if (coach == null || m.Drill == null || m.Drill.Kind != lesson.Kind) { _fail = $"lesson {k + 1} didn't start as a tutorial drill"; yield break; }

            float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f, modeT = 0f, viewT = 0f;
            Phase last = Phase.Final; ControlMode lastMode = ControlMode.Hidden;
            int shotStep = -1, plays = 0; bool pressed = false, shotDone = false, viewShot = false;
            float stepShotAt = -1f, upT = 0f, stepT = 0f;
            while (Time.realtimeSinceStartup - t0 < 300f)
            {
                yield return null;
                if (m.Phase != last)
                {
                    if (last == Phase.Live) plays++;
                    last = m.Phase; wait = 0f; liveT = 0f; pressed = false;
                }
                if (ctl.Mode != lastMode) { lastMode = ctl.Mode; modeT = 0f; pressed = false; } else modeT += Time.deltaTime;   // one press per mode (a throw, then the catch)
                if (m.Phase == Phase.Live) liveT += Time.deltaTime;

                // film each step when its button is up (or soon after it begins)
                if (coach.StepIndex != shotStep && !coach.Complete) { shotStep = coach.StepIndex; stepShotAt = Time.realtimeSinceStartup + 0.1f; shotDone = false; stepT = 0f; }
                stepT += Time.unscaledDeltaTime;
                // the button has to be up a moment, so its ring has faded in
                upT = !coach.Complete && !hud.MenuOpen && StepButtonUp(ctl, coach) ? upT + Time.unscaledDeltaTime : 0f;
                if (!shotDone && stepShotAt > 0 && Time.realtimeSinceStartup > stepShotAt && upT > (ctl.Mode == ControlMode.Receiver ? 0.15f : 0.35f) && coach.Current != null)
                {
                    shotDone = true;
                    Shot($"{tag}_step{shotStep + 1}_{Slug(coach.Current.Head)}");
                }

                if (m.Phase == Phase.Final)
                {
                    yield return Wait(1.6f);
                    Shot($"{tag}_z_done");
                    break;
                }
                if (m.NeedOffenseCall)
                {
                    if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.6f) continue;
                    if (plays == 0 && wait < 0.7f) Shot($"{tag}_a_playbook");
                    Call(runner, "OnOffensePick", lesson.Kind == DrillKind.Kick ? "fg" : lesson.Kind == DrillKind.Run ? Play(PlayType.Run) : Play(PlayType.Pass));
                    continue;
                }
                if (m.NeedDefenseCall)
                {
                    if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.6f) continue;
                    Call(runner, "CallDefense", "zone");
                    typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                    continue;
                }

                // the scripted thumb
                var q = (ControlPresses)PField.GetValue(ctl);
                int s = coach.Complete ? -1 : coach.StepIndex;
                bool sprint = false, steer = false;
                switch (ctl.Mode)
                {
                    case ControlMode.PreSnapOffense:
                        if (m.PhaseT > 1.2) q.Snap = true;
                        break;
                    case ControlMode.Quarterback:
                        if (liveT > 1.6f && !pressed)
                        {
                            pressed = true; q.Pass1 = true;
                            if (k == 0 && s >= 4) { q.PassBullet = true; if (s == 5) { q.AimX = 3f; q.AimZ = 2f; } }
                        }
                        break;
                    case ControlMode.Receiver: if (!pressed && (k != 0 || s != 2 || shotDone)) { pressed = true; q.Catch = 3; } break;   // the catch step is filmed first
                    case ControlMode.QbRunner:
                        steer = true;   // the QB before the handoff: just run, the moves wait for the back
                        break;
                    case ControlMode.Carrier:
                        steer = true;
                        if (k == 0 && s == 3) sprint = true;
                        if (k == 1)
                        {
                            if (s == 1) sprint = true;
                            if (!pressed && modeT > 0.5f && s >= 2)
                            {
                                pressed = true;
                                if (s == 2) { q.Action = true; q.JukeDir = 1f; }
                                else if (s == 3) q.Spin = true;
                                else if (s == 4) q.StiffArm = true;
                                else if (s == 5) q.Dive = true;
                            }
                        }
                        break;
                    case ControlMode.PreSnapDefense:
                        if (s == 0 && m.PhaseT > 0.6 && !pressed) { pressed = true; q.Select = (int)DefRole.S + 1; }
                        if (s == 1 && (shotDone || stepT > 2f)) { ctl.ViewHold = true; viewT += Time.unscaledDeltaTime; if (viewT > 1.4f && !viewShot) { viewShot = true; Shot($"{tag}_step2_held_zoom_out"); } }
                        break;
                    case ControlMode.Defense:
                        if (!pressed && liveT > 0.9f && s >= 2)
                        {
                            pressed = true;
                            if (s == 2) q.Switch = true;
                            else if (s == 3) q.Action = true;
                            else if (s == 4) { q.Action = true; q.HitStick = true; }
                            else if (s == 5) { q.Dive = true; q.Flick = ControlSettings.DefenseFlicks; }
                        }
                        break;
                    case ControlMode.Kick:
                        if (m.PhaseT > 1.0)
                        {
                            if (s == 0) ctl.KickAimHold = true;
                            else if (!pressed && m.PhaseT > 1.6) { pressed = true; ctl.KickAimHold = false; q.KickGo = true; q.KickPower = 0.86f; q.KickAim = 0f; }
                        }
                        break;
                }
                if (ctl.ViewHold && s != 1) { ctl.ViewHold = false; viewT = 0f; }
                ctl.StickHold = steer ? new Vector2(0f, 1f) : (Vector2?)null;
                ctl.TurboHold = sprint;
                PField.SetValue(ctl, q);
            }
            ctl.StickHold = null; ctl.TurboHold = false; ctl.KickAimHold = false; ctl.ViewHold = false;
            if (!coach.Complete) _fail = $"lesson {k + 1} ({lesson.Name}) gets through every step (stopped at step {coach.StepIndex + 1})";
            else if (m.Phase != Phase.Final) _fail = $"lesson {k + 1} ends";
            else if (!hud.MenuOpen) _fail = $"lesson {k + 1}: the finish cards show";
            else if (lesson.Kind == DrillKind.Kick && plays < 2) _fail = "kicking: SPLIT THE UPRIGHTS needs its own kick (the AIM AND KICK kick counted for it)";
            _log.AppendLine($"lesson {k + 1} {lesson.Name}: complete {coach.Complete}, {coach.StepIndex + 1}/{lesson.Steps.Length} steps, {plays} plays, {m.Drill.Rep} reps, {Time.realtimeSinceStartup - t0:0}s, final {m.Phase == Phase.Final}, cards {hud.MenuOpen}");
        }

        static bool StepButtonUp(MatchControls ctl, TutorialCoach coach)
        {
            var ring = coach.Current?.RingNow;
            if (ring == null) return true;
            foreach (var key in ring)
                if (key == "stick" ? ctl.StickScreenRect(out _) : ctl.ButtonScreenRect(key, out _)) return true;
            return false;
        }

        static string Slug(string s) => s.ToLowerInvariant().Replace(' ', '_');

        static string Play(PlayType t)
        {
            foreach (var p in Playbook.Plays) if (p.Type == t && p.Fake == FakeKind.None) return p.Id;
            return Playbook.Plays[0].Id;
        }

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
        }

        void Shot(string name)
        {
            var cam = Camera.main;
            if (cam == null) { _log.AppendLine("no camera for " + name); return; }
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
            File.WriteAllBytes($"{Dir}/{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
            _log.AppendLine(name);
        }
    }
}
