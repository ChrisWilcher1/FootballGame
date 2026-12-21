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
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 21 (Chris: nothing showed that the 50 is the first down): in a real quick game, silent, films the line to
    /// gain. 1st and 38 from your own 12 (line far away: the chip rides it or pins to the top with the yards to go),
    /// 3rd and 6 from the 44 and 2nd and 20 from the 30 on run plays (the chip must step out from under the touch
    /// buttons), and 1st and goal (no line, no chip). Writes Logs/line_to_gain/*.png and report.txt.
    /// </summary>
    public class LineToGainCaptureTests
    {
        int _w, _h; string _dev; RenderTexture _rt;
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
            try
            {
                yield return Device("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393));
                yield return Device("ipad", 1180, 820, new Rect(0, 20f / 820, 1, 1 - 20f / 820));
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false;
                SafeFrame.Override = null; MatchControls.ScreenOverride = null;
                Unrig();
                if (_rt != null) { _rt.Release(); _rt = null; }
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        static string Pick(PlayType t)
        {
            foreach (var p in Playbook.Plays) if (p.Type == t) return p.Id;
            return Playbook.Plays[0].Id;
        }

        IEnumerator Device(string dev, int w, int h, Rect safe)
        {
            _dev = dev; _w = w; _h = h;
            SafeFrame.Override = safe;
            MatchControls.ScreenOverride = new Vector2(w, h);
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(w, h, 24);
            ResumeStore.Clear();
            // offense situations: (down, los, first down, play)
            var off = new (int d, double los, double fd, string play)[] { (1, 12, 50, "pass"), (3, 44, 50, "run"), (2, 30, 50, "run"), (1, 62, 100, "pass") };
            int offDone = 0;
                MatchRunner.Autoplay = false;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
                MatchRunner.SeedOverride = 24680;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Frame(); yield return Frame();
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                var hud = Get<MatchHud>(runner, "_hud");
                var ctl = Get<MatchControls>(runner, "_ctl");
                float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
                Phase last = Phase.Final;
                bool preShot = true, filming = false; int frame = 0;
                string tag = "";
                while (Time.realtimeSinceStartup - t0 < 300f && (offDone < off.Length || filming || !preShot))
                {
                    yield return Frame();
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
                        preShot = true;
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
            _log.AppendLine($"{dev}: {Time.realtimeSinceStartup - t0:0}s");
            Assert.GreaterOrEqual(offDone, 4, dev + ": all line-to-gain situations were filmed");
            Unrig();
        }

        void Rig()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (cam.targetTexture != _rt) cam.targetTexture = _rt;
            float k = Mathf.Min(_w / 1920f, _h / 1080f);
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                if (c.renderMode == RenderMode.ScreenSpaceOverlay || c.worldCamera != cam)
                {
                    if (c.renderMode == RenderMode.WorldSpace) continue;
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam;
                    c.planeDistance = cam.nearClipPlane + 0.1f + 0.001f * (1000 - c.sortingOrder);
                }
                var sc = c.GetComponent<CanvasScaler>();
                if (sc != null && sc.enabled) sc.enabled = false;
                c.scaleFactor = sc != null ? k : 1f;
            }
        }

        static void Unrig()
        {
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.targetTexture = null;
        }

        static void Unrig()
        {
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.targetTexture = null;
        }

        IEnumerator Frame() { Rig(); yield return null; Rig(); }

        IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { Rig(); yield return null; t += Time.unscaledDeltaTime; }
            Rig();
        }

        void Shot(string name)
        {
            Rig();
            var cam = Camera.main;
            if (cam == null) { _log.AppendLine("no camera for " + name); return; }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_w, _h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes($"{Dir}/{_dev}_{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
            _log.AppendLine(_dev + "_" + name);
        }
    }
}
