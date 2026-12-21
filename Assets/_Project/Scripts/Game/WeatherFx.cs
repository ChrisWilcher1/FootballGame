using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootballGame.Game
{
    /// <summary>
    /// What falls: rain in two depths with splashes on the grass, or snow. Each is one mesh moved on the GPU
    /// (Resources/Shaders/Precip.shader), so the whole effect is two or three draw calls. A phone that had to step its
    /// graphics down draws half as many drops.
    /// </summary>
    public sealed class WeatherFx : MonoBehaviour
    {
        const string ShaderPath = "Shaders/Precip";

        sealed class Layer { public Material Mat; public Vector3 Box, Velocity, Drift; public bool Ground; public float Ahead; }

        readonly System.Collections.Generic.List<Layer> _layers = new System.Collections.Generic.List<Layer>();
        Camera _cam;
        float _clock;
        /// <summary>True while the game is paused: the drops hang where they are.</summary>
        public System.Func<bool> Frozen;
        /// <summary>Draw calls this weather adds.</summary>
        public int Layers => _layers.Count;

        /// <summary>Adds the weather to the match; null when it is clear.</summary>
        public static WeatherFx Add(Transform parent, Camera cam, Weather w, SkyKind sky)
        {
            if (!w.Falling || cam == null) return null;
            var shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported) { Debug.LogWarning("[FootballGame] no precipitation shader; " + w.Kind + " shows on the ground only"); return null; }
            var go = new GameObject("Weather" + w.Kind);
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<WeatherFx>();
            fx._cam = cam;
            bool night = sky == SkyKind.Night;
            float a = w.Amount;
            if (w.Kind == WeatherKind.Rain)
            {
                var c = night ? new Color(0.78f, 0.84f, 0.95f) : new Color(0.86f, 0.89f, 0.93f);
                fx.Layer_(shader, "RainNear", (int)(1500 * a), 0, new Vector3(26f, 18f, 26f), new Vector3(1.6f, -19f, 0.8f), new Vector4(0.011f, 0.62f, 1.1f, 0f), Alpha(c, 0.42f), 9f);
                fx.Layer_(shader, "RainFar", (int)(2400 * a), 0, new Vector3(80f, 34f, 80f), new Vector3(1.6f, -19f, 0.8f), new Vector4(0.014f, 0.95f, 1f, 0f), Alpha(c, 0.3f), 34f);
                fx.Layer_(shader, "Splashes", (int)(1100 * a), 2, new Vector3(44f, 1f, 44f), Vector3.zero, new Vector4(0.085f, 0.1f, 2f, 0f), Alpha(c, 0.42f), 20f);
            }
            else
            {
                var c = night ? new Color(0.92f, 0.95f, 1f) : new Color(0.97f, 0.98f, 1f);
                fx.Layer_(shader, "SnowNear", (int)(1300 * a), 1, new Vector3(26f, 18f, 26f), new Vector3(0.7f, -1.7f, 0.35f), new Vector4(0.055f, 0f, 2.4f, 0.22f), Alpha(c, 0.95f), 9f);
                fx.Layer_(shader, "SnowFar", (int)(2800 * a), 1, new Vector3(80f, 34f, 80f), new Vector3(0.9f, -2.1f, 0.45f), new Vector4(0.08f, 0f, 2.2f, 0.35f), Alpha(c, 0.85f), 34f);
            }
            fx.LateUpdate();
            return fx;
        }

        static Color Alpha(Color c, float a) { c.a = a; return c; }

        void Layer_(Shader shader, string name, int count, int mode, Vector3 box, Vector3 velocity, Vector4 size, Color color, float ahead)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Quads(count, (uint)(name.Length * 7919 + 13));
            var m = new Material(shader) { name = name };
            m.SetColor("_Color", color);
            m.SetVector("_Box", box);
            m.SetVector("_Fall", velocity);
            m.SetVector("_Size", size);
            m.SetFloat("_Mode", mode);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _layers.Add(new Layer { Mat = m, Box = box, Velocity = velocity, Ground = mode == 2, Ahead = ahead });
        }

        static Mesh Quads(int count, uint seed)
        {
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            var v = new Vector3[count * 4]; var uv = new Vector4[count * 4]; var tri = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                var at = new Vector3(R(), R(), R()); float a = R(), b = R();
                for (int k = 0; k < 4; k++)
                {
                    v[i * 4 + k] = at;
                    uv[i * 4 + k] = new Vector4((k & 1) * 2 - 1, (k >> 1) * 2 - 1, a, b);
                }
                int t = i * 6, q = i * 4;
                tri[t] = q; tri[t + 1] = q + 2; tri[t + 2] = q + 1; tri[t + 3] = q + 1; tri[t + 4] = q + 2; tri[t + 5] = q + 3;
            }
            var mesh = new Mesh { name = "Precip", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = v; mesh.SetUVs(0, uv); mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);   // the shader places it: never culled
            mesh.UploadMeshData(true);
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var l in _layers) if (l.Mat != null) Destroy(l.Mat);
            foreach (var f in GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) Destroy(f.sharedMesh);
        }

        void LateUpdate()
        {
            if (_cam == null) return;
            float dt = Frozen != null && Frozen() ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
            _clock = Mathf.Repeat(_clock + dt, 600f);
            var cam = _cam.transform.position;
            var fwd = _cam.transform.forward;
            float keep = RenderQuality.Level >= 2 ? 0.5f : 1f;
            foreach (var l in _layers)
            {
                l.Drift += l.Velocity * dt;
                l.Drift = new Vector3(Mathf.Repeat(l.Drift.x, l.Box.x), Mathf.Repeat(l.Drift.y, l.Box.y), Mathf.Repeat(l.Drift.z, l.Box.z));
                var c = cam + fwd * l.Ahead;
                if (l.Ground && fwd.y < -0.05f)
                {
                    // splashes gather where the camera is looking at the grass
                    float d = Mathf.Min(cam.y / -fwd.y, 60f);
                    c = cam + fwd * d; c.y = 0f;
                }
                l.Mat.SetVector("_Center", c);
                l.Mat.SetVector("_Drift", l.Drift);
                l.Mat.SetFloat("_Clock", _clock);
                l.Mat.SetFloat("_Keep", keep);
            }
        }
    }
}
