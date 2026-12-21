using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 21 (Chris, career game on build 1220.0743: a big blue cylinder on the goal line): the coach cam's seven zone
    /// discs were never hidden until the first ZOOM OUT, so they stood unscaled at the field's origin (goal line, middle)
    /// with an empty tag plate in the bottom-left corner. In a real quick game, silent: checks every coach-cam piece is
    /// hidden from the start, films the goal line from close up, checks ZOOM OUT still shows the zones and hides them
    /// again, and films the first play result on its new dark plate. Writes Logs/stray_marker/*.png and report.txt.
    /// </summary>
    public class StrayMarkerCaptureTests
    {
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/stray_marker";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        static int ActiveCoachPieces()
        {
            int n = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var nm = t.name;
                if (nm == "CoverageView" || nm == "CoverageLabels" || nm == "CoverageKey" || nm.StartsWith("JobTag")
                    || (nm.StartsWith("Zone") && nm.Length <= 5) || (nm.StartsWith("Job") && nm.Length <= 4)) n++;
            }
            return n;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator NoStrayZoneOnGoalLine()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            try
            {
                MatchRunner.Autoplay = false;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
                MatchRunner.SeedOverride = 97531;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null; yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                var hud = Get<MatchHud>(runner, "_hud");
                var ctl = Get<MatchControls>(runner, "_ctl");

                int stray = ActiveCoachPieces();
                _log.AppendLine($"coach-cam pieces showing at kickoff: {stray}");
                GoalLineShot(runner, "a_goal_line_both_ends");

                // the coach cam still draws its zones, and they go away when it closes
                var coverage = Get<CoverageView>(runner, "_coverage");
                coverage.Show(true);
                int up = ActiveCoachPieces();
                coverage.Show(false);
                int after = ActiveCoachPieces();
                _log.AppendLine($"coach cam open: {up} pieces; closed again: {after}");

                // the first play result, on its plate
                float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
                Phase last = Phase.Final; bool resultShot = false;
                while (Time.realtimeSinceStartup - t0 < 400f && !resultShot)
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
                        Call(runner, "OnOffensePick", Pick(PlayType.Pass));
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }
                    if (m.Phase == Phase.Dead && m.PhaseT > 0.4 && !string.IsNullOrEmpty(m.ResultText) && m.Kick == KickKind.None)
                    {
                        Shot("b_result_" + m.ResultText.Replace(' ', '_').Replace('·', '-'));
                        _log.AppendLine("result: " + m.ResultText);
                        resultShot = true;
                        continue;
                    }
                    var q = (ControlPresses)PField.GetValue(ctl);
                    switch (ctl.Mode)
                    {
                        case ControlMode.Kick: q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0; break;
                        case ControlMode.PreSnapOffense: if (m.PhaseT > 2.0) q.Snap = true; break;
                        case ControlMode.Quarterback: if (liveT > 1.6f) q.Pass2 = true; break;
                        case ControlMode.Receiver: q.Catch = 1; break;
                    }
                    PField.SetValue(ctl, q);
                }
                GoalLineShot(runner, "c_goal_line_later");
                int later = ActiveCoachPieces();
                _log.AppendLine($"coach-cam pieces showing later: {later}");

                Assert.AreEqual(0, stray, "no coach-cam zone, line or tag shows before ZOOM OUT");
                Assert.Greater(up, 2, "ZOOM OUT still shows the coach cam");
                Assert.AreEqual(0, after, "closing ZOOM OUT hides it all");
                Assert.AreEqual(0, later, "still nothing later in the game");
                Assert.IsTrue(resultShot, "a play result was filmed");
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false;
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        static string Pick(PlayType t)
        {
            foreach (var p in Playbook.Plays) if (p.Type == t) return p.Id;
            return Playbook.Plays[0].Id;
        }

        /// <summary>Close looks at the middle of each goal line, where the stray zones stood.</summary>
        void GoalLineShot(MatchRunner runner, string name)
        {
            var cam = Camera.main;
            if (cam == null) { _log.AppendLine("no camera for " + name); return; }
            var world = typeof(MatchRunner).GetMethod("World", NP);
            var pos = cam.transform.position; var rot = cam.transform.rotation;
            for (int end = 0; end < 2; end++)
            {
                var g = (Vector3)world.Invoke(runner, new object[] { 0.0, end == 0 ? 0.0 : 100.0, 0.0 });
                var into = (Vector3)world.Invoke(runner, new object[] { 0.0, end == 0 ? 10.0 : 90.0, 0.0 }) - g;
                cam.transform.position = g + into.normalized * 9f + Vector3.up * 2.2f + Vector3.right * 3f;
                cam.transform.LookAt(g + Vector3.up * 0.8f);
                Shot($"{name}_{end}");
            }
            cam.transform.SetPositionAndRotation(pos, rot);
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
