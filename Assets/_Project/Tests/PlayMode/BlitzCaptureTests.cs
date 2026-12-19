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
    /// Dec 18 (Chris: "all three blitzes on the playbook go right in the middle"): in a real quick game, silent, films
    /// the BLITZ tab of the defensive playbook, then each of the six blitzes: the ZOOM OUT coach cam before the snap
    /// (each blitzer's line runs down his lane) and three frames of the live play (0.45, 0.9, 1.35 s after the snap)
    /// from the broadcast camera. The human takes the X-side corner (never a blitzer) so the AI runs every rush. Logs
    /// where each blitzer crosses the line. Writes Logs/blitz/*.png and report.txt.
    /// </summary>
    public class BlitzCaptureTests
    {
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/blitz";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmBlitzes()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            string[] calls = { "blitz", "firezone", "overload", "cbfire", "sfire", "lbblitz" };
            int filmed = 0, crossings = 0, inLane = 0;
            bool bookShot = false;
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
                float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
                Phase last = Phase.Final;
                bool doneThisSnap = false, filming = false; int frame = 0;
                var crossed = new bool[Roles.Count];
                string tag = "";
                while (Time.realtimeSinceStartup - t0 < 900f && filmed < calls.Length)
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last)
                    {
                        if (filming && last == Phase.Live) { filming = false; filmed++; _log.AppendLine($"{tag}: play over, {m.ResultText}"); }
                        last = m.Phase; wait = 0f; liveT = 0f; doneThisSnap = false;
                    }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        Call(runner, "OnOffensePick", m.CanPunt ? "punt" : PassPlay());
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        if (!bookShot)
                        {
                            Call(runner, "ShowDefenseBook", 3);   // COACH'S PICKS, ZONE, MAN, BLITZ
                            yield return Wait(0.6f);
                            Shot("00_playbook_blitz_tab");
                            bookShot = true;
                        }
                        Call(runner, "CallDefense", calls[filmed % calls.Length]);
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }

                    if (!doneThisSnap && ctl.Mode == ControlMode.PreSnapDefense && m.PhaseT > 0.4 && m.Kick == KickKind.None)
                    {
                        doneThisSnap = true;
                        tag = $"b{filmed + 1}_{m.Call.Id}";
                        // the X-side corner is never a blitzer: the AI runs every rush
                        var p = (ControlPresses)PField.GetValue(ctl); p.Select = (int)DefRole.CBX + 1; PField.SetValue(ctl, p);
                        yield return null; yield return null;
                        ctl.ViewHold = true;
                        yield return Wait(1.6f);
                        Shot(tag + "_a_coach_cam");
                        var sb = new StringBuilder();
                        for (int r = 0; r < Roles.Count; r++) { var j = m.Def[r].Job; if (j.Blitz) sb.Append($" {(DefRole)r}:{j.Lane}{(j.Delay ? "+delay" : "")} at x{m.Def[r].B.X - m.Bx:+0.0;-0.0} lane x{m.Def[r].LaneX - m.Bx:+0.0;-0.0}"); }
                        _log.AppendLine($"{tag} ({m.Call.Name}): blitzers{sb}");
                        ctl.ViewHold = false;
                        yield return null;
                        System.Array.Clear(crossed, 0, crossed.Length);
                        filming = true; frame = 0;
                        continue;
                    }
                    if (filming && m.Phase == Phase.Live)
                    {
                        for (int r = 0; r < Roles.Count; r++)
                        {
                            var d = m.Def[r];
                            if (!d.Job.Blitz || crossed[r] || d.B.Z > m.Los) continue;
                            crossed[r] = true; crossings++;
                            double lane = d.LaneX - m.Bx, at = d.B.X - m.Bx;
                            bool ok = System.Math.Abs(at - lane) < 1.6;
                            if (ok) inLane++;
                            _log.AppendLine($"  {(DefRole)r} crossed the line at x{at:+0.0;-0.0} (lane x{lane:+0.0;-0.0}) {m.PlayT:0.00}s after the snap{(ok ? "" : "  OUT OF LANE")}");
                        }
                        double[] at3 = { 0.45, 0.9, 1.35 };
                        if (frame < at3.Length && m.PlayT >= at3[frame]) { Shot($"{tag}_{(char)('b' + frame)}_live_{at3[frame]:0.00}s"); frame++; }
                    }

                    var q = (ControlPresses)PField.GetValue(ctl);
                    switch (ctl.Mode)
                    {
                        case ControlMode.Kick: q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0; break;
                        case ControlMode.PreSnapOffense: if (m.PhaseT > 1.4) q.Snap = true; break;
                        case ControlMode.Quarterback: if (liveT > 1.9f) q.Pass1 = true; break;
                        case ControlMode.Receiver: q.Catch = 1; break;
                    }
                    PField.SetValue(ctl, q);
                }
                _log.AppendLine($"filmed {filmed} blitzes; blitzers crossed the line in their lane {inLane}/{crossings}; {Time.realtimeSinceStartup - t0:0}s");
                Assert.GreaterOrEqual(filmed, 4, "filmed most of the blitzes");
                Assert.GreaterOrEqual(inLane, crossings * 0.8, "blitzers cross the line in their lanes");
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

        static string PassPlay()
        {
            foreach (var p in Playbook.Plays) if (p.Type == PlayType.Pass) return p.Id;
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
