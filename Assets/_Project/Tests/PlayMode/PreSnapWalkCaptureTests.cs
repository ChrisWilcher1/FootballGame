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
using Pose = FootballGame.Presentation.Players.Pose;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 27, in a real quick game, silent: three defensive snaps (COVER 3, COVER 1, ZERO BLITZ). The stick walks the
    /// linebacker, a press corner and a down lineman out of his stance: sideways, back, then up against the line of
    /// scrimmage, and lets go. Checks that the drawn player follows, steps instead of sliding in a stance, and never
    /// crosses the line. Writes Logs/presnapwalk/*.png and report.txt.
    /// </summary>
    public class PreSnapWalkCaptureTests
    {
        // the shot is taken at the game view's own size: tags and buttons are laid out in its pixels (a fixed 1280x720
        // shot drew them off to the left, away from the players)
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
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
            string[] calls = { "zone", "cover1", "blitz" };
            DefRole[] men = { DefRole.LB, DefRole.CBX, DefRole.DL };
            int filmed = 0, walked = 0;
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
                        string tag = $"w{filmed + 1}_{men[filmed]}";
                        var p = (ControlPresses)PField.GetValue(ctl); p.Select = (int)men[filmed] + 1; PField.SetValue(ctl, p);
                        yield return null; yield return null;
                        var me = m.CtrlOf(m.Human); var view = views[m.All.IndexOf(me)];
                        Assert.AreSame(m.D(men[filmed]), me, "took him");
                        double x0 = me.B.X, z0 = me.B.Z, close = 99, top = 0; int legs = 0;
                        Vector3 v0 = view.transform.position;
                        Shot(tag + "_0_set");
                        var pushes = new[] { new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) };
                        for (int k = 0; k < pushes.Length; k++)
                        {
                            ctl.StickHold = pushes[k];
                            double until = m.PhaseT + (k == 2 ? 1.0 : 0.6); bool shot = false;
                            while (m.Phase == Phase.PreSnap && m.PhaseT < until)
                            {
                                yield return null;
                                close = System.Math.Min(close, me.B.Z - m.Los); top = System.Math.Max(top, me.B.Speed);
                                if (me.B.Speed > 1 && (Pose)Call(runner, "PoseOf", me, 0f, 0) == Pose.Normal) legs++;
                                if (!shot && until - m.PhaseT < (k == 2 ? 0.7 : 0.25)) { shot = true; Shot($"{tag}_{k + 1}_{(k == 0 ? "left" : k == 1 ? "back" : "up")}"); }
                            }
                        }
                        ctl.StickHold = null;
                        yield return Wait(0.25f);
                        Shot(tag + "_4_let_go");
                        float drawn = Vector3.Distance(v0, view.transform.position);
                        _log.AppendLine($"{tag} ({m.Call.Name}): sim ({x0:0.0},{z0 - m.Los:0.0}) -> ({me.B.X:0.0},{me.B.Z - m.Los:0.0}) from the line, top {top:0.0} yd/s, closest to the line {close:0.00}, drawn moved {drawn:0.0} m, frames on his feet {legs}, still pre-snap {m.Phase == Phase.PreSnap}");
                        Assert.GreaterOrEqual(close, Match.WalkLine - 1e-6, "never past the line");
                        Assert.Greater(legs, 5, "he steps, he doesn't slide in his stance");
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
            }
            finally
            {
                Time.timeScale = 1f;
                var c = Object.FindFirstObjectByType<MatchControls>(); if (c != null) c.StickHold = null;
                AudioListener.volume = oldVolume;
                MatchRunner.ReplaysOn = oldReplays;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false;
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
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
