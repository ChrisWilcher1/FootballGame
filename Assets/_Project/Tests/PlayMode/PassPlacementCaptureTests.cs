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
    /// Dec 28, in a real quick game, silent: placing a pass. Holds a thumb on receiver 1 the way the game would see it
    /// (a lob and a bullet, slid up, down and to the side), films the aiming ring with its LOB / BULLET tag, lets go, and
    /// films the ball in the air and at the catch. The left thumb keeps pushing up the field throughout. Checks that the ring
    /// is on screen and that the ball goes near it. Writes Logs/passplacement/*.png and report.txt.
    /// </summary>
    public class PassPlacementCaptureTests
    {
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/passplacement";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        static readonly (string Name, bool Bullet, Vector2 Aim, int Power)[] Ways =
        {
            ("lob_up", false, new Vector2(0, 5), 0), ("bullet_down", true, new Vector2(0, -5), 50), ("bullet_side", true, new Vector2(4, 0), 50),
            ("lob", false, Vector2.zero, 0), ("bullet", true, Vector2.zero, 0), ("bullet_up", true, new Vector2(0, 5), 50),
            ("bullet_full", true, Vector2.zero, 100), ("covered", false, Vector2.zero, 0),   // covered: slid to wherever the defense is, for the red ring
        };

        [UnityTest, Timeout(900000)]
        public IEnumerator FilmPlacedPasses()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            int way = 0, aims = 0, onScreen = 0, near = 0, thrown = 0;   // a play can end before the throw (a sack), and then that way is aimed again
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
                Phase last = Phase.Final; Flight seen = null; bool aimed = false, let = false, air = false, end = false; Match.PassSpot ring = default;
                while (Time.realtimeSinceStartup - t0 < 600f && way < Ways.Length)
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last)
                    {
                        if (last == Phase.Live && seen != null) way++;
                        last = m.Phase; wait = 0f; liveT = 0f; seen = null; aimed = let = air = end = false; ctl.AimHold = -1; ctl.StickHold = null;
                        if (way >= Ways.Length) break;
                    }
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
                        Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }
                    var w = Ways[way];
                    var q = (ControlPresses)PField.GetValue(ctl);
                    switch (ctl.Mode)
                    {
                        case ControlMode.Kick: q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0; break;
                        case ControlMode.PreSnapOffense: if (m.PhaseT > 1.4) q.Snap = true; break;
                        case ControlMode.Quarterback:
                            if (let) break;
                            if (w.Name == "covered") w.Aim = Worst(m);
                            if (liveT > 1.3f) { ctl.AimHold = 0; ctl.AimHoldYards = w.Aim; ctl.AimHoldBullet = w.Bullet; ctl.AimHoldPower = w.Power; }
                            if (liveT > 1.75f && !aimed)
                            {
                                aimed = true; aims++;
                                var mark = GameObject.Find("AimRing");   // lies on the grass; only found while it is showing
                                Vector2 p = mark != null ? (Vector2)Camera.main.WorldToScreenPoint(mark.transform.position) : new Vector2(-1, -1);
                                if (p.x > 0 && p.y > 0 && p.x < Screen.width && p.y < Screen.height) onScreen++;
                                _log.AppendLine($"{w.Name}: ring at {p.x:0},{p.y:0} of {Screen.width}x{Screen.height}, room {m.SpotRoom(m.PredictPass(m.Off[(int)OffRole.X], w.Bullet, w.Aim.x, w.Aim.y, w.Power / 100.0), w.Bullet):0.0} yd (green from -1, red below -4)");
                                Shot($"{way + 1}_{w.Name}_a_ring");
                            }
                            if (liveT > 1.9f)
                            {
                                let = true; ctl.AimHold = -1;
                                ring = m.PredictPass(m.Off[(int)OffRole.X], w.Bullet, w.Aim.x, w.Aim.y, w.Power / 100.0);
                                q.Pass1 = true; q.PassBullet = w.Bullet; q.BulletPower = w.Power; q.AimX = w.Aim.x; q.AimZ = w.Aim.y;
                                ctl.StickHold = new Vector2(0, 1);
                            }
                            break;
                    }
                    PField.SetValue(ctl, q);
                    var fl = m.Ball.Fl;
                    if (let && PassTargetView.IsPassInAir(m) && seen == null)
                    {
                        seen = fl; thrown++;
                        float d = Mathf.Sqrt((float)((fl.Ix - ring.X) * (fl.Ix - ring.X) + (fl.Iz - ring.Z) * (fl.Iz - ring.Z)));
                        if (d < 1.5f) near++;
                        _log.AppendLine($"  thrown to {fl.Ix:0.0},{fl.Iz:0.0} (ring said {ring.X:0.0},{ring.Z:0.0}), {fl.T:0.00}s, {fl.H:0.0} yd high");
                    }
                    if (seen == null || end) continue;
                    if (fl != null && !air && fl.t / fl.T > 0.5) { air = true; Shot($"{way + 1}_{w.Name}_b_air"); }
                    if (fl == null || fl.t / fl.T > 0.96)
                    {
                        end = true;
                        var x = m.Off[(int)OffRole.X].B; double dx = seen.Ex - x.X, dz = seen.Ez - x.Z;
                        _log.AppendLine($"  receiver {System.Math.Sqrt(dx * dx + dz * dz):0.0} yd from the ball as it comes down, running {x.Speed:0.0} yd/s");
                        Shot($"{way + 1}_{w.Name}_c_catch");
                    }
                }
                _log.AppendLine($"thrown {thrown} of {Ways.Length}; ring on screen {onScreen} of {aims}; ball within 1.5 yd of the ring {near}");
                Assert.AreEqual(Ways.Length, thrown, "every way was thrown");
                Assert.AreEqual(aims, onScreen, "the ring is on screen every time he aims");
                Assert.GreaterOrEqual(near, thrown - 1, "the ball goes where the ring was");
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

        /// <summary>The slide that puts a lob to the first receiver where the defense has it best covered.</summary>
        static Vector2 Worst(Match m)
        {
            var r = m.Off[(int)OffRole.X]; var worst = Vector2.zero; double least = 99;
            for (int i = 0; i < 8; i++)
            {
                var a = 5f * new Vector2(Mathf.Cos(i * Mathf.PI / 4), Mathf.Sin(i * Mathf.PI / 4)); double k = m.SpotRoom(m.PredictPass(r, false, a.x, a.y), false);
                if (k < least) { least = k; worst = a; }
            }
            return worst;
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
