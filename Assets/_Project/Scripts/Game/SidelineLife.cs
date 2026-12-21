using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 21 (Chris: props on the sideline so it looks more real): what stands around a pro field. Each team area has
    /// its substitutes, coaches and staff with benches, drinks, trunks and tables; the chain crew holds the sticks; four
    /// officials work the sidelines; photographers, camera crews, a reporter and security ring the field; numbered yard
    /// markers run down both sides. Everyone turns with the ball, shifts his weight, and gets out of the way when a play
    /// spills over. The benches react: arms up for their own big plays, heads down for the other side's; officials
    /// signal scores. Presentation only: nothing here touches the sim, so online play and replays are unaffected.
    /// People are low-poly meshes moved by blend shapes (no skeletons), props are one combined mesh per color set, and
    /// contact shadows are one mesh, to stay cheap on a phone.
    /// </summary>
    public sealed class SidelineLife : MonoBehaviour
    {
        const float Y = PlayerView.YardsToMeters;
        static readonly float Hw = (float)Field.HalfWidth;

        enum Job { Stand, Sit, HeadCoach, Coach, Official, BoxMan, RodBack, RodFront, Camera, Guard }

        sealed class Person
        {
            public Transform T; public SkinnedMeshRenderer R; public Job Job;
            public int Team = -1;            // 0 home, 1 away, -1 neither
            public Vector3 Home, Pos, Vel;   // meters; Home = where he belongs right now
            public float Yaw0, Yaw, Phase, Rate, Turn, Stride, Lag;
            public Vector2 Dodge;
            public int Idle = -1, Cheer = -1, Slump = -1, WalkA = -1, WalkB = -1;
            public float WIdle, WCheer, WSlump, WMove, CheerT, SlumpT, Wait, Keen;
            public float LIdle = -1, LCheer = -1, LSlump = -1, LA = -1, LB = -1;   // last weights sent to the renderer
            public bool Hidden, Extra; public float Shadow = 0.36f;
        }

        readonly List<Person> _people = new List<Person>();
        readonly Dictionary<int, Material> _mats = new Dictionary<int, Material>();
        Material _template; Uniform[] _uni; TeamStyle[] _style;
        Mesh _blobs; Vector3[] _blobPos; int _propBlobs;
        System.Func<float, float, float> _shade; Vector3 _sunDir; float _sunLen, _t; uint _rng = 90210;
        Transform _root;
        readonly Person[] _head = new Person[2];

        /// <summary>How many people stand around the field (for the capture test's report).</summary>
        public int Count => _people.Count;

        float Rnd() { _rng = _rng * 1664525u + 1013904223u; return (_rng >> 8) / 16777216f; }
        float Rnd(float a, float b) => a + (b - a) * Rnd();

        // ------------------------------------------------------------------ building

        public void Build(Material template, Uniform home, Uniform away, TeamStyle homeStyle, TeamStyle awayStyle, VenueStyle venue)
        {
            _template = template; _uni = new[] { home, away }; _style = new[] { homeStyle, awayStyle };
            _root = transform;
            if (SidelineAsset.Get("bench") == null) return;
            VenueAtmosphere.SunAngles(venue, out float pitch, out float yaw);
            bool sunny = venue.Sky == SkyKind.Day && venue.Roof == RoofKind.Open;
            _sunDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            _sunLen = sunny ? Mathf.Clamp(1.7f / Mathf.Tan(Mathf.Max(20f, pitch) * Mathf.Deg2Rad), 0.2f, 2.4f) : 0f;
            _shade = StadiumBuilder.FieldShade(venue);   // under a canopy nobody throws a long shadow
            bool small = venue.Decks <= 1;   // the lower leagues' little grounds: fewer staff, no big TV crew

            var blobs = new List<Vector4>();   // props' shadows: x, z, half sizes
            for (int k = 0; k < 2; k++) TeamArea(k, small, blobs);
            Neutral(small, blobs);
            BuildBlobs(blobs, sunny ? 0.5f : 0.4f);
        }

        void TeamArea(int k, bool small, List<Vector4> blobs)
        {
            float sx = k == 0 ? -1f : 1f, face = k == 0 ? 90f : -90f;   // home on the camera-left side; everyone faces the field
            var props = new List<CombineInstance>();
            void Prop(string n, float outYd, float z, float turn = 0f) => AddProp(props, blobs, n, sx * (Hw + outYd), z, face + turn);
            foreach (float z in new[] { 35.5f, 42f, 58f, 64.5f }) Prop("bench", 8.9f, z);
            Prop("drinks", 8.8f, 47.6f, 4f); Prop("phones", 8.9f, 50.6f); Prop("drinks", 8.8f, 53.2f, -5f);
            Prop("trunk", 9.1f, 31.4f, 12f); Prop("trunk", 9.2f, 68.8f, -8f);
            Prop("medtable", 8.9f, 38.8f + (k == 0 ? 0f : 22.4f), 3f);
            Prop("fan", 9.0f, 39.0f + (k == 0 ? 22.2f : 0f), 14f);
            Prop("net", 9.2f, 73.4f, 90f); Prop("ballrack", 8.6f, 71.4f, 20f);
            foreach (var (o, z) in new[] { (7.2f, 37.2f), (7.3f, 56.1f), (6.9f, 63.3f), (7.4f, 45.2f) }) Prop("loose", o, z, Rnd(-60f, 60f));
            Combine("Props" + k, props, Mat(k, 2));

            // substitutes: a loose line behind the coaches, in twos and threes, plus men on the benches
            string[] subs = { "sub_hips", "sub_collar", "sub_down", "sub_cross", "sub_lean", "sub_hips", "sub_bare", "sub_collar", "sub_kneel", "sub_cross", "sub_down", "sub_lean", "sub_hips", "sub_bare", "sub_cross", "sub_collar" };
            int n = small ? 10 : subs.Length;
            float z0 = 32.2f;
            for (int i = 0; i < n; i++)
            {
                z0 += i % 3 == 0 ? Rnd(2.4f, 3.4f) : Rnd(1.15f, 1.6f);
                if (z0 > 68f) break;
                var p = Add(subs[(i + k * 5) % subs.Length], Job.Stand, k, sx * (Hw + 5.6f + (i % 3 == 1 ? 1.1f : 0f) + Rnd(0f, 0.6f)), z0, face + Rnd(-14f, 14f), 0f, Rnd(0.97f, 1.04f));
                if (p != null) p.Extra = i % 3 == 1;
            }
            foreach (var (z, s) in new[] { (34.4f, "sub_sit"), (36.3f, "sub_sit2"), (41.2f, "sub_sit"), (57.1f, "sub_sit2"), (58.9f, "sub_sit"), (65.2f, "sub_sit2") })
            {
                if (small && s == "sub_sit2") continue;
                Add(s, Job.Sit, k, sx * (Hw + 8.86f), z + k * 0.35f, face + Rnd(-6f, 6f), 0f, 1f);
            }
            // the head coach walks the line with the ball; his assistants keep near him
            _head[k] = Add("coach_head", Job.HeadCoach, k, sx * (Hw + 4.35f), 50f, face, 0f, 1.02f);
            var c1 = Add("coach_cross", Job.Coach, k, sx * (Hw + 4.5f), 45f, face, 0f, 1f); if (c1 != null) c1.Lag = -5f;
            var c2 = Add("coach_clip", Job.Coach, k, sx * (Hw + 4.4f), 54f, face, 0f, 1f); if (c2 != null) c2.Lag = 4.2f;
            if (!small)
            {
                // these two stay put, beyond the ends of the assistants' walk
                Add("coach_point", Job.Stand, k, sx * (Hw + 4.5f), 31.5f, face, 0f, 1f);
                Add("coach_knees", Job.Stand, k, sx * (Hw + 4.4f), 67.6f, face, 0f, 1f);
                Add("staff_tablet", Job.Stand, k, sx * (Hw + 7.6f), 50.3f, face + 150f, 0f, 0.99f);
            }
            Add("trainer", Job.Stand, k, sx * (Hw + 7.3f), 39.6f, face, 0f, 1f);
            Add("water", Job.Stand, k, sx * (Hw + 6.6f), 52.9f, face, 0f, 0.97f);
            Add("ballkid", Job.Stand, k, sx * (Hw + 4.2f), 70.4f, face, 0f, 0.93f);
        }

        void Neutral(bool small, List<Vector4> blobs)
        {
            // yard markers down both sidelines, their numbers facing up and down the field
            var props = new List<CombineInstance>();
            foreach (float sx in new[] { -1f, 1f })
                for (int yd = 0; yd <= 100; yd += 10)
                    AddProp(props, blobs, yd == 0 || yd == 100 ? "markG" : "mark" + (yd <= 50 ? yd : 100 - yd), sx * (Hw + 3.5f), yd, sx * 12f);
            AddProp(props, blobs, "medcart", Hw + 8.6f, -15.5f, -150f);
            if (!small)
            {
                AddProp(props, blobs, "camcart", -(Hw + 8.2f), 23f, 90f);
                AddProp(props, blobs, "camcart", Hw + 8.2f, 79f, -90f);
            }
            Combine("PropsField", props, Mat(2, 3));

            // chain crew on the far sideline: the box man and two men on the sticks
            Add("chain", Job.BoxMan, -1, Hw + 2.0f, 50f, -90f, 0f, 1f);
            Add("chain", Job.RodBack, -1, Hw + 2.9f, 50f, -90f, 0f, 1.03f);
            Add("chain", Job.RodFront, -1, Hw + 2.0f, 60f, -90f, 0f, 0.98f);
            // officials just off the sideline: two on the line of scrimmage, two deep
            foreach (float sx in new[] { -1f, 1f })
            {
                Add("official", Job.Official, -1, sx * (Hw + 1.0f), 50f, -sx * 90f, 0f, 1f);
                var deep = Add("official", Job.Official, -1, sx * (Hw + 1.1f), 68f, -sx * 90f, 0f, 1.02f); if (deep != null) deep.Lag = 18f;
            }
            // media behind the end lines, away from the goal posts, and at the corners
            foreach (float ez in new[] { -1f, 1f })
            {
                float line = ez < 0 ? -13.6f : 113.6f, f = ez < 0 ? 0f : 180f;
                foreach (var (x, m) in new[] { (-19.5f, "photo_kneel"), (-17.7f, "photo_stand"), (-11.4f, "photo_kneel"), (12.2f, "photo_kneel"), (13.9f, "photo_kneel"), (20.8f, "photo_stand") })
                    if (!small || m == "photo_stand") Add(m, Job.Camera, -1, x + ez * 0.8f, line + ez * Rnd(0f, 0.9f), f, 0f, Rnd(0.95f, 1.03f));
                if (!small)
                {
                    Add("eng", Job.Camera, -1, ez * (Hw + 3.4f), ez < 0 ? -4f : 104f, -ez * 90f, 0f, 1f);
                    Tripod(-ez * (Hw + 4.4f), ez < 0 ? -8f : 108f, ez * 90f);
                }
            }
            if (!small)
            {
                Tripod(-(Hw + 5.2f), 77f, 90f); Tripod(Hw + 5.2f, 24f, -90f);
                Add("dish", Job.Camera, -1, -(Hw + 3.8f), 26.5f, 90f, 0f, 1f); Add("dish", Job.Camera, -1, Hw + 3.8f, 74.5f, -90f, 0f, 1f);
                Add("eng", Job.Camera, -1, -(Hw + 4.0f), 72.6f, 90f, 0f, 1.02f);
                Add("reporter", Job.Stand, -1, Hw + 4.6f, 28.4f, -90f, 0f, 0.95f);
                // operators up on the camera carts (seat height on the mast)
                Add("tvseat", Job.Sit, -1, -(Hw + 8.42f), 22.62f, 90f, 1.79f, 1f); Add("tvseat", Job.Sit, -1, Hw + 8.42f, 79.38f, -90f, 1.79f, 1f);
            }
            // security along the wall, watching the stands
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in small ? new[] { 10f, 90f } : new[] { -6f, 16f, 86f, 107f })
                    Add("security", Job.Guard, -1, sx * (Hw + 10.4f), z, sx * 90f, 0f, 1.03f);
            foreach (float z in new[] { -19.6f, 119.6f })
                foreach (float x in new[] { -15f, 15f }) Add("security", Job.Guard, -1, x, z, z < 0 ? 180f : 0f, 0f, 1.03f);
        }

        /// <summary>A camera on a tripod that turns with its operator.</summary>
        void Tripod(float xYd, float zYd, float yaw)
        {
            var p = Add("tvop", Job.Camera, -1, xYd, zYd, yaw, 0f, 1f);
            var m = SidelineAsset.Get("tvtripod");
            if (p == null || m == null) return;
            var go = new GameObject("Tripod");
            go.transform.SetParent(p.T, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.85f);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            Quiet(go.AddComponent<MeshRenderer>(), Mat(2, 3));
        }

        static void Quiet(Renderer r, Material m)
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // contact shadows come from the blob mesh
            r.receiveShadows = false;
        }

        /// <summary>set: 0 home, 1 away, 2 neutral. One material per color set and skin tone.</summary>
        Material Mat(int set, int tone)
        {
            int key = set * 16 + tone;
            if (_mats.TryGetValue(key, out var m)) return m;
            var st = _style[set == 1 ? 1 : 0]; var u = _uni[set == 1 ? 1 : 0];
            var saved = Resources.Load<Material>("PlayerBody");   // smoothness from alpha, same shader variant as the players
            m = new Material(saved != null ? saved : _template) { name = "Sideline" + key };
            // very dark or very light team colors would lose the folds of a jacket, so keep them off the ends
            Color p = LogoPainter.C(st.Primary); p = Color.Lerp(p, new Color(0.5f, 0.5f, 0.52f), LogoPainter.Luma(p) < 0.12f ? 0.12f : 0f);
            var tex = SidelineAsset.Palette(u, p, LogoPainter.C(st.Secondary), LogoPainter.C(st.Accent), Uniform.ToneColor(tone), 0.9f);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", saved != null ? 1f : 0.12f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            _mats[key] = m;
            return m;
        }

        void AddProp(List<CombineInstance> to, List<Vector4> blobs, string name, float xYd, float zYd, float yaw)
        {
            var m = SidelineAsset.Get(name);
            if (m == null) return;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            to.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(new Vector3(xYd * Y, 0f, zYd * Y), rot, Vector3.one) });
            var e = m.bounds.extents; float c = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)), s = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad));
            blobs.Add(new Vector4(xYd * Y, zYd * Y, (e.x * c + e.z * s) * 1.25f + 0.1f, (e.x * s + e.z * c) * 1.25f + 0.1f));
        }

        void Combine(string name, List<CombineInstance> parts, Material mat)
        {
            if (parts.Count == 0) return;
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Quiet(go.AddComponent<MeshRenderer>(), mat);
        }

        Person Add(string mesh, Job job, int team, float xYd, float zYd, float yaw, float height, float scale)
        {
            var m = SidelineAsset.Get(mesh);
            if (m == null) return null;
            int i = _people.Count;
            var go = new GameObject(mesh);
            go.transform.SetParent(_root, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = m;
            Quiet(r, Mat(team < 0 ? 2 : team, Uniform.ToneFor(i * 31 + 7)));
            r.updateWhenOffscreen = false;
            r.localBounds = new Bounds(new Vector3(0f, 1.1f, 0f), new Vector3(1.8f, 2.6f, 1.8f));   // arms up and a stride stay inside
            r.skinnedMotionVectors = false;
            var p = new Person
            {
                T = go.transform, R = r, Job = job, Team = team, Home = new Vector3(xYd * Y, height, zYd * Y), Yaw0 = yaw, Yaw = yaw,
                Phase = Rnd(0f, 50f), Rate = Rnd(0.22f, 0.5f), Keen = Rnd(), Turn = job == Job.Camera ? 80f : job == Job.Sit ? 22f : job == Job.Guard ? 10f : 55f,
                Idle = m.GetBlendShapeIndex("idle"), Cheer = m.GetBlendShapeIndex("cheer"), Slump = m.GetBlendShapeIndex("slump"),
                WalkA = m.GetBlendShapeIndex("walkA"), WalkB = m.GetBlendShapeIndex("walkB")
            };
            p.Pos = p.Home;
            go.transform.localPosition = p.Pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            _people.Add(p);
            return p;
        }

        // ------------------------------------------------------------------ contact shadows

        const float BlobY = 0.03f;   // just over the team area's painted apron

        void BuildBlobs(List<Vector4> props, float alpha)
        {
            var baseMat = Resources.Load<Material>("CoverageZone");   // a saved see-through material, so its shader variant is on the phone
            if (baseMat == null) return;
            var mat = new Material(baseMat) { name = "SidelineShadow" };
            const int S = 64;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f, d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(255f * d * d * (3f - 2f * d)));
                }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "Blob", wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply(true, true);
            var c = new Color(0.01f, 0.03f, 0.015f, Mathf.Clamp01(alpha * 1.5f));
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 20;

            _propBlobs = props.Count;
            int n = props.Count + _people.Count;
            _blobPos = new Vector3[n * 4];
            var uv = new Vector2[n * 4]; var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(0, 1); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(1, 0);
                int t = i * 6, v = i * 4;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2; tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            for (int i = 0; i < props.Count; i++)
            {
                var b = props[i];
                Vector3 mid = new Vector3(b.x, BlobY, b.y) + _sunDir * SunLen(b.x, b.y) * 0.2f;
                _blobPos[i * 4] = mid + new Vector3(-b.z, 0, -b.w); _blobPos[i * 4 + 1] = mid + new Vector3(-b.z, 0, b.w);
                _blobPos[i * 4 + 2] = mid + new Vector3(b.z, 0, b.w); _blobPos[i * 4 + 3] = mid + new Vector3(b.z, 0, -b.w);
            }
            for (int i = 0; i < _people.Count; i++) SetBlob(i);
            _blobs = new Mesh { name = "SidelineShadows" };
            _blobs.MarkDynamic();
            _blobs.vertices = _blobPos; _blobs.uv = uv; _blobs.triangles = tris;
            _blobs.bounds = new Bounds(new Vector3(0, 0, 50f * Y), new Vector3(90f, 2f, 150f));
            var go = new GameObject("SidelineShadows");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _blobs;
            Quiet(go.AddComponent<MeshRenderer>(), mat);
        }

        float SunLen(float x, float z) => _sunLen <= 0f || _shade == null ? _sunLen : _sunLen * (1f - _shade(x / Y, z / Y));

        void SetBlob(int i)
        {
            var p = _people[i];
            int v = (_propBlobs + i) * 4;
            if (p.Hidden || p.Home.y > 0.1f) { for (int k = 0; k < 4; k++) _blobPos[v + k] = Vector3.zero; return; }
            // round under the lights, stretched away from the sun in the afternoon
            Vector3 f = _sunLen > 0f ? _sunDir : Vector3.forward, s = new Vector3(f.z, 0f, -f.x);
            Vector3 c = new Vector3(p.Pos.x, BlobY, p.Pos.z);
            float w = p.Shadow * 1.5f;
            Vector3 a = c - f * w, b = c + f * (w + SunLen(p.Pos.x, p.Pos.z));
            _blobPos[v] = a - s * w; _blobPos[v + 1] = b - s * w; _blobPos[v + 2] = b + s * w; _blobPos[v + 3] = a + s * w;
        }

        // ------------------------------------------------------------------ reactions

        /// <summary>A team's bench goes up (power 0..1: how many of them and how long); the other side's heads drop.</summary>
        public void React(int team, float power)
        {
            foreach (var p in _people)
            {
                if (p.Team < 0) continue;
                if (p.Team == team)
                {
                    if (p.Keen > 0.15f + power) continue;
                    p.CheerT = Mathf.Max(p.CheerT, 0.9f + power * 2.6f + p.Keen); p.SlumpT = 0f; p.Wait = 0.1f + Rnd() * 0.45f;
                }
                else if (power > 0.55f && p.Keen < power * 0.7f && p.CheerT <= 0f) { p.SlumpT = 2f + power * 2f; p.Wait = 0.4f + Rnd() * 0.9f; }
            }
        }

        /// <summary>Both arms straight up from the officials: a touchdown or a good kick.</summary>
        public void SignalScore()
        {
            foreach (var p in _people) if (p.Job == Job.Official) { p.CheerT = 2.6f; p.Wait = 0.15f + 0.2f * p.Keen; }
        }

        // ------------------------------------------------------------------ every frame

        /// <summary>
        /// ball, los: world positions. box, back, front: where the down box and the two sticks stand (front/back inactive
        /// when there is no line to gain). views: the men in play, so people can get out of their way.
        /// </summary>
        public void Tick(float dt, Vector3 ball, Vector3 los, Transform box, Transform back, Transform front, float attackDir, bool live, MatchPlayerView[] views, Camera cam)
        {
            if (_people.Count == 0) return;
            _t += dt;
            bool thin = RenderQuality.Level >= 2;   // a phone that had to step its graphics down draws a shorter bench
            Vector3 cp = cam != null ? cam.transform.position : Vector3.up * 100f, cf = cam != null ? cam.transform.forward : Vector3.forward;
            bool low = cam != null && cp.y < 4.5f;   // a close-up (a touchdown dance): nobody may stand in front of the lens
            float edge = (Hw - 1f) * Y;
            for (int i = 0; i < _people.Count; i++)
            {
                var p = _people[i];
                // where he belongs
                switch (p.Job)
                {
                    case Job.HeadCoach: p.Home.z = Mathf.Clamp(los.z / Y, 39.5f, 60.5f) * Y; break;
                    case Job.Coach: if (_head[p.Team] != null) p.Home.z = _head[p.Team].Pos.z + p.Lag * Y; break;   // keeps his distance from the head coach himself
                    case Job.Official: p.Home.z = Mathf.Clamp((live ? Mathf.Lerp(los.z, ball.z, p.Lag > 0f ? 0.8f : 0.9f) : los.z) / Y + p.Lag * attackDir, -9f, 109f) * Y; break;
                    case Job.BoxMan: Hold(p, box); break;
                    case Job.RodBack: Hold(p, back); break;
                    case Job.RodFront: Hold(p, front); break;
                }
                // out of the way of anyone who comes over the sideline
                Vector2 push = Vector2.zero;
                bool held = p.Job == Job.BoxMan || p.Job == Job.RodBack || p.Job == Job.RodFront;   // he stays with his pole
                if (!held && p.Job != Job.Sit && p.Job != Job.Guard && views != null)
                    foreach (var v in views)
                    {
                        if (v == null) continue;
                        Vector3 q = v.transform.position;
                        if (Mathf.Abs(q.x) < edge && q.z > -10f * Y && q.z < 110f * Y && p.Job != Job.Official) continue;
                        float dx = p.Home.x + p.Dodge.x - q.x, dz = p.Home.z + p.Dodge.y - q.z, d2 = dx * dx + dz * dz;
                        const float R = 1.9f;
                        if (d2 > R * R) continue;
                        float d = Mathf.Sqrt(d2);
                        Vector2 away = d > 0.05f ? new Vector2(dx, dz) / d : new Vector2(Mathf.Sign(p.Home.x), 0f);
                        away.x += Mathf.Sign(p.Home.x) * 0.6f;   // backward, not onto the field
                        push += away.normalized * (R - d);
                    }
                Vector2 dodge = Vector2.ClampMagnitude(p.Dodge + push, 2.4f);
                p.Dodge = push.sqrMagnitude > 0f ? Vector2.MoveTowards(p.Dodge, dodge, 6f * dt) : Vector2.MoveTowards(p.Dodge, Vector2.zero, 1.1f * dt);

                // get there: a walk, a jog, or a run for the officials and the chain crew
                Vector3 want = p.Home + new Vector3(p.Dodge.x, 0f, p.Dodge.y), to = want - p.Pos;
                float dist = to.magnitude;
                if (dist > 32f) { p.Pos = want; p.Vel = Vector3.zero; }   // a change of possession or a cut: he is already there
                else if (dist > 0.001f)
                {
                    float top = held ? 40f : p.Job == Job.Official ? 7.5f : p.Dodge.sqrMagnitude > 0.01f ? 6f : 1.7f;
                    float slack = held || p.Job == Job.Official || p.Dodge.sqrMagnitude > 0.01f ? 0f : p.Vel.sqrMagnitude > 0.01f ? 0.05f : p.Job == Job.Coach ? 0.5f : 1.2f;   // coaches don't twitch with every yard
                    Vector3 vel = dist > slack ? to / dist * Mathf.Min(top, held ? dist / Mathf.Max(dt, 1e-3f) : dist * 3f) : Vector3.zero;
                    p.Vel = held ? vel : Vector3.MoveTowards(p.Vel, vel, 14f * dt);
                    p.Pos += Vector3.ClampMagnitude(p.Vel * dt, dist);
                }
                else p.Vel = Vector3.zero;
                float speed = p.Vel.magnitude;

                bool hide = thin && p.Extra || p.Job == Job.RodBack && !back.gameObject.activeSelf || p.Job == Job.RodFront && !front.gameObject.activeSelf;   // no line to gain (goal to go, a try): the sticks are off
                if (low && !hide)
                {
                    Vector3 rel = p.Pos + Vector3.up * 1.1f - cp;
                    float along = Vector3.Dot(rel, cf);
                    hide = rel.sqrMagnitude < 4f || (along > 0f && along < 5f && (rel - cf * along).sqrMagnitude < 1f);
                }
                if (hide != p.Hidden) { p.Hidden = hide; p.T.gameObject.SetActive(!hide); }
                if (hide) continue;

                // turn with the ball (or the way he is running)
                float yaw = p.Yaw0;
                if (p.Job != Job.Guard && !(p.Job == Job.Stand && Mathf.Abs(Mathf.DeltaAngle(p.Yaw0, p.Pos.x < 0f ? 90f : -90f)) > 60f))
                {
                    Vector3 d = ball - p.Pos;
                    if (d.x * d.x + d.z * d.z > 1f) yaw = p.Yaw0 + Mathf.Clamp(Mathf.DeltaAngle(p.Yaw0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), -p.Turn, p.Turn);
                }
                if (speed > 1.2f && p.WalkA >= 0 && !held) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(p.Vel.x, p.Vel.z) * Mathf.Rad2Deg, Mathf.Clamp01((speed - 1.2f) / 1.5f) * 0.85f);   // a pole man keeps facing the field: turning swings his hand off the pole
                p.Yaw = Mathf.LerpAngle(p.Yaw, yaw, 1f - Mathf.Exp(-(speed > 1f ? 8f : 2.4f) * dt));

                // pose weights
                if (p.Wait > 0f) p.Wait -= dt;
                else { if (p.CheerT > 0f) p.CheerT -= dt; if (p.SlumpT > 0f) p.SlumpT -= dt; }
                float cheer = p.Wait <= 0f && p.CheerT > 0f ? 1f : 0f, slump = p.Wait <= 0f && p.SlumpT > 0f && cheer == 0f ? 1f : 0f;
                float move = Mathf.Clamp01(speed / 0.9f);
                p.WCheer = Mathf.MoveTowards(p.WCheer, cheer, 4.5f * dt);
                p.WSlump = Mathf.MoveTowards(p.WSlump, slump, 1.8f * dt);
                p.WMove = Mathf.MoveTowards(p.WMove, move, 6f * dt);
                float sway = Mathf.Sin(_t * p.Rate + p.Phase) + 0.45f * Mathf.Sin(_t * p.Rate * 2.7f + p.Phase * 1.7f);
                p.WIdle = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(0.5f + sway * 0.6f)) * (1f - p.WCheer) * (1f - p.WSlump) * (1f - p.WMove) * (held ? 0.25f : 1f);
                float hop = 0f;
                if (p.WCheer > 0f && p.Job != Job.Official && p.Job != Job.Sit && p.WalkA >= 0) hop = Mathf.Abs(Mathf.Sin((_t + p.Phase) * (6f + p.Keen * 2f))) * 0.13f * p.WCheer * (1f - p.WMove);

                p.T.localPosition = p.Pos + Vector3.up * hop;
                p.T.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
                if (!p.R.isVisible) continue;
                Weight(p.R, p.Idle, p.WIdle, ref p.LIdle);
                Weight(p.R, p.Cheer, p.WCheer * (p.Job == Job.Official ? 1f : 0.86f + 0.14f * Mathf.Sin((_t + p.Phase) * 9f)), ref p.LCheer);
                Weight(p.R, p.Slump, p.WSlump, ref p.LSlump);
                if (p.WalkA >= 0)
                {
                    p.Stride += speed / Mathf.Lerp(0.7f, 1.5f, speed / 7f) * Mathf.PI * dt;
                    float s = Mathf.Sin(p.Stride) * p.WMove * (1f - p.WCheer * 0.6f);
                    Weight(p.R, p.WalkA, Mathf.Max(0f, s), ref p.LA);
                    Weight(p.R, p.WalkB, Mathf.Max(0f, -s), ref p.LB);
                }
            }
            if (_blobs != null)
            {
                for (int i = 0; i < _people.Count; i++) SetBlob(i);
                _blobs.vertices = _blobPos;
            }
        }

        /// <summary>Behind the pole he holds, with his right hand on it.</summary>
        static void Hold(Person p, Transform pole)
        {
            if (pole == null || !pole.gameObject.activeSelf) return;   // no line to gain: he waits where he was
            var q = pole.localPosition;
            // facing the field (-x): his right hand, 16 cm to his right and 38 cm in front, is on the pole
            p.Home.x = q.x + 0.42f; p.Home.z = q.z - 0.18f;
            p.Dodge = Vector2.zero; p.Turn = 0f;
        }

        static void Weight(SkinnedMeshRenderer r, int shape, float w, ref float last)
        {
            if (shape < 0) return;
            w *= 100f;
            if (Mathf.Abs(w - last) < 0.4f && !(w == 0f && last != 0f)) return;
            last = w;
            r.SetBlendShapeWeight(shape, w);
        }
    }
}
