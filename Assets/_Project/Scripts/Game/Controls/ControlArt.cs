using UnityEngine;

namespace FootballGame.Game.Controls
{
    /// <summary>
    /// Generated sprites for the touch controls: receiver shapes (circle, triangle, rounded square, so the
    /// buttons and on-field markers read without relying on color), a soft glow ring and a stick rim.
    /// </summary>
    public static class ControlArt
    {
        static Sprite _circle, _tri, _square, _glow, _ring, _arrow, _thumb, _mTrack, _mLine, _mGlow;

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

        /// <summary>Middle and width of the power meter's line, as shares of the sprite's half size (its glow needs the rest).</summary>
        public const float MeterRadius = 0.9f, MeterWidth = 0.055f;
        public static Sprite MeterTrack => _mTrack != null ? _mTrack : (_mTrack = Make(384, (x, y) => Hoop(x, y, MeterWidth * 0.5f + 0.012f, 384)));
        public static Sprite MeterLine => _mLine != null ? _mLine : (_mLine = Make(384, (x, y) => Hoop(x, y, MeterWidth * 0.5f, 384)));
        public static Sprite MeterGlow => _mGlow != null ? _mGlow : (_mGlow = Make(192, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
            return 0.7f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(d - MeterRadius) / 0.1f), 1.8f);
        }));
        static float Hoop(float x, float y, float half, int size)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
            return Mathf.Clamp01((half - Mathf.Abs(d - MeterRadius)) * size * 0.5f + 0.5f);
        }

        /// <summary>Down arrow (shaft + head) for the KICK button: it shows which way to pull.</summary>
        public static Sprite ArrowDown => _arrow != null ? _arrow : (_arrow = Make(128, (x, y) =>
        {
            Vector2 p = new Vector2(x - 0.5f, y - 0.5f);
            float shaft = Mathf.Min(Mathf.Clamp01((0.085f - Mathf.Abs(p.x)) * 128), Mathf.Clamp01((0.44f - p.y) * 128) * Mathf.Clamp01((p.y + 0.06f) * 128));
            Vector2 a = new Vector2(0, -0.44f), b = new Vector2(0.34f, 0.0f), c = new Vector2(-0.34f, 0.0f);   // counter-clockwise, apex down
            float head = Mathf.Clamp01(Mathf.Min(Edge(p, a, b), Mathf.Min(Edge(p, b, c), Edge(p, c, a))) * 128);
            return Mathf.Max(shaft, head);
        }));
        /// <summary>A thumb pad seen from above (soft-filled oval with a brighter rim), for the ghost-thumb hints.</summary>
        public static Sprite Thumb => _thumb != null ? _thumb : (_thumb = Make(128, (x, y) =>
        {
            float dx = (x - 0.5f) / 0.34f, dy = (y - 0.5f) / 0.46f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);   // 1 at the oval's edge
            float inside = Mathf.Clamp01((1f - d) * 40);
            float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.1f);
            return Mathf.Max(inside * 0.55f, rim);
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
