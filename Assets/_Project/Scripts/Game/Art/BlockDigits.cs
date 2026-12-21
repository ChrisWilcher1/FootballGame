using UnityEngine;

namespace FootballGame.Game.Art
{
    /// <summary>
    /// Athletic block numerals drawn straight into pixels (no font texture needed), for jersey numbers and the
    /// painted yard numbers. Each digit is a seven-segment shape with thick strokes and squared corners.
    /// </summary>
    public static class BlockDigits
    {
        // segments a..g per digit
        static readonly string[] Seg = { "abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg" };

        /// <summary>Is (u,v) inside digit d? u,v in 0..1, v up. t = stroke thickness.</summary>
        public static bool Inside(int d, float u, float v, float t = 0.24f)
        {
            if (u < 0 || u > 1 || v < 0 || v > 1) return false;
            string s = Seg[d];
            foreach (char c in s)
            {
                switch (c)
                {
                    case 'a': if (v >= 1 - t) return true; break;
                    case 'b': if (u >= 1 - t && v >= 0.5f) return true; break;
                    case 'c': if (u >= 1 - t && v <= 0.5f) return true; break;
                    case 'd': if (v <= t) return true; break;
                    case 'e': if (u <= t && v <= 0.5f) return true; break;
                    case 'f': if (u <= t && v >= 0.5f) return true; break;
                    case 'g': if (v >= 0.5f - t * 0.5f && v <= 0.5f + t * 0.5f) return true; break;
                }
            }
            return false;
        }

        /// <summary>Coverage (0..1) of a number string at (u,v) inside its box, with 4x supersampling.</summary>
        public static float Coverage(string text, float u, float v, float du, float dv, float stroke = 0.24f)
        {
            int n = text.Length;
            float gap = 0.14f, cw = (1f - gap * (n - 1)) / n;
            float hit = 0;
            for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    float uu = u + (sx - 0.5f) * du * 0.5f, vv = v + (sy - 0.5f) * dv * 0.5f;
                    for (int i = 0; i < n; i++)
                    {
                        float x0 = i * (cw + gap);
                        if (uu >= x0 && uu <= x0 + cw && Inside(text[i] - '0', (uu - x0) / cw, vv, stroke)) { hit += 0.25f; break; }
                    }
                }
            return hit;
        }

        /// <summary>A square texture of a number on a background (opaque: no alpha shader variants needed). With
        /// <paramref name="cutout"/> the background is transparent (alpha = coverage) for the saved alpha-clip
        /// JerseyDigits material (alpha blended), so no patch shows around the number.</summary>
        public static Texture2D NumberTexture(string text, Color fg, Color bg, int size = 128, bool cutout = false)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var px = new Color32[size * size];
            float margin = 0.14f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = ((x + 0.5f) / size - margin) / (1 - 2 * margin), v = ((y + 0.5f) / size - margin) / (1 - 2 * margin);
                    float c = Coverage(text, u, v, 1f / size / (1 - 2 * margin), 1f / size / (1 - 2 * margin), cutout ? 0.2f : 0.24f);   // jersey digits a bit thinner so their holes stay open at a distance
                    var col = Color.Lerp(bg, fg, c);
                    if (cutout) { col = fg; col.a = c; }
                    px[y * size + x] = col;
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 2;
            return tex;
        }
    }
}
