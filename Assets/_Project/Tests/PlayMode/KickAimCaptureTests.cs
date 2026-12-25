using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 25 (Chris: choose the direction of a kick before pulling back): in a real quick game, silent, with real
    /// touches on a virtual touchscreen: a field goal from the right hash, the kickoff after it and a punt. Each kick is
    /// pointed with a drag on the field, the thumb lifts, then KICK is pulled back a little crooked and let go; the
    /// direction has to hold and the ball has to go there. Writes Logs/kick_aim/*.png and report.txt.
    /// </summary>
    public class KickAimCaptureTests
    {
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/kick_aim";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();
        Touchscreen _screen;
        string _fail;

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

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
                        : ps[i].ParameterType == typeof(string) ? "Kick aim 1560x720" : ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
            try { mi.Invoke(null, args); } catch (System.Exception e) { Debug.Log("PhoneSize: " + e.Message); }
#endif
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator PointThenPull()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            PhoneSize();
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _screen = InputSystem.AddDevice<Touchscreen>("KickAimScreen");
            int fg = 0, kickoffs = 0, punts = 0;
            try
            {
                MatchRunner.Autoplay = false;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
                MatchRunner.SeedOverride = 24680;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null; yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                var hud = Get<MatchHud>(runner, "_hud");
                var ctl = Get<MatchControls>(runner, "_ctl");
                float t0 = Time.realtimeSinceStartup, wait = 0f, liveT = 0f;
                Phase last = Phase.Final;
                while (Time.realtimeSinceStartup - t0 < 900f && (fg == 0 || kickoffs == 0 || punts == 0))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        if (fg == 0) { m.SetSituation(4, 72, 77, 3.0); Call(runner, "OnOffensePick", "fg"); }
                        else { m.SetSituation(4, 40, 46, 0); Call(runner, "OnOffensePick", "punt"); }
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }
                    if (ctl.Mode == ControlMode.Kick && m.PhaseT > 0.6)
                    {
                        var kind = m.Kick;
                        if (kind == KickKind.FieldGoal) fg++; else if (kind == KickKind.Punt) punts++; else kickoffs++;
                        yield return OneKick(m, ctl, kind);
                        Assert.IsNull(_fail, _fail);
                        last = Phase.Final;
                        continue;
                    }
                    var q = (ControlPresses)PField.GetValue(ctl);
                    if (ctl.Mode == ControlMode.PreSnapOffense && m.PhaseT > 1.6) q.Snap = true;
                    PField.SetValue(ctl, q);
                }
                _log.AppendLine($"field goals {fg}, kickoffs {kickoffs}, punts {punts}; {Time.realtimeSinceStartup - t0:0}s");
                Assert.IsTrue(fg > 0 && kickoffs > 0 && punts > 0, "a field goal, a kickoff and a punt were kicked");
            }
            finally
            {
                InputSystem.RemoveDevice(_screen);
                InputSystem.settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
#endif
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false;
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        IEnumerator OneKick(Match m, MatchControls ctl, KickKind kind)
        {
            string tag = kind.ToString().ToLowerInvariant();
            float pt = ctl.PointPx;
            Shot(tag + "_a_ready");
            var hud = Object.FindFirstObjectByType<MatchHud>();
            var tipText = typeof(MatchHud).GetField("_tipText", NP).GetValue(hud) as Component;
            if (hud.TipShowing)
            {
                var card = new Vector3[4]; var words = new Vector3[4];
                ((RectTransform)typeof(MatchHud).GetField("_tip", NP).GetValue(hud)).GetWorldCorners(card);
                ((RectTransform)tipText.transform).GetWorldCorners(words);
                if (words[0].x < card[0].x || words[2].x > card[2].x || words[0].y < card[0].y || words[2].y > card[2].y) { _fail = tag + ": the coach tip's words stay on its card"; yield break; }
                _log.AppendLine(tag + ": coach tip fits its card");
            }
            float start = ctl.KickAimDeg;
            if (kind == KickKind.FieldGoal && start < 2f) { _fail = $"{tag}: from the right hash the line starts straight ahead, not at the posts ({start:0.0} deg)"; yield break; }
            // the left thumb points it: out to the right, and for the field goal back to the posts
            Vector2 a = new Vector2(W * 0.3f, H * 0.5f), b = a + new Vector2(70f * pt, 0f);
            yield return Drag(1, a, b, 0.35f);
            Shot(tag + "_b_pointed_right");
            float right = ctl.KickAimDeg;
            if (kind == KickKind.FieldGoal) yield return Drag(1, b, a + new Vector2((6f - start * ctl.KickPtPerDeg) * pt, 0f), 0.35f, false);
            else yield return Drag(1, b, a - new Vector2(70f * pt, 0f), 0.35f, false);
            Shot(tag + "_c_pointed_back");
            Touch(1, TouchPhase.Ended, kind == KickKind.FieldGoal ? a + new Vector2((6f - start * ctl.KickPtPerDeg) * pt, 0f) : a - new Vector2(70f * pt, 0f));
            yield return null; yield return null;
            float held = ctl.KickAimDeg;
            if (right < start + 3f) { _fail = $"{tag}: a drag to the right points the kick right (got {right:0.0} deg)"; yield break; }
            if (kind == KickKind.FieldGoal ? Mathf.Abs(held) > 1f : held > -3f) { _fail = $"{tag}: the drag back turns it back ({held:0.0} deg)"; yield break; }
            yield return Wait(1.3f);
            Shot(tag + "_d_thumb_off_pull_hint");
            if (!ctl.KickHintShowing) { _fail = tag + ": the pull-back hint comes up once the direction is set"; yield break; }
            if (!Mathf.Approximately(held, ctl.KickAimDeg)) { _fail = tag + ": the direction stays when the thumb lifts"; yield break; }

            if (!ctl.ButtonScreenRect("kick", out var r)) { _fail = tag + ": KICK is showing"; yield break; }
            Vector2 k = r.center + new Vector2(0f, r.height * 0.45f), pull = k + new Vector2(8f * pt, -0.84f * ctl.KickPullPt * pt);
            yield return Drag(2, k, pull, 0.5f);
            Shot(tag + "_e_pulled_back");
            float power = ctl.KickPower, aim = ctl.KickAimDeg;
            if (Mathf.Abs(power - 0.84f) > 0.03f) { _fail = $"{tag}: the pull sets the power ({power:0.00})"; yield break; }
            if (!Mathf.Approximately(held, aim)) { _fail = $"{tag}: a slightly crooked pull keeps the direction ({held:0.0} to {aim:0.0} deg)"; yield break; }
            float sign = Camera.main.WorldToScreenPoint(new Vector3((m.Poss == 1 ? -1f : 1f) * 5f, 0f, (float)(m.Poss == 1 ? 100 - m.Los : m.Los) * 0.9144f)).x >= W * 0.5f ? 1f : -1f;
            var want = m.PredictKick(power, aim * sign);
            Touch(2, TouchPhase.Ended, pull);
            float t = 0f; bool s1 = false, s2 = false, s3 = false; string over = "";
            while (t < 12f && (m.Phase == Phase.PreSnap || m.Phase == Phase.Live))
            {
                yield return null;
                t += Time.unscaledDeltaTime;
                if (!m.Kicked) continue;
                if (!s1) { s1 = true; yield return Wait(0.35f); Shot(tag + "_f_in_the_air"); BallOnScreen(m, tag); }
                else if (!s2) { s2 = true; yield return Wait(0.9f); Shot(tag + "_g_later"); BallOnScreen(m, tag); }
                else if (!s3 && kind != KickKind.FieldGoal && m.Ball.Holder != null) { s3 = true; yield return Wait(0.8f); Shot(tag + "_h_fielded"); }
            }
            if (_fail != null) yield break;
            if (!s1) { _fail = tag + ": letting go kicks it"; yield break; }
            over = m.ResultText;
            _log.AppendLine($"{tag}: pointed {held:0.0} deg, power {power:0.00}, headed for x {want.X:0.0} z {want.Z:0.0}, came down x {m.KickLandX:0.0} z {m.KickLandZ:0.0}, blocked {m.Blocked}, {over}");
            if (kind != KickKind.FieldGoal && !m.Blocked && Mathf.Abs((float)(m.KickLandX - want.X)) > 3.5f) _fail = $"{tag}: it comes down where it was pointed (x {m.KickLandX:0.0}, wanted {want.X:0.0})";
        }

        /// <summary>While the kick is in the air the ball is in the picture, so you see it go where you pointed it.</summary>
        void BallOnScreen(Match m, string tag)
        {
            if (m.Ball.Fl == null || !m.Ball.Fl.Kick) return;
            bool flip = m.Poss == 1;
            var v = Camera.main.WorldToViewportPoint(new Vector3((float)(flip ? -m.Ball.X : m.Ball.X), (float)m.Ball.Y, (float)(flip ? 100 - m.Ball.Z : m.Ball.Z)) * 0.9144f);
            _log.AppendLine($"{tag}: ball at {v.x:0.00}, {v.y:0.00} of the picture");
            if (v.z < 0 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) _fail = $"{tag}: the ball stays in the picture while it flies ({v.x:0.00}, {v.y:0.00}, {v.z:0.0})";
        }

        void Touch(int id, TouchPhase phase, Vector2 at) => InputSystem.QueueStateEvent(_screen, new TouchState { touchId = id, phase = phase, position = at });

        /// <summary>A thumb goes down (begin) and slides; it stays down until Touch(..., Ended).</summary>
        IEnumerator Drag(int id, Vector2 from, Vector2 to, float seconds, bool begin = true)
        {
            if (begin) { Touch(id, TouchPhase.Began, from); yield return null; }
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                t += Time.unscaledDeltaTime;
                Touch(id, TouchPhase.Moved, Vector2.Lerp(from, to, t / seconds));
            }
            yield return null; yield return null;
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
