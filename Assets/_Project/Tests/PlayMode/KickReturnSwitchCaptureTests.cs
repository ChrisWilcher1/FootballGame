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
    /// Dec 25 (Chris: no player switching on a punt return): in a real quick game, silent, taps the SWITCH button that is
    /// on the screen while a punt and a kickoff are in the air and films it. Writes Logs/kickreturn.
    /// </summary>
    public class KickReturnSwitchCaptureTests
    {
        const int W = 1280, H = 720;
        const string Dir = "Logs/kickreturn";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        /// <summary>The button when it is on the screen, else null.</summary>
        static object Button(MatchControls ctl, string key)
        {
            var all = (IDictionary)typeof(MatchControls).GetField("_btn", NP).GetValue(ctl);
            var b = all[key];
            return (bool)b.GetType().GetField("Visible").GetValue(b) ? b : null;
        }

        static void Tap(MatchControls ctl, string key)
        {
            var b = Button(ctl, key);
            Assert.IsNotNull(b, key + " is on the screen in " + ctl.Mode);
            typeof(MatchControls).GetMethod("Fire", NP).Invoke(ctl, new[] { b });
        }

        /// <summary>The man the human controls is on the screen, clear of its edges.</summary>
        void InPicture(MatchRunner runner, Match m, string who)
        {
            var views = (IList)typeof(MatchRunner).GetField("_views", NP).GetValue(runner);
            var v = Camera.main.WorldToViewportPoint(((Component)views[m.All.IndexOf(m.Ctrl)]).transform.position);
            _log.AppendLine($"{who}: {m.Ctrl.Label} at {v.x:0.00}, {v.y:0.00} of the screen");
            Assert.IsTrue(v.z > 0 && v.x > 0.03f && v.x < 0.97f && v.y > 0.05f && v.y < 0.95f, $"{who} is in the picture: {v}");
            if (m.Returner != null)
            {
                var rv = Camera.main.WorldToViewportPoint(((Component)views[m.All.IndexOf(m.Returner)]).transform.position);
                Assert.IsTrue(rv.z > 0 && rv.y > 0.05f, $"{who}: the returner stays in the picture: {rv}");
            }
            var ball = (Component)typeof(MatchRunner).GetField("_ball", NP).GetValue(runner);
            var b = Camera.main.WorldToViewportPoint(ball.transform.position);
            _log.AppendLine($"  ball at {b.x:0.00}, {b.y:0.00}, {ball.transform.position.y:0.0} m up, drawn {ball.transform.localScale.y:0.00}");
            Assert.IsTrue(b.z > 0 && b.x > 0f && b.x < 1f && b.y > 0f && b.y < 1f, $"{who}: the ball is in the picture: {b}");
            var ring = typeof(MatchRunner).GetField("_passTarget", NP).GetValue(runner);
            Assert.IsTrue((bool)ring.GetType().GetProperty("Visible").GetValue(ring), who + ": the landing ring is up");
            Assert.IsTrue((bool)ring.GetType().GetProperty("BallRingVisible").GetValue(ring), who + ": the ball in the air is ringed");
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator SwitchOnPuntAndKickoffReturns()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            try
            {
                MatchRunner.Autoplay = false;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
                MatchRunner runner = null; MatchHud hud = null; MatchControls ctl = null;
                var press = typeof(MatchControls).GetField("_p", NP);
                int punts = 0, kickoffs = 0, seed = 24680, calls = 0;
                float t0 = Time.realtimeSinceStartup, wait = 0f, liveT = 0f;
                Phase last = Phase.Final;
                bool done = false;
                while (Time.realtimeSinceStartup - t0 < 900f && (punts < 1 || kickoffs < 1))
                {
                    if (runner == null || Get<Match>(runner, "_m").Phase == Phase.Final)
                    {
                        // a first game, or another one: not every game has a CPU punt
                        Time.timeScale = 1f;
                        GameSetup.Started = true;
                        MatchRunner.SeedOverride = (uint)seed++;
                        yield return SceneManager.LoadSceneAsync("Match");
                        yield return null; yield return null;
                        runner = Object.FindFirstObjectByType<MatchRunner>();
                        hud = Get<MatchHud>(runner, "_hud"); ctl = Get<MatchControls>(runner, "_ctl");
                        last = Phase.Final;
                    }
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; done = false; }
                    if (m.Phase == Phase.Final) continue;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall || m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        if (m.NeedOffenseCall) Call(runner, "OnOffensePick", m.CanPunt ? "punt" : calls++ % 2 == 0 ? "dive" : "curl");
                        else
                        {
                            Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                            typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        }
                        continue;
                    }
                    bool punt = m.Kick == KickKind.Punt && m.HumanOnDefense, kickoff = m.Kick == KickKind.Kickoff && m.HumanOnOffense;
                    bool inAir = m.Phase == Phase.Live && m.Kicked && m.Ball.Fl != null && m.Ball.Fl.Kick;
                    Time.timeScale = punt || kickoff ? 1f : 3f;
                    if (inAir && !done && (punt && punts < 1 || kickoff && kickoffs < 1))
                    {
                        done = true;
                        string n = punt ? "punt" : "kickoff";
                        yield return Wait(1.2f);
                        Assert.AreSame(m.Returner, m.Ctrl, n + ": he starts as the returner");
                        if (punt) Assert.IsNotNull(Button(ctl, "fair"), "FAIR CATCH is still there");
                        InPicture(runner, m, n + " returner");
                        Shot(n + "_1_before");
                        Tap(ctl, "switch");
                        yield return Wait(0.6f);
                        var man = m.Ctrl;
                        Assert.AreNotSame(m.Returner, man, n + ": SWITCH took a blocker");
                        Assert.AreEqual(ControlMode.Coverage, ctl.Mode, n + ": SWITCH and nothing that doesn't work");
                        InPicture(runner, m, n + " blocker");
                        Shot(n + "_2_switched");
                        _log.AppendLine($"{n}: {m.Returner.Label} -> {man.Label}, mode {ctl.Mode}");
                        while (m.Phase == Phase.Live && m.Ball.Fl != null) yield return null;
                        yield return Wait(0.2f);
                        Shot(n + "_3_caught");
                        _log.AppendLine($"{n}: phase {m.Phase} ctrl {m.Ctrl?.Label} returner {m.Returner?.Label} holder {m.Ball.Holder?.Label} {m.ResultText}");
                        if (m.Phase == Phase.Live && m.Ball.Holder == m.Returner) Assert.AreSame(m.Returner, m.Ctrl, n + ": the ball is his to run");
                        if (punt) punts++; else kickoffs++;
                        continue;
                    }
                    var p = (ControlPresses)press.GetValue(ctl);
                    if (ctl.Mode == ControlMode.Kick) { p.KickGo = true; p.KickPower = 0.85f; p.KickAim = 0; }
                    else if (ctl.Mode == ControlMode.PreSnapOffense && m.PhaseT > 0.8) p.Snap = true;
                    else if (ctl.Mode == ControlMode.Quarterback && liveT > 1.9f) p.Pass1 = true;
                    press.SetValue(ctl, p);
                }
                _log.AppendLine($"punts {punts} kickoffs {kickoffs} in {Time.realtimeSinceStartup - t0:0}s");
                Assert.Greater(punts, 0, "the CPU punted to the human");
                Assert.Greater(kickoffs, 0, "the CPU kicked off to the human");
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays;
                MatchRunner.SeedOverride = 0;
                GameSetup.Started = false;
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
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
