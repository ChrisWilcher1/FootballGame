using System.Collections;
using System.Collections.Generic;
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
    /// Temporary pass-2 capture (not committed): a human game with the test pressing buttons, filming the defense
    /// camera, the tackle ring and the ball-in-the-air buttons (SWAT/SWITCH/PICK, HIGH POINT/SECURE/IN STRIDE).
    /// Writes Logs/ratings/*.png and Logs/ratings/report.txt.
    /// </summary>
    public class RatingsCaptureTests
    {
        const int W = 1280, H = 720;
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly Dictionary<string, int> _count = new Dictionary<string, int>();
        readonly StringBuilder _log = new StringBuilder();

        [UnityTest, Timeout(1200000)]
        public IEnumerator FilmRatingTagsAndRatingsPage()
        {
            Directory.CreateDirectory("Logs/ratings");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            try
            {
                MatchRunner.Autoplay = false;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
                MatchRunner.SeedOverride = 24680; PlayerPrefs.SetInt("fg.ratingtags", 1);
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null; yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                var m = (Match)typeof(MatchRunner).GetField("_m", NP).GetValue(runner);
                var ctl = (MatchControls)typeof(MatchRunner).GetField("_ctl", NP).GetValue(runner);
                var pField = typeof(MatchControls).GetField("_p", NP);
                _log.AppendLine($"human={m.Human}");
                float t0 = Time.realtimeSinceStartup, liveT = 0f, callWait = 0f;
                Phase lastPhase = m.Phase;
                bool paused = false;
                while (Time.realtimeSinceStartup - t0 < 600f && !paused)
                {
                    yield return null;
                    if (m.Phase != lastPhase) { lastPhase = m.Phase; liveT = 0f; callWait = 0f; }
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.Phase == Phase.Final) break;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall)
                    {
                        callWait += Time.deltaTime;
                        if (callWait > 0.6f) { Shot("off_playcall"); m.ChooseOffense(PassPlay()); }
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        callWait += Time.deltaTime;
                        if (callWait > 0.6f) { Shot("def_playcall"); m.ChooseDefense(DefenseCalls.Calls[Random.Range(0, DefenseCalls.Calls.Length)].Id); }
                        continue;
                    }
                    if ((Done() || Time.realtimeSinceStartup - t0 > 420f) && m.Phase == Phase.PreSnap && m.Kick == KickKind.None && m.PhaseT > 1.2)
                    {
                        Shot("presnap_tags_closeup", true);
                        typeof(MatchRunner).GetMethod("Pause", NP).Invoke(runner, null);
                        yield return null; yield return null;
                        Shot("pause_menu", true);
                        typeof(MatchRunner).GetMethod("ShowPauseMenu", NP).Invoke(runner, null);
                        for (int pg = 0; pg < 4; pg++)
                        {
                            typeof(MatchRunner).GetField("_rosterPage", NP).SetValue(runner, pg);
                            typeof(MatchRunner).GetMethod("ShowRatingsMenu", NP).Invoke(runner, null);
                            yield return null; yield return null;
                            Shot("ratings_page_" + pg, true);
                        }
                        paused = true;
                        break;
                    }
                    var p = (ControlPresses)pField.GetValue(ctl);
                    switch (ctl.Mode)
                    {
                        case ControlMode.Kick: p.KickGo = true; p.KickPower = 0.85f; p.KickAim = 0; break;
                        case ControlMode.PreSnapOffense:
                            if (m.PhaseT > 1.0) Shot("off_presnap"); if (m.PhaseT > 1.6) p.Snap = true;
                            break;
                        case ControlMode.PreSnapDefense:
                            if (m.PhaseT > 1.0) Shot("def_presnap");
                            break;
                        case ControlMode.Quarterback:
                            if (liveT > 0.9f) Shot("off_live_qb");
                            if (liveT > 1.9f) p.Pass1 = true;
                            break;
                        case ControlMode.Receiver:
                            Shot("receiver_ball_in_air");
                            p.Catch = 1 + (_count["receiver_ball_in_air"] % 3);
                            break;
                        case ControlMode.DefenseBallInAir:
                            Shot("defense_ball_in_air");
                            break;
                        case ControlMode.Defense:
                            if (liveT > 1.0f) Shot(m.Ball.Holder != null && m.Ball.Holder != m.QB ? "defense_chase_ring" : "def_live");
                            if (liveT > 1.0f && m.Ball.Holder != null && m.Ball.Holder != m.QB && (_count.TryGetValue("defense_chase_ring", out int c) && c == 1)) p.Action = true;
                            break;
                    }
                    pField.SetValue(ctl, p);
                }
                _log.AppendLine("shots: " + string.Join(", ", Keys()));
                _log.AppendLine($"final phase {m.Phase}, wall {Time.realtimeSinceStartup - t0:0}s");
            }
            finally
            {
                AudioListener.volume = oldVolume;
                MatchRunner.SeedOverride = 0;
                GameSetup.Started = false;
                File.WriteAllText("Logs/ratings/report.txt", _log.ToString());
            }
        }

        IEnumerable<string> Keys() { foreach (var kv in _count) yield return kv.Key + "=" + kv.Value; }

        bool Done()
        {
            string[] want = { "def_presnap", "def_live", "off_presnap", "off_live_qb" };
            foreach (var w in want) if (!_count.TryGetValue(w, out int n) || n < 2) return false;
            return true;
        }

        static string PassPlay()
        {
            foreach (var p in Playbook.Plays) if (p.Type == PlayType.Pass) return p.Id;
            return Playbook.Plays[0].Id;
        }

        float _lastShot;
        void Shot(string kind, bool force = false)
        {
            _count.TryGetValue(kind, out int n);
            if (n >= 3) return;
            if (!force && Time.realtimeSinceStartup - _lastShot < 0.25f && kind != "receiver_ball_in_air" && kind != "defense_ball_in_air") return;
            _lastShot = Time.realtimeSinceStartup;
            _count[kind] = n + 1;
            var cam = Camera.main;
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
            File.WriteAllBytes($"Logs/ratings/{kind}_{n + 1}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
            _log.AppendLine($"{kind}_{n + 1}");
        }
    }
}
