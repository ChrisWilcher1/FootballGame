using System;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 28 (Chris: the aiming ring "needs to be a little more refined"): while a receiver button is held, a slim ring lies
    /// on the grass where the ball will come down, like the landing ring that takes over once it is thrown
    /// (<see cref="PassTargetView"/>). Players run over it instead of under it, and a dark edge keeps it clear of the white
    /// lines. Green is open, yellow tight, red covered. Presentation only.
    /// </summary>
    public sealed class AimRingView
    {
        /// <summary>Radius of the drawn ring in yards, about as far as a receiver can reach for the ball.</summary>
        public const float RadiusYds = 1.5f;
        /// <summary>Far down the field it is drawn bigger than life, so it is never narrower than this on screen (points).</summary>
        const float MinWidthPt = 48f;
        const float RingAt = 0.76f;   // where the ring sits on the texture; the rest is its glow

        // How much room the spot has (Match.SpotRoom, in yards). Over 18,000 staged throws of every kind (pass probe), about a
        // third each: green was caught 86% of the time with 1% intercepted, yellow 69% and 5%, red 62% and 7%.
        const double OpenRoom = -1, CoveredRoom = -4, RoomSlack = 0.4;
        static readonly Color[] CoverColors = { new Color(1f, 0.3f, 0.25f), new Color(1f, 0.84f, 0.22f), new Color(0.3f, 1f, 0.5f) };

        readonly Transform _root;
        readonly Material _mat;
        readonly Func<double, double, double, Vector3> _world;
        readonly float _y;
        int _cover = -1, _who = -1;   // cover: 0 covered, 1 tight, 2 open
        float _in;                    // 0..1, how far it has faded in
        Vector3 _at; Color _color;

        public bool Visible => _root.gameObject.activeSelf;
        public Vector3 Position => _root.position;
        /// <summary>Half the ring's width on screen, in pixels, so a button over it can go faint.</summary>
        public float HalfWidthPx { get; private set; }

        public AimRingView(Transform parent, Material baseMat, Func<double, double, double, Vector3> world, float yardsToMeters)
        {
            _world = world; _y = yardsToMeters;
            var go = new GameObject("AimRing", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            _root = go.transform;
            var mesh = new Mesh { name = "AimRing" };
            mesh.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            // the saved transparent material keeps its shader variant in the phone build (as the landing ring does)
            var zone = Resources.Load<Material>("CoverageZone");
            if (zone != null) _mat = new Material(zone);
            else { _mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Unlit")); CoverageView.MakeTransparent(_mat); }
            _mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;
            var tex = Paint(256);
            _mat.mainTexture = tex;
            if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", tex);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
        }

        public void Hide()
        {
            _cover = _who = -1; _in = 0f;
            if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false);
        }

        /// <summary>Per frame while a receiver is aimed at. who: his button; room: Match.SpotRoom; pt: pixels in a point.</summary>
        public void Show(int who, double x, double z, double room, Camera cam, float pt)
        {
            bool fresh = who != _who;
            if (fresh) { _cover = -1; _in = 0f; }
            _who = who;
            // it holds a color until the room is clearly past the line, so the ring doesn't flicker
            double open = OpenRoom, covered = CoveredRoom;
            if (_cover >= 0) { open += _cover == 2 ? -RoomSlack : RoomSlack; covered += _cover == 0 ? RoomSlack : -RoomSlack; }
            _cover = room >= open ? 2 : room < covered ? 0 : 1;
            float dt = Time.unscaledDeltaTime, ease = 1f - Mathf.Exp(-22f * dt);
            var to = _world(x, z, 0.04);
            _at = fresh ? to : Vector3.Lerp(_at, to, ease);
            _color = fresh ? CoverColors[_cover] : Color.Lerp(_color, CoverColors[_cover], ease);
            _in = Mathf.MoveTowards(_in, 1f, dt / 0.12f);

            float radius = RadiusYds * _y;
            Vector3 a = cam.WorldToScreenPoint(_at), b = cam.WorldToScreenPoint(_at + cam.transform.right * radius);
            float half = Mathf.Abs(b.x - a.x);
            if (half > 0.01f) { float k = Mathf.Max(1f, MinWidthPt * 0.5f * pt / half); radius *= k; half *= k; }
            HalfWidthPx = half;

            float settle = 1f + 0.35f * (1f - _in) * (1f - _in);   // drops onto the spot
            float s = radius / RingAt * settle;
            _root.position = _at;
            _root.localScale = new Vector3(s, 1f, s);
            // square to the camera, so the breaks in the ring sit still
            _root.rotation = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f);
            var c = _color; c.a = 0.95f * _in;
            _mat.color = c;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
        }

        /// <summary>The ring in white, for tinting: four arcs with a dark edge, a soft glow in and out of them, a dot in the middle.</summary>
        static Texture2D Paint(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "AimRing", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color32[n * n];
            float edge = 2.2f / n;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) / n * 2f - 1f, y = (j + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
                    float off = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg, 90f) - 45f);   // degrees from the nearest break
                    // seen from the match camera the near and far arcs are squashed to about half, so they are painted heavier
                    float far = r > 1e-4f ? y * y / (r * r) : 0f, heavy = 1f + 0.9f * far;
                    float Band(float half) => Mathf.Clamp01((half * heavy - Mathf.Abs(r - RingAt)) / edge + 0.5f);
                    float Dot(float rad) => Mathf.Clamp01((rad - r) / edge + 0.5f);
                    float lit = Mathf.Max(Band(0.045f) * Smooth(5f, 7f, off), Dot(0.07f));
                    float dark = 0.6f * Mathf.Max(Band(0.08f) * Smooth(3f, 5f, off), Dot(0.105f));
                    float glow = r > RingAt ? 0.13f * (1f - Smooth(RingAt, 1f, r)) : 0.12f * Smooth(0.25f, RingAt, r);
                    float under = dark + (1f - dark) * glow, alpha = lit + (1f - lit) * under;
                    float white = alpha > 1e-4f ? (lit + (1f - lit) * (1f - dark) * glow) / alpha : 1f;
                    byte w = (byte)(Mathf.Clamp01(white) * 255f);
                    px[j * n + i] = new Color32(w, w, w, (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    }
}
