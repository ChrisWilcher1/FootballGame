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

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 18, in a real quick game, silent: films the KICK pull-back hint ~3 s into the first human kick (nothing
    /// touched), defensive DIVE layouts at the carrier (a run of shots from the press until he is up again), carrier
    /// dives on the "dive" run, and long runs (a shot 25 yards past the line, carrier speed logged every 10 yards so
    /// the late-run fatigue shows). Writes Logs/dec18dive/*.png and report.txt.
    /// </summary>
    public class Dec18DiveCaptureTests
    {
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/dec18dive";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmDivesKickHintAndBreakaways()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            int defDives = 0, defDown = 0, carrierDives = 0, longRuns = 0; bool hintDone = false, hintShown = false;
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
                float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f, kickT = 0f;
                Phase last = Phase.Final;
                bool divedThisPlay = false, longShot = false; int speedMark = 0; double los = 0;
                int offPlays = 0;
                while (Time.realtimeSinceStartup - t0 < 900f && (defDives < 3 || carrierDives < 2 || !hintDone))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last)
                    {
                        if (m.Phase == Phase.Live) { los = m.Los; divedThisPlay = false; longShot = false; speedMark = 0; }
                        last = m.Phase; wait = 0f; liveT = 0f; kickT = 0f;
                    }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        // run the "dive" (straight-ahead run) so the carrier dive and long runs come up
                        Call(runner, "OnOffensePick", m.CanPunt && m.Down == 4 ? "punt" : (offPlays++ % 2 == 0 ? "dive" : PassPlay()));
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        Call(runner, "CallDefense", "zone");
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }

                    var q = (ControlPresses)PField.GetValue(ctl);
                    var holder = m.Ball.Holder;

                    // the long-run log: carrier speed every 10 yards past the line
                    if (m.Phase == Phase.Live && holder != null && m.Kick == KickKind.None)
                    {
                        double past = System.Math.Abs(holder.B.Z - los);
                        if (past >= 10 * (speedMark + 1))
                        {
                            speedMark++;
                            double sp = System.Math.Sqrt(holder.B.Vx * holder.B.Vx + holder.B.Vz * holder.B.Vz);
                            double near = 99; Player who = null;
                            foreach (var p in m.All)
                                if (p.Offense != holder.Offense && !p.B.Down)
                                {
                                    double d = System.Math.Sqrt((p.B.X - holder.B.X) * (p.B.X - holder.B.X) + (p.B.Z - holder.B.Z) * (p.B.Z - holder.B.Z));
                                    if (d < near) { near = d; who = p; }
                                }
                            double wsp = who == null ? 0 : System.Math.Sqrt(who.B.Vx * who.B.Vx + who.B.Vz * who.B.Vz);
                            _log.AppendLine($"run {holder.Label} {past:0} yd past the line: {sp:0.0} yd/s (carried {holder.B.CarryDist:0} yd); nearest chaser {who?.Label} {near:0.0} yd away at {wsp:0.0} yd/s");
                        }
                        if (!longShot && past >= 25 && longRuns < 3) { longShot = true; longRuns++; Shot($"long{longRuns}_25yd"); }
                    }

                    if (ctl.Mode == ControlMode.Kick)
                    {
                        if (!hintDone)
                        {
                            // nothing touched: about 3 s in, the pull-back hint should be up
                            kickT += Time.unscaledDeltaTime;
                            if (kickT < 3.1f) { PField.SetValue(ctl, q); continue; }
                            hintShown = ctl.KickHintShowing; hintDone = true;
                            _log.AppendLine($"kick hint at {kickT:0.0}s ({m.Kick}): showing {hintShown}");
                            Shot("kick_hint_3s");
                            yield return Wait(0.5f);
                            Shot("kick_hint_3_5s");
                        }
                        q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0;
                    }
                    else if (m.Phase == Phase.Live && m.Kick == KickKind.None && holder != null && m.HumanOnDefense && !divedThisPlay && defDives < 3 && liveT > 0.6f)
                    {
                        // a defender closing on the carrier from 2.5-4.5 yd: take him and lay out
                        Player best = null; double bd = 99; int role = -1;
                        for (int r = 0; r < 7; r++)
                        {
                            var d = m.D((DefRole)r);
                            if (d == null || d.B.Down || d.Eng != null) continue;
                            double dist = System.Math.Sqrt((d.B.X - holder.B.X) * (d.B.X - holder.B.X) + (d.B.Z - holder.B.Z) * (d.B.Z - holder.B.Z));
                            if (dist < bd) { bd = dist; best = d; role = r; }
                        }
                        if (best != null && bd > 2.5 && bd < 4.5)
                        {
                            if (m.CtrlOf(m.Human) != best) { q.Select = role + 1; PField.SetValue(ctl, q); yield return null; q = (ControlPresses)PField.GetValue(ctl); }
                            q.Dive = true; PField.SetValue(ctl, q);
                            divedThisPlay = true; defDives++;
                            string tag = $"def{defDives}";
                            _log.AppendLine($"{tag}: {best.Label} lays out at {holder.Label} from {bd:0.0} yd");
                            yield return null;
                            float[] at = { 0.12f, 0.3f, 0.55f, 0.9f, 1.4f, 2.0f };
                            float el = 0f; int k = 0;
                            while (k < at.Length)
                            {
                                yield return null; el += Time.unscaledDeltaTime;
                                if (el >= at[k]) { Shot($"{tag}_{k}_{at[k]:0.00}s"); _log.AppendLine($"  {at[k]:0.00}s: {best.Label} down {best.B.Down}, lunge {best.Lunge}, play {m.Phase}"); if (best.B.Down) defDown++; k++; }
                            }
                            continue;
                        }
                    }
                    else if (m.Phase == Phase.Live && m.Kick == KickKind.None && m.OffHuman && holder != null && holder == m.CtrlOf(m.Human) && holder != m.QB && !divedThisPlay && carrierDives < 2 && liveT > 0.9f && holder.WrapBy == null)
                    {
                        q.Dive = true; PField.SetValue(ctl, q);
                        divedThisPlay = true; carrierDives++;
                        string tag = $"carrier{carrierDives}";
                        double z0 = holder.B.Z;
                        _log.AppendLine($"{tag}: {holder.Label} dives from {z0:0.0}");
                        yield return null;
                        float[] at = { 0.1f, 0.25f, 0.45f, 0.8f, 1.3f };
                        float el = 0f; int k = 0;
                        while (k < at.Length)
                        {
                            yield return null; el += Time.unscaledDeltaTime;
                            if (el >= at[k]) { Shot($"{tag}_{k}_{at[k]:0.00}s"); SideShot($"{tag}_{k}_{at[k]:0.00}s_side", runner, m, holder); _log.AppendLine($"  {at[k]:0.00}s: {RigInfo(runner, m, holder)}"); k++; }
                        }
                        _log.AppendLine($"  {tag}: carrier at {holder.B.Z:0.0} ({System.Math.Abs(holder.B.Z - z0):0.0} yd from the launch), phase {m.Phase}");
                        continue;
                    }
                    else
                    {
                        switch (ctl.Mode)
                        {
                            case ControlMode.PreSnapOffense: if (m.PhaseT > 1.4) q.Snap = true; break;
                            case ControlMode.Quarterback: if (liveT > 1.9f) q.Pass1 = true; break;
                            case ControlMode.Receiver: q.Catch = 1; break;
                        }
                    }
                    PField.SetValue(ctl, q);
                }
                _log.AppendLine($"kick hint shown {hintShown}; defensive dives {defDives} (shots with him down {defDown}); carrier dives {carrierDives}; long runs {longRuns}; {Time.realtimeSinceStartup - t0:0}s");
                Assert.IsTrue(hintDone, "reached a human kick");
                Assert.IsTrue(hintShown, "the pull-back hint is up 3 s into an untouched kick");
                Assert.Greater(defDives + carrierDives, 0, "filmed a dive");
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

        /// <summary>What the view and the rig say about him: sim Down, the pose pushed to the view, the rig's fall state,
        /// the root pivot (at the feet) angles and the head's height above the turf.</summary>
        static string RigInfo(MatchRunner runner, Match m, Player p)
        {
            var views = Get<MatchPlayerView[]>(runner, "_views");
            int i = m.All.IndexOf(p);
            if (i < 0 || views[i] == null) return "no view";
            var v = views[i];
            var vf = typeof(MatchPlayerView).GetField("_pose", NP);
            var anim = typeof(MatchPlayerView).GetField("_anim", NP).GetValue(v);
            string A(string f) { if (anim == null) return "?"; var fi = anim.GetType().GetField(f, NP); return fi == null ? "?" : string.Format("{0:0.##}", fi.GetValue(anim)); }
            var r = v.Rig;
            return $"sim down {p.B.Down} act {p.Act} | view pose {vf?.GetValue(v)} forceDown {v.ForceDown} puppet {v.Puppet} | rig dive {A("_dive")} down {A("_down")} fallT {A("_fallT")} pitchDir {A("_fallPitchDir")} rollDir {A("_fallRollDir")} landed {A("_diveLanded")} wasDown {A("_wasDown")}"
                + (r != null ? $" | root euler {r.Root.localEulerAngles} pos {r.Root.localPosition} head y {r.Head.position.y - v.transform.position.y:0.00} pelvis y {r.Pelvis.position.y - v.transform.position.y:0.00}" : " | no rig");
        }

        /// <summary>A field-level shot from his side, 6 m off, so flat and upright can't be confused.</summary>
        void SideShot(string name, MatchRunner runner, Match m, Player p)
        {
            var views = Get<MatchPlayerView[]>(runner, "_views");
            int i = m.All.IndexOf(p);
            if (i < 0 || views[i] == null) return;
            var t = views[i].transform;
            var go = new GameObject("SideProbeCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.nearClipPlane = 0.1f;
            Vector3 c = t.position + t.forward * 0.9f;   // the middle of a man lying forward from his feet
            go.transform.position = c + t.right * 6f + Vector3.up * 0.8f;
            go.transform.LookAt(c + Vector3.up * 0.5f);
            var rt = RenderTexture.GetTemporary(640, 360, 24);
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); tex.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes($"{Dir}/{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex); Object.Destroy(go);
            _log.AppendLine($"{name} (view yaw {t.eulerAngles.y:0}, sim face {p.B.Face * Mathf.Rad2Deg:0})");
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
