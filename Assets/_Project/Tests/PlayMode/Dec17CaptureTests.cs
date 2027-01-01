using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Presentation.CameraRig;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Films Chris's Dec 17 list in a real quick game, silent: the AUDIBLE button and its cards on defense, the carrier
    /// DIVE, the camera swinging behind a punt returner or an interception, FAIR CATCH, a kick fielded in the end zone
    /// and the kneel, and the coverage SWITCH. Writes Logs/dec17/*.png and report.txt (camera yaw against the play).
    /// </summary>
    public class Dec17CaptureTests
    {
        const int W = 1280, H = 720;
        const string Dir = "Logs/dec17";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmDec17List()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f; FootballGame.Game.Menu.MenuPages.Moving = false;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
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
                var cam = Get<BroadcastCamera>(runner, "_cam");
                int audibles = 0, dives = 0, swings = 0, fairs = 0, kneels = 0, covers = 0, offCalls = 0;
                float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f, nextYaw = 0f;
                Phase last = Phase.Final;
                bool diveShot = false, swingShot = false, kneelShot = false;
                while (Time.realtimeSinceStartup - t0 < 600f && !(audibles >= 1 && dives >= 2 && swings >= 2 && kneels >= 1 && fairs >= 1 && covers >= 1))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; diveShot = swingShot = kneelShot = false; }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        // 4th down: punt, so the camera swing gets filmed (it turns to follow their returner)
                        Call(runner, "OnOffensePick", m.CanPunt ? "punt" : offCalls++ % 2 == 0 ? "dive" : PassPlay());
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }

                    // the camera against the play, twice a second on kick plays and turnovers
                    if (m.Phase == Phase.Live && cam != null && Time.realtimeSinceStartup > nextYaw && (m.Kick != KickKind.None || (m.Ball.Holder != null && !m.Ball.Holder.Offense)))
                    {
                        nextYaw = Time.realtimeSinceStartup + 0.5f;
                        var h = m.Ball.Holder;
                        _log.AppendLine($"yaw t{liveT:0.0} kick {m.Kick} kicked {m.Kicked} holder {(h == null ? "-" : h.Offense ? "off" : "def")} poss {m.Poss} camYaw {cam.CurrentYaw:0} target {cam.Yaw:0} mode {ctl.Mode}");
                    }

                    // AUDIBLE: the button, the cards, the new call lined up
                    if (audibles < 1 && ctl.Mode == ControlMode.PreSnapDefense && m.CanAudible && m.PhaseT > 0.6)
                    {
                        Shot("d1_defense_presnap_audible_button");
                        Call(runner, "OpenAudible"); yield return null; yield return null;
                        Shot("d2_audible_cards");
                        var from = m.Call;
                        var list = (System.Collections.Generic.List<DefCall>)Call(runner, "AudibleChoices");
                        Call(runner, "CloseAudible");
                        Call(runner, "CallAudible", list[0].Id);
                        yield return null; yield return null;
                        Shot("d3_after_audible");
                        _log.AppendLine($"audible {from.Name} -> {m.Call.Name} (choices: {string.Join(", ", list.ConvertAll(c => c.Cat + " " + c.Name))})");
                        audibles++;
                        continue;
                    }

                    var p = (ControlPresses)PField.GetValue(ctl);
                    switch (ctl.Mode)
                    {
                        case ControlMode.Kick: p.KickGo = true; p.KickPower = 0.85f; p.KickAim = 0; break;
                        case ControlMode.PreSnapOffense: if (m.PhaseT > 1.4) p.Snap = true; break;
                        case ControlMode.Quarterback: if (liveT > 1.9f) p.Pass1 = true; break;
                        case ControlMode.Receiver: p.Catch = 1; break;
                        case ControlMode.Carrier:
                            if (!diveShot && liveT > 1.3f && m.Kick == KickKind.None && m.Ctrl != null && m.Ctrl.WrapBy == null)
                            {
                                Shot("d4_dive_button");
                                p.Dive = true; diveShot = true; PField.SetValue(ctl, p);
                                yield return Wait(0.15f); Shot($"d5_dive_{dives}_a");
                                yield return Wait(0.2f); Shot($"d5_dive_{dives}_b");
                                _log.AppendLine($"dive {dives}: {m.ResultText} at {m.Los:0.0}");
                                dives++;
                                continue;
                            }
                            break;
                        case ControlMode.Returner:
                            if (fairs < 1) { Shot("d6_fair_catch_button"); p.Catch = 2; fairs++; _log.AppendLine("fair catch called"); }
                            break;
                        case ControlMode.Coverage:
                            if (covers < 1) { Shot("d7_coverage_switch"); p.Switch = true; covers++; }
                            break;
                    }
                    PField.SetValue(ctl, p);

                    // the swing: a punt in the air toward your man, or a pick
                    if (!swingShot && m.Phase == Phase.Live && cam != null && Mathf.Abs(Mathf.DeltaAngle(cam.Yaw, m.Poss == 1 ? 180f : 0f)) > 90f)
                    {
                        swingShot = true;
                        Shot($"d8_swing_{swings}_start");
                        yield return Wait(0.3f); Shot($"d8_swing_{swings}_mid");
                        yield return Wait(0.6f); Shot($"d8_swing_{swings}_done");
                        swings++;
                        continue;
                    }
                    // a kick fielded in the end zone: stand still, he kneels
                    if (!kneelShot && m.Phase == Phase.Live && m.ReturnerInEndZone && m.Returner == m.Ctrl)
                    {
                        kneelShot = true;
                        Shot("d9_end_zone_catch");
                        float k = 0f;
                        while (m.Phase == Phase.Live && k < 4f) { yield return null; k += Time.deltaTime; }
                        yield return Wait(0.2f);
                        Shot("d9_kneel");
                        _log.AppendLine($"end zone: {m.ResultText} after {k:0.0}s");
                        kneels++;
                    }
                }
                _log.AppendLine($"audibles {audibles} dives {dives} swings {swings} fair {fairs} kneels {kneels} coverage {covers} in {Time.realtimeSinceStartup - t0:0}s");
                Assert.Greater(audibles, 0, "an audible was called");
                Assert.Greater(dives, 0, "the carrier dove");
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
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
