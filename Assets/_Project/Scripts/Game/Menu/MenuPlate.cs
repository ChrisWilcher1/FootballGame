using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>A gradient: colors at positions from 0 to 1, along a direction in degrees (0 up, 90 right, 180 down).</summary>
    public sealed class Ramp
    {
        public readonly float Angle;
        public readonly float[] At;
        public readonly Color[] Colors;

        public Ramp(float angle, params (float at, Color color)[] stops)
        {
            Angle = angle; At = new float[stops.Length]; Colors = new Color[stops.Length];
            for (int i = 0; i < stops.Length; i++) { At[i] = stops[i].at; Colors[i] = stops[i].color; }
        }
        public static Ramp Flat(Color c) => new Ramp(180, (0, c), (1, c));

        public Color Of(float t)
        {
            if (t <= At[0]) return Colors[0];
            for (int i = 1; i < At.Length; i++) if (t <= At[i]) return Color.Lerp(Colors[i - 1], Colors[i], (t - At[i - 1]) / Mathf.Max(1e-5f, At[i] - At[i - 1]));
            return Colors[Colors.Length - 1];
        }
    }

    /// <summary>
    /// A flat plate with cut corners: a gradient edge around a gradient face, drawn as a mesh with a soft rim. It needs no
    /// texture, so it is sharp at any size and every plate on a page draws together.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuPlate : MaskableGraphic
    {
        /// <summary>The soft rim, in the plate's own units (about a pixel on a phone).</summary>
        const float Rim = 0.7f;
        float _cut, _edge;
        Ramp _rim, _face;

        public void Look(float cut, float edge, Ramp rim, Ramp face)
        {
            _cut = cut; _edge = edge; _rim = rim; _face = face;
            SetVerticesDirty();
        }

        struct Pt { public Vector2 P; public float A; public Pt(Vector2 p, float a) { P = p; A = a; } }
        static readonly List<Pt> _poly = new List<Pt>(), _clip = new List<Pt>();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_face == null) return;
            var r = GetPixelAdjustedRect();
            if (r.width <= 0 || r.height <= 0) return;
            if (_edge > 0) { Shape(vh, r, _cut, _rim); r = Shrink(r, _edge); Shape(vh, r, Mathf.Max(0, _cut - _edge * 0.4f), _face); }
            else Shape(vh, r, _cut, _face);
        }

        static Rect Shrink(Rect r, float by) => new Rect(r.x + by, r.y + by, r.width - 2 * by, r.height - 2 * by);

        /// <summary>The corners, clockwise from the left end of the top edge.</summary>
        public static Vector2[] Corners(Rect r, float cut)
        {
            float k = Mathf.Min(cut, Mathf.Min(r.width, r.height) * 0.5f);
            return new[]
            {
                new Vector2(r.xMin + k, r.yMax), new Vector2(r.xMax - k, r.yMax), new Vector2(r.xMax, r.yMax - k), new Vector2(r.xMax, r.yMin + k),
                new Vector2(r.xMax - k, r.yMin), new Vector2(r.xMin + k, r.yMin), new Vector2(r.xMin, r.yMin + k), new Vector2(r.xMin, r.yMax - k),
            };
        }

        void Shape(VertexHelper vh, Rect r, float cut, Ramp ramp)
        {
            var inner = Corners(r, cut);
            _poly.Clear();
            foreach (var c in inner) _poly.Add(new Pt(c, 1f));
            Paint(vh, r, ramp);
            if (cut <= 0) return;   // a plain rectangle's edges lie on whole pixels or off the screen
            var outer = Corners(Shrink(r, -Rim), cut + Rim * 0.586f);
            for (int i = 0; i < 8; i++)
            {
                int j = (i + 1) % 8;
                _poly.Clear();
                _poly.Add(new Pt(outer[i], 0f)); _poly.Add(new Pt(outer[j], 0f)); _poly.Add(new Pt(inner[j], 1f)); _poly.Add(new Pt(inner[i], 1f));
                Paint(vh, r, ramp);
            }
        }

        /// <summary>Fills the shape in <see cref="_poly"/>, cut into one piece per step of the gradient so its colors are exact.</summary>
        void Paint(VertexHelper vh, Rect r, Ramp ramp)
        {
            float a = ramp.Angle * Mathf.Deg2Rad; var dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            float length = Mathf.Abs(r.width * dir.x) + Mathf.Abs(r.height * dir.y);
            var whole = _poly.ToArray();
            for (int s = 0; s <= ramp.At.Length; s++)
            {
                float lo = s == 0 ? -10f : ramp.At[s - 1], hi = s == ramp.At.Length ? 10f : ramp.At[s];
                if (hi - lo < 1e-4f || (s == 0 && hi <= 0f) || (s == ramp.At.Length && lo >= 1f && whole.Length == 8)) continue;
                _poly.Clear(); _poly.AddRange(whole);
                Cut(r.center, dir / length, lo, 1f); Cut(r.center, dir / length, hi, -1f);
                if (_poly.Count < 3) continue;
                int first = vh.currentVertCount;
                foreach (var p in _poly)
                {
                    var c = ramp.Of(Vector2.Dot(p.P - r.center, dir) / length + 0.5f) * color; c.a *= p.A;
                    vh.AddVert(p.P, c, Vector2.zero);
                }
                for (int i = 2; i < _poly.Count; i++) vh.AddTriangle(first, first + i - 1, first + i);
            }
        }

        /// <summary>Keeps the part of the shape on one side of a line across the gradient.</summary>
        static void Cut(Vector2 center, Vector2 dir, float at, float side)
        {
            _clip.Clear();
            for (int i = 0; i < _poly.Count; i++)
            {
                Pt a = _poly[i], b = _poly[(i + 1) % _poly.Count];
                float da = (Vector2.Dot(a.P - center, dir) + 0.5f - at) * side, db = (Vector2.Dot(b.P - center, dir) + 0.5f - at) * side;
                if (da >= 0) _clip.Add(a);
                if (da * db < 0) { float t = da / (da - db); _clip.Add(new Pt(Vector2.Lerp(a.P, b.P, t), Mathf.Lerp(a.A, b.A, t))); }
            }
            _poly.Clear(); _poly.AddRange(_clip);
        }
    }

    /// <summary>Brushed-metal lettering: colors a Text from top to bottom in several steps.</summary>
    public sealed class SteelLetters : BaseMeshEffect
    {
        public Ramp Ramp;
        static readonly List<UIVertex> _in = new List<UIVertex>(), _out = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Ramp == null || vh.currentVertCount == 0) return;
            _in.Clear(); _out.Clear();
            vh.GetUIVertexStream(_in);
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var v in _in) { top = Mathf.Max(top, v.position.y); bottom = Mathf.Min(bottom, v.position.y); }
            float h = Mathf.Max(1e-3f, top - bottom);
            // six vertices a letter: top left, top right, bottom right, bottom right, bottom left, top left
            for (int i = 0; i + 5 < _in.Count; i += 6)
            {
                UIVertex tl = _in[i], tr = _in[i + 1], br = _in[i + 2], bl = _in[i + 4];
                float a = (top - tl.position.y) / h, b = (top - bl.position.y) / h, from = a;
                for (int s = 0; s <= Ramp.At.Length; s++)
                {
                    float to = s == Ramp.At.Length ? b : Mathf.Min(b, Ramp.At[s]);
                    if (to <= from + 1e-4f) continue;
                    float t0 = (from - a) / (b - a), t1 = (to - a) / (b - a);
                    UIVertex p = Mix(tl, bl, t0, from), q = Mix(tr, br, t0, from), r = Mix(tr, br, t1, to), w = Mix(tl, bl, t1, to);
                    _out.Add(p); _out.Add(q); _out.Add(r); _out.Add(r); _out.Add(w); _out.Add(p);
                    from = to;
                }
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(_out);
        }

        UIVertex Mix(UIVertex a, UIVertex b, float t, float at)
        {
            var v = a;
            v.position = Vector3.Lerp(a.position, b.position, t);
            v.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
            var c = Ramp.Of(at); c.a *= a.color.a / 255f;
            v.color = c;
            return v;
        }
    }

    /// <summary>A button gives under the thumb and springs back when let go.</summary>
    public sealed class MenuPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        float _t = 1f; bool _down;
        public void OnPointerDown(PointerEventData e) => _down = true;
        public void OnPointerUp(PointerEventData e) { _down = false; _t = 0f; }
        void OnDisable() { if (_down || _t < 1f) transform.localScale = Vector3.one; _down = false; _t = 1f; }

        void Update()
        {
            if (_down) { transform.localScale = Vector3.one * Mathf.MoveTowards(transform.localScale.x, 0.94f, Time.unscaledDeltaTime * 1.2f); return; }
            if (_t >= 1f) return;
            _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / 0.24f);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, MenuMotion.Bounce(_t));
        }
    }

    /// <summary>Keeps a picture covering the whole screen, with some to spare at the sides for the pan.</summary>
    public sealed class MenuCover : MonoBehaviour
    {
        public float Aspect = 16f / 9f, Spare = 1.14f;
        Vector2 _last;
        public void Apply()
        {
            var size = ((RectTransform)transform.parent).rect.size; _last = size;
            float w = Mathf.Max(size.x, size.y * Aspect) * Spare;
            UiKit.Place((RectTransform)transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, w / Aspect));
        }
        void LateUpdate() { if (((RectTransform)transform.parent).rect.size != _last) Apply(); }
    }

    /// <summary>Keeps the fade under a player at the bottom of the screen, however tall the screen is.</summary>
    public sealed class MenuFloor : MonoBehaviour
    {
        const float Height = 240f;
        public RectTransform Screen, Stage, Fade;
        float _last = float.NaN;

        /// <summary>The bottom of the screen in stage units, measured down from the stage's top.</summary>
        float Bottom => MenuPage.Height * 0.5f - Stage.InverseTransformPoint(Screen.TransformPoint(0f, Screen.rect.yMin, 0f)).y;
        public void Apply() { _last = Bottom; MenuPage.At(Fade, -900, _last - Height, MenuPage.Width + 1800, Height); }
        void LateUpdate() { if (!Mathf.Approximately(Bottom, _last)) Apply(); }
    }
}
