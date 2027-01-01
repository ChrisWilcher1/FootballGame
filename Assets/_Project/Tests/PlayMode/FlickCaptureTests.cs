using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Game.Controls;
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
    /// Dec 28, in a real quick game, silent, at iPhone and iPad size: TACKLE with Settings > Defense flicks on (open, then blocked,
    /// when STRIP turns into SHED), the old buttons with it off, and the settings page. Checks that the words stay on the screen
    /// and off the other buttons, that STRIP and DIVE only show with it off, and that a sideways flick while blocked tries a SHED.
    /// Writes Logs/flicks/*.png and report.txt. It never saves the setting.
    /// </summary>
    public class FlickCaptureTests
    {
        int _w, _h; string _dev; RenderTexture _rt;
        const string Dir = "Logs/flicks";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder(); int _wrong;

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmTheFlickButton()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            ControlSettings.EnsureLoaded();
            bool oldFlicks = ControlSettings.DefenseFlicks;
            MatchRunner.ReplaysOn = false;
            try
            {
                yield return Device("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393));
                yield return Device("ipad", 1180, 820, new Rect(0, 20f / 820, 1, 1 - 20f / 820));
                Assert.AreEqual(0, _wrong, _log.ToString());
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays;
                ControlSettings.DefenseFlicks = oldFlicks;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false;
                SafeFrame.Override = null; MatchControls.ScreenOverride = null;
                Unrig();
                if (_rt != null) { _rt.Release(); _rt = null; }
                ResumeStore.Clear();
            }
        }

        /// <summary>Notes the line at once, because a failed test may never reach its end.</summary>
        void Note(string line) { _log.AppendLine(line); File.WriteAllText(Dir + "/report.txt", _log.ToString()); }

        /// <summary>A failed check is counted and the film goes on, so one run shows everything that is wrong.</summary>
        void Check(bool ok, string what) { if (ok) return; _wrong++; Note("WRONG: " + what); }

        IEnumerator Device(string dev, int w, int h, Rect safe)
        {
            ControlSettings.DefenseFlicks = true;
            Time.timeScale = 1f;   // the last one ended on the pause menu
            _dev = dev; _w = w; _h = h;
            SafeFrame.Override = safe;
            MatchControls.ScreenOverride = new Vector2(w, h);
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(w, h, 24);
            ResumeStore.Clear();
            MatchRunner.Autoplay = false;
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
            MatchRunner.SeedOverride = 24681;
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Frame(); yield return Frame();
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            var ctl = Get<MatchControls>(runner, "_ctl");
            bool open = false, blocked = false, tried = false, off = false, page = false;
            float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
            Phase last = Phase.Final;
            while (Time.realtimeSinceStartup - t0 < 500f && !(open && blocked && tried && off && page))
            {
                yield return Frame();
                var m = Get<Match>(runner, "_m");
                if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; }
                if (m.Phase == Phase.Final) break;
                wait += Time.unscaledDeltaTime;
                if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                if (m.NeedOffenseCall || m.NeedDefenseCall)
                {
                    var hud = Get<MatchHud>(runner, "_hud");
                    if (!hud.MenuOpen || wait < 0.5f) continue;
                    if (m.NeedOffenseCall) Call(runner, "OnOffensePick", m.CanPunt ? "punt" : Playbook.Plays[0].Id);
                    else { Call(runner, "CallDefense", "zone"); typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu(); }
                    continue;
                }

                var me = m.Ctrl;
                bool mine = m.Phase == Phase.Live && m.HumanOnDefense && ctl.Mode == ControlMode.Defense && liveT > 0.15f;
                var q = (ControlPresses)PField.GetValue(ctl);
                if (mine && !open && !ctl.Blocked) { open = true; Shot("1_open"); Words(ctl, false); }
                if (mine && !blocked && ctl.Blocked && Match.IsBlocked(me)) { blocked = true; yield return Frame(); Shot("2_blocked"); if (ctl.Blocked) Words(ctl, true); }
                if (mine && blocked && !tried && m.Phase == Phase.Live && Match.IsBlocked(me) && me.ShedTries == 0)
                {
                    q.Flick = q.Strip = true; q.FlickDir = 1; PField.SetValue(ctl, q);
                    yield return Wait(0.1f);
                    tried = me.ShedTries > 0 || !Match.IsBlocked(me);
                    Note($"{dev}: flicked while blocked, {(Match.IsBlocked(me) ? "he held on" : "off the block")}");
                    continue;
                }
                if (mine && tried && !off)
                {
                    ControlSettings.DefenseFlicks = false;
                    yield return Frame(); yield return Frame();
                    Shot("3_off"); off = true;
                    if (ctl.Mode == ControlMode.Defense) Check(Shows(ctl, "strip") && Shows(ctl, "dive"), dev + ": off, the old buttons are back");
                    Check(!Word(ctl, 0).gameObject.activeSelf, dev + ": off, no words");
                    ControlSettings.DefenseFlicks = true;
                    Call(runner, "Pause"); yield return Wait(0.2f);
                    Call(runner, "ShowSettingsMenu"); yield return Wait(0.4f);
                    Shot("4_settings"); page = true;
                    continue;
                }

                switch (ctl.Mode)
                {
                    case ControlMode.Kick: q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0; break;
                    case ControlMode.PreSnapOffense: if (m.PhaseT > 1.0) q.Snap = true; break;
                    case ControlMode.PreSnapDefense: if (me != m.Def[(int)DefRole.DL]) q.Select = (int)DefRole.DL + 1; break;
                    case ControlMode.Quarterback: if (liveT > 1.9f) q.Pass1 = true; break;
                    case ControlMode.Receiver: q.Catch = 1; break;
                }
                PField.SetValue(ctl, q);
            }
            Note($"{dev}: open {open}, blocked {blocked}, tried {tried}, off {off}, settings {page}");
            Check(open && blocked && tried && off && page, dev + ": saw every step");
            Unrig();
        }

        static RectTransform Word(MatchControls ctl, int i) => ((RectTransform[])typeof(MatchControls).GetField("_flickWord", NP).GetValue(ctl))[i];

        /// <summary>Whether a thumb button is on the screen, by its key.</summary>
        static bool Shows(MatchControls ctl, string key)
        {
            var b = ((IDictionary)typeof(MatchControls).GetField("_btn", NP).GetValue(ctl))[key];
            var t = b.GetType(); const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            return (bool)(t.GetField("Visible", any)?.GetValue(b) ?? t.GetProperty("Visible", any).GetValue(b));
        }

        /// <summary>The four words are right, inside the safe part of the screen, and off every button.</summary>
        void Words(MatchControls ctl, bool shed)
        {
            Canvas.ForceUpdateCanvases();
            Check(!Shows(ctl, "strip") && !Shows(ctl, "dive"), _dev + ": on, no STRIP or DIVE button");
            var s = SafeFrame.Normalized(); var others = new System.Collections.Generic.List<Rect>(); ctl.VisibleButtonRects(others);
            string side = shed ? "SHED" : "STRIP";
            for (int i = 0; i < 4; i++)
            {
                var rt = Word(ctl, i); var text = rt.GetComponentInChildren<Text>();
                Check(text.text == (i == 0 ? "HIT" : i == 1 ? "DIVE" : side), $"{_dev}: word {i} says {text.text}");
                var box = Px(rt); float pw = Mathf.Min(box.width, box.width * text.preferredWidth / Mathf.Max(1f, text.rectTransform.rect.width)), ph = box.height * 0.6f;
                var r = new Rect(box.center.x - pw / 2, box.center.y - ph / 2, pw, ph);   // the letters, not the box they sit in
                Note($"{_dev}: {text.text} at {r}");
                Check(r.yMin >= 0 && r.xMin >= s.xMin * _w - 1 && r.xMax <= s.xMax * _w + 1, $"{_dev}: {text.text} is off the safe screen");
                foreach (var o in others)
                {
                    // the buttons are round: from the nearest letter to the button's middle, against its radius (the rect is a tenth bigger)
                    var near = new Vector2(Mathf.Clamp(o.center.x, r.xMin, r.xMax), Mathf.Clamp(o.center.y, r.yMin, r.yMax));
                    float gap = (near - o.center).magnitude - o.width / 2.2f;
                    Note($"{_dev}:   {gap:0} px from the button at {o.center}");
                    Check(gap > 0, $"{_dev}: {text.text} runs into the button at {o.center}");
                }
            }
        }

        static Rect Px(RectTransform rt)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(Camera.main, c[0]), b = RectTransformUtility.WorldToScreenPoint(Camera.main, c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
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
            if (cam == null) { Note("no camera for " + name); return; }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_w, _h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes($"{Dir}/{_dev}_{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
            Note(_dev + "_" + name);
        }
    }
}
