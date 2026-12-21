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
    /// Dec 21 (Chris: nothing showed that the 50 is the first down): in a real quick game, silent, films the line to
    /// gain. 1st and 30 from your own 20 (the yellow line is far out of the pre-snap shot: the "1ST DOWN AT THE 50 · 30
    /// YDS" chip pins to the top), 3rd and 6 from the 44 (line in shot: the chip rides the yellow line, the sideline
    /// sticks), a run play live, and the same pre-snap on defense. Writes Logs/line_to_gain/*.png and report.txt.
    /// </summary>
    public class LineToGainCaptureTests
    {
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/line_to_gain";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(900000)]
        public IEnumerator FilmLineToGain()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            // offense situations: (down, los, first down, play)
            var off = new (int d, double los, double fd, string play)[] { (1, 20, 50, "pass"), (3, 44, 50, "run"), (1, 62, 100, "pass") };
            int offDone = 0, defDone = 0;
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
                bool preShot = true, filming = false; int frame = 0;
                string tag = "";
                while (Time.realtimeSinceStartup - t0 < 700f && (offDone < off.Length || defDone < 1))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last)
                    {
                        if (filming && last == Phase.Live) { filming = false; _log.AppendLine($"{tag}: play over, {m.ResultText}"); }
                        last = m.Phase; wait = 0f; liveT = 0f;
                    }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        if (offDone < off.Length && m.Kick == KickKind.None)
                        {
                            var s = off[offDone];
                            m.SetSituation(s.d, s.los, s.fd, 0);
                            Call(runner, "OnOffensePick", Pick(s.play == "run" ? PlayType.Run : PlayType.Pass));
                            tag = $"o{offDone + 1}_{s.d}and{(s.fd >= 100 ? "goal" : (s.fd - s.los).ToString("0"))}_at{s.los:0}_{s.play}";
                            offDone++; preShot = false;
                        }
                        else { Call(runner, "OnOffensePick", m.CanPunt ? "punt" : m.CanFieldGoal ? "fg" : Pick(PlayType.Pass)); preShot = true; }
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        if (defDone < 1 && m.Kick == KickKind.None)
                        {
                            m.SetSituation(1, 20, 50, 0);
                            tag = "d1_1and30_at20"; defDone++; preShot = false;
                        }
                        else preShot = true;
                        Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }
                    if (!preShot && m.Phase == Phase.PreSnap && m.PhaseT > 0.8 && !hud.MenuOpen)
                    {
                        preShot = true;
                        Shot(tag + "_a_presnap");
                        _log.AppendLine($"{tag}: {m.DownText()} at {m.SpotText()}, first down at {m.FirstDown}, poss {m.Poss}");
                        filming = true; frame = 0;
                        continue;
                    }
                    if (filming && m.Phase == Phase.Live)
                    {
                        double[] at = { 0.8, 1.8, 2.8 };
                        if (frame < at.Length && m.PlayT >= at[frame]) { Shot($"{tag}_{(char)('b' + frame)}_live_{at[frame]:0.0}s"); frame++; }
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
                _log.AppendLine($"{Time.realtimeSinceStartup - t0:0}s");
                Assert.GreaterOrEqual(offDone, 2, "offense line-to-gain situations were filmed");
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
