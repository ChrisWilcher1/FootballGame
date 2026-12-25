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
                MatchRunner.SeedOverride = 24680;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null; yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                var hud = Get<MatchHud>(runner, "_hud");
                var ctl = Get<MatchControls>(runner, "_ctl");
                var press = typeof(MatchControls).GetField("_p", NP);
                int punts = 0, kickoffs = 0;
                float t0 = Time.realtimeSinceStartup, wait = 0f;
                Phase last = Phase.Final;
                bool done = false;
                while (Time.realtimeSinceStartup - t0 < 900f && (punts < 1 || kickoffs < 1))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last) { last = m.Phase; wait = 0f; done = false; }
                    if (m.Phase == Phase.Final) break;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall || m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        if (m.NeedOffenseCall) Call(runner, "OnOffensePick", m.CanPunt ? "punt" : "dive");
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
                        yield return Wait(0.4f);
                        Assert.AreSame(m.Returner, m.Ctrl, n + ": he starts as the returner");
                        if (punt) Assert.IsNotNull(Button(ctl, "fair"), "FAIR CATCH is still there");
                        Shot(n + "_1_before");
                        Tap(ctl, "switch");
                        yield return Wait(0.15f);
                        var man = m.Ctrl;
                        Assert.AreNotSame(m.Returner, man, n + ": SWITCH took a blocker");
                        Assert.AreEqual(ControlMode.Coverage, ctl.Mode, n + ": SWITCH and nothing that doesn't work");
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
