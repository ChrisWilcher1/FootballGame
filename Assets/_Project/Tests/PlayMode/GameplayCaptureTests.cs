using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// Plays real CPU-vs-CPU games in the Match scene with the full broadcast presentation and proves each animation
    /// actually triggers in gameplay: every time the presentation directors play something for the first couple of
    /// times (a block, a shed move, a tackle, a catch, a breakup, a stiff arm, each touchdown celebration, the
    /// three-point stance) it photographs it from a close camera at three moments, plus the broadcast camera.
    /// Writes Logs/gameplay/ (one PNG per shot), Logs/gameplay_sheet.png (one row per animation) and
    /// Logs/gameplay_report.txt (counts, what never happened, and the order of voices after each touchdown).
    /// Never fails on a missing animation (a game may simply not produce one); the report says what was missing.
    /// </summary>
    public class GameplayCaptureTests
    {
        static readonly string[] Wanted =
        {
            "presnap_stance", "block_engaged", "shed_swim", "shed_rip", "shed_bull", "tackle_wrap", "tackle_broken",
            "catch_hands", "catch_contested", "breakup_swat", "stiff_arm", "td_floss", "td_cwalk", "td_rally",
            "kick_kickoff", "punt_drop", "kick_punt", "kick_fg", "kick_return", "punt_return",
            "tackle_wrap_drive", "jam_handfight", "jam_reroute", "jam_whiff",
        };
        const int PerKind = 2, Cell = 384;
        static readonly float[] Close = { 0.12f, 0.4f, 0.8f };

        struct Shot { public string Kind; public int N; public Vector3 At, Aux; public Transform Follow, Follow2; public float When; public int Idx; public bool Broadcast; }

        readonly List<Shot> _pending = new List<Shot>();
        readonly Dictionary<string, int> _taken = new Dictionary<string, int>();
        readonly Dictionary<string, Texture2D[]> _first = new Dictionary<string, Texture2D[]>();
        readonly StringBuilder _timeline = new StringBuilder();
        float _now;

        [UnityTest, Timeout(3600000)]
        public IEnumerator PlayGamesAndCaptureEveryAnimation()
        {
            Directory.CreateDirectory("Logs/gameplay");
            GameplayLog.Clear();
            GameplayLog.OnEvent += OnEvent;
            MatchRunner.Autoplay = true;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;   // silent test runs: calls still play and log, nothing reaches the speakers
            float wallStart = Time.realtimeSinceStartup;
            try
            {
                for (int game = 0; game < 6 && !AllDone() && Time.realtimeSinceStartup - wallStart < 2400f; game++)
                {
                    MatchRunner.SeedOverride = (uint)(4242 + game * 7919);
                    _timeline.AppendLine($"--- game {game + 1}, seed {MatchRunner.SeedOverride}");
                    yield return SceneManager.LoadSceneAsync("Match");
                    yield return null;
                    var runner = Object.FindFirstObjectByType<MatchRunner>();
                    Assert.IsNotNull(runner, "Match scene has no MatchRunner");
                    float gameStart = _now;
                    while (!AllDone() && _now - gameStart < 900f && Time.realtimeSinceStartup - wallStart < 2400f)
                    {
                        yield return null;
                        _now += Time.deltaTime;
                        TakeDueShots();
                        if (IsFinal(runner)) break;
                    }
                    var gm = typeof(MatchRunner).GetField("_m", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(runner) as Match;
                    if (gm != null) _timeline.AppendLine($"--- game {game + 1} ended: phase {gm.Phase}, half {gm.Half}, clock {gm.Clock:0}, score {gm.Score.H}-{gm.Score.A}, ticks {gm.TickNo}");
                }
            }
            finally
            {
                GameplayLog.OnEvent -= OnEvent;
                MatchRunner.Autoplay = false;
                AudioListener.volume = oldVolume;
                MatchRunner.SeedOverride = 0;
            }
            WriteSheet();
            WriteReport();
        }

        static bool IsFinal(MatchRunner r)
        {
            var f = typeof(MatchRunner).GetField("_m", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var m = f?.GetValue(r) as Match;
            return m != null && m.Phase == Phase.Final;
        }

        bool AllDone() => Wanted.All(k => _taken.TryGetValue(k, out int n) && n >= PerKind) && _pending.Count == 0;

        void OnEvent(string kind, Vector3 at)
        {
            if (kind.StartsWith("say:") || kind.StartsWith("cut:") || kind.StartsWith("td_")) _timeline.AppendLine($"{_now,8:0.00}s  {kind}");
            string key = kind.StartsWith("td_rally_gather") ? null : kind;
            if (key == null || !Wanted.Contains(key)) return;
            _taken.TryGetValue(key, out int n);
            if (n >= PerKind) return;
            _taken[key] = n + 1;
            bool td = key.StartsWith("td_");
            float[] times = key == "presnap_stance" ? new[] { 0.8f, 1.1f, 1.4f } : td ? new[] { 1.5f, 3.2f, 4.8f } : key == "punt_drop" ? new[] { 0.05f, 0.2f, 0.33f } : key.StartsWith("kick_") && key != "kick_return" ? new[] { 0.02f, 0.12f, 0.3f } : Close;
            for (int i = 0; i < times.Length; i++) _pending.Add(new Shot { Kind = key, N = n, At = at, Aux = GameplayLog.Aux, Follow = GameplayLog.Follow, Follow2 = GameplayLog.Follow2, When = _now + times[i], Idx = i });
            _pending.Add(new Shot { Kind = key, N = n, At = at, Aux = GameplayLog.Aux, Follow = GameplayLog.Follow, Follow2 = GameplayLog.Follow2, When = _now + times[1], Idx = 3, Broadcast = true });
        }

        void TakeDueShots()
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var s = _pending[i];
                if (_now < s.When) continue;
                _pending.RemoveAt(i);
                Vector3 at = s.Follow != null ? s.Follow.position : s.At;
                Texture2D tex;
                if (s.Broadcast) tex = RenderMain();
                else if (s.Kind == "presnap_stance") tex = RenderStance(at, s.Follow2 != null ? s.Follow2.position : s.Aux);
                else if (s.Kind.StartsWith("td_")) tex = RenderFront(at, s.Follow != null ? s.Follow.forward : Vector3.forward, s.Kind == "td_rally");
                else if (s.Kind.EndsWith("_return") && s.Follow != null) tex = RenderCarrySide(at, s.Follow);
                else if (s.Follow2 != null) tex = RenderPair(at, s.Follow2.position);
                else tex = RenderClose(at, false);
                if (tex == null) continue;
                File.WriteAllBytes($"Logs/gameplay/{s.Kind}_{s.N + 1}_{(s.Broadcast ? "broadcast" : "close" + (s.Idx + 1))}.png", tex.EncodeToPNG());
                if (s.N == 0)
                {
                    if (!_first.TryGetValue(s.Kind, out var row)) _first[s.Kind] = row = new Texture2D[4];
                    row[s.Idx] = tex;
                }
                else Object.Destroy(tex);
            }
        }

        static Texture2D RenderMain()
        {
            var cam = Camera.main;
            return cam == null ? null : Render(cam);
        }

        static Camera _closeCam;
        static Texture2D RenderClose(Vector3 at, bool side)
        {
            var main = Camera.main;
            if (_closeCam == null)
            {
                _closeCam = new GameObject("CaptureCam").AddComponent<Camera>();
                if (main != null) _closeCam.CopyFrom(main);
                _closeCam.enabled = false;
                _closeCam.fieldOfView = 40f;
            }
            Vector3 off = side ? new Vector3(5.5f, 1.6f, 0.6f) : new Vector3(3.2f, 1.7f, 2.6f);
            _closeCam.transform.position = at + off;
            _closeCam.transform.LookAt(at + Vector3.up * (side ? 0.6f : 0.9f));
            return Render(_closeCam);
        }

        // the end lineman from outside the line, side-on and low, so nothing stands between camera and stance
        static Texture2D RenderStance(Vector3 guard, Vector3 center)
        {
            RenderClose(guard, false);   // makes sure the camera exists
            Vector3 outward = guard - center; outward.y = 0f;
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.right;
            _closeCam.transform.position = guard + outward * 3.4f + Vector3.up * 0.9f;
            _closeCam.transform.LookAt(guard + Vector3.up * 0.55f);
            return Render(_closeCam);
        }

        // the scorer from in front and a little to the side (wider for the rally, to see the group)
        static Texture2D RenderFront(Vector3 at, Vector3 fwd, bool wide)
        {
            RenderClose(at, false);
            fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float k = wide ? 2.2f : 1f;
            _closeCam.transform.position = at + fwd * (2.8f * k) + right * (1.0f * k) + Vector3.up * (1.3f + (wide ? 1.4f : 0f));
            _closeCam.transform.LookAt(at + Vector3.up * 1.0f);
            return Render(_closeCam);
        }

        // a ball carrier from his right side and a little ahead, where the ball is tucked
        static Texture2D RenderCarrySide(Vector3 at, Transform t)
        {
            RenderClose(at, false);
            Vector3 fwd = t.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            _closeCam.transform.position = at + right * 2.6f + fwd * 1.2f + Vector3.up * 1.35f;
            _closeCam.transform.LookAt(at + Vector3.up * 1.0f);
            return Render(_closeCam);
        }

        // two men in contact, from the side of the line between them, low and tight, so arms and hands read.
        // Of the two sides, take the one with the clearest view (no third body between the camera and the pair),
        // and back off as they separate so both stay in frame after a shed.
        static Texture2D RenderPair(Vector3 a, Vector3 b)
        {
            RenderClose(a, false);
            _closeCam.nearClipPlane = 0.25f;
            Vector3 mid = (a + b) * 0.5f, ab = b - a; ab.y = 0f;
            Vector3 side = ab.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, ab.normalized) : Vector3.right;
            float dist = 3.0f + Mathf.Clamp(ab.magnitude - 1f, 0f, 4f) * 0.9f;
            var bodies = Object.FindObjectsByType<MatchPlayerView>(FindObjectsSortMode.None);
            Vector3 best = mid + side * dist; float bestClear = -1f;
            foreach (float sgn in new[] { 1f, -1f })
            {
                foreach (float lift in new[] { 1.25f, 2.1f })
                {
                    Vector3 cam = mid + side * (dist * sgn) + Vector3.up * lift;
                    float clear = 99f;
                    foreach (var v in bodies)
                    {
                        if (v == null || !v.gameObject.activeInHierarchy) continue;
                        Vector3 p = v.transform.position;
                        if ((p - a).sqrMagnitude < 0.5f || (p - b).sqrMagnitude < 0.5f) continue;
                        Vector3 q = p + Vector3.up * 1f, seg = (mid + Vector3.up * 0.95f) - cam;
                        float t = Mathf.Clamp01(Vector3.Dot(q - cam, seg) / seg.sqrMagnitude);
                        clear = Mathf.Min(clear, Vector3.Distance(q, cam + seg * t));
                    }
                    clear -= lift > 2f ? 0.35f : 0f;   // prefer the low view when both are clear
                    if (clear > bestClear) { bestClear = clear; best = cam; }
                }
            }
            _closeCam.transform.position = best;
            _closeCam.transform.LookAt(mid + Vector3.up * 0.95f);
            return Render(_closeCam);
        }

        static Texture2D Render(Camera cam)
        {
            var rt = RenderTexture.GetTemporary(Cell, Cell, 24);
            var old = cam.targetTexture;
            float aspect = cam.aspect;
            cam.targetTexture = rt; cam.aspect = 1f;
            cam.Render();
            cam.targetTexture = old; cam.ResetAspect();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Cell, Cell, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        void WriteSheet()
        {
            var rows = Wanted.Where(k => _first.ContainsKey(k)).ToList();
            if (rows.Count == 0) return;
            var sheet = new Texture2D(Cell * 4, Cell * rows.Count, TextureFormat.RGB24, false);
            for (int r = 0; r < rows.Count; r++)
            {
                var row = _first[rows[r]];
                for (int c = 0; c < 4; c++)
                    if (row[c] != null) sheet.SetPixels(c * Cell, (rows.Count - 1 - r) * Cell, Cell, Cell, row[c].GetPixels());
            }
            sheet.Apply();
            File.WriteAllBytes("Logs/gameplay_sheet.png", sheet.EncodeToPNG());
            File.WriteAllText("Logs/gameplay_sheet.txt", "rows top to bottom: " + string.Join(", ", rows)
                + "\ncolumns: close camera at three moments after the event (touchdowns: the broadcast camera), then the broadcast camera\n");
        }

        void WriteReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("In-game animation capture");
            sb.AppendLine("counts (all events seen):");
            foreach (var kv in GameplayLog.Counts.OrderBy(k => k.Key)) sb.AppendLine($"  {kv.Key}: {kv.Value}");
            var missing = Wanted.Where(k => !GameplayLog.Counts.ContainsKey(k)).ToList();
            sb.AppendLine("never happened: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)));
            sb.AppendLine();
            sb.AppendLine("timeline (touchdown celebrations and every voice line, in order):");
            sb.Append(_timeline);
            File.WriteAllText("Logs/gameplay_report.txt", sb.ToString());
            Debug.Log("[GameplayCapture] " + sb);
        }
    }
}
