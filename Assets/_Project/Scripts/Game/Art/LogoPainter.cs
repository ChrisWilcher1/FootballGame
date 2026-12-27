using System.Collections.Generic;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game.Art
{
    /// <summary>
    /// Paints original team logos procedurally: a shaped badge (shield, circle, diamond, hexagon, rounded
    /// badge) with a border, an inner ring and slanted block monogram letters with an outline. The same sampler
    /// feeds UI textures, the midfield logo, end zones and helmet decals, so a team looks the same everywhere.
    /// </summary>
    public static class LogoPainter
    {
        public static Color C(uint rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        public static float Luma(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        /// <summary>Of the candidates, the color that stands out most against bg.</summary>
        public static Color Contrast(Color bg, params Color[] options)
        {
            Color best = Color.white; float bd = -1;
            foreach (var o in options)
            {
                float d = Mathf.Abs(Luma(o) - Luma(bg)) + 0.25f * (Mathf.Abs(o.r - bg.r) + Mathf.Abs(o.g - bg.g) + Mathf.Abs(o.b - bg.b));
                if (d > bd) { bd = d; best = o; }
            }
            return best;
        }

        static bool InShape(LogoShape s, float x, float y)
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            switch (s)
            {
                case LogoShape.Circle: return x * x + y * y <= 1f;
                case LogoShape.Diamond: return ax / 0.95f + ay <= 1f;
                case LogoShape.Hexagon: return ay <= 0.87f && ax * 0.866f + ay * 0.5f <= 0.87f;
                case LogoShape.Badge:
                {
                    const float h = 0.82f, r = 0.28f;
                    float qx = Mathf.Max(ax - (h - r), 0), qy = Mathf.Max(ay - (h + 0.08f - r), 0);
                    return ax <= h && ay <= h + 0.08f && qx * qx + qy * qy <= r * r;
                }
                default: // shield: flat top with notched corners, straight sides, curved point at the bottom
                {
                    if (y > 0.92f || ax > 0.84f) return false;
                    if (y > 0.72f && ax > 0.84f - (y - 0.72f)) return false;
                    if (y >= -0.15f) return true;
                    float t = (-0.15f - y) / 0.85f;
                    if (t > 1f) return false;
                    return ax <= 0.84f * Mathf.Pow(1f - t * t, 0.55f) * (1f - 0.25f * t);
                }
            }
        }

        /// <summary>Smallest scale k at which (x,y) is inside the shape (k &lt; 1: inside). Bisection; shapes are star-shaped.</summary>
        static float Scale(LogoShape s, float x, float y)
        {
            float lo = 0.01f, hi = 3f;
            if (!InShape(s, x / hi, y / hi)) return hi;
            for (int i = 0; i < 14; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (InShape(s, x / mid, y / mid)) hi = mid; else lo = mid;
            }
            return hi;
        }

        public struct Palette { public Color Border, Ring, Fill, Letter, Outline; }

        public static Palette Colors(TeamStyle s)
        {
            Color p = C(s.Primary), sec = C(s.Secondary), acc = C(s.Accent);
            var pal = new Palette { Fill = p, Ring = sec };
            pal.Letter = Contrast(p, acc, sec, Color.white);
            pal.Outline = Contrast(pal.Letter, sec, p, Color.black);
            pal.Border = Contrast(sec, acc, p, Color.white);
            return pal;
        }

        static readonly Dictionary<string, Texture2D> Emblems = new Dictionary<string, Texture2D>();

        /// <summary>
        /// Dec 18 (Chris: each team should have its own logo, not just its initial): the league's ten teams have a
        /// drawn mascot emblem, Resources/Logos/{Abbr}.bytes (a 512 px PNG on a transparent background, stored as
        /// .bytes because *.png goes through Git LFS). Teams without one (career tier opponents) keep the painted
        /// monogram badge. Readable, so the helmet, midfield and banner painters can sample it too.
        /// </summary>
        public static Texture2D Emblem(TeamStyle s)
        {
            if (s == null || string.IsNullOrEmpty(s.Abbr)) return null;
            if (Emblems.TryGetValue(s.Abbr, out var t)) return t;
            t = null;
            var bytes = Resources.Load<TextAsset>("Logos/" + s.Abbr);
            if (bytes != null && InLeague(s))
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Emblem_" + s.Abbr };
                if (t.LoadImage(bytes.bytes, false)) { t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 2; }
                else t = null;
            }
            Emblems[s.Abbr] = t;
            return t;
        }

        static bool InLeague(TeamStyle s)
        {
            foreach (var t in League.Teams) if (t.Abbr == s.Abbr && t.Name == s.Name) return true;
            return false;
        }

        /// <summary>Logo color at (x,y) in -1..1 (y up). px = one pixel in those units. Alpha = coverage.</summary>
        public static Color Sample(TeamStyle s, Palette pal, float x, float y, float px)
        {
            var em = Emblem(s);
            if (em != null)
            {
                if (x < -1f || x > 1f || y < -1f || y > 1f) return new Color(0, 0, 0, 0);
                // pick the mip that matches the sample spacing so small decals don't shimmer
                float texels = px * 0.5f * em.width;
                float mip = Mathf.Clamp(Mathf.Log(Mathf.Max(1f, texels), 2f), 0, em.mipmapCount - 1);
                return em.GetPixelBilinear((x + 1f) * 0.5f, (y + 1f) * 0.5f, Mathf.RoundToInt(mip));
            }
            float k = Scale(s.Shape, x, y);
            float a = Mathf.Clamp01((1f - k) / (px * 1.2f) + 0.5f);
            if (a <= 0f) return new Color(0, 0, 0, 0);
            Color c = pal.Border;
            c = Color.Lerp(c, pal.Ring, Mathf.Clamp01((0.9f - k) / (px * 1.2f) + 0.5f));
            c = Color.Lerp(c, pal.Fill, Mathf.Clamp01((0.8f - k) / (px * 1.2f) + 0.5f));
            // subtle top-light gradient for depth
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(y) * 0.08f);
            // monogram, slanted for speed
            string mono = s.Mono;
            float boxH = mono.Length > 1 ? 0.8f : 0.95f;
            float boxW = boxH * BlockFont.Aspect(mono);
            if (boxW > 1.2f) { boxH *= 1.2f / boxW; boxW = 1.2f; }
            float lx = x - y * 0.16f;
            float u = (lx + boxW * 0.5f) / boxW, v = (y + boxH * 0.5f) / boxH;
            float d = BlockFont.TextDist(mono, u, v) * boxH;   // logo units, negative inside the letters
            const float outline = 0.075f;
            if (d < outline + px)
            {
                c = Color.Lerp(c, pal.Outline, Mathf.Clamp01((outline - d) / px + 0.5f));
                c = Color.Lerp(c, pal.Letter, Mathf.Clamp01(-d / px + 0.5f));
            }
            c.a = a;
            return c;
        }

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>Logo on a transparent background, for UI images.</summary>
        public static Texture2D Texture(TeamStyle s, int size = 256)
        {
            var em = Emblem(s);
            if (em != null) return em;
            string key = $"{s.Abbr}/{s.Name}/{s.Mono}/{s.Shape}/{s.Primary}/{s.Secondary}/{s.Accent}/{size}";   // your own team can change its look
            if (Cache.TryGetValue(key, out var t) && t != null) return t;
            var pal = Colors(s);
            var px = new Color[size * size];
            float p = 2f / size;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float x = -1f + (i + 0.5f) * p, y = -1f + (j + 0.5f) * p;
                    px[j * size + i] = Sample(s, pal, x / 0.97f, y / 0.97f, p);
                }
            t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Logo_" + s.Abbr };
            t.SetPixels(px);
            t.Apply(true, false);
            Cache[key] = t;
            return t;
        }

        public static Sprite Sprite(TeamStyle s, int size = 256)
        {
            var t = Texture(s, size);
            return UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Helmet shell texture for <see cref="HelmetMesh"/>: u runs around the head (0 back, 0.25 right side,
        /// 0.5 front, 0.75 left), v from chin (0) to crown (1). Logos on both sides, a center stripe over the top.
        /// </summary>
        public static Texture2D HelmetTexture(TeamStyle s, Color shell, Color stripe, Color stripeEdge, int w = 512, int h = 256)
        {
            var pal = Colors(s);
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++)
            {
                float v = (j + 0.5f) / h;
                float ring = Mathf.Max(Mathf.Sin(Mathf.PI * v), 0.05f);
                for (int i = 0; i < w; i++)
                {
                    float u = (i + 0.5f) / w;
                    Color c = shell;
                    // stripe along the meridian through front and back (u = 0.5 and u = 0/1), top half only
                    float du = Mathf.Min(Mathf.Abs(u - 0.5f), Mathf.Min(u, 1f - u)) * 2f * Mathf.PI * ring; // arc distance
                    if (v > 0.5f)
                    {
                        if (du < 0.11f) c = stripeEdge;
                        if (du < 0.065f) c = stripe;
                    }
                    // side logos
                    foreach (float cu in new[] { 0.25f, 0.75f })
                    {
                        float lx = (u - cu) * 2f * Mathf.PI / 0.5f; // radians -> logo units (logo half-size 0.5 rad)
                        float ly = (v - 0.56f) * Mathf.PI / 0.5f;
                        if (Mathf.Abs(lx) < 1.1f && Mathf.Abs(ly) < 1.1f)
                        {
                            var lc = Sample(s, pal, lx, ly, 2f * Mathf.PI / w / 0.5f);
                            c = Color.Lerp(c, new Color(lc.r, lc.g, lc.b, 1f), lc.a);
                        }
                    }
                    px[j * w + i] = c;
                }
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "Helmet_" + s.Abbr };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        static Mesh _helmet;

        /// <summary>Unit-diameter UV sphere with the helmet UV layout described on <see cref="HelmetTexture"/>.</summary>
        public static Mesh HelmetMesh()
        {
            if (_helmet != null) return _helmet;
            const int seg = 40, rings = 22;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings, th = Mathf.PI * v;
                float y = -Mathf.Cos(th) * 0.5f, rad = Mathf.Sin(th) * 0.5f;
                for (int sIdx = 0; sIdx <= seg; sIdx++)
                {
                    float u = (float)sIdx / seg, a = 2f * Mathf.PI * u;
                    verts.Add(new Vector3(Mathf.Sin(a) * rad, y, -Mathf.Cos(a) * rad));
                    uvs.Add(new Vector2(u, v));
                }
            }
            int row = seg + 1;
            void Tri(int a, int b, int c)
            {
                Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                Vector3 mid = (verts[a] + verts[b] + verts[c]) / 3f;
                if (Vector3.Dot(n, mid) >= 0) { tris.Add(a); tris.Add(b); tris.Add(c); }
                else { tris.Add(a); tris.Add(c); tris.Add(b); }
            }
            for (int r = 0; r < rings; r++)
                for (int sIdx = 0; sIdx < seg; sIdx++)
                {
                    int a = r * row + sIdx, b = a + 1, c = a + row, d = c + 1;
                    if (r > 0) Tri(a, c, b);
                    if (r < rings - 1) Tri(b, c, d);
                }
            _helmet = new Mesh { name = "HelmetShell" };
            _helmet.SetVertices(verts); _helmet.SetUVs(0, uvs); _helmet.SetTriangles(tris, 0);
            _helmet.RecalculateNormals(); _helmet.RecalculateBounds();
            return _helmet;
        }
    }
}
