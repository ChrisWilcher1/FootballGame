using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 18, in a real quick game, silent: on three defensive snaps (COVER 3, COVER 1, ZERO BLITZ) films the normal
    /// pre-snap view, the ZOOM OUT coach cam with every defender's job drawn, and a tap that takes the safety while the
    /// game waits; checks that a tap on each defender's body finds him in both views, that the game clock and the
    /// snap wait while the coach cam is up, and how long the CPU offense waits before it snaps.
    /// Writes Logs/coachcam/*.png and report.txt.
    /// </summary>
    public class CoachCamCaptureTests
    {
        // the shot is taken at the game view's own size: tags and buttons are laid out in its pixels (a fixed 1280x720
        // shot drew them off to the left, away from the players)
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/coachcam";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmCoachCam()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            string[] calls = { "zone", "cover1", "blitz" };
            int filmed = 0, hitOk = 0, hitAll = 0, waitsOk = 0, picksOk = 0;
            try
            {
                MatchRunner.Autoplay = false;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
                MatchRunner.SeedOverride = 13579;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null; yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                var hud = Get<MatchHud>(runner, "_hud");
                var ctl = Get<MatchControls>(runner, "_ctl");
                var views = Get<MatchPlayerView[]>(runner, "_views");
                float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
                Phase last = Phase.Final;
                bool doneThisSnap = false; double preT = 0; int defSnaps = 0;
                while (Time.realtimeSinceStartup - t0 < 700f && filmed < calls.Length)
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last)
                    {
                        if (last == Phase.PreSnap && m.Phase == Phase.Live && m.HumanOnDefense && m.Kick == KickKind.None)
                        {
                            defSnaps++;
                            _log.AppendLine($"snap on defense after {preT:0.00}s pre-snap ({m.Call.Name}); you: {m.CtrlOf(m.Human)?.Label}");
                        }
                        last = m.Phase; wait = 0f; liveT = 0f; doneThisSnap = false;
                    }
                    if (m.Phase == Phase.PreSnap) preT = m.PhaseT;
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
                        Call(runner, "CallDefense", calls[filmed % calls.Length]);
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }

                    if (!doneThisSnap && ctl.Mode == ControlMode.PreSnapDefense && m.PhaseT > 0.4 && m.Kick == KickKind.None)
                    {
                        doneThisSnap = true;
                        string tag = $"c{filmed + 1}_{m.Call.Id}";
                        Shot(tag + "_a_normal");
                        HitTest(m, ctl, views, "normal", ref hitOk, ref hitAll);

                        // ZOOM OUT held: the camera pulls up and back; the game (and the snap) waits
                        ctl.ViewHold = true;
                        yield return null;
                        double ph0 = m.PhaseT, clk0 = m.Clock;
                        yield return Wait(1.8f);
                        bool waited = m.Phase == Phase.PreSnap && System.Math.Abs(m.PhaseT - ph0) < 1e-9 && System.Math.Abs(m.Clock - clk0) < 1e-9;
                        if (waited) waitsOk++;
                        _log.AppendLine($"{tag}: coach cam {(bool)typeof(MatchRunner).GetField("_coachCam", NP).GetValue(runner)}, game waited {waited} (PhaseT {ph0:0.00} -> {m.PhaseT:0.00}, clock {clk0:0.0} -> {m.Clock:0.0}), button held {ctl.ViewHeld}");
                        Shot(tag + "_b_coach_cam");
                        HitTest(m, ctl, views, "coach cam", ref hitOk, ref hitAll);

                        // a tap on the safety while the game waits: he's yours at once
                        var p = (ControlPresses)PField.GetValue(ctl); p.Select = (int)DefRole.S + 1; PField.SetValue(ctl, p);
                        yield return null; yield return null; yield return Wait(0.3f);
                        bool took = m.CtrlOf(m.Human) == m.D(DefRole.S);
                        if (took) picksOk++;
                        _log.AppendLine($"{tag}: took the safety while waiting: {took}");
                        Shot(tag + "_c_took_safety");

                        // let go: back to the normal view at once and the play goes on
                        ctl.ViewHold = false;
                        yield return null;
                        bool off = !(bool)typeof(MatchRunner).GetField("_coachCam", NP).GetValue(runner);
                        yield return Wait(0.5f);
                        _log.AppendLine($"{tag}: let go -> coach cam off {off}");
                        Shot(tag + "_d_let_go");
                        filmed++;
                        continue;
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
                _log.AppendLine($"filmed {filmed} defensive snaps; taps found the defender {hitOk}/{hitAll}; game waited {waitsOk}/{filmed}; picks {picksOk}/{filmed}; defensive snaps {defSnaps}; {Time.realtimeSinceStartup - t0:0}s");
                Assert.Greater(filmed, 0, "filmed a defensive snap");
                Assert.AreEqual(filmed, waitsOk, "the game waits under the coach cam");
                Assert.AreEqual(filmed, picksOk, "a tap under the coach cam takes the defender");
                Assert.GreaterOrEqual(hitOk, hitAll * 0.9, "a tap on a defender's body finds him");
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

        static string Label(MatchControls ctl)
        {
            foreach (var t in ctl.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if (t.transform.parent != null && t.transform.parent.name == "view") return t.text.Replace("\n", " ");
            return "?";
        }

        /// <summary>A tap at each defender's waist, as the touch code would send it: does PickAt find that defender?</summary>
        void HitTest(Match m, MatchControls ctl, MatchPlayerView[] views, string what, ref int ok, ref int all)
        {
            var cam = Camera.main;
            var sb = new StringBuilder();
            for (int i = 0; i < m.All.Count; i++)
            {
                var p = m.All[i];
                if (p.Offense || views[i] == null) continue;
                var sp = cam.WorldToScreenPoint(views[i].transform.position + Vector3.up * 0.9f);
                int got = ctl.PickAt(sp, ctl.SelectTapPt * ctl.PointPx);
                all++;
                if (got == p.Slot) ok++;
                sb.Append($" {p.Label}{(got == p.Slot ? "" : "(MISS->" + got + ")")}");
            }
            _log.AppendLine($"  hit test {what}:{sb}");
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
