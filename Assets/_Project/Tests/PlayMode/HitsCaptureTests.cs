using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Films the contact of real CPU games (Dec 21): each tackle, big hit, pile-on and bump as a strip of eight stills from
    /// beside it, and the same moments from the broadcast camera. Writes Logs/hits/*.png and Logs/hits_report.txt, with
    /// what the falling bodies cost per frame.
    /// </summary>
    public class HitsCaptureTests
    {
        static readonly Dictionary<string, int> Want = new Dictionary<string, int> { { "tackle_fall", 8 }, { "tackle_big", 3 }, { "pile_on", 3 }, { "bump", 3 }, { "tackle_broken", 2 }, { "td_floss", 1 }, { "td_cwalk", 1 }, { "td_rally", 1 } };
        const int W = 480, H = 300, Stills = 8;
        const float Every = 0.18f;

        sealed class Film { public string Name; public Transform Who; public Vector3 Side; public float From; public int Shot; public Texture2D Near, Wide; }
        readonly List<Film> _films = new List<Film>();
        readonly Dictionary<string, int> _taken = new Dictionary<string, int>();
        float _now;

        [UnityTest, Timeout(1800000)]
        public IEnumerator FilmTheHits()
        {
            Directory.CreateDirectory("Logs/hits");
            GameplayLog.Clear(); GameplayLog.OnEvent += OnEvent;
            MatchRunner.Autoplay = true; ContactDirector.WorstMs = 0f; ContactDirector.TotalMs = 0f; ContactDirector.Frames = ContactDirector.Slow = 0;
            float volume = AudioListener.volume, wall = Time.realtimeSinceStartup; AudioListener.volume = 0f;
            int capture = Time.captureFramerate; Time.captureFramerate = 60;
            var report = new StringBuilder();
            try
            {
                for (int game = 0; game < 3 && !Done() && Time.realtimeSinceStartup - wall < 900f; game++)
                {
                    MatchRunner.SeedOverride = (uint)(2112 + game * 7919);
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return null;
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    Assert.IsNotNull(runner);
                    var mf = typeof(MatchRunner).GetField("_m", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    while (!Done() && Time.realtimeSinceStartup - wall < 900f)
                    {
                        yield return null;
                        _now += Time.deltaTime;
                        Roll();
                        if (mf?.GetValue(runner) is Match m && m.Phase == Phase.Final) break;
                    }
                    _films.Clear();
                }
            }
            finally
            {
                GameplayLog.OnEvent -= OnEvent; MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                AudioListener.volume = volume; Time.captureFramerate = capture;
            }
            report.AppendLine($"contact cost per frame: average {ContactDirector.TotalMs / Mathf.Max(1, ContactDirector.Frames):0.000} ms, worst {ContactDirector.WorstMs:0.00} ms, {ContactDirector.Slow} frames over 2 ms, of {ContactDirector.Frames}");
            foreach (var k in GameplayLog.Counts.OrderBy(k => k.Key)) if (!k.Key.StartsWith("say:")) report.AppendLine($"{k.Key}: {k.Value}");
            File.WriteAllText("Logs/hits_report.txt", report.ToString());
            Assert.Greater(GameplayLog.Counts.TryGetValue("tackle_fall", out int falls) ? falls : 0, 0, "no tackle ever became a falling body");
        }

        bool Done() => _films.Count == 0 && Want.All(w => _taken.TryGetValue(w.Key, out int n) && n >= w.Value);

        void OnEvent(string kind, Vector3 at)
        {
            if (!Want.TryGetValue(kind, out int want) || GameplayLog.Follow == null || _films.Count >= 2) return;
            _taken.TryGetValue(kind, out int n);
            if (n >= want) return;
            _taken[kind] = n + 1;
            Texture2D Strip() => new Texture2D(W * Stills, H, TextureFormat.RGB24, false);
            _films.Add(new Film { Name = $"{kind}_{n + 1}", Who = GameplayLog.Follow, Side = GameplayLog.Follow.right, From = _now, Near = Strip(), Wide = Strip() });
        }

        void Roll()
        {
            for (int i = _films.Count - 1; i >= 0; i--)
            {
                var f = _films[i];
                float every = f.Name.StartsWith("td_") ? 0.3f : Every;
                if (_now < f.From + f.Shot * every || f.Who == null || Camera.main == null) continue;
                Vector3 at = f.Who.position; at.y = 0f; Vector3 side = f.Side; side.y = 0f; side.Normalize();
                Still(Side(at + side * 4.2f + Vector3.up * 1.5f, at + Vector3.up * 0.7f), f.Near, f.Shot);
                Still(Camera.main, f.Wide, f.Shot);
                if (++f.Shot < Stills) continue;
                f.Near.Apply(); f.Wide.Apply();
                File.WriteAllBytes($"Logs/hits/{f.Name}_side.png", f.Near.EncodeToPNG());
                File.WriteAllBytes($"Logs/hits/{f.Name}_broadcast.png", f.Wide.EncodeToPNG());
                Object.Destroy(f.Near); Object.Destroy(f.Wide);
                _films.RemoveAt(i);
            }
        }

        static Camera _side;
        static Camera Side(Vector3 from, Vector3 look)
        {
            if (_side == null) { _side = new GameObject("HitsCam").AddComponent<Camera>(); _side.CopyFrom(Camera.main); _side.enabled = false; _side.fieldOfView = 45f; }
            _side.transform.position = from; _side.transform.LookAt(look);
            return _side;
        }

        static void Still(Camera cam, Texture2D strip, int k)
        {
            var rt = RenderTexture.GetTemporary(W, H, 24); var old = cam.targetTexture; var was = RenderTexture.active;
            cam.targetTexture = rt; cam.aspect = W / (float)H; cam.Render(); cam.targetTexture = old; cam.ResetAspect();
            RenderTexture.active = rt; strip.ReadPixels(new Rect(0, 0, W, H), k * W, 0); RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
