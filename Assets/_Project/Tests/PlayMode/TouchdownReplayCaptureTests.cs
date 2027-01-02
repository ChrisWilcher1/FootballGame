using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Three real touchdowns in autoplayed games, one for each celebration, through the game's own camera: the close shot of the
    /// scorer, the middle of the replay, and the next formation. In the replay and the formation all fourteen men must be there, with
    /// every renderer they had just before the touchdown switched on again, and nobody still a puppet of the celebration.
    /// Two things are set by the test. An autoplayed game never asks for an instant replay, so the touchdown is put in the runner's own
    /// queue (_pendingReplay) and runs from there as usual. And each new game starts its dances where the last one stopped.
    /// Pictures and report.txt in Logs/touchdown_replay/. Silent.
    /// </summary>
    public class TouchdownReplayCaptureTests
    {
        const string Dir = "Logs/touchdown_replay";
        const int W = 1560, H = 720;
        const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly StringBuilder _log = new StringBuilder();
        readonly List<string> _faults = new List<string>();
        string _scored;

        static object Get(object o, string f)
        {
            var i = o.GetType().GetField(f, NP | BindingFlags.Public);
            Assert.IsNotNull(i, f);
            return i.GetValue(o);
        }
        static void Set(object o, string f, object v)
        {
            var i = o.GetType().GetField(f, NP);
            Assert.IsNotNull(i, f);
            i.SetValue(o, v);
        }

        void OnEvent(string kind, Vector3 at) { if (kind == "td_floss" || kind == "td_cwalk" || kind == "td_rally") _scored = kind; }

        [UnityTest, Timeout(2400000)]
        public IEnumerator FilmTouchdownReplayAndNextFormation()
        {
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            Directory.CreateDirectory(Dir);
            float volume = AudioListener.volume, wall = Time.realtimeSinceStartup; int capture = Time.captureFramerate, done = 0;
            GameplayLog.OnEvent += OnEvent;
            try
            {
                AudioListener.volume = 0f; MatchRunner.Autoplay = true; Time.captureFramerate = 60;
                for (int game = 0; game < 12 && done < 3 && Time.realtimeSinceStartup - wall < 1800f; game++)
                {
                    MatchRunner.SeedOverride = (uint)(4242 + game * 7919);
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return null;
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    Assert.IsNotNull(runner);
                    var td = (TouchdownDirector)Get(runner, "_td");
                    Set(td, "_count", done);
                    _scored = null;
                    Dictionary<MatchPlayerView, Renderer[]> live = null;
                    while (done < 3 && Time.realtimeSinceStartup - wall < 1800f)
                    {
                        var m = (Match)Get(runner, "_m");
                        if (m.Phase == Phase.Final) break;
                        if (m.Phase == Phase.Live) live = Drawn(((IEnumerable)Get(runner, "_models")).Cast<MatchPlayerView>());
                        yield return null;
                        if (_scored == null) continue;
                        string name = $"{++done}_{_scored}"; _scored = null;
                        _log.AppendLine($"{name}: game {game + 1}, seed {MatchRunner.SeedOverride}, {m.Score.H}-{m.Score.A}");
                        yield return Follow(runner, td, name, live);
                    }
                }
            }
            finally
            {
                GameplayLog.OnEvent -= OnEvent;
                AudioListener.volume = volume; Time.captureFramerate = capture;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                foreach (var f in _faults) _log.AppendLine("FAULT " + f);
                _log.AppendLine($"{done} touchdowns, {Time.realtimeSinceStartup - wall:0} s");
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
            Assert.AreEqual(3, done, "touchdowns filmed");
            Assert.IsEmpty(_faults, string.Join("\n", _faults));
        }

        /// <summary>One touchdown, from the whistle to the next formation.</summary>
        IEnumerator Follow(MatchRunner runner, TouchdownDirector td, string name, Dictionary<MatchPlayerView, Renderer[]> before)
        {
            var mark = ((IEnumerable)Get(runner, "_marks")).Cast<object>().Last();
            Assert.IsTrue((bool)Get(mark, "Score"), "the last play is the touchdown");
            Set(runner, "_pendingReplay", mark);
            int hidden = 0; float t = 0f; bool close = false, late = false, replay = false, begun = false;
            for (int frame = 0; frame < 6000; frame++)
            {
                yield return null;
                var m = (Match)Get(runner, "_m");
                var views = (MatchPlayerView[])Get(runner, "_views");
                if (Get(runner, "_rep").ToString() == "Playing")
                {
                    int start = (int)Get(runner, "_repStart"), end = (int)Get(runner, "_repEnd");
                    var ghost = Get(runner, "_ghost");
                    int tick = (int)ghost.GetType().GetProperty("Tick").GetValue(ghost);
                    if (replay || tick < (start + end) / 2) continue;
                    replay = true; Shot(name + "_c_replay"); Check(name + " replay", views, before, false);
                    continue;
                }
                if (td.Active)
                {
                    hidden = Mathf.Max(hidden, views.Count(v => v != null && before.TryGetValue(v, out var had) && had.Any(r => r != null && !r.enabled)));
                    t = (float)Get(td, "_t");
                    if (!begun && t >= 0f) { begun = true; Mates(name + " as it starts", td, m, views); }
                    if (!close && t > 0.6f) { close = true; Shot(name + "_a_close"); }
                    if (!late && t > 2.5f) { late = true; Shot(name + "_b_celebration"); Mates(name + " at 2.5 s", td, m, views); }
                }
                if (m.Phase != Phase.PreSnap || m.PhaseT < 0.8 || !replay) continue;
                _log.AppendLine($"  close shot taken {close}, most men with something hidden during the celebration {hidden}");
                Shot(name + "_d_next_formation"); Above(name + "_e_from_above", views); Check(name + " next formation", views, before, true);
                yield break;
            }
            _faults.Add($"{name}: close shot {close}, replay {replay}, but no next formation in 6000 frames");
        }

        /// <summary>How far each teammate is from the scorer, and whether the rally has called him in (it leaves out anyone beyond 45 m).</summary>
        void Mates(string when, TouchdownDirector td, Match m, MatchPlayerView[] views)
        {
            int s = (int)Get(td, "_scorer");
            var far = Enumerable.Range(0, views.Length).Where(i => i != s && m.All[i].TeamIdx == m.All[s].TeamIdx)
                .Select(i => $"{views[i].name} {(views[i].transform.position - views[s].transform.position).magnitude:0.0} m{(views[i].Puppet ? " called in" : "")}");
            _log.AppendLine($"  {when}: scorer {views[s].name}, teammates {string.Join(", ", far)}");
        }

        static IEnumerable<Renderer> Parts(MatchPlayerView v) =>
            v.GetComponentsInChildren<Renderer>(true).Concat(v.Rig != null ? v.Rig.GetComponentsInChildren<Renderer>(true) : new Renderer[0]).Distinct();

        /// <summary>What is switched on for every man in the game, on the field or not: the other unit may line up next.</summary>
        static Dictionary<MatchPlayerView, Renderer[]> Drawn(IEnumerable<MatchPlayerView> views) =>
            views.Where(v => v != null).ToDictionary(v => v, v => Parts(v).Where(r => r.enabled).ToArray());

        void Check(string when, MatchPlayerView[] views, Dictionary<MatchPlayerView, Renderer[]> before, bool formation)
        {
            int active = views.Count(v => v != null && v.gameObject.activeInHierarchy && v.Rig != null && v.Rig.gameObject.activeInHierarchy);
            int whole = 0, seen = 0;
            foreach (var v in views.Where(v => v != null))
            {
                var off = before.TryGetValue(v, out var had) ? had.Where(r => r == null || !r.enabled).Select(r => r == null ? "(gone)" : r.name).ToArray() : new[] { "(not there before)" };
                if (off.Length == 0) whole++; else _faults.Add($"{when}: {v.name} is missing {string.Join(", ", off)}");
                Vector3 p = Camera.main.WorldToViewportPoint(v.transform.position + Vector3.up);
                if (p.z > 0f && p.x > 0f && p.x < 1f && p.y > 0f && p.y < 1f) seen++;
                // where he is, and whether anything of him is really drawn there
                var body = Parts(v).Where(x => x.enabled && x.gameObject.activeInHierarchy).ToArray();
                var big = body.OrderByDescending(x => x.bounds.size.sqrMagnitude).FirstOrDefault();
                Vector3 w = v.transform.position;
                _log.AppendLine($"    {v.name}: at {w.x:0.0} {w.y:0.00} {w.z:0.0}, picture {(p.x - 0.5f) * Camera.main.aspect / (W / (float)H) + 0.5f:0.00} {p.y:0.00}, {body.Length} parts drawn, scale {v.transform.lossyScale.y:0.00}, {(big == null ? "nothing" : $"{big.name} at {big.bounds.center.x:0.0} {big.bounds.center.y:0.0} {big.bounds.center.z:0.0}")}");
                if (formation && v.Puppet) _faults.Add($"{when}: {v.name} is still a puppet");
            }
            if (active != 14) _faults.Add($"{when}: {active} of 14 men active");
            var c = Camera.main.transform;
            _log.AppendLine($"    camera at {c.position.x:0.0} {c.position.y:0.0} {c.position.z:0.0}, turned {c.eulerAngles.x:0.0} down and {c.eulerAngles.y:0.0} round, lens {Camera.main.fieldOfView:0.0}");
            _log.AppendLine($"  {when}: {active} active, {whole} drawn whole, {seen} inside the picture");
        }

        /// <summary>The same moment from straight above, so that nobody can stand behind anybody.</summary>
        static void Above(string name, MatchPlayerView[] views)
        {
            var b = new Bounds(views[0].transform.position, Vector3.zero);
            foreach (var v in views) b.Encapsulate(v.transform.position);
            var cam = new GameObject("Above").AddComponent<Camera>();
            cam.CopyFrom(Camera.main); cam.enabled = false; cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(b.extents.z, b.extents.x * H / W) + 2f;
            cam.transform.SetPositionAndRotation(b.center + Vector3.up * 20f, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            Shot(name, cam);
            Object.Destroy(cam.gameObject);
        }

        static void Shot(string name, Camera cam = null)
        {
            if (cam == null) cam = Camera.main;
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);
            var old = cam.targetTexture; var was = RenderTexture.active;
            cam.targetTexture = rt; cam.aspect = W / (float)H; cam.Render(); cam.targetTexture = old; cam.ResetAspect();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes($"{Dir}/{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
