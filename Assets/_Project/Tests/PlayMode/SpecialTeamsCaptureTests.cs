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
    /// Dec 20 (Chris: special teams plays, fakes, audibles on both sides): in a real quick game, silent, films
    /// the SPECIAL TEAMS tabs (offense and defense, on a 4th down), a fake punt pass and a fake field goal run (the
    /// pre-snap look, which must match the real kick, then the play), the offense's AUDIBLE cards and the new formation
    /// after checking into POWER, and on defense a PUNT BLOCK and an FG BLOCK (the audible cards on the kick, the
    /// rush). Writes Logs/special_teams/*.png and report.txt.
    /// </summary>
    public class SpecialTeamsCaptureTests
    {
        static int W => Mathf.Max(64, Screen.width);
        static int H => Mathf.Max(64, Screen.height);
        const string Dir = "Logs/special_teams";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", NP);
        readonly StringBuilder _log = new StringBuilder();

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmSpecialTeams()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f; FootballGame.Game.Menu.MenuPages.Moving = false;
            bool oldReplays = MatchRunner.ReplaysOn;
            MatchRunner.ReplaysOn = false;
            // offense: fake punt pass, fake FG run, an audible; defense: punt block, FG block
            string[] offPlan = { "fakepuntpass", "fakefgrun", "audible" };
            string[] defPlan = { "puntblock", "fgblock" };
            int offDone = 0, defDone = 0, filmed = 0;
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
                float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
                Phase last = Phase.Final;
                bool preShot = false, filming = false; int frame = 0;
                string tag = "", plan = "";
                while (Time.realtimeSinceStartup - t0 < 1200f && (offDone < offPlan.Length || defDone < defPlan.Length))
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase != last)
                    {
                        if (filming && last == Phase.Live) { filming = false; filmed++; _log.AppendLine($"{tag}: play over, {m.ResultText}{(m.Blocked ? " (BLOCKED)" : "")}"); }
                        last = m.Phase; wait = 0f; liveT = 0f;
                    }
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        plan = offDone < offPlan.Length ? offPlan[offDone] : "";
                        if (plan == "fakepuntpass" || plan == "fakefgrun")
                        {
                            if (plan == "fakepuntpass") m.SetSituation(4, 40, 46, 0); else m.SetSituation(4, 72, 77, 3.0);
                            Call(runner, "ShowOffenseBook", 1 + System.Enum.GetValues(typeof(PlayCat)).Length);   // COACH'S PICKS, QUICK, SHORT, DEEP, RUN, SPECIAL, SPECIAL TEAMS
                            yield return Wait(0.6f);
                            Shot($"o{offDone + 1}_a_offense_special_teams_tab");
                            Call(runner, "OnOffensePick", plan);
                        }
                        else if (plan == "audible") { m.SetSituation(1, 35, 45, 0); Call(runner, "OnOffensePick", "slant"); }
                        else Call(runner, "OnOffensePick", m.CanPunt ? "punt" : m.CanFieldGoal ? "fg" : PassPlay());
                        tag = $"o{offDone + 1}_{plan}";
                        preShot = plan == ""; 
                        if (plan != "") offDone++;
                        continue;
                    }
                    if (m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (wait += Time.unscaledDeltaTime) < 0.5f) continue;
                        plan = defDone < defPlan.Length ? defPlan[defDone] : "";
                        if (plan != "")
                        {
                            if (plan == "puntblock") m.SetSituation(4, 32, 41, 0); else m.SetSituation(4, 74, 80, -3.0);
                            // the CPU offense called its play when the phase began: make it the kick for this down
                            typeof(Match).GetField("_offPick", NP).SetValue(m, plan == "puntblock" ? "punt" : "fg");
                            Call(runner, "ShowDefenseBook", 5);   // COACH'S PICKS, ZONE, MAN, BLITZ, SPECIAL, SPECIAL TEAMS
                            yield return Wait(0.6f);
                            Shot($"d{defDone + 1}_a_defense_special_teams_tab");
                            Call(runner, "CallDefense", plan == "puntblock" ? "puntret" : "fgsafe");   // then audible into the block
                            tag = $"d{defDone + 1}_{plan}";
                            defDone++;
                            preShot = false;
                        }
                        else { Call(runner, "CallDefense", DefenseCalls.Calls[0].Id); preShot = true; }
                        typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                        continue;
                    }

                    if (!preShot && m.Phase == Phase.PreSnap && m.PhaseT > 0.5 && !hud.MenuOpen)
                    {
                        preShot = true;
                        if (tag.Contains("audible"))
                        {
                            Shot(tag + "_b_presnap_slant");
                            Call(runner, "OpenAudible");
                            yield return Wait(0.6f);
                            Shot(tag + "_c_audible_cards");
                            Call(runner, "CloseAudible");
                            Call(runner, "CallOffAudible", "power");
                            yield return Wait(0.5f);
                            Shot(tag + "_d_after_audible_power");
                            _log.AppendLine($"{tag}: audible slant -> {m.Play.Name}, QB depth {m.QB.B.Z - m.Los:0.0}, call {m.Call.Name}");
                        }
                        else if (tag.StartsWith("d"))
                        {
                            Shot(tag + "_b_presnap_" + m.Call.Id + "_" + m.LooksLike);
                            Call(runner, "OpenAudible");
                            yield return Wait(0.6f);
                            Shot(tag + "_c_audible_cards");
                            Call(runner, "CloseAudible");
                            Call(runner, "CallAudible", tag.Contains("punt") ? "puntblock" : "fgblock");
                            yield return Wait(0.4f);
                            Shot(tag + "_d_after_audible_" + m.Call.Id);
                            _log.AppendLine($"{tag}: offense shows {m.LooksLike} ({m.Play.Name}), defense now {m.Call.Name}");
                        }
                        else
                        {
                            Shot(tag + "_b_presnap_looks_like_" + m.LooksLike);
                            _log.AppendLine($"{tag}: {m.Play.Name} shows {m.LooksLike} vs {m.Call.Name}");
                        }
                        filming = true; frame = 0;
                        continue;
                    }
                    if (filming && m.Phase == Phase.Live)
                    {
                        double[] at = { 0.5, 1.2, 2.0, 3.0 };
                        if (frame < at.Length && m.PlayT >= at[frame]) { Shot($"{tag}_{(char)('e' + frame)}_live_{at[frame]:0.0}s"); frame++; }
                    }

                    var q = (ControlPresses)PField.GetValue(ctl);
                    switch (ctl.Mode)
                    {
                        case ControlMode.Kick: q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0; break;
                        case ControlMode.PreSnapOffense: if (m.PhaseT > 1.6) q.Snap = true; break;
                        case ControlMode.Quarterback: if (liveT > 1.6f) q.Pass2 = true; break;
                        case ControlMode.Receiver: q.Catch = 1; break;
                    }
                    PField.SetValue(ctl, q);
                }
                _log.AppendLine($"filmed {filmed} plays; {Time.realtimeSinceStartup - t0:0}s");
                Assert.GreaterOrEqual(offDone, 3, "the offense's fakes and audible were filmed");
                Assert.GreaterOrEqual(defDone, 2, "the defense's block calls were filmed");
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
