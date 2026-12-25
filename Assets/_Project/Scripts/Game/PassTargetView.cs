using System;
using UnityEngine;
using FootballGame.Sim.Matches;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 20 (Chris: "should there be a target spot as to where the ball is going to land when thrown? Like in older
    /// football games"): once a pass is in the air, an ice-blue ring on the grass marks where it comes down. It starts wide
    /// and closes in on the spot as the ball drops, so you can run your man under it on offense or jump the route on
    /// defense. Never before the throw (it would give the read away). Settings > Pass target turns it off.
    /// Presentation only: it reads the flight the sim already decided.
    /// </summary>
    public sealed class PassTargetView
    {
        const string Key = "fg.passtarget";
        /// <summary>The player's setting (on by default).</summary>
        public static bool On { get => PlayerPrefs.GetInt(Key, 1) == 1; set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); } }

        /// <summary>Outer radius of the ring when the ball lands (yards); it starts StartScale times wider.</summary>
        public const float RadiusYds = 1.15f, StartScale = 2.3f;
        // Dec 20: ice blue, not gold: gold is your own man's marker and the two ran together at the catch
        static readonly Color Ice = new Color(0.45f, 0.88f, 1f);

        /// <summary>Radius of the ring around a high kick, as a share of its distance from the camera: about the same size on the screen at any height.</summary>
        public const float BallRingPerMeter = 0.018f;

        readonly Transform _root, _ballRing;
        readonly Material _mat, _ballMat;
        readonly Func<double, double, double, Vector3> _world;
        readonly float _y;

        /// <summary>The ring is up (for tests and captures).</summary>
        public bool Visible => _root.gameObject.activeSelf;
        /// <summary>Where it sits, in world space.</summary>
        public Vector3 Position => _root.position;

        public PassTargetView(Transform parent, Material baseMat, Func<double, double, double, Vector3> world, float yardsToMeters)
        {
            _world = world; _y = yardsToMeters;
            var go = new GameObject("PassTarget", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            _root = go.transform;
            go.GetComponent<MeshFilter>().sharedMesh = BuildMesh();
            // the saved transparent material (Editor/CoverageMaterial) keeps its shader variant in the phone build
            var zone = Resources.Load<Material>("CoverageZone");
            if (zone != null) _mat = new Material(zone);
            else { _mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Unlit")); CoverageView.MakeTransparent(_mat); }
            _mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;   // over the coach-cam zones and the grass decals
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            // the same ring again, upright around the ball while a kick is high
            var bgo = new GameObject("KickBallRing", typeof(MeshFilter), typeof(MeshRenderer));
            bgo.transform.SetParent(parent, false);
            _ballRing = bgo.transform;
            bgo.GetComponent<MeshFilter>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            _ballMat = new Material(_mat);
            var br = bgo.GetComponent<MeshRenderer>();
            br.sharedMaterial = _ballMat;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            br.receiveShadows = false;
            bgo.SetActive(false);
        }

        /// <summary>The ring around the ball is up (for tests and captures).</summary>
        public bool BallRingVisible => _ballRing.gameObject.activeSelf;

        /// <summary>
        /// Dec 25: a kick 20 yards up is a brown speck against the stands and the towers, so it wears a ring in the color of
        /// its landing spot, facing the camera. high = 0 (near the ground, off) to 1. Call after Tick: it shows with the landing ring.
        /// </summary>
        public void TickBall(Vector3 ball, Camera cam, float high)
        {
            bool on = Visible && high > 0.02f && cam != null;
            if (_ballRing.gameObject.activeSelf != on) _ballRing.gameObject.SetActive(on);
            if (!on) return;
            Vector3 to = cam.transform.position - ball;
            _ballRing.position = ball;
            _ballRing.rotation = Quaternion.FromToRotation(Vector3.up, to);
            _ballRing.localScale = Vector3.one * (to.magnitude * BallRingPerMeter);
            var c = Ice; c.a = 0.95f * high;
            _ballMat.color = c;
            if (_ballMat.HasProperty("_BaseColor")) _ballMat.SetColor("_BaseColor", c);
        }

        /// <summary>A forward pass in the air (not a kick, a long snap or a throw-away)?</summary>
        public static bool IsPassInAir(Match m) =>
            m != null && m.Phase == Phase.Live && m.Ball.Fl != null && !m.Ball.Fl.Kick && !m.Ball.Fl.Snap && !m.Ball.Fl.Away && m.Ball.Holder == null;

        /// <summary>Dec 25: your own kickoff or punt in the air (not a field goal): the ring shows where it comes down.</summary>
        public static bool IsOwnKickInAir(Match m) =>
            m != null && m.Phase == Phase.Live && m.HumanKicks && m.Kick != KickKind.FieldGoal && m.Ball.Fl != null && m.Ball.Fl.Kick && m.Ball.Holder == null;

        /// <summary>Dec 25: a kickoff or punt coming down to your return team: the same ring shows where.</summary>
        public static bool IsKickToYouInAir(Match m) =>
            m != null && m.Phase == Phase.Live && m.Kicked && m.Ball.Fl != null && m.Ball.Fl.Kick && m.Ball.Holder == null
            && (m.Kick == KickKind.Kickoff ? m.HumanOnOffense : m.Kick == KickKind.Punt && m.HumanOnDefense);

        /// <summary>Per frame. show = the setting is on and this is a game a person is playing (not attract, not a replay).</summary>
        public void Tick(Match m, bool show)
        {
            bool on = show && (IsPassInAir(m) || IsOwnKickInAir(m) || IsKickToYouInAir(m));
            if (_root.gameObject.activeSelf != on) _root.gameObject.SetActive(on);
            if (!on) return;
            var f = m.Ball.Fl;
            float u = f.T > 1e-6 ? Mathf.Clamp01((float)(f.t / f.T)) : 1f;
            // closes in on the spot as the ball comes down, and firms up
            float s = Mathf.Lerp(StartScale, 1f, 1f - (1f - u) * (1f - u));
            float pulse = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 10f) * (1f - u);
            float d = RadiusYds * _y * s * pulse;
            _root.position = _world(f.Ex, f.Ez, 0.03);
            _root.localScale = new Vector3(d, 1f, d);
            _root.rotation = Quaternion.Euler(0f, Time.unscaledTime * 40f, 0f);   // the tick marks turn slowly
            var c = Ice; c.a = Mathf.Lerp(0.55f, 0.95f, u);
            _mat.color = c;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
        }

        /// <summary>A unit ring (outer radius 1) with a dot in the middle and four short ticks pointing in.</summary>
        static Mesh BuildMesh()
        {
            const int seg = 48;
            const float rIn = 0.8f, rOut = 1f, dot = 0.14f, tIn = 0.55f, tW = 0.06f;
            var v = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, cx = Mathf.Cos(a), sz = Mathf.Sin(a);
                v.Add(new Vector3(cx * rIn, 0, sz * rIn)); v.Add(new Vector3(cx * rOut, 0, sz * rOut));
                if (i < seg) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 }); }
            }
            int c0 = v.Count; v.Add(Vector3.zero);
            for (int i = 0; i <= seg / 2; i++) { float a = i * Mathf.PI * 2f / (seg / 2); v.Add(new Vector3(Mathf.Cos(a) * dot, 0, Mathf.Sin(a) * dot)); }
            for (int i = 0; i < seg / 2; i++) t.AddRange(new[] { c0, c0 + i + 2, c0 + i + 1 });
            for (int q = 0; q < 4; q++)
            {
                float a = q * Mathf.PI / 2f; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var side = new Vector3(-dir.z, 0, dir.x) * tW;
                int b = v.Count;
                v.Add(dir * tIn - side); v.Add(dir * tIn + side); v.Add(dir * rIn - side); v.Add(dir * rIn + side);
                t.AddRange(new[] { b, b + 2, b + 3, b, b + 3, b + 1 });
            }
            var mesh = new Mesh { name = "PassTargetRing" };
            mesh.SetVertices(v);
            // both windings so it shows from any camera
            int n = t.Count; for (int i = 0; i < n; i += 3) t.AddRange(new[] { t[i], t[i + 2], t[i + 1] });
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
