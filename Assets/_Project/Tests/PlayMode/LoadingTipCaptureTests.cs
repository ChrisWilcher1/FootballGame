using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Game.Controls;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 28 (Chris: coach tips on the loading screen, not in the middle of the game), silent: starts a quick game the
    /// way PLAY does and films the loading screen and the flyover at iPhone and iPad size, then plays snaps on both sides
    /// of the ball with every tip fresh, and checks each frame that no tip or button instruction comes up. A practice
    /// drill still shows its tips. Writes Logs/loadingtip/*.png and report.txt.
    /// </summary>
    public class LoadingTipCaptureTests
    {
        int _w, _h; string _dev; RenderTexture _rt;
        const string Dir = "Logs/loadingtip";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator TipOnTheWayInNoneInTheGame()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn, oldTips = Tips.On;
            MatchRunner.ReplaysOn = false;
            try
            {
                yield return Way("ipad", 1180, 820, new Rect(0, 20f / 820, 1, 1 - 20f / 820), -1);
                yield return Way("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), -1);
                yield return Play();
                yield return Way("practice", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), (int)DrillKind.Pass);
                yield return Practice();
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays; Tips.On = oldTips;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Practice = -1;
                SafeFrame.Override = null; MatchControls.ScreenOverride = null;
                Unrig();
                if (_rt != null) { _rt.Release(); _rt = null; }
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        /// <summary>From PLAY to the kickoff: the cover with a tip, the tip over the flyover, then nothing left behind.</summary>
        IEnumerator Way(string dev, int w, int h, Rect safe, int drill)
        {
            _dev = dev; _w = w; _h = h;
            SafeFrame.Override = safe;
            MatchControls.ScreenOverride = new Vector2(w, h);
            Unrig();
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(w, h, 24);
            ResumeStore.Clear();
            Tips.On = true; Tips.Reset(); PlayerPrefs.DeleteKey("hint.turbo");
            MatchRunner.Autoplay = false;
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = drill; GameSetup.Tutorial = -1;
            MatchRunner.SeedOverride = 13579;
            var before = Object.FindFirstObjectByType<MatchRunner>();
            float t0 = Time.realtimeSinceStartup;
            LoadingScreen.Load("Match");
            string tip = LoadingScreen.Tip;
            if (drill < 0) Assert.IsFalse(string.IsNullOrEmpty(tip), dev + ": a tip on the loading screen");
            else Assert.IsNull(tip, dev + ": a drill coaches on the field");
            Assert.IsTrue(LoadingScreen.Covering);
            MatchRunner runner = null;
            for (int i = 0; i < 60 && (runner == null || runner == before); i++) { yield return null; runner = Object.FindFirstObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner);
            Shot("1_loading");
            int frames = 0;
            while (LoadingScreen.Covering && frames < 60) { yield return Frame(); frames++; }
            Assert.IsFalse(LoadingScreen.Covering, dev + ": the cover comes off by itself");
            _log.AppendLine($"{dev}: '{tip}' uncovered {Time.realtimeSinceStartup - t0:0.00}s after PLAY, {frames} frames after the match was built");
            yield return Wait(1.2f);
            if (drill < 0) Assert.AreEqual(tip, LoadingScreen.Tip, dev + ": still readable over the flyover");
            Shot("2_flyover");
            float f0 = Time.realtimeSinceStartup;
            while (Get<float>(runner, "_flyT") > 0f && Time.realtimeSinceStartup - f0 < 20f) yield return Frame();
            yield return Wait(0.6f);
            Assert.IsNull(Object.FindFirstObjectByType<LoadingScreen>(), dev + ": gone before the first play");
            Shot("3_first_play");
        }

        /// <summary>Two snaps on each side of the ball: every frame, no tip, no TURBO message and no line that says what to press.</summary>
        IEnumerator Play()
        {
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            var hud = Get<MatchHud>(runner, "_hud");
            var ctl = Get<MatchControls>(runner, "_ctl");
            var hint = Get<Text>(hud, "_hint"); var toast = Get<Text>(hud, "_toast");
            var hints = new HashSet<string>(); var modes = new HashSet<ControlMode>();
            int off = 0, def = 0; float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f; Phase last = Phase.Final;
            while (Time.realtimeSinceStartup - t0 < 500f && (off < 2 || def < 2))
            {
                yield return Frame();
                var m = Get<Match>(runner, "_m");
                Assert.IsFalse(hud.TipShowing, "a coach tip came up in " + ctl.Mode);
                foreach (var word in new[] { "TAP", "PULL BACK", "HOLD ", "STICK" }) StringAssert.DoesNotContain(word, hint.text ?? "", "instructions in " + ctl.Mode);
                StringAssert.DoesNotContain("TURBO:", toast.text ?? "");
                if (hints.Add(hint.text ?? "")) _log.AppendLine($"hint line in {ctl.Mode}: '{hint.text}'");
                bool scrimmage = m.Kick == KickKind.None;
                if (modes.Add(ctl.Mode)) Shot("game_" + ctl.Mode);
                if (m.Phase != last)
                {
                    if (last == Phase.PreSnap && m.Phase == Phase.Live && scrimmage) { if (m.HumanOnOffense) off++; else def++; }
                    last = m.Phase; wait = 0f; liveT = 0f;
                }
                if (m.Phase == Phase.Final) break;
                if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                if (m.NeedOffenseCall || m.NeedDefenseCall)
                {
                    if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                    if (m.NeedOffenseCall) { Call(runner, "OnOffensePick", m.CanPunt ? "punt" : PassPlay()); continue; }
                    Call(runner, "CallDefense", "zone");
                    typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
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
            yield return Wait(1f);
            _log.AppendLine($"snaps on offense {off}, on defense {def}; modes seen: {string.Join(", ", modes)}");
            Assert.GreaterOrEqual(off, 2); Assert.GreaterOrEqual(def, 2);
            CollectionAssert.Contains(modes, ControlMode.PreSnapOffense); CollectionAssert.Contains(modes, ControlMode.PreSnapDefense);
        }

        /// <summary>Practice is where the pop-ups live now.</summary>
        IEnumerator Practice()
        {
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            var hud = Get<MatchHud>(runner, "_hud");
            float t0 = Time.realtimeSinceStartup; bool seen = false;
            while (!seen && Time.realtimeSinceStartup - t0 < 30f)
            {
                yield return Frame();
                seen = hud.TipShowing;
                var m = Get<Match>(runner, "_m");
                if (!seen && m.NeedOffenseCall && hud.MenuOpen) Call(runner, "OnOffensePick", PassPlay());
            }
            Shot("4_tip");
            Assert.IsTrue(seen, "a practice drill still teaches");
        }

        static string PassPlay()
        {
            foreach (var p in Playbook.Plays) if (p.Type == PlayType.Pass) return p.Id;
            return Playbook.Plays[0].Id;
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
