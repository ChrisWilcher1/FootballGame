using System;
using System.Collections.Generic;
using System.Linq;
using FootballGame.Sim.Matches;
using FootballGame.Presentation.Players;
using UnityEngine;

/// <summary>What the eye sees when a runner is tackled: how fast his body stops, how far it carries, how alike the falls are.</summary>
public static class Stats
{
    public static void Run(uint seed, int games)
    {
        var stop = new List<float>(); var carry = new List<float>(); var peak = new List<float>(); var low = new List<float>(); var spread = new List<Vector3>(); var jumps = new List<(float, string)>(); int falls = 0, over = 0; var seen = new HashSet<(int, int, int)>(); var legs = new List<float>(); var odd = new List<string>(); var deep = new List<(float, string)>(); var settle = new List<float>(); var length = new List<float>(); var alive = new List<float>(); int calls = 0, lineupFrames = 0; var hop = new List<float>(); var hopAt = new List<(float, string)>(); int nearF = 0, thru = 0, merged = 0; var mergers = new HashSet<string>(); var trod = new List<string>(); int onHim = 0, upF = 0; var onMen = new HashSet<string>(); int lastTrod = -99; var bent = new List<float>(); var still = new float[14]; int inside = 0, frames = 0; float pop = 0;
        for (int g = 0; g < games; g++)
        {
            var s = new Stage(seed + (uint)g * 101) { Linger = 90 }; int who = -1, t = 0; var dn = new int[14]; Vector3 p0 = default, last = default; float v0 = 0, stopT = -1; bool was = false; var prevPos = new Vector3[14]; var J0 = new Vector3[14][]; var J1 = new Vector3[14][]; for (int k = 0; k < 14; k++) { J0[k] = new Vector3[15]; J1[k] = new Vector3[15]; } int poss = -1;
            for (int i = 0; i < 60 * 1500 && s.M.Phase != Phase.Final; i++)
            {
                var h = s.M.Ball.Holder; bool up = h != null && !h.B.Down; float v = 0; if (up && s.M.Phase == Phase.Live) v = s.Views[s.M.All.IndexOf(h)].Velocity.magnitude;
                s.Step();
                bool act = s.M.Phase == Phase.Live || s.M.Phase == Phase.Dead;
                for (int k = 0; k < 14; k++)
                {
                    var q = s.Views[k].Rig.Pelvis.position; if (act && was) pop = Math.Max(pop, (q - prevPos[k]).magnitude); prevPos[k] = q;
                    if (!act) continue;
                    var r = s.Views[k].Rig; low.Add(Math.Min(r.Head.position.y, Math.Min(r.Pelvis.position.y, ContactIK_Ankle(r))));
                    if (low[low.Count - 1] < -0.15f) deep.Add((low[low.Count - 1], $"seed {seed + (uint)g * 101} tick {s.M.TickNo} man {k} head {r.Head.position.y:0.00} hip {r.Pelvis.position.y:0.00} down={s.M.All[k].B.Down} act={s.M.All[k].Act} pose={s.Views[k].CurrentPose} {s.M.Phase}"));
                    // every man on the turf: 1 s after going down, is he lying there or still doing gymnastics?
                    dn[k] = s.M.All[k].B.Down ? dn[k] + 1 : 0; if (dn[k] > 0 && dn[k] < 60) bent.Add(Vector3.Angle(r.Head.up, r.Torso.up)); if (dn[k] == 36) still[k] = 0; if (dn[k] > 36 && dn[k] <= 72) { var c = J0[k]; var e = (r.ThighL.position + r.ThighR.position - c[0] - c[1]) * 0.5f; still[k] += ((ContactIK.Ankle(r, true) - c[13] - e).magnitude + (ContactIK.Ankle(r, false) - c[14] - e).magnitude + (r.Head.position - c[5] - e).magnitude) / 3f; if (dn[k] == 72) alive.Add(still[k]); } if (dn[k] == 1) falls++; if (dn[k] > 0 && dn[k] < 100 && r.Pelvis.position.y > r.Torso.position.y + r.Torso.up.y * 0.5f + 0.2f && Math.Max(ContactIK.Ankle(r, true).y, ContactIK.Ankle(r, false).y) > 0.75f) { over++; if (dn[k] != 0 && !seen.Contains((g, s.M.TickNo - dn[k], k))) seen.Add((g, s.M.TickNo - dn[k], k)); }
                    if (dn[k] == 60) { float hi = Math.Max(ContactIK.Ankle(r, true).y, ContactIK.Ankle(r, false).y), nk = r.Torso.position.y + r.Torso.up.y * 0.5f; legs.Add(hi); if (hi > 0.45f || nk > 0.6f) odd.Add($"{seed + (uint)g * 101}:{s.M.TickNo - 60} man {k} ankle {hi:0.00} neck {nk:0.00} act={s.M.All[k].Act}"); }
                }
                for (int k = 0; k < 14; k++)
                {
                    FootballGame.Presentation.Players.FallingBody.Read(s.Views[k].Rig, J1[k]);
                    if (act && was && poss == s.M.Poss) { int at = 0; float mv = 0; for (int q = 0; q < 15; q++) { float d = (J1[k][q] - J0[k][q]).magnitude; if (d > mv) { mv = d; at = q; } } jumps.Add((mv, $"seed {seed + (uint)g * 101} tick {s.M.TickNo} man {k} joint {at} down={s.M.All[k].B.Down} act={s.M.All[k].Act} {s.M.Phase}")); }
                    var tmp = J0[k]; J0[k] = J1[k]; J1[k] = tmp;
                }
                // the play-call screen comes up over the same field: nobody may hop
                if (s.M.Phase == Phase.PlayCall) { lineupFrames++; for (int k = 0; k < 14; k++) { var q = (J0[k][0] + J0[k][1]) * 0.5f - (J1[k][0] + J1[k][1]) * 0.5f; hop.Add(q.magnitude); if (q.magnitude > 0.15f) hopAt.Add((q.magnitude, $"{seed + (uint)g * 101}:{s.M.TickNo}/{k}")); } if (was) calls++; for (int k = 0; k < 14; k++) for (int o = k + 1; o < 14; o++) { var d = J0[k][2] - J0[o][2]; d.y = 0; if (d.magnitude < 0.33f && J0[k][5].y > 0.95f && J0[o][5].y > 0.95f) { merged++; mergers.Add($"call {seed}:{s.M.TickNo}/{k}+{o}"); } } }
                // after the whistle: two men on their feet (or getting there) in the same spot
                if (s.M.Phase == Phase.Dead && s.M.PhaseT > 0.9) for (int k = 0; k < 14; k++) for (int o = k + 1; o < 14; o++)
                {
                    var A = J0[k]; var B = J0[o]; if (A[5].y < 0.95f || B[5].y < 0.95f) continue;
                    var d = A[2] - B[2]; d.y = 0; if (d.magnitude < 0.33f) { merged++; mergers.Add($"{seed + (uint)g * 101}:{s.M.TickNo - (int)(s.M.PhaseT * 60)}/{k}+{o}"); }
                }
                // after the whistle: a man on his feet with a shoe inside a man lying on the turf
                if ((s.M.Phase == Phase.Dead || s.M.Phase == Phase.PlayCall) && s.M.PhaseT > 0.3) for (int k = 0; k < 14; k++)
                {
                    if (J0[k][5].y < 1.1f) continue;
                    upF++; bool on = false;
                    for (int o = 0; o < 14; o++)
                    {
                        if (o == k || J0[o][5].y > 0.6f) continue;
                        for (int L = 0; L < 2 && !on; L++) for (int w = 0; w <= 6; w++) if ((Vector3.Lerp(J0[o][2], J0[o][5], w / 6f) - J0[k][13 + L]).magnitude < 0.2f) { on = true; onMen.Add($"{seed + (uint)g * 101}:{s.M.TickNo - (int)(s.M.PhaseT * 60)}/{k}on{o}"); break; }
                    }
                    if (on) onHim++;
                }
                // the runner's shins and feet against every man on the turf: does he wade through them?
                if (h != null && !h.B.Down && s.M.Phase == Phase.Live)
                {
                    int c = s.M.All.IndexOf(h); var a = J0[c];
                    for (int k = 0; k < 14; k++)
                    {
                        if (k == c || !s.M.All[k].B.Down) continue;
                        var b = J0[k]; if ((s.Views[k].transform.position - s.Views[c].transform.position).magnitude > 2f) continue;
                        nearF++; float gap = 9f;
                        for (int L = 0; L < 2; L++) for (int u = 0; u <= 4; u++)
                        {
                            var q = Vector3.Lerp(a[11 + L], a[13 + L], u / 4f);
                            void Seg(int x, int y, float rad) { for (int w = 0; w <= 6; w++) gap = Math.Min(gap, (Vector3.Lerp(b[x], b[y], w / 6f) - q).magnitude - rad - 0.05f); }
                            Seg(2, 5, 0.13f); Seg(0, 1, 0.11f); Seg(0, 11, 0.07f); Seg(1, 12, 0.07f); Seg(5, 6, 0.11f); Seg(11, 13, 0.05f); Seg(12, 14, 0.05f);
                        }
                        if (gap < -0.03f) { thru++; if (s.M.TickNo - lastTrod > 60) trod.Add($"{seed + (uint)g * 101}:{s.M.TickNo}"); lastTrod = s.M.TickNo; }
                    }
                }
                poss = s.M.Poss;
                was = act;
                if (up && h.B.Down && who < 0) { who = s.M.All.IndexOf(h); t = 0; v0 = v; p0 = last = s.Views[who].Rig.Pelvis.position; stopT = -1; }
                else if (who >= 0)
                {
                    t++; var p = s.Views[who].Rig.Pelvis.position; var d = p - last; d.y = 0; last = p;
                    if (t == 66 && act) { var r = s.Views[who].Rig; settle.Add(d.magnitude * 60); length.Add((r.Head.position - (ContactIK.Ankle(r, true) + ContactIK.Ankle(r, false)) * 0.5f).magnitude); }
                    if (stopT < 0 && d.magnitude * 60 < 0.4f) stopT = t / 60f;
                    for (int k = 0; k < 14; k++) if (k != who) { frames++; if ((s.Views[k].Rig.Torso.position - s.Views[who].Rig.Torso.position).magnitude < 0.2f) inside++; }
                    if (t == 67 || !act)
                    {
                        if (v0 > 3f) { var c = p - p0; c.y = 0; carry.Add(c.magnitude); stop.Add(stopT < 0 ? 1 : stopT); var hd = s.Views[who].Rig.Head.position - p; spread.Add(Quaternion.Inverse(s.Views[who].transform.rotation) * hd.normalized); }
                        who = -1;
                    }
                }
            }
        }
        string F(List<float> l) { l.Sort(); return l.Count == 0 ? "-" : $"p10 {l[l.Count / 10]:0.00} median {l[l.Count / 2]:0.00} p90 {l[l.Count * 9 / 10]:0.00} max {l[l.Count - 1]:0.00}"; }
        var mean = spread.Aggregate(Vector3.zero, (x, y) => x + y) / Math.Max(1, spread.Count);
        Console.WriteLine($"tackles at speed {stop.Count}\nseconds until his body stops: {F(stop)}\nmeters carried after contact: {F(carry)}\nfall variety (0 all alike .. 1 every way): {1 - mean.magnitude:0.00}\nother chest inside his: {inside * 100.0 / Math.Max(1, frames):0.00}% of frames\nlowest joint: min {low.Min():0.00} p0.1% {low.OrderBy(x => x).ElementAt(low.Count / 1000):0.00}\nbiggest one-frame jump {pop:0.00} m");
        Console.WriteLine($"falling bodies: average {FootballGame.Game.ContactDirector.TotalMs / Math.Max(1, FootballGame.Game.ContactDirector.Frames):0.000} ms a frame, worst {FootballGame.Game.ContactDirector.WorstMs:0.00} ms, {FootballGame.Game.ContactDirector.Slow} frames over 2 ms");
        Console.WriteLine($"speed 1.1 s after going down (m/s): {F(settle)}\nneck to ankles then (standing 1.4 m): {F(length)}");
        Console.WriteLine($"hop when the play-call screen comes up: {F(hop)}; {hopAt.Count} over 0.15 m in {lineupFrames} frames of {calls} calls: {string.Join(" ", hopAt.Take(6).Select(x => x.Item2 + $"={x.Item1:0.00}"))}");
        Console.WriteLine($"standing inside each other after the whistle: {merged} frames, {mergers.Count} pairs: {string.Join(" ", mergers.Take(8))}");
        Console.WriteLine($"standing on a downed man after the whistle: {onHim} of {upF} frames, {onMen.Count} times: {string.Join(" ", onMen.Take(8))}");
        Console.WriteLine($"runner legs through a man on the turf: {thru} of {nearF} close frames, {trod.Count} times: {string.Join(" ", trod)}");
        Console.WriteLine($"neck bent from the chest while down (degrees): {F(bent)}, over 50: {bent.Count(x => x > 50f) * 100f / Math.Max(1, bent.Count):0.0}% of frames");
        Console.WriteLine($"feet and head move on the turf, 0.6 to 1.2 s after going down (m): {F(alive)}");
        Console.WriteLine($"upside down: {seen.Count} of {falls} falls, {over / 60f / Math.Max(1, seen.Count):0.00} s each: {string.Join(" ", seen.Take(12))}");
        Console.WriteLine($"highest ankle 1 s after going down: {F(legs)}; odd ones {odd.Count} of {legs.Count}"); foreach (var o in odd.Take(14)) Console.WriteLine("  odd " + o);
        foreach (var j in deep.OrderBy(x => x.Item1).Take(5)) Console.WriteLine($"  under the turf {j.Item1:0.00}: {j.Item2}"); Console.WriteLine($"  frames under -0.15: {deep.Count} of {low.Count}");
        foreach (var j in jumps.OrderByDescending(x => x.Item1).Take(12)) Console.WriteLine($"  jump {j.Item1:0.00} m: {j.Item2}");
    }
    static float ContactIK_Ankle(FootballGame.Presentation.Players.PlayerRig r) => Math.Min(FootballGame.Presentation.Players.ContactIK.Ankle(r, true).y, FootballGame.Presentation.Players.ContactIK.Ankle(r, false).y);
}
