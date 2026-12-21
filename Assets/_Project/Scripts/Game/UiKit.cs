using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>Small helpers for runtime-built uGUI (placeholder HUD until the designed UI arrives).</summary>
    public static class UiKit
    {
        static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>
        /// One canvas setup for every screen: 1920x1080 reference, scaled with "Expand" so the whole 16:9 layout always
        /// fits (iPhone: matches height and gets wider; iPad 4:3: matches width and gets taller). Returns a content rect
        /// inset to the device safe area (Dynamic Island, rounded corners, home bar); put full-screen dims on the
        /// canvas itself and everything else in the returned rect.
        /// </summary>
        public static RectTransform SetupCanvas(GameObject canvasGo)
        {
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
            return SafeChild(canvasGo.transform);
        }

        /// <summary>A child rect kept on the device safe area; its parent must cover the whole screen.</summary>
        public static RectTransform SafeChild(Transform fullScreenParent)
        {
            var safe = new GameObject("Safe", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(fullScreenParent, false);
            safe.gameObject.AddComponent<SafeFrame>().Apply();
            return safe;
        }

        /// <summary>Stretches a solid overlay well past its parent so it still covers the screen edges outside the safe area.</summary>
        public static RectTransform Bleed(RectTransform rt) => Fill(rt, -600, -600, -600, -600);

        public static RectTransform Img(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        public static Text Label(RectTransform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var t = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.text = text; t.font = Font; t.fontStyle = style; t.fontSize = size;
            t.alignment = anchor; t.color = color; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 8; t.resizeTextMaxSize = size;
            var r = t.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        public static Sprite Circle(int size) => Make(size, (x, y, r) => Mathf.Clamp01(r - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r))));

        public static Sprite RoundRect(int size, float radius) => Make(size, (x, y, r) =>
        {
            float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
            return Mathf.Clamp01(radius - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) + 0.5f);
        }, radius);

        /// <summary>An upward-pointing triangle (apex at the top), for arrows.</summary>
        public static Sprite Triangle(int size = 32) => Make(size, (x, y, r) =>
        {
            float px = x + 0.5f, py = y + 0.5f, s = size;
            float half = (s - py) / s * s * 0.5f;   // half-width at this height: full at the bottom, 0 at the top
            return Mathf.Clamp01(half - Mathf.Abs(px - s * 0.5f) + 0.5f) * Mathf.Clamp01(py + 0.5f) * Mathf.Clamp01(s - py + 0.5f);
        });

        /// <summary>A parallelogram (slanted ends), for broadcast-style banners and tabs.</summary>
        public static Sprite Slant(int w = 256, int h = 64, float slant = 0.25f)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            float off = h * slant;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float left = (y + 0.5f) / h * off, right = w - off + (y + 0.5f) / h * off;
                    float a = Mathf.Clamp01(x + 0.5f - left + 0.5f) * Mathf.Clamp01(right - (x + 0.5f) + 0.5f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100);
        }

        /// <summary>Vertical gradient from transparent (bottom) to opaque (top), tinted by the Image color.</summary>
        public static Sprite Fade(int h = 64, bool up = true)
        {
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[4 * h];
            for (int y = 0; y < h; y++)
            {
                float a = (y + 0.5f) / h; if (!up) a = 1 - a;
                a = a * a * (3 - 2 * a);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f), 100);
        }

        public static RawImage Raw(Transform parent, string name, Texture tex)
        {
            var go = new GameObject(name, typeof(RawImage));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RawImage>();
            r.texture = tex; r.raycastTarget = false;
            r.rectTransform.anchorMin = r.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            return r;
        }

        /// <summary>Places a rect by anchor point, position offset and size.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Stretches a rect over its parent with insets (left, bottom, right, top).</summary>
        public static RectTransform Fill(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        static Sprite Make(int size, System.Func<int, int, float, float> alpha, float border = 0)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(alpha(x, y, r) * 255));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }
    }
}
