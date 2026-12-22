using UnityEngine;

namespace FootballGame.Game.Art
{
    /// <summary>
    /// The two small repeating textures the turf shader builds the grass from, painted at load. Blades: thousands of
    /// overlapping blades seen from above (r = light and shadow, g = how dry the blade is, b and a = which way it
    /// leans). Noise: soft patches at three scales, for thick and thin grass, wear, standing water and snow.
    /// </summary>
    public static class TurfMaps
    {
        static Texture2D _blades, _noise;

        public static Texture2D Blades => _blades != null ? _blades : _blades = Make("TurfBlades", 512, BladePixels(512));
        public static Texture2D Noise => _noise != null ? _noise : _noise = Make("TurfNoise", 256, NoisePixels(256));

        static Texture2D Make(string name, int size, Color32[] px)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, true)   // data, not color: linear
            { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        public static Color32[] BladePixels(int S)
        {
            uint seed = 20261221;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            var height = new float[S * S]; var dry = new float[S * S]; var lx = new float[S * S]; var ly = new float[S * S];
            int blades = S * S / 22;
            for (int b = 0; b < blades; b++)
            {
                float level = b / (float)blades;                       // later blades lie on top and catch more light
                float x = R() * S, y = R() * S, ang = (R() + R() + R() - 1.5f) * 1.7f + (R() < 0.5f ? 0f : Mathf.PI);
                float len = S * (0.028f + 0.04f * R()), wide = 1.1f + 1.3f * R(), bend = (R() - 0.5f) * 0.05f;
                float light = 0.18f + 0.62f * level + (R() - 0.5f) * 0.3f, dead = R() < 0.09f ? 0.75f + 0.25f * R() : 0.3f * R();
                for (float s = 0f; s < len; s += 0.8f)
                {
                    float k = s / len, a = ang + bend * s, half = wide * (1f - k * k) * 0.5f + 0.35f;
                    float dx = Mathf.Sin(a), dy = Mathf.Cos(a);
                    x += dx * 0.8f; y += dy * 0.8f;
                    for (float o = -half; o <= half; o += 0.7f)
                    {
                        int px = ((int)Mathf.Floor(x + dy * o) % S + S) % S, py = ((int)Mathf.Floor(y - dx * o) % S + S) % S, i = py * S + px;
                        // a blade is lighter toward its tip and along one edge
                        height[i] = Mathf.Clamp01(light * (0.72f + 0.42f * k) + o / half * 0.07f);
                        dry[i] = dead; lx[i] = dx * 0.6f + dy * o / half * 0.5f; ly[i] = dy * 0.6f - dx * o / half * 0.5f;
                    }
                }
            }
            float mean = 0f;
            foreach (float h in height) mean += h;
            mean /= height.Length;
            var outPx = new Color32[S * S];
            for (int i = 0; i < outPx.Length; i++)
                outPx[i] = new Color(Mathf.Clamp01(0.5f + (height[i] - mean) * 1.15f), dry[i], 0.5f + lx[i] * 0.5f, 0.5f + ly[i] * 0.5f);
            return outPx;
        }

        public static Color32[] NoisePixels(int S)
        {
            var px = new Color32[S * S];
            var ch = new float[3][];
            for (int c = 0; c < 3; c++)
            {
                var f = new float[S * S];
                float amp = 1f; int cells = 4 + c;
                for (int o = 0; o < 5; o++, cells *= 2, amp *= 0.55f) Octave(f, S, cells, amp, (uint)(c * 131 + o * 17 + 7));
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (float v in f) { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
                for (int i = 0; i < f.Length; i++) f[i] = (f[i] - lo) / (hi - lo);
                ch[c] = f;
            }
            for (int i = 0; i < px.Length; i++) px[i] = new Color(ch[0][i], ch[1][i], ch[2][i], 1f);
            return px;
        }

        /// <summary>Adds one layer of smooth noise that repeats every S pixels.</summary>
        static void Octave(float[] f, int S, int cells, float amp, uint seed)
        {
            var g = new float[cells * cells];
            for (int i = 0; i < g.Length; i++) { seed = seed * 1664525u + 1013904223u; g[i] = (seed >> 8) / 16777216f; }
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float fx = x * cells / (float)S, fy = y * cells / (float)S;
                    int x0 = (int)fx, y0 = (int)fy; float tx = fx - x0, ty = fy - y0;
                    tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
                    int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                    float a = Mathf.Lerp(g[y0 * cells + x0], g[y0 * cells + x1], tx), b = Mathf.Lerp(g[y1 * cells + x0], g[y1 * cells + x1], tx);
                    f[y * S + x] += amp * Mathf.Lerp(a, b, ty);
                }
        }
    }
}
