using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FootballGame.Game.Art
{
    /// <summary>
    /// A bold athletic alphabet drawn from stroke centerlines (polylines in a 4 x 6 box) with a fixed stroke width,
    /// sampled as a distance field so letters are clean at any size, outlines are exact, and antialiasing is
    /// analytic. Used for logos, end zone lettering and anything painted into procedural textures.
    /// </summary>
    public static class BlockFont
    {
        const float Stroke = 0.68f;                      // half width, in box units
        const float BW = 4f + 2f * Stroke, BH = 6f + 2f * Stroke;

        static readonly Dictionary<char, string> Src = new Dictionary<char, string>
        {
            ['A'] = "0,0 0,4.5 1.2,6 2.8,6 4,4.5 4,0|0,2.8 4,2.8",
            ['B'] = "0,0 0,6 3,6 4,5 4,4 3,3.1 0,3.1|3,3.1 4,2.1 4,1 3,0 0,0",
            ['C'] = "4,6 1.1,6 0,4.9 0,1.1 1.1,0 4,0",
            ['D'] = "0,0 0,6 2.8,6 4,4.8 4,1.2 2.8,0 0,0",
            ['E'] = "4,6 0,6 0,0 4,0|0,3.1 3,3.1",
            ['F'] = "4,6 0,6 0,0|0,3.1 3,3.1",
            ['G'] = "4,6 1.1,6 0,4.9 0,1.1 1.1,0 4,0 4,2.9 2.2,2.9",
            ['H'] = "0,0 0,6|4,0 4,6|0,3.1 4,3.1",
            ['I'] = "0.4,6 3.6,6|2,6 2,0|0.4,0 3.6,0",
            ['J'] = "1,6 4,6|3.2,6 3.2,1.1 2.1,0 1,0 0,1.1",
            ['K'] = "0,0 0,6|4,6 0.2,2.4|1.5,3.4 4,0",
            ['L'] = "0,6 0,0 4,0",
            ['M'] = "0,0 0,6 2,3.2 4,6 4,0",
            ['N'] = "0,0 0,6 4,0 4,6",
            ['O'] = "1.1,0 0,1.1 0,4.9 1.1,6 2.9,6 4,4.9 4,1.1 2.9,0 1.1,0",
            ['P'] = "0,0 0,6 3,6 4,5 4,4 3,3 0,3",
            ['Q'] = "1.1,0 0,1.1 0,4.9 1.1,6 2.9,6 4,4.9 4,1.1 2.9,0 1.1,0|2.6,1.6 4.1,-0.1",
            ['R'] = "0,0 0,6 3,6 4,5 4,4 3,3 0,3|2.2,3 4,0",
            ['S'] = "4,6 1,6 0,5 0,4.1 1,3.1 3,3.1 4,2.1 4,1 3,0 0,0",
            ['T'] = "0,6 4,6|2,6 2,0",
            ['U'] = "0,6 0,1.1 1.1,0 2.9,0 4,1.1 4,6",
            ['V'] = "0,6 2,0 4,6",
            ['W'] = "0,6 0.9,0 2,3.4 3.1,0 4,6",
            ['X'] = "0,6 4,0|0,0 4,6",
            ['Y'] = "0,6 2,3 4,6|2,3 2,0",
            ['Z'] = "0,6 4,6 0,0 4,0",
            ['0'] = "1.1,0 0,1.1 0,4.9 1.1,6 2.9,6 4,4.9 4,1.1 2.9,0 1.1,0",
            ['1'] = "0.8,4.8 2.2,6 2.2,0|0.8,0 3.6,0",
            ['2'] = "0,4.9 1.1,6 2.9,6 4,4.9 4,4 0,0 4,0",
            ['3'] = "0,6 4,6 2,3.6 2.9,3.6 4,2.5 4,1.1 2.9,0 0,0",
            ['4'] = "3,0 3,6 0,1.9 4,1.9",
            ['5'] = "4,6 0,6 0,3.5 2.9,3.5 4,2.4 4,1.1 2.9,0 0,0",
            ['6'] = "3.6,6 1.1,6 0,4.9 0,1.1 1.1,0 2.9,0 4,1.1 4,2.4 2.9,3.5 0,3.5",
            ['7'] = "0,6 4,6 1.4,0",
            ['8'] = "1.1,3.1 0,4.1 0,5 1,6 3,6 4,5 4,4.1 2.9,3.1 1.1,3.1 0,2.1 0,1.1 1.1,0 2.9,0 4,1.1 4,2.1 2.9,3.1",
            ['9'] = "0.4,0 2.9,0 4,1.1 4,4.9 2.9,6 1.1,6 0,4.9 0,3.6 1.1,2.5 4,2.5",
            ['-'] = "0.5,3 3.5,3",
            ['\''] = "2,6 2,4.6",
            ['.'] = "1.6,0.15 2.4,0.15",
        };

        static readonly Dictionary<char, Vector4[]> Segs = new Dictionary<char, Vector4[]>();

        static Vector4[] Glyph(char c)
        {
            c = char.ToUpperInvariant(c);
            if (Segs.TryGetValue(c, out var s)) return s;
            if (!Src.TryGetValue(c, out var src)) { Segs[c] = null; return null; }
            var list = new List<Vector4>();
            foreach (var poly in src.Split('|'))
            {
                var pts = poly.Split(' ');
                for (int i = 0; i + 1 < pts.Length; i++)
                {
                    var a = pts[i].Split(','); var b = pts[i + 1].Split(',');
                    list.Add(new Vector4(float.Parse(a[0], CultureInfo.InvariantCulture), float.Parse(a[1], CultureInfo.InvariantCulture),
                                         float.Parse(b[0], CultureInfo.InvariantCulture), float.Parse(b[1], CultureInfo.InvariantCulture)));
                }
            }
            s = list.ToArray();
            Segs[c] = s;
            return s;
        }

        /// <summary>Distance from (u,v) (0..1 over the glyph cell) to the stroke centerline, in box units.</summary>
        static float CenterDist(char c, float u, float v)
        {
            var segs = Glyph(c);
            if (segs == null) return 99f;
            float x = u * BW - Stroke, y = v * BH - Stroke, best = 99f;
            foreach (var s in segs)
            {
                float dx = s.z - s.x, dy = s.w - s.y;
                float l2 = Mathf.Max(dx * dx + dy * dy, 1e-6f);
                float t = Mathf.Clamp01(((x - s.x) * dx + (y - s.y) * dy) / l2);
                float ex = x - s.x - dx * t, ey = y - s.y - dy * t;
                float d = ex * ex + ey * ey;
                if (d < best) best = d;
            }
            return Mathf.Sqrt(best);
        }

        /// <summary>Is (u,v) on glyph c? u,v in 0..1 over the glyph cell, v up.</summary>
        public static bool Inside(char c, float u, float v) => CenterDist(c, u, v) <= Stroke;

        /// <summary>Glyph advance as a fraction of glyph width (letter spacing included).</summary>
        public const float Advance = 1.18f;

        /// <summary>Width/height ratio of a text line.</summary>
        public static float Aspect(string text) => text.Length == 0 ? 0 : (text.Length * Advance - (Advance - 1f)) * BW / BH;

        /// <summary>
        /// Signed distance from (u,v) to the edge of the text laid across a box u 0..1, v 0..1
        /// (box aspect = Aspect(text)), in units of the box height. Negative inside the letters.
        /// </summary>
        public static float TextDist(string text, float u, float v)
        {
            if (text.Length == 0) return 99f;
            float total = text.Length * Advance - (Advance - 1f);
            float x = u * total;
            int i = Mathf.FloorToInt(x / Advance);
            float best = 99f;
            for (int j = i - 1; j <= i + 1; j++)
            {
                if (j < 0 || j >= text.Length || text[j] == ' ') continue;
                float d = CenterDist(text[j], x - j * Advance, v);
                if (d < best) best = d;
            }
            return (best - Stroke) / BH;
        }

        public static bool TextInside(string text, float u, float v) => TextDist(text, u, v) <= 0f;

        /// <summary>Antialiased coverage of text at (u,v); du,dv = one pixel in box units.</summary>
        public static float TextCoverage(string text, float u, float v, float du, float dv)
            => Mathf.Clamp01(-TextDist(text, u, v) / Mathf.Max(dv, 1e-5f) + 0.5f);

        /// <summary>True within rv (box-height units) of the letters: for outlines.</summary>
        public static bool NearText(string text, float u, float v, float ru, float rv) => TextDist(text, u, v) <= rv;
    }
}
