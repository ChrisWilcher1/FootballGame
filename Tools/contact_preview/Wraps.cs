using System;
using System.Collections.Generic;
using System.Linq;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using UnityEngine;

/// <summary>Wrap tackles in numbers: do the planted feet stay put, are the arms round the runner, does the hit move both men?
/// wraps [seed] [games], and a line for each wrap with a third argument.</summary>
public static class Wraps
{
    sealed class Man
    {
        public readonly Vector3[] Was = new Vector3[2]; public bool On;
        public readonly List<float> Slide = new List<float>();
        /// <summary>How fast the foot that carries him moves over the grass (yards a second): the slower of the shoes on the turf.</summary>
        public float Tick(PlayerRig r)
        {
            float best = -1f;
            for (int s = 0; s < 2; s++)
            {
                Vector3 a = ContactIK.Ankle(r, s == 0), d = a - Was[s]; d.y = 0f;
                if (On && a.y < 0.17f) { float v = d.magnitude * 60f / 0.9144f; if (best < 0f || v < best) best = v; }
                Was[s] = a;
            }
            On = true; return best;
        }
    }

    static float FromHim(PlayerRig t, PlayerRig c, int L)
    {
        Transform f = L == 0 ? t.ForearmL : t.ForearmR; Vector3 w = f.position + f.rotation * new Vector3(0, -ContactIK.Forearm, 0), lo = c.Pelvis.position, hi = c.Torso.position + c.Torso.up * 0.25f;
        return (w - Vector3.Lerp(lo, hi, Mathf.Clamp01(Vector3.Dot(w - lo, hi - lo) / (hi - lo).sqrMagnitude))).magnitude;
    }

