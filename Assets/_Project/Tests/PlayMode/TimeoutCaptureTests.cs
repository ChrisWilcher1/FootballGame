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
    /// Dec 28, in a real quick game, silent: the TIMEOUT button at the whistle, over the playbook and before the snap, at
    /// iPhone and iPad size. On the iPhone it is pressed over the playbook, on the iPad at the line of scrimmage. Checks
    /// that the clock stands still until the snap, that the scorebug light goes out, that the button is on the screen and
    /// clear of the pause button, the playbook's header and the thumb buttons, and that the pause menu hides it.
    /// Writes Logs/timeouts/*.png and report.txt.
    /// </summary>
    public class TimeoutCaptureTests
    {
        int _w, _h; string _dev; RenderTexture _rt;
        const string Dir = "Logs/timeouts";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmTheTimeout()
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

        IEnumerator Device(string dev, int w, int h, Rect safe)
        {
            _dev = dev; _w = w; _h = h;
            SafeFrame.Override = safe;
            MatchControls.ScreenOverride = new Vector2(w, h);
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(w, h, 24);
            ResumeStore.Clear();
            MatchRunner.Autoplay = false;
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
            MatchRunner.SeedOverride = 13579;
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Frame(); yield return Frame();
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            var hud = Get<MatchHud>(runner, "_hud");
            var ctl = Get<MatchControls>(runner, "_ctl");
            var pressIn = dev == "iphone" ? Phase.PlayCall : Phase.PreSnap;
            float pressedAt = 0f;
            bool dead = false, book = false, line = false, pressed = false, snapped = false, paused = false, lineOut = false; double clock = 0;
            float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
            Phase last = Phase.Final;
            while (Time.realtimeSinceStartup - t0 < 500f && !(snapped && lineOut && dead && book && paused))
            {
                yield return Frame();
                var m = Get<Match>(runner, "_m");
                if (pressed && !snapped)
                {
                    Assert.AreEqual(clock, m.Clock, 1e-9, $"{dev}: the clock stands still in {m.Phase}");
                    if (m.Phase == Phase.PreSnap && Time.unscaledTime > pressedAt + 1.7f && !lineOut)   // CLOCK STOPPED (1.4 s) has gone
                    {
                        lineOut = true; Shot("5_line_light_out");
                        Assert.IsFalse(hud.TimeoutButtonShowing, "used: no button");
                    }
                    if (m.Phase == Phase.Live) { snapped = true; _log.AppendLine($"{dev}: stopped at {clock:0.00} until the snap"); }
                }
                if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; }
                if (m.Phase == Phase.Final) break;
                if (m.Phase == Phase.Live) { liveT += Time.deltaTime; Assert.IsFalse(hud.TimeoutButtonShowing, "never during a play"); }
                wait += Time.unscaledDeltaTime;

                if (!dead && m.Phase == Phase.Dead && m.PhaseT > 0.7 && hud.TimeoutButtonShowing) { dead = true; Clear(hud, ctl); Shot("1_whistle"); }
                if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                if (m.NeedOffenseCall || m.NeedDefenseCall)
                {
                    if (!hud.MenuOpen || wait < 0.5f) continue;
                    if (hud.TimeoutButtonShowing)
                    {
                        if (!book) { book = true; Clear(hud, ctl); Shot("2_playbook"); }
                        if (!pressed && pressIn == Phase.PlayCall && line && paused)   // after the shots that need it unused
                        {
                            clock = m.Clock; pressed = Press(hud); pressedAt = Time.unscaledTime;
                            yield return Wait(0.3f);
                            Assert.IsFalse(Btn(hud).GetComponent<Button>().interactable, "says CLOCK STOPPED, can't be pressed again");
                            Shot("3_playbook_pressed");
                            Assert.AreEqual(0, m.TimeoutsLeft(m.Human), "spent"); Assert.AreEqual(1, m.TimeoutsLeft(1 - m.Human), "only his");
                        }
                    }
                    if (m.NeedOffenseCall) Call(runner, "OnOffensePick", m.CanPunt ? "punt" : RunPlay());
                    else { Call(runner, "CallDefense", "zone"); typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu(); }
                    continue;
                }
                if (m.Phase == Phase.PreSnap && m.PhaseT > 0.7 && hud.TimeoutButtonShowing)
                {
                    if (!line) { line = true; Clear(hud, ctl); Shot("4_line_" + (m.HumanOnOffense ? "offense" : "defense")); }
                    if (!paused)
                    {
                        paused = true;
                        Call(runner, "Pause"); yield return Wait(0.2f);
                        Assert.IsTrue(hud.MenuOpen, "paused"); Assert.IsFalse(hud.TimeoutButtonShowing, "not over the pause menu");
                        typeof(MatchRunner).GetField("_paused", NP).SetValue(runner, false); Time.timeScale = 1f; hud.HideMenu();
                        yield return Frame();
                    }
                    if (!pressed && pressIn == Phase.PreSnap && m.HumanOnDefense && hud.TimeoutButtonShowing)
                    {
                        Assert.AreEqual(-1, (int)Call(runner, "DefenderAt", ScreenRect(hud).center, 4000f), "a tap on it takes no defender");
                        clock = m.Clock; pressed = Press(hud); pressedAt = Time.unscaledTime;
                        yield return Wait(0.3f);
                        Shot("3_line_pressed");
                        Assert.AreEqual(0, m.TimeoutsLeft(m.Human), "spent");
                        continue;
                    }
                }

                var q = (ControlPresses)PField.GetValue(ctl);
                switch (ctl.Mode)
                {
                    case ControlMode.Kick: q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0; break;
                    case ControlMode.PreSnapOffense: if (m.PhaseT > 1.4 && (!pressed || lineOut)) q.Snap = true; break;
                    case ControlMode.Quarterback: if (liveT > 1.9f) q.Pass1 = true; break;
                    case ControlMode.Receiver: q.Catch = 1; break;
                }
                PField.SetValue(ctl, q);
            }
            _log.AppendLine($"{dev}: whistle {dead}, playbook {book}, line {line}, pressed {pressed}, light out {lineOut}, snapped {snapped}, pause {paused}");
            Assert.IsTrue(dead && book && line && pressed && lineOut && snapped && paused, dev + ": saw every step");
            Unrig();
        }

        /// <summary>A real click on the button.</summary>
        static bool Press(MatchHud hud)
        {
            Btn(hud).GetComponent<Button>().onClick.Invoke();
            return true;
        }

        static RectTransform Btn(MatchHud hud) => (RectTransform)typeof(MatchHud).GetField("_timeoutBtn", NP).GetValue(hud);

        Rect ScreenRect(MatchHud hud) => Px(Btn(hud));

        static Rect Px(RectTransform rt)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(Camera.main, c[0]), b = RectTransformUtility.WorldToScreenPoint(Camera.main, c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        /// <summary>Where the words themselves are; their box can be much wider.</summary>
        static Rect Words(Text t)
        {
            var r = Px(t.rectTransform);
            float w = Mathf.Min(r.width, t.preferredWidth * r.width / t.rectTransform.rect.width);
            float x = t.alignment == TextAnchor.MiddleRight ? r.xMax - w : t.alignment == TextAnchor.MiddleCenter ? r.center.x - w / 2 : r.xMin;
            return new Rect(x, r.y, w, r.height);
        }

        /// <summary>The button is on the safe part of the screen and covers nothing else he can press or needs to read.</summary>
        void Clear(MatchHud hud, MatchControls ctl)
        {
            Canvas.ForceUpdateCanvases();
            var r = ScreenRect(hud);
            var s = SafeFrame.Normalized();
            _log.AppendLine($"{_dev}: button {r} of {_w}x{_h}");
            Assert.GreaterOrEqual(r.xMin, s.xMin * _w - 1); Assert.LessOrEqual(r.yMax, s.yMax * _h + 1);
            Assert.IsFalse(r.Overlaps(Px((RectTransform)typeof(MatchHud).GetField("_pauseBtn", NP).GetValue(hud))), "clear of pause");
            if (hud.MenuOpen)
            {
                var page = ((FootballGame.Game.Menu.MenuPages)typeof(MatchHud).GetField("_menus", NP).GetValue(hud)).Page;
                foreach (var b in page.Root.GetComponentsInChildren<Button>()) Assert.IsFalse(r.Overlaps(Px((RectTransform)b.transform)), "clear of the playbook's " + b.name);
                foreach (var t in page.Root.GetComponentsInChildren<Text>()) Assert.IsFalse(r.Overlaps(Words(t)), "clear of the playbook's words: " + t.text);
            }
            var others = new System.Collections.Generic.List<Rect>(); ctl.VisibleButtonRects(others);
            foreach (var o in others) Assert.IsFalse(r.Overlaps(o), "clear of the thumb buttons");
        }

        static string RunPlay()
        {
            foreach (var p in Playbook.Plays) if (p.Type == PlayType.Run) return p.Id;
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
