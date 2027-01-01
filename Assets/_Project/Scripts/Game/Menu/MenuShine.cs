using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>
    /// Light that spreads from a point: beams like a sunburst, or an even glow. It fades to nothing at its edge, which is a
    /// circle, or a card's cut corners when <see cref="_cut"/> is not negative.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuRays : MaskableGraphic
    {
        const int Smooth = 32;
        int _beams; float _share, _turn, _cut = -1f, _reach = 1f; Vector2 _from; Color _light;

        /// <summary><paramref name="beams"/> beams (0: an even glow) that fill <paramref name="share"/> of the circle; <paramref name="from"/> is the middle, 0 to 1 from the top left.</summary>
        public void Look(Color light, int beams, float share, Vector2 from, float cut = -1f, float reach = 1f) { _light = light; _beams = beams; _share = share; _from = from; _cut = cut; _reach = reach; SetVerticesDirty(); }

        /// <summary>How far the beams are turned, in degrees.</summary>
        public float Turned { get => _turn; set { _turn = value; SetVerticesDirty(); } }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (r.width <= 0 || r.height <= 0) return;
            var mid = new Vector2(r.xMin + r.width * _from.x, r.yMax - r.height * _from.y);
            var corners = _cut >= 0 ? MenuPlate.Corners(r, _cut) : null;
            int n = _beams > 0 ? _beams : Smooth; float step = 2f * Mathf.PI / n, wide = step * (_beams > 0 ? _share : 1f), at = _turn * Mathf.Deg2Rad;
            var gone = _light; gone.a = 0f; var near = _light * color; gone *= color;
            for (int i = 0; i < n; i++)
            {
                float a = at + i * step;
                int v = vh.currentVertCount;
                vh.AddVert(mid, near, Vector2.zero);
                vh.AddVert(Edge(r, mid, corners, a - wide * 0.5f), gone, Vector2.zero);
                vh.AddVert(Edge(r, mid, corners, a + wide * 0.5f), gone, Vector2.zero);
                vh.AddTriangle(v, v + 1, v + 2);
            }
        }

        /// <summary>Where a beam in this direction ends.</summary>
        Vector2 Edge(Rect r, Vector2 mid, Vector2[] corners, float angle)
        {
            var d = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            float far = Mathf.Min(r.width, r.height) * 0.5f * _reach;
            if (corners == null) return mid + d * far;
            far = Mathf.Max(r.width, r.height) * _reach;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 a = corners[i], e = corners[(i + 1) % corners.Length] - a, m = a - mid;
                float cross = d.x * e.y - d.y * e.x;
                if (Mathf.Abs(cross) < 1e-5f) continue;
                float t = (m.x * e.y - m.y * e.x) / cross, u = (m.x * d.y - m.y * d.x) / cross;
                if (t > 0f && u >= -0.001f && u <= 1.001f) far = Mathf.Min(far, t);
            }
            return mid + d * far;
        }
    }

    /// <summary>A band of light that crosses a plate now and then, or once when told to.</summary>
    public sealed class MenuShine : MonoBehaviour
    {
        const float Sweep = 0.9f, Half = 0.16f;
        MenuPlate _plate; Ramp _band; float _cut, _every, _t; bool _gone;

        /// <summary>Every <paramref name="every"/> seconds, the first time after <paramref name="wait"/>; 0 only when <see cref="Now"/> says so.</summary>
        public void Look(float cut, float light, float every, float wait)
        {
            _plate = GetComponent<MenuPlate>(); _cut = cut; _every = every; _t = Sweep + Mathf.Max(0f, every - wait);
            var w = new Color(1f, 1f, 1f, 0f);
            _band = new Ramp(112, (0f, w), (0.3f, new Color(1f, 1f, 1f, light * 0.4f)), (0.5f, new Color(1f, 1f, 1f, light)), (1f, w));
            At(1f);
        }
        public void Now() => _t = 0f;

        void At(float k)
        {
            float mid = Mathf.Lerp(-Half, 1f + Half, k);
            _gone = k >= 1f;
            _band.At[0] = mid - Half; _band.At[1] = mid - Half * 0.35f; _band.At[2] = mid; _band.At[3] = mid + Half * 0.5f;
            _plate.Look(_cut, 0f, null, _band);
        }

        void Update()
        {
            if (_plate == null) return;
            _t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_every > 0f && _t > Sweep + _every) _t = 0f;
            if (_t <= Sweep) At(_t / Sweep); else if (!_gone) At(1f);
        }
    }
}
