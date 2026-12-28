using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game.Art
{
    /// <summary>
    /// Draws play-call card diagrams from the real playbook and defense tables (the same numbers the simulation
    /// uses to line players up), so what the card shows is what the play does: formation, routes with arrow or
    /// sit ends, run paths and blocks; for defenses, alignment, rushers, man matchups and zone drops.
    /// </summary>
    public static class PlayArt
    {
        public static readonly Color Route1 = new Color(0.2f, 0.62f, 1f), Route2 = new Color(1f, 0.78f, 0.15f), Route3 = new Color(0.3f, 0.85f, 0.4f); // same as MatchControls.TargetColors
        static readonly Color Ink = new Color(0.94f, 0.96f, 1f), Faint = new Color(1f, 1f, 1f, 0.13f), RunInk = new Color(1f, 0.5f, 0.2f);
        static readonly Color DefInk = new Color(1f, 0.36f, 0.33f), ZoneInk = new Color(0.35f, 0.7f, 1f, 0.32f);

        const int W = 240, H = 240;
        const float X0 = -17f, X1 = 17f, Z0 = -8f, Z1 = 30f;

        sealed class Canvas
        {
            public readonly Color[] Px = new Color[W * H];
            public Canvas() { for (int i = 0; i < Px.Length; i++) Px[i] = new Color(0, 0, 0, 0); }

            public static Vector2 P(double x, double z) => new Vector2((float)((x - X0) / (X1 - X0) * W), (float)((z - Z0) / (Z1 - Z0) * H));

            void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= W || y >= H || a <= 0) return;
                a *= c.a;
                var d = Px[y * W + x];
                float oa = a + d.a * (1 - a);
                if (oa <= 0) return;
                Px[y * W + x] = new Color((c.r * a + d.r * d.a * (1 - a)) / oa, (c.g * a + d.g * d.a * (1 - a)) / oa, (c.b * a + d.b * d.a * (1 - a)) / oa, oa);
            }

            public void Line(Vector2 a, Vector2 b, float r, Color c)
            {
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 1), x1 = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 1);
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 1), y1 = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 1);
                Vector2 ab = b - a; float len2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(H - 1, y1); y++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(W - 1, x1); x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                        float d = Vector2.Distance(p, a + ab * t);
                        Blend(x, y, c, Mathf.Clamp01(r - d + 0.5f));
                    }
            }

            public void Disc(Vector2 c0, float r, Color c, float ring = 0f)
            {
                for (int y = Mathf.Max(0, (int)(c0.y - r - 2)); y <= Mathf.Min(H - 1, (int)(c0.y + r + 2)); y++)
                    for (int x = Mathf.Max(0, (int)(c0.x - r - 2)); x <= Mathf.Min(W - 1, (int)(c0.x + r + 2)); x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c0);
                        float a = Mathf.Clamp01(r - d + 0.5f);
                        if (ring > 0) a = Mathf.Min(a, Mathf.Clamp01(d - (r - ring) + 0.5f));
                        Blend(x, y, c, a);
                    }
            }

            public void Ex(Vector2 c0, float r, float w, Color c)
            {
                Line(c0 + new Vector2(-r, -r), c0 + new Vector2(r, r), w, c);
                Line(c0 + new Vector2(-r, r), c0 + new Vector2(r, -r), w, c);
            }

            public void Path(List<Vector2> pts, float w, Color c, bool arrow, bool sit)
            {
                for (int i = 0; i + 1 < pts.Count; i++) Line(pts[i], pts[i + 1], w, c);
                if (pts.Count < 2) return;
                Vector2 e = pts[pts.Count - 1], dir = (e - pts[pts.Count - 2]).normalized, n = new Vector2(-dir.y, dir.x);
                if (sit) Line(e - n * 7f, e + n * 7f, w, c);
                else if (arrow) { Line(e, e - dir * 9f + n * 6f, w, c); Line(e, e - dir * 9f - n * 6f, w, c); }
            }

            public Texture2D Bake(string name)
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = name };
                t.SetPixels(Px);
                t.Apply(true, true);
                return t;
            }
        }

        static void Field(Canvas cv)
        {
            for (int z = -5; z <= 30; z += 5) cv.Line(Canvas.P(X0, z), Canvas.P(X1, z), z == 0 ? 1.6f : 0.6f, z == 0 ? new Color(1, 1, 1, 0.45f) : Faint);
        }

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>Offensive play diagram: blue = receiver 1 (X), yellow = 2 (Z), green = back.</summary>
        public static Texture2D Offense(OffPlay pl, bool flip = false)
        {
            string key = (flip ? "of_" : "o_") + pl.Id;
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var cv = new Canvas();
            Field(cv);
            var fm = Playbook.Form(pl.Form);
            double s = flip ? -1 : 1; const double bx = 0, L = 0;
            double pXx = bx + s * fm.Xx, pXz = L + fm.Xz, pZx = bx + s * fm.Zx, pZz = L + fm.Zz, pRx = bx + s * fm.RBx, pRz = L + fm.RBz;
            float dot = 7.5f;

            List<Vector2> Route(Leg[] legs, double px, double pz, bool backfield)
            {
                var pts = new List<Vector2> { Canvas.P(px, pz) };
                if (legs == null) return pts;
                double inw = System.Math.Abs(px - bx) < 0.5 ? s : System.Math.Sign(bx - px);
                foreach (var l in legs) pts.Add(Canvas.P(backfield ? px + s * l.In : px + inw * l.In, pz + l.Fwd));
                return pts;
            }

            if (pl.Chain != null)
            {
                // a trick play: the ball's whole way in the run's ink, hand to hand; the fakes after a hand-off stay faint
                double sd = s * pl.Side; var hand = new Color(1, 1, 1, 0.5f);
                Vector2 At(double lat, double depth) => Canvas.P(bx + sd * lat, L + depth);
                Leg[] After(OffRole r) => r == OffRole.X ? pl.XPath : r == OffRole.Z ? pl.ZPath : r == OffRole.RB ? pl.RunPath : null;
                Vector2 Start(OffRole r) => r == OffRole.X ? Canvas.P(pXx, pXz) : r == OffRole.Z ? Canvas.P(pZx, pZz) : r == OffRole.RB ? Canvas.P(pRx, pRz) : Canvas.P(bx, L + fm.QB);
                var from = Canvas.P(bx, L + fm.QB);
                for (int k = 0; k < pl.Chain.Length; k++)
                {
                    var ex = pl.Chain[k]; var spot = At(ex.Lat, ex.Depth); bool last = k == pl.Chain.Length - 1;
                    var run = new List<Vector2> { Start(ex.To), spot };
                    if (ex.To == OffRole.QB) run = new List<Vector2> { spot, from };   // the toss back
                    else if (last) foreach (var l in After(ex.To)) run.Add(At(l.In, l.Fwd));
                    cv.Path(run, last ? 3.2f : 2f, last ? RunInk : hand, last, false);
                    cv.Disc(spot, 4f, RunInk);
                }
                if (pl.X != null) cv.Path(Route(pl.X, pXx, pXz, false), 2.6f, Route1, true, pl.EndX == RouteEnd.Sit);
                else if (pl.XPath == null) cv.Path(new List<Vector2> { Canvas.P(pXx, pXz), Canvas.P(pXx - s * 1.5, pXz + 3.5) }, 2.2f, Route1, false, true);
                if (pl.Z != null) cv.Path(Route(pl.Z, pZx, pZz, false), 2.6f, Route2, true, pl.EndZ == RouteEnd.Sit);
                if (pl.TrickPass && pl.Last == OffRole.Z)
                {
                    // the back slips out after his hand-off: he is a receiver too
                    var slip = new List<Vector2> { At(pl.Chain[1].Lat, pl.Chain[1].Depth) }; foreach (var l in pl.RunPath) slip.Add(At(l.In, l.Fwd));
                    cv.Path(slip, 2.6f, Route3, true, false);
                }
            }
            else if (pl.Type == PlayType.Pass)
            {
                if (pl.PlayAction)
                {
                    var fake = new List<Vector2> { Canvas.P(pRx, pRz), Canvas.P(bx + s * 0.3, L - 3.2) };
                    cv.Path(fake, 1.4f, new Color(1, 1, 1, 0.5f), false, false);
                }
                cv.Path(Route(pl.X, pXx, pXz, false), 2.6f, Route1, true, pl.EndX == RouteEnd.Sit);
                cv.Path(Route(pl.Z, pZx, pZz, false), 2.6f, Route2, true, pl.EndZ == RouteEnd.Sit);
                cv.Path(Route(pl.RB, pRx, pRz, !fm.RbWide), 2.6f, Route3, true, pl.EndRB == RouteEnd.Sit);
            }
            else
            {
                var path = new List<Vector2> { Canvas.P(pRx, pRz) };
                double sd = s * pl.Side;
                foreach (var leg in pl.RunPath) path.Add(Canvas.P(bx + sd * leg.In, L + leg.Fwd));
                cv.Path(path, 3.2f, RunInk, true, false);
                // receivers block the corners: short stubs with a T
                cv.Path(new List<Vector2> { Canvas.P(pXx, pXz), Canvas.P(pXx - s * 1.5, pXz + 3.5) }, 2.2f, Route1, false, true);
                cv.Path(new List<Vector2> { Canvas.P(pZx, pZz), Canvas.P(pZx + s * 1.5, pZz + 3.5) }, 2.2f, Route2, false, true);
            }
            // linemen block stubs and the formation
            foreach (double lx in new[] { bx - 1.15, bx, bx + 1.15 })
            {
                cv.Line(Canvas.P(lx, L - 0.9), Canvas.P(lx, L + 1.4), 1.6f, Ink);
                cv.Line(Canvas.P(lx - 0.5, L + 1.4), Canvas.P(lx + 0.5, L + 1.4), 1.6f, Ink);
                cv.Disc(Canvas.P(lx, L - 0.9), dot, Ink, 2.4f);
            }
            cv.Disc(Canvas.P(bx, L + fm.QB), dot, Ink);
            cv.Disc(Canvas.P(pXx, pXz), dot, Route1);
            cv.Disc(Canvas.P(pZx, pZz), dot, Route2);
            cv.Disc(Canvas.P(pRx, pRz), dot, pl.Last == OffRole.RB ? RunInk : Route3);
            var tex = cv.Bake("Play_" + pl.Id + (flip ? "_flip" : ""));
            Cache[key] = tex;
            return tex;
        }

        /// <summary>Defensive call diagram against a standard shotgun look.</summary>
        public static Texture2D Defense(DefCall call)
        {
            if (Cache.TryGetValue("d_" + call.Id, out var cached) && cached != null) return cached;
            var cv = new Canvas();
            Field(cv);
            var fm = Playbook.Formations["gun"];
            double L = 6, s = 1, bx = 0; // line drawn a little up so deep zones fit
            double pXx = fm.Xx, pZx = fm.Zx, pRx = fm.RBx;
            var ctx = new AlignCtx { Bx = bx, L = L, S = s, Xx = pXx, Zx = pZx };
            var recX = new double[Roles.Count]; var recZ = new double[Roles.Count];
            recX[(int)OffRole.X] = pXx; recZ[(int)OffRole.X] = L + fm.Xz;
            recX[(int)OffRole.Z] = pZx; recZ[(int)OffRole.Z] = L + fm.Zz;
            recX[(int)OffRole.RB] = pRx; recZ[(int)OffRole.RB] = L + fm.RBz;
            recX[(int)OffRole.QB] = bx; recZ[(int)OffRole.QB] = L + fm.QB;
            // offense, faint
            var faintO = new Color(1, 1, 1, 0.35f);
            foreach (double lx in new[] { bx - 1.15, bx, bx + 1.15 }) cv.Disc(Canvas.P(lx, L - 0.9), 6f, faintO, 2f);
            cv.Disc(Canvas.P(bx, L + fm.QB), 6f, faintO, 2f);
            for (int r = 4; r <= 6; r++) cv.Disc(Canvas.P(recX[r], recZ[r]), 6f, faintO, 2f);
            // zones first (under everything)
            for (int i = 0; i < Roles.Count; i++)
            {
                var job = call.Jobs[i];
                if (job.Type != JobType.Zone) continue;
                var lm = DefenseCalls.Landmark(job, ctx, call);
                var c = job.Deep ? new Color(0.3f, 0.55f, 1f, 0.3f) : new Color(1f, 0.85f, 0.3f, 0.3f);
                cv.Disc(Canvas.P(lm.X, System.Math.Min(lm.Z, Z1 - 3)), job.Deep ? 30f : 22f, c);
            }
            for (int i = 0; i < Roles.Count; i++)
            {
                var job = call.Jobs[i];
                var al = DefenseCalls.Align((DefRole)i, job, ctx, recX, recZ, call);
                var p = Canvas.P(al.X, al.Z);
                switch (job.Type)
                {
                    case JobType.Rush:
                        if (job.Blitz)
                        {
                            // Dec 18: a blitzer's arrow runs his lane (the gap, or around the edge) and then bends
                            // to the passer; a delayed blitz starts with a short dashed creep
                            var lx = DefenseCalls.LaneX(job, ctx);
                            var rp = DefenseCalls.RushPoint(job, lx, L, L + fm.QB);
                            var pts = new List<Vector2> { p };
                            if (job.Delay)
                            {
                                var creep = Canvas.P(al.X + (lx - al.X) * 0.4, al.Z - 1.4);
                                Dashed(cv, p, creep, 2f, DefInk);
                                pts[0] = creep;
                            }
                            pts.Add(Canvas.P(rp.X, rp.Z));
                            pts.Add(Canvas.P(bx + (rp.X - bx) * 0.3, L + fm.QB + 1.2));
                            cv.Path(pts, 2.4f, DefInk, true, false);
                        }
                        else cv.Path(new List<Vector2> { p, Canvas.P(bx + (al.X - bx) * 0.35, L + fm.QB + 1.5) }, 2.4f, DefInk, true, false);
                        break;
                    case JobType.Man:
                        int on = (int)job.On;
                        var q = Canvas.P(recX[on], recZ[on] + 1.2);
                        Dashed(cv, p, q, 1.6f, new Color(1f, 1f, 1f, 0.75f));
                        break;
                    case JobType.Zone:
                    {
                        var lm = DefenseCalls.Landmark(job, ctx, call);
                        cv.Path(new List<Vector2> { p, Canvas.P(lm.X, System.Math.Min(lm.Z, Z1 - 3)) }, 2f, job.Deep ? new Color(0.45f, 0.7f, 1f) : new Color(1f, 0.85f, 0.3f), true, false);
                        break;
                    }
                    case JobType.Spy:
                        cv.Disc(Canvas.P(bx, L + fm.QB + 3), 10f, new Color(0.8f, 0.5f, 1f, 0.9f), 2f);
                        cv.Line(p, Canvas.P(bx, L + fm.QB + 3), 1.4f, new Color(0.8f, 0.5f, 1f, 0.9f));
                        break;
                }
                cv.Ex(p, 6f, 2.4f, job.Type == JobType.Rush ? DefInk : Ink);
            }
            var tex = cv.Bake("Def_" + call.Id);
            Cache["d_" + call.Id] = tex;
            return tex;
        }

        static void Dashed(Canvas cv, Vector2 a, Vector2 b, float w, Color c)
        {
            float len = Vector2.Distance(a, b);
            int n = Mathf.Max(1, (int)(len / 9f));
            for (int i = 0; i < n; i += 2)
                cv.Line(Vector2.Lerp(a, b, (float)i / n), Vector2.Lerp(a, b, Mathf.Min(1f, (float)(i + 1) / n)), w, c);
        }
    }
}
