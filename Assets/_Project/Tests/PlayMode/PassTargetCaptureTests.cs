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
    /// Dec 20, in a real quick game, silent: the pass landing ring. On the human's own throws and on the CPU's throws
    /// against the human defense, films the ball early in the air and just before it comes down, and checks that the
    /// ring is up only while a pass is in the air, sits on the flight's landing spot, closes in as the ball drops, and
    /// stays off with the setting off. On defense, also checks the man you control is still yours after the throw.
    /// Writes Logs/passtarget/*.png and report.txt.
    /// </summary>
    public class PassTargetCaptureTests
    {
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/passtarget";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmPassTarget()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn, oldOn = PassTargetView.On;
            MatchRunner.ReplaysOn = false;
            PassTargetView.On = true;
            int offShots = 0, defShots = 0, onSpot = 0, checks = 0, shrank = 0, earlyLate = 0, offHidden = 0, offChecks = 0, kept = 0, keptAll = 0, preShown = 0;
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
                var ring = Get<PassTargetView>(runner, "_passTarget");
                Assert.IsNotNull(ring, "the ring is built");
                float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
                Phase last = Phase.Final;
                Flight seen = null; bool early = false, late = false; float earlyScale = 0f;
                Player youAtSnap = null;
                int throwsWithSettingOff = 0, flipFrame = -1;
                while (Time.realtimeSinceStartup - t0 < 900f && (offShots < 3 || defShots < 3 || throwsWithSettingOff < 1))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last)
                    {
                        if (last == Phase.Live && youAtSnap != null && seen != null) { keptAll++; if (m.CtrlOf(m.Human) == youAtSnap) kept++; }
                        last = m.Phase; wait = 0f; liveT = 0f; seen = null; early = late = false; youAtSnap = null;
                        if (m.Phase == Phase.Live && m.HumanOnDefense && m.Kick == KickKind.None) youAtSnap = m.CtrlOf(m.Human);
                    }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.Phase == Phase.PreSnap && ring.Visible) preShown++;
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
                        Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }

                    if (PassTargetView.IsPassInAir(m))
                    {
                        var f = m.Ball.Fl;
                        if (seen != f)
                        {
                            seen = f;
                            // after three of each, one throw with the setting off: no ring
                            if (offShots >= 3 && defShots >= 3 && PassTargetView.On) { PassTargetView.On = false; flipFrame = Time.frameCount; }
                        }
                        double u = f.t / f.T;
                        if (!PassTargetView.On)
                        {
                            // the frame the setting flipped on was already drawn with the ring; it goes on the next one
                            if (Time.frameCount > flipFrame) { offChecks++; if (!ring.Visible) offHidden++; }
                            if (u > 0.5 && !late) { late = true; throwsWithSettingOff++; Shot("off_setting"); }
                            continue;
                        }
                        bool def = m.HumanOnDefense;
                        if (def ? defShots >= 3 : offShots >= 3) continue;
                        string tag = def ? $"def{defShots + 1}" : $"off{offShots + 1}";
                        if (!early && u > 0.2)
                        {
                            early = true; earlyScale = ring.Visible ? GetScale(runner) : 0f;
                            Check(m, ring, ref onSpot, ref checks);
                            Shot($"{tag}_a_early");
                        }
                        else if (early && !late && u > 0.8)
                        {
                            late = true;
                            float s = ring.Visible ? GetScale(runner) : 0f;
                            if (s > 0 && s < earlyScale) shrank++;
                            Check(m, ring, ref onSpot, ref checks);
                            _log.AppendLine($"{tag}: ring {earlyScale:0.00} m -> {s:0.00} m, flight {f.T:0.00}s, to ({f.Ex:0.0},{f.Ez:0.0}), you {m.CtrlOf(m.Human)?.Label}");
                            Shot($"{tag}_b_late");
                            earlyLate++;
                            if (def) defShots++; else offShots++;
                        }
                    }

                    var q = (ControlPresses)PField.GetValue(ctl);
                    switch (ctl.Mode)
                    {
                        case ControlMode.Kick: q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0; break;
                        case ControlMode.PreSnapOffense: if (m.PhaseT > 1.4) q.Snap = true; break;
                        case ControlMode.Quarterback: if (liveT > 1.9f) q.Pass1 = true; break;
                    }
                    PField.SetValue(ctl, q);
                }
                _log.AppendLine($"offense throws filmed {offShots}, defense {defShots}; ring on the landing spot {onSpot}/{checks}; closed in {shrank}/{earlyLate}; " +
                                $"setting off hid it {offHidden}/{offChecks}; frames with a ring before the snap {preShown}; kept your defender through the throw {kept}/{keptAll}; {Time.realtimeSinceStartup - t0:0}s");
                Assert.Greater(offShots + defShots, 1, "filmed throws");
                Assert.AreEqual(checks, onSpot, "the ring sits where the ball lands");
                Assert.AreEqual(earlyLate, shrank, "the ring closes in as the ball comes down");
                Assert.AreEqual(offChecks, offHidden, "the setting turns it off");
                Assert.AreEqual(0, preShown, "never before the snap");
                Assert.AreEqual(keptAll, kept, "no auto switch on the throw");
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays;
                PassTargetView.On = oldOn;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false;
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        static float GetScale(MatchRunner runner)
        {
            var t = runner.transform.Find("PassTarget");
            return t != null ? t.localScale.x : 0f;
        }

        void Check(Match m, PassTargetView ring, ref int ok, ref int all)
        {
            all++;
            var f = m.Ball.Fl;
            bool mirror = m.Poss == 1;
            var want = new Vector3((float)(mirror ? -f.Ex : f.Ex) * Presentation.Players.PlayerView.YardsToMeters, 0f, (float)(mirror ? 100 - f.Ez : f.Ez) * Presentation.Players.PlayerView.YardsToMeters);
            var got = ring.Position; got.y = 0f;
            float d = Vector3.Distance(want, got);
            if (ring.Visible && d < 0.3f) ok++;
            else _log.AppendLine($"  ring off the spot: visible {ring.Visible}, {d:0.00} m away");
        }

        static string PassPlay()
        {
            foreach (var p in Playbook.Plays) if (p.Type == PlayType.Pass) return p.Id;
            return Playbook.Plays[0].Id;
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
