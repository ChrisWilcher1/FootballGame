using UnityEngine;
using FootballGame.Sim.Movement;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 21 (Chris: "does the turbo run out? It seemed like the turbo was good the whole way through a sprint down the
    /// sideline"). The only turbo gauge was a ring around the stick, under the thumb, and its tag said TURBO! whenever the
    /// button was held, even with the bar empty. This draws the bar where your eyes are: an arc on the grass around your
    /// man that empties as you sprint. Orange while full enough, flickering while burning, red when GASSED (empty, no turbo
    /// until it refills to the restart mark, shown as a tick). It shows once you start using it and fades out when full.
    /// Presentation only: it reads Body.TurboEnergy / TurboOn / TurboGassed from the sim.
    /// </summary>
    public sealed class TurboMeterView
    {
        const int Seg = 56;
        /// <summary>Arc radii in meters, just outside the gold "you" ring (0.65 m).</summary>
        public const float RIn = 0.8f, ROut = 0.98f;
        static readonly Color Orange = new Color(1f, 0.55f, 0.1f), Red = new Color(1f, 0.22f, 0.18f);

        readonly Transform _root;
        readonly Mesh _fill;
        readonly Material _fillMat, _trackMat;
        readonly Vector3[] _v = new Vector3[(Seg + 1) * 2];
        float _shownFill = -1f, _alpha, _fullT;

        /// <summary>The meter is up (for tests and captures).</summary>
        public bool Visible => _root.gameObject.activeSelf;
        /// <summary>The share of the arc drawn (0..1).</summary>
        public float Fill => _shownFill;

        public TurboMeterView(Transform parent, Material baseMat)
        {
            var go = new GameObject("TurboMeter");
            go.transform.SetParent(parent, false);
            _root = go.transform;
            _trackMat = MakeMat(baseMat, 4);
            _fillMat = MakeMat(baseMat, 6);
            Part("Track", BuildTrack(), _trackMat);
            _fill = new Mesh { name = "TurboFill" };
            _fill.MarkDynamic();
            var tris = new int[Seg * 12];
            for (int i = 0; i < Seg; i++)
            {
                int k = i * 2, t = i * 12;
                tris[t] = k; tris[t + 1] = k + 1; tris[t + 2] = k + 3; tris[t + 3] = k; tris[t + 4] = k + 3; tris[t + 5] = k + 2;
                tris[t + 6] = k; tris[t + 7] = k + 3; tris[t + 8] = k + 1; tris[t + 9] = k; tris[t + 10] = k + 2; tris[t + 11] = k + 3;   // both windings
            }
            _fill.vertices = _v;
            _fill.triangles = tris;
            _fill.bounds = new Bounds(Vector3.zero, new Vector3(ROut * 2, 0.1f, ROut * 2));
            Part("Fill", _fill, _fillMat);
            go.SetActive(false);
        }

        static Material MakeMat(Material baseMat, int queue)
        {
            // the saved transparent material (Editor/CoverageMaterial) keeps its shader variant in the phone build
            var zone = Resources.Load<Material>("CoverageZone");
            Material m;
            if (zone != null) m = new Material(zone);
            else { m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Unlit")); CoverageView.MakeTransparent(m); }
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + queue;
            return m;
        }

        void Part(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static void SetColor(Material m, Color c)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        /// <summary>
        /// Per frame. show: a live play with your man ringed. feet: his model's position. b: his sim body.
        /// The arc fills clockwise from 12 o'clock as the camera sees it.
        /// </summary>
        public void Tick(bool show, Vector3 feet, Body b, Camera cam, float dt)
        {
            if (!show || b == null)
            {
                _alpha = 0f; _fullT = 0f;
                if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false);
                return;
            }
            float e = Mathf.Clamp01((float)b.TurboEnergy);
            // up as soon as the bar is touched; fades out after a moment back at full
            _fullT = e >= 0.999f && !b.TurboOn ? _fullT + dt : 0f;
            float want = _fullT > 0.8f ? 0f : 1f;
            _alpha = Mathf.MoveTowards(_alpha, want, dt * (want > _alpha ? 8f : 2.5f));
            bool on = _alpha > 0.01f;
            if (_root.gameObject.activeSelf != on) _root.gameObject.SetActive(on);
            if (!on) return;

            _root.position = new Vector3(feet.x, feet.y + 0.03f, feet.z);
            float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
            _root.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Mathf.Abs(e - _shownFill) > 0.004f) Rebuild(e);

            Color c = b.TurboGassed ? Red : Color.Lerp(Red, Orange, Mathf.InverseLerp(0.1f, 0.3f, e));
            float flick = b.TurboOn ? 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 24f) : b.TurboGassed ? 0.6f + 0.25f * Mathf.Sin(Time.unscaledTime * 7f) : 0.85f;
            c.a = flick * _alpha;
            SetColor(_fillMat, c);
            var t = b.TurboGassed ? Red : new Color(0f, 0f, 0f);
            t.a = (b.TurboGassed ? 0.28f : 0.35f) * _alpha;
            SetColor(_trackMat, t);
        }

        void Rebuild(float e)
        {
            _shownFill = e;
            float sweep = e * Mathf.PI * 2f;
            for (int i = 0; i <= Seg; i++)
            {
                // clockwise from straight ahead (local +z, which faces away from the camera = 12 o'clock on screen)
                float a = sweep * i / Seg, sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                _v[i * 2] = new Vector3(sx * RIn, 0f, cz * RIn);
                _v[i * 2 + 1] = new Vector3(sx * ROut, 0f, cz * ROut);
            }
            _fill.vertices = _v;
        }

        /// <summary>The dark full circle behind the fill, plus a tick at the GASSED restart mark.</summary>
        static Mesh BuildTrack()
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= Seg; i++)
            {
                float a = i * Mathf.PI * 2f / Seg, sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                v.Add(new Vector3(sx * RIn, 0, cz * RIn)); v.Add(new Vector3(sx * ROut, 0, cz * ROut));
                if (i < Seg) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 }); }
            }
            float ga = (float)new TurboTuning().GassedRestart * Mathf.PI * 2f, w = 0.035f;
            var dir = new Vector3(Mathf.Sin(ga), 0, Mathf.Cos(ga)); var side = new Vector3(dir.z, 0, -dir.x) * w;
            int b = v.Count;
            v.Add(dir * (RIn - 0.06f) - side); v.Add(dir * (RIn - 0.06f) + side); v.Add(dir * (ROut + 0.06f) - side); v.Add(dir * (ROut + 0.06f) + side);
            t.AddRange(new[] { b, b + 2, b + 3, b, b + 3, b + 1 });
            int n = t.Count; for (int i = 0; i < n; i += 3) t.AddRange(new[] { t[i], t[i + 2], t[i + 1] });
            var mesh = new Mesh { name = "TurboTrack" };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
