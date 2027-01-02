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
    /// Dec 28, silent. FilmTheDesigns: ten snaps with the CPU on both sides, for how the blockers move on each kind of play and
    /// how the exchanges of the trick plays look. YourTrickPlays: a person calls three of them from the TRICK tab, and the
    /// controls must follow the ball to the man who has it. Writes Logs/playdesign/NN_play_v_call/0000.jpg at 30 frames a
    /// second, Logs/playdesign/yours/*.png and a report beside each.
    /// </summary>
    public class PlayDesignFilmTests
    {
        const int W = 960, H = 540;
        const string Dir = "Logs/playdesign";
        static int ScreenW => Mathf.Max(64, Screen.width);
        static int ScreenH => Mathf.Max(64, Screen.height);
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly StringBuilder _log = new StringBuilder();

        static readonly (string Play, string Call)[] Clips =
        {
            ("screen", "cover2"), ("screen", "blitz"), ("counter", "cover2"), ("power", "cover1"), ("jet", "cover2"),
            ("reverse", "cover1"), ("dblreverse", "cover2"), ("hbpass", "cover1"), ("flicker", "cover2"), ("wrpass", "cover1")
        };

        static readonly (string Play, string Call)[] TightEnd =
        {
            ("teoff", "cover1"), ("teweak", "cover2"), ("testick", "cover1"), ("tecorner", "cover2"), ("teseam", "cover1"), ("teboot", "cover1")
        };

        static T Get<T>(object o, string f) => (T)typeof(MatchRunner).GetField(f, NP).GetValue(o);
        static object Call(object o, string m, params object[] a) => typeof(MatchRunner).GetMethod(m, NP).Invoke(o, a);

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmTheDesigns() => Film(Dir, Clips, 3);

        /// <summary>Jan 2027: the six tight end plays. He has his own model, number and stance, and must be the one on the field.</summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmTheTightEnd() => Film("Logs/tightend", TightEnd, 1);

        IEnumerator Film(string Dir, (string Play, string Call)[] Clips, int leastThrows)
        {
            Directory.CreateDirectory(Dir);
            float volume = AudioListener.volume, wall = Time.realtimeSinceStartup;
            int capture = Time.captureFramerate, done = 0;
            AudioListener.volume = 0f; Time.captureFramerate = 60; _log.Clear();
            int throws = 0, backward = 0; bool threw = false;
            try
            {
                MatchRunner.Autoplay = true; MatchRunner.SeedOverride = 4242;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false;
                GameSetup.Practice = (int)DrillKind.Run;   // every snap from the same spot, no kickoffs
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                int clip = -1, frame = 0, shot = 0; string dir = null; bool ended = false;
                while (done < Clips.Length && Time.realtimeSinceStartup - wall < 1200f)
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m == null) continue;
                    if (m.Phase == Phase.Final) break;
                    if (m.Phase == Phase.PlayCall)
                    {
                        if (clip + 1 >= Clips.Length && ended) continue;
                        if (clip < 0 || ended)
                        {
                            clip++; ended = false; frame = shot = 0;
                            dir = $"{Dir}/{clip + 1:00}_{Clips[clip].Play}_v_{Clips[clip].Call}";
                            if (Directory.Exists(dir)) Directory.Delete(dir, true);
                            Directory.CreateDirectory(dir);
                        }
                        m.Rng.Seed((uint)(7100 + clip * 37));
                        m.ChooseOffense(Clips[clip].Play); m.ChooseDefense(Clips[clip].Call);
                        continue;
                    }
                    if (clip < 0 || ended) continue;
                    bool roll = m.Phase == Phase.PreSnap ? m.PhaseT > 0.7 : m.Phase == Phase.Live ? m.PlayT < 8 : m.PhaseT < 0.8;
                    if (m.Phase != Phase.Live) threw = false;
                    else if (m.Thrown && !threw)
                    {
                        threw = true; throws++;
                        var passer = Get<MatchPlayerView[]>(runner, "_views")[m.All.IndexOf(m.Passer)];
                        float upfield = passer.transform.forward.z * (m.Poss == 1 ? -1f : 1f);   // team 1 is drawn going the other way
                        if (upfield < 0.2f) backward++;
                        _log.AppendLine($"  {m.Passer.Label} lets go at {m.PlayT:0.00} s, turned {upfield:0.00} upfield (1 = straight, -1 = his back to it)");
                    }
                    if (roll && frame++ % 2 == 0) Shot($"{dir}/{shot++:0000}.jpg");
                    if (m.Phase == Phase.Dead && m.PhaseT >= 0.8)
                    {
                        ended = true; done++;
                        if (Playbook.NeedsTe(m.Play))
                        {
                            var te = m.All.FindIndex(p => p.Spot != null && p.Spot == m.OffTeam.TightEnd);
                            Assert.GreaterOrEqual(te, 0, m.Play.Id + ": the tight end is on the field");
                            var v = Get<MatchPlayerView[]>(runner, "_views")[te];
                            Assert.IsTrue(v != null && v.gameObject.activeInHierarchy, m.Play.Id + ": and he is drawn");
                            Assert.AreSame(Get<MatchPlayerView[,,]>(runner, "_models")[m.All[te].TeamIdx, 0, 7], v, m.Play.Id + ": with his own model");
                            StringAssert.EndsWith(" " + m.OffTeam.TightEnd.Number, v.name, m.Play.Id);
                        }
                        _log.AppendLine($"{clip + 1:00} {m.Play.Id} v {m.Call.Id}: {m.ResultText}; {m.PlayT:0.00} s, {shot} frames");
                    }
                }
            }
            finally
            {
                AudioListener.volume = volume; Time.captureFramerate = capture;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Practice = -1;
                File.WriteAllText(Dir + "/report.txt", $"rules {Match.RulesVersion}\n{_log}");
            }
            Assert.AreEqual(Clips.Length, done, "every snap was filmed");
            Assert.GreaterOrEqual(throws, leastThrows, "some passes were thrown");
            Assert.AreEqual(0, backward, "nobody throws with his back to his receivers");
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator YourTrickPlays()
        {
            Directory.CreateDirectory(Dir + "/yours");
            foreach (var f in Directory.GetFiles(Dir + "/yours")) File.Delete(f);
            string[] plays = { "dblreverse", "hbpass", "wrpass" };
            float volume = AudioListener.volume, wall = Time.realtimeSinceStartup;
            _log.Clear();
            bool replays = MatchRunner.ReplaysOn; int capture = Time.captureFramerate;
            AudioListener.volume = 0f; MatchRunner.ReplaysOn = false; Time.captureFramerate = 60;
            int next = 0, passers = 0, carriers = 0;
            try
            {
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 13579;
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.Practice = -1;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return null; yield return null;
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                var hud = Get<MatchHud>(runner, "_hud");
                var ctl = Get<MatchControls>(runner, "_ctl");
                var pField = typeof(MatchControls).GetField("_p", NP);
                bool mine = false, book = false; float menu = 0f; double hadIt = 0; string was = ""; int shots = 0;
                while (next < plays.Length && Time.realtimeSinceStartup - wall < 900f)
                {
                    yield return null;
                    var m = Get<Match>(runner, "_m");
                    if (m.Phase == Phase.Final) break;
                    if (mine && m.Phase == Phase.Dead) { mine = false; next++; _log.AppendLine($"  {m.ResultText}"); }
                    if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                    if (m.NeedOffenseCall || m.NeedDefenseCall)
                    {
                        if (!hud.MenuOpen || (menu += Time.unscaledDeltaTime) < 0.5f) continue;
                        menu = 0f;
                        if (m.NeedDefenseCall)
                        {
                            Call(runner, "CallDefense", "zone");
                            typeof(MatchRunner).GetField("_menuShown", NP).SetValue(runner, false); hud.HideMenu();
                            continue;
                        }
                        if (!book)
                        {
                            book = true;
                            for (int k = 1; k < 9; k++)
                            {
                                hud.SelectTab(k);
                                if (hud.CurrentTab != k) break;
                                for (int i = 0; i < 50; i++) yield return null;   // the cards have come in
                                ScreenShot($"book_tab{k}", 1560, 720);
                            }
                        }
                        Call(runner, "OnOffensePick", plays[next]);
                        mine = true; hadIt = 0; was = ""; shots = 0;
                        _log.AppendLine(plays[next]);
                        continue;
                    }

                    var q = (ControlPresses)pField.GetValue(ctl);
                    if (mine && m.Phase == Phase.Live)
                    {
                        string now = $"{ctl.Mode} you {m.CtrlOf(m.Human)?.Label} ball {m.Ball.Holder?.Label ?? (m.Exchanging ? "tossed" : "in the air")}";
                        if (now != was)
                        {
                            _log.AppendLine($"  {m.PlayT:0.00} {now}"); was = now; hadIt = m.PlayT;
                            if (ctl.Mode == ControlMode.Quarterback && m.Ball.Holder != null && m.Ball.Holder != m.QB) passers++;
                            if (ctl.Mode == ControlMode.Carrier && m.Ball.Holder != null && m.Ball.Holder == m.CtrlOf(m.Human)) carriers++;
                        }
                        if (shots < 9 && m.PlayT > shots * 0.4) ScreenShot($"{next + 1}_{plays[next]}_{shots++}");
                        if (ctl.Mode == ControlMode.Quarterback && m.Ball.Holder != m.QB && m.PlayT - hadIt > 0.7) q.Pass1 = true;
                    }
                    else if (m.Phase == Phase.Live && ctl.Mode == ControlMode.Quarterback && m.PlayT > 1.9) q.Pass1 = true;
                    switch (ctl.Mode)
                    {
                        case ControlMode.Kick: q.KickGo = true; q.KickPower = 0.85f; q.KickAim = 0; break;
                        case ControlMode.PreSnapOffense: if (m.PhaseT > 1.4) { if (mine) ScreenShot($"{next + 1}_{plays[next]}_before"); q.Snap = true; } break;
                        case ControlMode.Receiver: q.Catch = 1; break;
                    }
                    pField.SetValue(ctl, q);
                }
            }
            finally
            {
                AudioListener.volume = volume; MatchRunner.ReplaysOn = replays; Time.captureFramerate = capture;
                MatchRunner.SeedOverride = 0; GameSetup.Started = false;
                ResumeStore.Clear();
                File.WriteAllText(Dir + "/yours/report.txt", _log.ToString());
            }
            Assert.AreEqual(plays.Length, next, "all three were run");
            Assert.Greater(passers, 0, "the passing buttons went to the man who throws the trick pass");
            Assert.Greater(carriers, 0, "the running buttons went to the man with the reverse");
        }

        static void Shot(string path)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var rt = RenderTexture.GetTemporary(W, H, 24); var old = cam.targetTexture; var was = RenderTexture.active;
            cam.targetTexture = rt; cam.aspect = W / (float)H; cam.Render(); cam.targetTexture = old; cam.ResetAspect();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            Object.Destroy(tex);
        }

        void ScreenShot(string name, int w = 0, int h = 0)
        {
            if (w == 0) { w = ScreenW; h = ScreenH; }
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
            var rt = RenderTexture.GetTemporary(w, h, 24);
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.aspect = w / (float)h;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = old; cam.ResetAspect();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i].isRootCanvas && modes[i] == RenderMode.ScreenSpaceOverlay) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = null; }
            File.WriteAllBytes($"{Dir}/yours/{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
            _log.AppendLine(name);
        }
    }
}
