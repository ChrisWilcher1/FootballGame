using UnityEngine;

namespace FootballGame.Game.Controls
{
    /// <summary>
    /// Generated sprites for the touch controls: receiver shapes (circle, triangle, rounded square, so the
    /// buttons and on-field markers read without relying on color), a soft glow ring and a stick rim.
    /// </summary>
    public static class ControlArt
    {
        static Sprite _circle, _tri, _square, _glow, _ring;

        public static Sprite Circle => _circle != null ? _circle : (_circle = Make(128, (x, y) => Disc(x, y, 0.5f)));
        public static Sprite Triangle => _tri != null ? _tri : (_tri = Make(128, Tri));
        public static Sprite Square => _square != null ? _square : (_square = Make(128, (x, y) => RoundBox(x, y, 0.40f, 0.12f)));
        /// <summary>Soft glow, brightest at 70 % radius: drawn 1.35x behind a pressed button so it shows around the thumb.</summary>
        public static Sprite Glow => _glow != null ? _glow : (_glow = Make(128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) / 0.5f;
            return d > 1 ? 0 : Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(d - 0.72f) / 0.28f), 1.6f);
        }));
        /// <summary>Thin ring for the stick base rim (orange while sprinting).</summary>
        public static Sprite Ring => _ring != null ? _ring : (_ring = Make(128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f));
            return Mathf.Clamp01((0.5f - d) * 128) * Mathf.Clamp01((d - 0.44f) * 128);
        }));

        /// <summary>Receiver shape by index: 0 = 1 (circle), 1 = 2 (triangle), 2 = RB (square). Use for the field markers too.</summary>
        public static Sprite Shape(int i) => i == 1 ? Triangle : i == 2 ? Square : Circle;

        static float Disc(float x, float y, float r)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f));
            return Mathf.Clamp01((r - d) * 128);
        }

        static float RoundBox(float x, float y, float half, float rad)
        {
            float qx = Mathf.Abs(x - 0.5f) - (half - rad), qy = Mathf.Abs(y - 0.5f) - (half - rad);
            float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - rad;
            return Mathf.Clamp01(-outside * 128);
        }

        // rounded equilateral triangle pointing up, roughly the same visual weight as the circle
        static float Tri(float x, float y)
        {
            Vector2 p = new Vector2(x - 0.5f, y - 0.44f);
            Vector2 a = new Vector2(0, 0.46f), b = new Vector2(-0.48f, -0.38f), c = new Vector2(0.48f, -0.38f);
            float e = Mathf.Min(Edge(p, a, b), Mathf.Min(Edge(p, b, c), Edge(p, c, a)));
            return Mathf.Clamp01(e * 128);
        }

        static float Edge(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 n = new Vector2(a.y - b.y, b.x - a.x).normalized;   // inward normal for a counter-clockwise triangle
            return Vector2.Dot(p - a, n);
        }

        static Sprite Make(int size, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha((x + 0.5f) / size, (y + 0.5f) / size)) * 255));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