    public static void Run(uint seed, int games, bool each)
    {
        var slide = new[] { new List<float>(), new List<float>() }; var air = new int[2]; int frames = 0, wraps = 0;
        var bend = new List<float>(); var hand = new List<float>(); var pitch = new List<float>(); var chest = new List<float>(); var jump = new List<float>(); var under = new List<float>(); var into = new List<float>(); var fallHand = new List<float>(); var fallBend = new List<float>(); var spring = new[] { new List<float>(), new List<float>() }; var gap = new float[2]; var twist = new List<float>(); int thru = 0;
        var worst = new SortedDictionary<string, List<(float V, string At)>>();
        void Bad(string what, float v, string at) { if (!worst.TryGetValue(what, out var l)) worst[what] = l = new List<(float V, string At)>(); l.Add((v, at)); }
        for (int g = 0; g < games; g++)
        {
            var s = new Stage(seed + (uint)g * 101); Player car = null, tk = null; Man[] men = null; var hip = new Vector3[2]; var hv = new Vector3[2]; int start = 0; var mine = new List<float>(); float bendMax = 0; Vector3 vt = default, vc = default; string how = "";
            var hj = new Vector3[2]; int hc = -1, ht = -1, since = 99; var was = new Vector3[14]; for (int i = 0; i < 60 * 1500 && s.M.Phase != Phase.Final; i++)
            {
                for (int k = 0; k < 14; k++) was[k] = s.Views[k].Velocity;
                s.Step();
                var h = s.M.Ball.Holder; var by = h?.WrapBy;
                // from the hit to half a second after it: does anyone pop?
                if (by != null && !h.B.Down)
                {
                    hc = s.M.All.IndexOf(h); ht = s.M.All.IndexOf(by);
                    if (since > 30) { hj[0] = s.Views[ht].Rig.Pelvis.position; hj[1] = s.Views[hc].Rig.Pelvis.position; }
                    since = 0;
                }
                else since++;
                if (hc >= 0 && since <= 30) for (int m = 0; m < 2; m++)
                {
                    var q = s.Views[m == 0 ? ht : hc].Rig.Pelvis.position;
                    Bad((m == 0 ? "tackler" : "runner") + " moved in one frame, " + (since == 0 ? "in the wrap" : "after it"), (q - hj[m]).magnitude, $"{seed + (uint)g * 101}:{s.M.TickNo}"); hj[m] = q;
                }
                // the first quarter second of the fall: does he hang on?
                if (hc >= 0 && since > 0 && since <= 15 && s.M.All[hc].B.Down)
                {
                    var T = s.Views[ht].Rig; var C = s.Views[hc].Rig; Vector3 lo = C.Pelvis.position, hi = C.Torso.position + C.Torso.up * 0.25f;
                    for (int L = 0; L < 2; L++)
                    {
                        Transform f = L == 0 ? T.ForearmL : T.ForearmR; Vector3 w = f.position + f.rotation * new Vector3(0, -ContactIK.Forearm, 0);
                        fallHand.Add((w - Vector3.Lerp(lo, hi, Mathf.Clamp01(Vector3.Dot(w - lo, hi - lo) / (hi - lo).sqrMagnitude))).magnitude); fallBend.Add(Vector3.Angle(f.up, (L == 0 ? T.ArmL : T.ArmR).up));
                    }
                }
                // how much further from him each hand got in this one frame: the first of the fall, and those after it
                if (hc >= 0 && since <= 10)
                {
                    float most = -9f; int at = s.M.TickNo;
                    for (int L = 0; L < 2; L++) { float d = FromHim(s.Views[ht].Rig, s.Views[hc].Rig, L); most = Mathf.Max(most, d - gap[L]); gap[L] = d; }
                    if (since > 0 && s.M.All[hc].B.Down) { spring[since == 1 ? 0 : 1].Add(most); if (since == 1) Bad("a hand springs off him as they go down", most, $"{seed + (uint)g * 101}:{at}"); }
                }
                if (by == null || h.B.Down) { if (car != null && each) { mine.Sort(); Console.WriteLine($"{seed + (uint)g * 101} {start} {how} frames {s.M.TickNo - start} tackler foot {(mine.Count == 0 ? 0 : mine[mine.Count / 2]):0.0} yd/s"); } car = null; continue; }
                int c = s.M.All.IndexOf(h), t = s.M.All.IndexOf(by); var R = new[] { s.Views[t].Rig, s.Views[c].Rig };
                if (car != h || tk != by)
                {
                    car = h; tk = by; men = new[] { new Man(), new Man() }; wraps++; start = s.M.TickNo; mine.Clear();
                    vt = was[t]; vc = was[c]; Vector3 to = s.Views[t].transform.position - s.Views[c].transform.position; to.y = 0;
                    Vector3 rel = vt - vc; float gl = rel.magnitude > 0.1f ? Mathf.Abs(Vector3.Cross(to.normalized, rel.normalized).y) : 0f;
                    how = $"from {Vector3.Angle(to, vc.magnitude > 0.5f ? vc : s.Views[c].transform.forward):0} closing {rel.magnitude:0.0} m/s off-centre {gl:0.00} speed {vc.magnitude:0.0} breaks={h.WrapBreaks}";
                    men[0].Tick(R[0]); men[1].Tick(R[1]); hip[0] = R[0].Pelvis.position; hip[1] = R[1].Pelvis.position; continue;
                }
                frames++;
                for (int m = 0; m < 2; m++)
                {
                    float v = men[m].Tick(R[m]); if (v < 0f) air[m]++; else { slide[m].Add(v); if (m == 0) mine.Add(v); }
                    Vector3 d = R[m].Pelvis.position - hip[m]; hip[m] = R[m].Pelvis.position; jump.Add((d * 60f - hv[m]).magnitude); hv[m] = d * 60f;
                    under.Add(Mathf.Min(ContactIK.Ankle(R[m], true).y, ContactIK.Ankle(R[m], false).y));
                }
                Vector3 a = R[1].Pelvis.position, b = R[1].Torso.position + R[1].Torso.up * 0.25f; float near = 9f; int both = 0;
                foreach (bool left in new[] { true, false })
                {
                    var f = left ? R[0].ForearmL : R[0].ForearmR; var w = f.position + f.rotation * new Vector3(0, -ContactIK.Forearm, 0);
                    float q = Mathf.Clamp01(Vector3.Dot(w - a, b - a) / (b - a).sqrMagnitude), dd = (w - Vector3.Lerp(a, b, q)).magnitude; near = Mathf.Min(near, dd); if (dd < 0.36f) both++;
                    bend.Add(Vector3.Angle(-f.up, -(left ? R[0].ArmL : R[0].ArmR).up));
                }
                string here = $"{seed + (uint)g * 101}:{s.M.TickNo}+{s.M.TickNo - start}";
                Vector3 chestT = R[0].Torso.position + R[0].Torso.up * 0.25f, skullT = R[0].Head.position + R[0].Head.up * 0.14f, skullC = R[1].Head.position + R[1].Head.up * 0.14f;
                if (s.M.TickNo - start > 8) { Bad("hands off him after 8 frames", near, here); Bad("tackler upright after 8 frames", -Vector3.Angle(R[0].Torso.up, Vector3.up), here); }
                Bad("chests close", -(chestT - b).magnitude, here); Bad("helmets close", -(skullT - skullC).magnitude, here);
                Bad("tackler's helmet in the runner", -(skullT - Vector3.Lerp(a, b, Mathf.Clamp01(Vector3.Dot(skullT - a, b - a) / (b - a).sqrMagnitude))).magnitude, here);
                for (int m = 0; m < 2; m++)
                {
                    string who = m == 0 ? "tackler" : "runner";
                    Bad(who + " feet apart", Vector3.Distance(ContactIK.Ankle(R[m], true), ContactIK.Ankle(R[m], false)), here); Bad(who + " hips low", -R[m].Pelvis.position.y, here);
                    Bad(who + " in the air", Mathf.Min(ContactIK.Ankle(R[m], true).y, ContactIK.Ankle(R[m], false).y), here); Bad(who + " foot in the turf", -under[under.Count - 2 + m], here);
                }
                for (int k = 0; k < 14; k++) if (k != t && k != c && !s.M.All[k].B.Down) { var o = s.Views[k].Rig.Torso.position; Bad("another man inside them", -Mathf.Min((o - R[0].Torso.position).magnitude, (o - R[1].Torso.position).magnitude), here + "/" + k); }
                for (int L = 0; L < 2; L++)
                {
                    Transform f = L == 0 ? R[0].ForearmL : R[0].ForearmR; float d = 9f; Vector3 e = f.position, w = e + f.rotation * new Vector3(0, -ContactIK.Forearm, 0);
                    for (int q = 0; q <= 6; q++) { var z = Vector3.Lerp(e, w, q / 6f); d = Mathf.Min(d, (z - Vector3.Lerp(a, b, Mathf.Clamp01(Vector3.Dot(z - a, b - a) / (b - a).sqrMagnitude))).magnitude); }
                    into.Add(d);
                }
                hand.Add(both == 2 ? 2 : both); pitch.Add(Vector3.Angle(R[0].Torso.up, Vector3.up));
                chest.Add((R[0].Torso.position + R[0].Torso.up * 0.25f - b).magnitude); if (chest[chest.Count - 1] < 0.25f) thru++;
                twist.Add(Vector3.Angle(R[1].Torso.up, Vector3.up));
            }
        }
        string F(List<float> l) { if (l.Count == 0) return "-"; var x = l.OrderBy(v => v).ToList(); return $"p10 {x[x.Count / 10]:0.00} median {x[x.Count / 2]:0.00} p90 {x[x.Count * 9 / 10]:0.00} max {x[x.Count - 1]:0.00}"; }
        Console.WriteLine($"{wraps} wraps, {frames} frames");
        for (int m = 0; m < 2; m++) Console.WriteLine($"{(m == 0 ? "tackler" : "runner ")} standing foot, yd/s: {F(slide[m])}; over 1 yd/s in {100.0 * slide[m].Count(v => v > 1f) / Math.Max(1, slide[m].Count):0}% of frames; both feet off the grass {100.0 * air[m] / Math.Max(1, frames):0}%");
        Console.WriteLine($"tackler's hands on the runner: both {100.0 * hand.Count(v => v > 1.5f) / Math.Max(1, frames):0}%, one {100.0 * hand.Count(v => v == 1f) / Math.Max(1, frames):0}%, none {100.0 * hand.Count(v => v == 0f) / Math.Max(1, frames):0}%\nelbow bend: {F(bend)}; nearly straight (<25) {100.0 * bend.Count(v => v < 25f) / Math.Max(1, bend.Count):0}%\ntackler's chest from upright: {F(pitch)}\nrunner's chest from upright: {F(twist)}\nchest to chest (m): {F(chest)}; under 0.25 {thru} frames\nhips' change of speed in one frame (m/s): {F(jump)}\nlowest ankle (m): {F(under)}");
        Console.WriteLine($"forearm to the runner's spine (m): {F(into)}; under 0.10 {100.0 * into.Count(v => v < 0.1f) / Math.Max(1, into.Count):0}%\nfirst 0.25 s of the fall: hand to his spine {F(fallHand)}, still on him {100.0 * fallHand.Count(v => v < 0.36f) / Math.Max(1, fallHand.Count):0}%; elbow bend {F(fallBend)}, nearly straight {100.0 * fallBend.Count(v => v < 25f) / Math.Max(1, fallBend.Count):0}%");
        Console.WriteLine($"a hand's move away from him in one frame (m): first of the fall {F(spring[0])}, over 0.08 in {spring[0].Count(v => v > 0.08f)} of {spring[0].Count}; the next nine {F(spring[1])}");
        Console.WriteLine("worst, one a wrap (seed:tick+frames after the hit), and the level one frame in a hundred passes");
        foreach (var w in worst)
        {
            var l = w.Value.OrderByDescending(x => x.V).ToList(); var top = new List<string>(); var had = new HashSet<string>();
            foreach (var x in l) { var id = x.At.Split('+')[0].Split(':'); if (had.Add(id[0] + "/" + int.Parse(id[1]) / 60)) top.Add($"{x.At}={Mathf.Abs(x.V):0.00}"); if (top.Count == 6) break; }
            Console.WriteLine($"  {w.Key} [{Mathf.Abs(l[l.Count / 100].V):0.00}] {string.Join("  ", top)}");
        }
    }
}
