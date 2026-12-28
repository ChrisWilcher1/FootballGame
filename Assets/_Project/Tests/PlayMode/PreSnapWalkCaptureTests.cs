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
using UnityEngine.UI;
using Pose = FootballGame.Presentation.Players.Pose;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 27, in a real quick game, silent: three defensive snaps (COVER 3, COVER 1, ZERO BLITZ). The stick walks the
    /// linebacker, a press corner and a down lineman out of his stance: outside, back, then up against the line of
    /// scrimmage, and lets go, at iPhone and iPad size. Checks that the drawn player follows, steps instead of sliding in
    /// a stance, stays on screen and never crosses the line. Writes Logs/presnapwalk/*.png and report.txt.
    /// </summary>
    public class PreSnapWalkCaptureTests
    {
        int _w, _h; string _dev; RenderTexture _rt;
        const string Dir = "Logs/presnapwalk";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmTheWalk()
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
                var c = Object.FindFirstObjectByType<MatchControls>(); if (c != null) c.StickHold = null;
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
            string[] calls = { "zone", "cover1", "blitz" };
            DefRole[] men = { DefRole.LB, DefRole.CBX, DefRole.DL };
            int filmed = 0, walked = 0;
            MatchRunner.Autoplay = false;
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
            MatchRunner.SeedOverride = 13579;
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Frame(); yield return Frame();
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
                yield return Frame();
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
                    string tag = $"w{filmed + 1}_{men[filmed]}";
                    var p = (ControlPresses)PField.GetValue(ctl); p.Select = (int)men[filmed] + 1; PField.SetValue(ctl, p);
                    yield return Frame(); yield return Frame();
                    var me = m.CtrlOf(m.Human); var view = views[m.All.IndexOf(me)];
                    Assert.AreSame(m.D(men[filmed]), me, "took him");
                    double x0 = me.B.X, z0 = me.B.Z, close = 99, top = 0; int legs = 0;
                    Vector3 v0 = view.transform.position; float drawn = 0f, edge = 1f;
                    float outside = me.B.X >= m.Bx ? 1f : -1f;   // away from the ball: no teammate in the way, and the hard side for the camera
                    Shot(tag + "_0_set");
                    var pushes = new[] { new Vector2(outside, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) };
                    for (int k = 0; k < pushes.Length; k++)
                    {
                        ctl.StickHold = pushes[k];
                        double until = m.PhaseT + (k == 2 ? 1.0 : 0.6); bool shot = false;
                        while (m.Phase == Phase.PreSnap && m.PhaseT < until)
                        {
                            yield return Frame();
                            close = System.Math.Min(close, me.B.Z - m.Los); top = System.Math.Max(top, me.B.Speed);
                            drawn = Mathf.Max(drawn, Vector3.Distance(v0, view.transform.position));
                            float vx = Camera.main.WorldToViewportPoint(view.transform.position + Vector3.up * 0.9f).x;
                            edge = Mathf.Min(edge, Mathf.Min(vx, 1f - vx));
                            if (me.B.Speed > 1 && (Pose)Call(runner, "PoseOf", me, 0f, 0) == Pose.Normal) legs++;
                            if (!shot && until - m.PhaseT < (k == 2 ? 0.7 : 0.25)) { shot = true; Shot($"{tag}_{k + 1}_{(k == 0 ? "outside" : k == 1 ? "back" : "up")}"); }
                        }
                    }
                    ctl.StickHold = null;
                    yield return Wait(0.25f);
                    Shot(tag + "_4_let_go");
                    _log.AppendLine($"{tag} ({m.Call.Name}): sim ({x0:0.0},{z0 - m.Los:0.0}) -> ({me.B.X:0.0},{me.B.Z - m.Los:0.0}) from the line, top {top:0.0} yd/s, closest to the line {close:0.00}, moved up to {drawn:0.0} m, nearest the screen edge {edge * 100:0}%, frames on his feet {legs}, still pre-snap {m.Phase == Phase.PreSnap}");
                    Assert.GreaterOrEqual(close, Match.WalkLine - 1e-6, "never past the line");
                    Assert.Greater(legs, 5, "he steps, he doesn't slide in his stance");
                    Assert.Greater(edge, 0.02f, dev + ": he stays on screen");
                    if (drawn > 1f) walked++;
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
            _log.AppendLine($"filmed {filmed}, walked {walked}, defensive snaps {defSnaps}");
            Assert.AreEqual(calls.Length, filmed, "filmed all three");
            Assert.AreEqual(filmed, walked, "the drawn player moved");
            Unrig();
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
