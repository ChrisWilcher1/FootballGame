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

    public static void Run(uint seed, int games, bool each)
    {
        var slide = new[] { new List<float>(), new List<float>() }; var air = new int[2]; int frames = 0, wraps = 0;
        var bend = new List<float>(); var hand = new List<float>(); var pitch = new List<float>(); var chest = new List<float>(); var jump = new List<float>(); var under = new List<float>(); var twist = new List<float>(); int thru = 0;
        for (int g = 0; g < games; g++)
        {
            var s = new Stage(seed + (uint)g * 101); Player car = null, tk = null; Man[] men = null; var hip = new Vector3[2]; var hv = new Vector3[2]; int start = 0; var mine = new List<float>(); float bendMax = 0; Vector3 vt = default, vc = default; string how = "";
            var was = new Vector3[14]; for (int i = 0; i < 60 * 1500 && s.M.Phase != Phase.Final; i++)
            {
                for (int k = 0; k < 14; k++) was[k] = s.Views[k].Velocity;
                s.Step();
                var h = s.M.Ball.Holder; var by = h?.WrapBy;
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
                hand.Add(both == 2 ? 2 : both); pitch.Add(Vector3.Angle(R[0].Torso.up, Vector3.up));
                chest.Add((R[0].Torso.position + R[0].Torso.up * 0.25f - b).magnitude); if (chest[chest.Count - 1] < 0.25f) thru++;
                twist.Add(Vector3.Angle(R[1].Torso.up, Vector3.up));
            }
        }
        string F(List<float> l) { if (l.Count == 0) return "-"; var x = l.OrderBy(v => v).ToList(); return $"p10 {x[x.Count / 10]:0.00} median {x[x.Count / 2]:0.00} p90 {x[x.Count * 9 / 10]:0.00} max {x[x.Count - 1]:0.00}"; }
        Console.WriteLine($"{wraps} wraps, {frames} frames");
        for (int m = 0; m < 2; m++) Console.WriteLine($"{(m == 0 ? "tackler" : "runner ")} standing foot, yd/s: {F(slide[m])}; over 1 yd/s in {100.0 * slide[m].Count(v => v > 1f) / Math.Max(1, slide[m].Count):0}% of frames; both feet off the grass {100.0 * air[m] / Math.Max(1, frames):0}%");
        Console.WriteLine($"tackler's hands on the runner: both {100.0 * hand.Count(v => v > 1.5f) / Math.Max(1, frames):0}%, one {100.0 * hand.Count(v => v == 1f) / Math.Max(1, frames):0}%, none {100.0 * hand.Count(v => v == 0f) / Math.Max(1, frames):0}%\nelbow bend: {F(bend)}; nearly straight (<25) {100.0 * bend.Count(v => v < 25f) / Math.Max(1, bend.Count):0}%\ntackler's chest from upright: {F(pitch)}\nrunner's chest from upright: {F(twist)}\nchest to chest (m): {F(chest)}; under 0.25 {thru} frames\nhips' change of speed in one frame (m/s): {F(jump)}\nlowest ankle (m): {F(under)}");
    }
}
