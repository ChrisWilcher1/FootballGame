using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 25 (Chris: choose the direction of a kick before pulling back): a dashed line on the grass from the ball to
    /// where the kick is headed, up from the moment you can kick. MatchControls draws the marker at the far end.
    /// Presentation only: it draws what Match.PredictKick says.
    /// </summary>
    public sealed class KickAimView
    {
        /// <summary>Dash and gap length, and the line's half width at the ball and how much it grows per yard (yards).</summary>
        public const float Dash = 1.3f, Gap = 0.9f, HalfWidth = 0.09f, Widen = 0.004f;
        const int MaxDashes = 40;

        readonly GameObject _go;
        readonly Mesh _mesh;
        readonly Material _mat;
        readonly float _yard;
        readonly Vector3[] _v = new Vector3[MaxDashes * 4];
        Vector3 _from, _to;

        /// <summary>The line is up (for tests and captures).</summary>
        public bool Visible => _go.activeSelf;

        public KickAimView(Transform parent, Material baseMat, float yardsToMeters)
        {
            _yard = yardsToMeters;
            _go = new GameObject("KickAimLine", typeof(MeshFilter), typeof(MeshRenderer));
            _go.transform.SetParent(parent, false);
            _mesh = new Mesh { name = "KickAimLine" };
            _mesh.MarkDynamic();
            _mesh.vertices = _v;
            var t = new int[MaxDashes * 12];
            for (int i = 0; i < MaxDashes; i++)
            {
                // both windings so it shows from any camera
                int v = i * 4, k = i * 12;
                t[k] = v; t[k + 1] = v + 2; t[k + 2] = v + 3; t[k + 3] = v; t[k + 4] = v + 3; t[k + 5] = v + 1;
                t[k + 6] = v; t[k + 7] = v + 3; t[k + 8] = v + 2; t[k + 9] = v; t[k + 10] = v + 1; t[k + 11] = v + 3;
            }
            _mesh.triangles = t;
            _go.GetComponent<MeshFilter>().sharedMesh = _mesh;
            // the saved transparent material keeps its shader variant in the phone build (as the pass target does)
            var zone = Resources.Load<Material>("CoverageZone");
            if (zone != null) _mat = new Material(zone);
            else { _mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Unlit")); CoverageView.MakeTransparent(_mat); }
            _mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;
            var r = _go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _go.SetActive(false);
        }

        public void Hide() { if (_go.activeSelf) _go.SetActive(false); }

        /// <summary>Per frame: the line from the ball to where the kick is headed (world space).</summary>
        public void Show(Vector3 from, Vector3 to, Color color)
        {
            if (!_go.activeSelf) _go.SetActive(true);
            _mat.color = color;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", color);
            if (from == _from && to == _to) return;
            _from = from; _to = to;
            Vector3 dir = to - from; dir.y = 0f;
            float len = dir.magnitude / _yard;
            dir = len > 1e-3f ? dir.normalized : Vector3.forward;
            var side = new Vector3(-dir.z, 0f, dir.x);
            for (int i = 0; i < MaxDashes; i++)
            {
                // a dash past the end folds to nothing
                float a = Mathf.Min(len, 0.8f + i * (Dash + Gap)), b = Mathf.Min(len, a + Dash);
                Vector3 pa = from + dir * (a * _yard), pb = from + dir * (b * _yard);
                Vector3 wa = side * ((HalfWidth + Widen * a) * _yard), wb = side * ((HalfWidth + Widen * b) * _yard);
                _v[i * 4] = pa - wa; _v[i * 4 + 1] = pa + wa; _v[i * 4 + 2] = pb - wb; _v[i * 4 + 3] = pb + wb;
            }
            _mesh.vertices = _v;
            _mesh.RecalculateBounds();
        }
    }
}
