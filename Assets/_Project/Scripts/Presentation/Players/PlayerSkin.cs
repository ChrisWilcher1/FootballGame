using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>Which body a player wears: linemen, the middle build (QB, RB, TE, LB), the lean one (WR, CB, S), or the single body everyone had before Dec 26.</summary>
    public enum PlayerBuild { Line, Middle, Lean, Classic }

    /// <summary>
    /// The rigged player model (made with Meshy, rest pose baked, Unity space, meters) loaded from
    /// Resources/Players/<build>_fgs.bytes (line, middle, lean; player = the old single body). One shared mesh per build; each player gets its own bone transforms.
    /// File layout (little endian): "FGS1", bones, verts, indices; per bone: name (u8 length + utf8), parent (i32),
    /// rest position (3 f32); then positions, normals (3 f32 each), uvs (2 f32), bone indices (4 u8),
    /// weights (4 f32) per vertex; then u16 triangle indices. The Dec 26 bodies end with "NUM1" and their jersey number
    /// patches (<see cref="Patch"/>), written by Tools/player_bodies/pack.py.
    /// </summary>
    public sealed class PlayerMeshAsset
    {
        public string[] Names;
        public int[] Parents;
        public Vector3[] Rest;
        public Mesh Mesh;
        public Color32[] Parts, Skin;   // part map (R = part * 32, G = cloth shade) and skin texels; only read to paint uniforms, so not kept as textures
        /// <summary>Width and height of the maps, texels.</summary>
        public int MapSize;
        /// <summary>
        /// Dec 21 detail map (same UV layout, baked offline by Tools/player_detail): R = ambient occlusion, G = trim id * 16
        /// (1 helmet stripe, 2 stripe edge, 3 trim A band/collar, 4 trim B band, 5 pants stripe, 6 pants stripe edge,
        /// 8/9 helmet logo right/left), B,A = the logo decal's x,y (-1..1) on the helmet sides. Null on old data.
        /// </summary>
        public Color32[] Detail;

        /// <summary>Tangent-space folds, seams and pads (same UV layout). Null on the old body.</summary>
        public Texture2D Normal;
        /// <summary>A jersey number's square laid over this body's own chest or back: a grid of (N + 1) x (N + 1) points, z in model space.</summary>
        public struct Patch { public int N; public float Y, Height, Width; public bool Front; public float[] Z; }
        public Patch[] Numbers;
        /// <summary>The face behind the mask, with its expressions. Null on the old body.</summary>
        public FaceShape Face;
        /// <summary>How much deeper this chest is than the build the contact poses were made on, meters (a lineman's belly).</summary>
        public float Girth;

        /// <summary>Everyone in the old single body (before/after pictures).</summary>
        public static bool ClassicOnly;
        static readonly PlayerMeshAsset[] _cached = new PlayerMeshAsset[4];
        static readonly bool[] _tried = new bool[4];
        static readonly string[] Files = { "line", "middle", "lean", "player" };

        /// <summary>The model, or null if its files are missing (the procedural body is used then).</summary>
        public static PlayerMeshAsset Get(PlayerBuild build = PlayerBuild.Middle)
        {
            if (ClassicOnly) build = PlayerBuild.Classic;
            return Load(build) ?? Load(PlayerBuild.Classic);
        }

        static PlayerMeshAsset Load(PlayerBuild build)
        {
            int k = (int)build;
            if (_tried[k]) return _cached[k];
            _tried[k] = true;
            string file = "Players/" + Files[k];
            var data = Resources.Load<TextAsset>(file + "_fgs");
            var parts = Resources.Load<TextAsset>(file + "_parts");
            var skin = Resources.Load<TextAsset>(file + "_skin");
            if (data == null || parts == null || skin == null) return null;
            PlayerMeshAsset a;
            try { a = Parse(data.bytes); }
            catch (System.Exception e) { Debug.LogWarning("Player model failed to load: " + e.Message); return null; }
            a.Parts = Pixels(parts.bytes, out a.MapSize);
            a.Skin = Pixels(skin.bytes, out _);
            var detail = Resources.Load<TextAsset>(file + "_detail");
            if (detail != null) a.Detail = Pixels(detail.bytes, out _);
            if (a.Detail != null && a.Detail.Length != a.Parts.Length) a.Detail = null;
            var normal = Resources.Load<TextAsset>(file + "_normal");
            if (normal != null) a.Normal = Drawn(normal.bytes);
            a.AddPads();
            a.Face = FaceShape.Load(file);
            a.Face?.Fit(a.Mesh, a.Index("Head"));
            return _cached[k] = a;
        }

        static Color32[] Pixels(byte[] png, out int size)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(png, false);
            var px = t.GetPixels32();
            size = t.width;
            if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t);
            return px;
        }

        // goes to the screen as it is: linear, with mips, no copy kept
        static Texture2D Drawn(byte[] png)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
            t.LoadImage(png, true);
            return t;
        }

        static PlayerMeshAsset Parse(byte[] bytes)
        {
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (new string(br.ReadChars(4)) != "FGS1") throw new IOException("bad header");
            int nb = br.ReadInt32(), nv = br.ReadInt32(), ni = br.ReadInt32();
            var a = new PlayerMeshAsset { Names = new string[nb], Parents = new int[nb], Rest = new Vector3[nb] };
            for (int i = 0; i < nb; i++)
            {
                int len = br.ReadByte();
                a.Names[i] = System.Text.Encoding.UTF8.GetString(br.ReadBytes(len));
                a.Parents[i] = br.ReadInt32();
                a.Rest[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            }
            Vector3 V() => new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            var pos = new Vector3[nv]; for (int i = 0; i < nv; i++) pos[i] = V();
            var nrm = new Vector3[nv]; for (int i = 0; i < nv; i++) nrm[i] = V();
            var uv = new Vector2[nv]; for (int i = 0; i < nv; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            var bi = br.ReadBytes(nv * 4);
            var bw = new BoneWeight[nv];
            for (int i = 0; i < nv; i++)
            {
                float w0 = br.ReadSingle(), w1 = br.ReadSingle(), w2 = br.ReadSingle(), w3 = br.ReadSingle();
                bw[i] = new BoneWeight
                {
                    boneIndex0 = bi[i * 4], boneIndex1 = bi[i * 4 + 1], boneIndex2 = bi[i * 4 + 2], boneIndex3 = bi[i * 4 + 3],
                    weight0 = w0, weight1 = w1, weight2 = w2, weight3 = w3
                };
            }
            var tris = new int[ni];
            for (int i = 0; i < ni; i++) tris[i] = nv < 65536 ? br.ReadUInt16() : br.ReadInt32();
            var m = new Mesh { name = "Player" };
            if (nv >= 65536) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = pos; m.normals = nrm; m.uv = uv; m.boneWeights = bw; m.triangles = tris;
            var bind = new Matrix4x4[nb];
            for (int i = 0; i < nb; i++) bind[i] = Matrix4x4.Translate(-a.Rest[i]);   // bones rest with identity rotation
            m.bindposes = bind;
            m.RecalculateTangents();
            m.RecalculateBounds();
            m.UploadMeshData(false);
            a.Mesh = m;
            float front = 0f;
            for (int i = 0; i < nv; i++) if (pos[i].y > 1.12f && pos[i].y < 1.42f && Mathf.Abs(pos[i].x) < 0.1f) front = Mathf.Max(front, pos[i].z);
            a.Girth = Mathf.Max(0f, front - 0.165f);
            if (br.BaseStream.Position < br.BaseStream.Length && new string(br.ReadChars(4)) == "NUM1")
            {
                a.Numbers = new Patch[br.ReadInt32()];
                for (int i = 0; i < a.Numbers.Length; i++)
                {
                    var p = new Patch { N = br.ReadInt32(), Y = br.ReadSingle(), Height = br.ReadSingle(), Width = br.ReadSingle(), Front = br.ReadInt32() > 0 };
                    p.Z = new float[(p.N + 1) * (p.N + 1)];
                    for (int k = 0; k < p.Z.Length; k++) p.Z[k] = br.ReadSingle();
                    a.Numbers[i] = p;
                }
            }
            return a;
        }

        /// <summary>
        /// Two more bones, one at each shoulder joint, that turn half as far as the arm. Cloth that hangs partly on the shoulder and
        /// partly on the arm goes with them; without them it folds in on itself when the arm goes up and the cuff drops off the arm.
        /// </summary>
        void AddPads()
        {
            int n = Names.Length;
            var names = new List<string>(Names); var parents = new List<int>(Parents); var rest = new List<Vector3>(Rest);
            var bind = new List<Matrix4x4>(Mesh.bindposes); var weights = Mesh.boneWeights;
            var w = new float[n + 2]; var used = new List<int>();
            for (int k = 0; k < 2; k++)
            {
                string side = k == 0 ? "Left" : "Right";
                int arm = Index(side + "Arm"), fore = Index(side + "ForeArm"), hand = Index(side + "Hand"), pad = n + k;
                names.Add(side + "Pad"); parents.Add(Parents[arm]); rest.Add(Rest[arm]); bind.Add(Matrix4x4.Translate(-Rest[arm]));
                for (int i = 0; i < weights.Length; i++)
                {
                    var b = weights[i];
                    System.Array.Clear(w, 0, w.Length); used.Clear();
                    void Add(int bone, float v) { if (v <= 0f) return; if (w[bone] == 0f) used.Add(bone); w[bone] += v; }
                    Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
                    float upper = w[arm], limb = upper + w[fore] + w[hand], body = 1f - limb, half = Mathf.Min(upper, body);
                    if (half < 0.002f) continue;
                    foreach (int j in used) if (j != arm && j != fore && j != hand) w[j] *= 1f - half / body;
                    w[arm] -= half; Add(pad, 2f * half);
                    used.Sort((x, y) => w[y].CompareTo(w[x]));
                    float sum = 0f; for (int j = 0; j < used.Count && j < 4; j++) sum += w[used[j]];
                    int B(int j) => j < used.Count ? used[j] : 0;
                    float W(int j) => j < used.Count ? w[used[j]] / sum : 0f;
                    weights[i] = new BoneWeight { boneIndex0 = B(0), boneIndex1 = B(1), boneIndex2 = B(2), boneIndex3 = B(3), weight0 = W(0), weight1 = W(1), weight2 = W(2), weight3 = W(3) };
                }
            }
            Names = names.ToArray(); Parents = parents.ToArray(); Rest = rest.ToArray();
            Mesh.bindposes = bind.ToArray(); Mesh.boneWeights = weights;
        }

        public int Index(string name) => System.Array.IndexOf(Names, name);

        Mesh[] _numberMeshes;

        /// <summary>
        /// The number squares, in model space and skinned like the jersey under them: every point takes the blend of bones of the
        /// spot of cloth it covers, so a number stays just outside the jersey however he bends (made once per body).
        /// </summary>
        public Mesh[] NumberMeshes()
        {
            if (_numberMeshes != null && _numberMeshes.Length > 0 && _numberMeshes[0] != null) return _numberMeshes;
            var body = Mesh.vertices; var weights = Mesh.boneWeights; var tris = Mesh.triangles;
            _numberMeshes = new Mesh[Numbers.Length];
            for (int k = 0; k < Numbers.Length; k++) _numberMeshes[k] = NumberMesh(Numbers[k], body, weights, tris);
            return _numberMeshes;
        }

        Mesh NumberMesh(Patch p, Vector3[] body, BoneWeight[] weights, int[] bodyTris)
        {
            int w = p.N + 1;
            float outward = p.Front ? 1f : -1f, x0 = -0.5f * p.Width, y0 = p.Y + 0.5f * p.Height, dx = p.Width / p.N, dy = p.Height / p.N;
            var pos = new Vector3[w * w]; var uv = new Vector2[w * w]; var bw = new BoneWeight[w * w]; var depth = new float[w * w];
            for (int i = 0; i < pos.Length; i++)
            {
                int col = i % w, row = i / w;
                pos[i] = new Vector3(x0 + col * dx, y0 - row * dy, p.Z[i]);
                float x = (float)col / p.N;
                uv[i] = new Vector2(p.Front ? 1f - x : x, 1f - (float)row / p.N);   // read from in front of him, his right is on the left
                depth[i] = float.MinValue;
            }
            // the outermost piece of cloth in line with each point
            for (int t = 0; t < bodyTris.Length; t += 3)
            {
                int ia = bodyTris[t], ib = bodyTris[t + 1], ic = bodyTris[t + 2];
                Vector3 a = body[ia], b = body[ib], c = body[ic];
                int c0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - x0) / dx)), c1 = Mathf.Min(p.N, Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - x0) / dx));
                int r0 = Mathf.Max(0, Mathf.CeilToInt((y0 - Mathf.Max(a.y, Mathf.Max(b.y, c.y))) / dy)), r1 = Mathf.Min(p.N, Mathf.FloorToInt((y0 - Mathf.Min(a.y, Mathf.Min(b.y, c.y))) / dy));
                if (c0 > c1 || r0 > r1) continue;
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-9f) continue;
                for (int row = r0; row <= r1; row++)
                    for (int col = c0; col <= c1; col++)
                    {
                        int i = row * w + col;
                        float qx = pos[i].x, qy = pos[i].y;
                        float u = ((b.x - qx) * (c.y - qy) - (c.x - qx) * (b.y - qy)) / area, v = ((c.x - qx) * (a.y - qy) - (a.x - qx) * (c.y - qy)) / area, s = 1f - u - v;
                        if (u < -1e-4f || v < -1e-4f || s < -1e-4f) continue;
                        float d = outward * (u * a.z + v * b.z + s * c.z);
                        if (d <= depth[i]) continue;
                        depth[i] = d;
                        bw[i] = Blend(weights[ia], u, weights[ib], v, weights[ic], s);
                    }
            }
            for (int i = 0; i < pos.Length; i++)   // off the edge of the body: the nearest cloth
            {
                if (depth[i] > float.MinValue) continue;
                int best = 0; float near = float.MaxValue;
                for (int j = 0; j < body.Length; j++) { float d = (body[j] - pos[i]).sqrMagnitude; if (d < near) { near = d; best = j; } }
                bw[i] = weights[best];
            }
            var tris = new int[p.N * p.N * 6];
            for (int row = 0, t = 0; row < p.N; row++)
                for (int col = 0; col < p.N; col++)
                {
                    int i = row * w + col, r = i + 1, d = i + w, e = d + 1;
                    if (p.Front) { tris[t++] = i; tris[t++] = d; tris[t++] = r; tris[t++] = r; tris[t++] = d; tris[t++] = e; }
                    else { tris[t++] = i; tris[t++] = r; tris[t++] = d; tris[t++] = r; tris[t++] = e; tris[t++] = d; }
                }
            var m = new Mesh { name = "Number" };
            m.vertices = pos; m.uv = uv; m.boneWeights = bw; m.triangles = tris; m.bindposes = Mesh.bindposes;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static readonly float[] _sum = new float[256];

        /// <summary>The bones of a point inside a triangle: the corners' weights mixed, the four strongest kept.</summary>
        static BoneWeight Blend(BoneWeight a, float u, BoneWeight b, float v, BoneWeight c, float s)
        {
            System.Array.Clear(_sum, 0, _sum.Length);
            void Add(BoneWeight q, float k)
            {
                k = Mathf.Max(0f, k);
                _sum[q.boneIndex0] += q.weight0 * k; _sum[q.boneIndex1] += q.weight1 * k; _sum[q.boneIndex2] += q.weight2 * k; _sum[q.boneIndex3] += q.weight3 * k;
            }
            Add(a, u); Add(b, v); Add(c, s);
            int Top() { int j = 0; for (int i = 1; i < _sum.Length; i++) if (_sum[i] > _sum[j]) j = i; return j; }
            var w = new BoneWeight();
            w.boneIndex0 = Top(); w.weight0 = _sum[w.boneIndex0]; _sum[w.boneIndex0] = 0f;
            w.boneIndex1 = Top(); w.weight1 = _sum[w.boneIndex1]; _sum[w.boneIndex1] = 0f;
            w.boneIndex2 = Top(); w.weight2 = _sum[w.boneIndex2]; _sum[w.boneIndex2] = 0f;
            w.boneIndex3 = Top(); w.weight3 = _sum[w.boneIndex3];
            float all = w.weight0 + w.weight1 + w.weight2 + w.weight3;
            w.weight0 /= all; w.weight1 /= all; w.weight2 /= all; w.weight3 /= all;
            return w;
        }
    }

    /// <summary>
    /// Drives the skinned model from the procedural rig: every frame each bone takes the rotation of the rig pivot it
    /// follows (relative to the character), so all the tuned procedural motion (stances, throws, pitches, fakes,
    /// tackles, falls) carries over to the real body. Limbs are first aligned from the model's rest pose (arms
    /// angled out) to the rig's (arms and legs straight down); the spine and neck blend between pelvis, torso
    /// and head. The hips follow the pelvis pivot's position.
    /// </summary>
    public sealed class PlayerSkin : MonoBehaviour
    {
        struct Link { public Transform Bone; public Transform A, B; public float Blend; public Quaternion Align; }

        PlayerRig _rig;
        Transform _hips;
        Vector3 _hipsRest, _pelvisRest;
        Transform _footL, _footR, _toeL, _toeR;
        Transform _padL, _padR, _armL, _armR, _shoulderL, _shoulderR;
        Vector3 _restL, _restR;   // which way the upper arms hang on the model
        /// <summary>Knee to ankle on this body, meters.</summary>
        public float ShinLength { get; private set; }
        /// <summary>Ankle to the ground standing flat, meters.</summary>
        public float SoleHeight { get; private set; }
        readonly List<Link> _links = new List<Link>();

        public static PlayerSkin Build(GameObject go, PlayerRig rig, PlayerMeshAsset a, Material mat)
        {
            var bones = new Transform[a.Names.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var t = new GameObject(a.Names[i]).transform;
                var parent = a.Parents[i] >= 0 ? bones[a.Parents[i]] : go.transform;
                t.SetParent(parent, false);
                t.localPosition = a.Parents[i] >= 0 ? a.Rest[i] - a.Rest[a.Parents[i]] : a.Rest[i];
                bones[i] = t;
            }
            var meshGo = new GameObject("Body");
            meshGo.transform.SetParent(go.transform, false);
            var smr = meshGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = a.Mesh;
            smr.bones = bones;
            smr.rootBone = bones[0];
            smr.sharedMaterial = mat;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.zero, new Vector3(2.4f, 2.6f, 2.4f));   // falls and dives stay inside
            smr.quality = SkinQuality.Bone4;
            smr.receiveShadows = true;

            var s = go.AddComponent<PlayerSkin>();
            s._rig = rig;
            s._hips = bones[a.Index("Hips")];
            s._hipsRest = a.Rest[a.Index("Hips")];
            s._pelvisRest = go.transform.InverseTransformPoint(rig.Pelvis.position);
            Vector3 R(string n) => a.Rest[a.Index(n)];
            Quaternion Down(string from, string to, float outDeg = 0f) =>
                Quaternion.FromToRotation((R(to) - R(from)).normalized, Quaternion.Euler(0, 0, outDeg) * Vector3.down);
            void L(string bone, Transform pa, Transform pb = null, float blend = 0f, Quaternion? align = null)
            {
                int i = a.Index(bone);
                if (i < 0) return;
                s._links.Add(new Link { Bone = bones[i], A = pa, B = pb, Blend = blend, Align = align ?? Quaternion.identity });
            }
            // parents before children (world rotations are set in this order)
            L("Hips", rig.Pelvis);
            L("Spine02", rig.Pelvis, rig.Torso, 0.4f);
            L("Spine01", rig.Pelvis, rig.Torso, 0.75f);
            L("Spine", rig.Torso);
            L("neck", rig.Torso, rig.Head, 0.5f);
            L("Head", rig.Head);
            L("LeftShoulder", rig.Torso); L("RightShoulder", rig.Torso);
            // arms hang a little away from the body (the pads and hips are wide)
            var aL = Down("LeftArm", "LeftForeArm", -9f); var aR = Down("RightArm", "RightForeArm", 9f);
            var fL = Down("LeftForeArm", "LeftHand", -7f); var fR = Down("RightForeArm", "RightHand", 7f);
            L("LeftArm", rig.ArmL, null, 0, aL); L("LeftForeArm", rig.ForearmL, null, 0, fL); L("LeftHand", rig.ForearmL, null, 0, fL);
            L("RightArm", rig.ArmR, null, 0, aR); L("RightForeArm", rig.ForearmR, null, 0, fR); L("RightHand", rig.ForearmR, null, 0, fR);
            var tL = Down("LeftUpLeg", "LeftLeg"); var tR = Down("RightUpLeg", "RightLeg");
            var sL = Down("LeftLeg", "LeftFoot"); var sR = Down("RightLeg", "RightFoot");
            L("LeftUpLeg", rig.ThighL, null, 0, tL); L("LeftLeg", rig.ShinL, null, 0, sL); L("LeftFoot", rig.ShinL);
            L("RightUpLeg", rig.ThighR, null, 0, tR); L("RightLeg", rig.ShinR, null, 0, sR); L("RightFoot", rig.ShinR);
            Transform T(string n) { int i = a.Index(n); return i < 0 ? null : bones[i]; }
            s._padL = T("LeftPad"); s._armL = T("LeftArm"); s._shoulderL = T("LeftShoulder");
            s._restL = (R("LeftForeArm") - R("LeftArm")).normalized; s._restR = (R("RightForeArm") - R("RightArm")).normalized;
            s._padR = T("RightPad"); s._armR = T("RightArm"); s._shoulderR = T("RightShoulder");
            s._footL = bones[a.Index("LeftFoot")]; s._footR = bones[a.Index("RightFoot")];
            int tl = a.Index("LeftToeBase"), tr = a.Index("RightToeBase");
            if (tl >= 0 && tr >= 0) { s._toeL = bones[tl]; s._toeR = bones[tr]; }
            s.ShinLength = ((R("LeftFoot") - R("LeftLeg")).magnitude + (R("RightFoot") - R("RightLeg")).magnitude) * 0.5f;
            s.SoleHeight = (R("LeftFoot").y + R("RightFoot").y) * 0.5f;
            if (a.Numbers != null)
            {
                // the contact poses reach with this body's own arms and stop at its own chest
                rig.Forearm = ((R("LeftHand") - R("LeftForeArm")).magnitude + (R("RightHand") - R("RightForeArm")).magnitude) * 0.5f + 0.015f;
                rig.Girth = a.Girth;
            }
            rig.Skin = s;
            s.Apply();
            return s;
        }

        /// <summary>Copies the rig's pose onto the bones. Called by the animator after every pose.</summary>
        public void Apply()
        {
            var root = transform;
            var inv = Quaternion.Inverse(root.rotation);
            Vector3 pelvis = root.InverseTransformPoint(_rig.Pelvis.position);
            _hips.position = root.TransformPoint(_hipsRest + (pelvis - _pelvisRest));
            for (int i = 0; i < _links.Count; i++)
            {
                var k = _links[i];
                var q = inv * k.A.rotation;
                if (k.B != null) q = Quaternion.Slerp(q, inv * k.B.rotation, k.Blend);
                k.Bone.rotation = root.rotation * q * k.Align;
            }
            if (_padL != null) _padL.rotation = _shoulderL.rotation * HalfTurn(Quaternion.Inverse(_shoulderL.rotation) * _armL.rotation, _restL);
            if (_padR != null) _padR.rotation = _shoulderR.rotation * HalfTurn(Quaternion.Inverse(_shoulderR.rotation) * _armR.rotation, _restR);
            Ankle(_footL, _toeL, _rig.AnkleL, _rig.ToeL); Ankle(_footR, _toeR, _rig.AnkleR, _rig.ToeR);
        }

        /// <summary>
        /// Half the arm's turn from hanging, as a shoulder makes it: forward and out to the side. An arm straight up has two halfway
        /// points, and the nearer one can be behind his back (and change from frame to frame), so the side is chosen here.
        /// </summary>
        public static Quaternion HalfTurn(Quaternion arm, Vector3 hang)
        {
            if (arm.w < 0f) arm = new Quaternion(-arm.x, -arm.y, -arm.z, -arm.w);
            float side = Mathf.Sign(hang.x);
            var half = new Quaternion(arm.x, arm.y, arm.z, arm.w + 1f).normalized;
            Vector3 mid = half * hang;
            if (arm.w < 0.5f && mid.z + mid.x * side < 0f)
            {
                half = new Quaternion(-arm.x, -arm.y, -arm.z, 1f - arm.w).normalized;
                mid = half * hang;
            }
            // and lifted out to the side a little as the arm goes up, like the shoulder of a pad
            Vector3 lifted = mid + new Vector3(side * 0.25f * (1f - Vector3.Dot(hang, arm * hang)), 0f, 0f);
            return Quaternion.FromToRotation(mid, lifted) * half;
        }

        static void Ankle(Transform foot, Transform toe, float ankle, float bend)
        {
            foot.localRotation = foot.localRotation * Quaternion.Euler(ankle, 0f, 0f);
            if (toe != null) toe.localRotation = Quaternion.Euler(-bend, 0f, 0f);
        }

        /// <summary>A man on the turf: a foot whose toes would dig into the ground lies out flat instead. After <see cref="Apply"/>.</summary>
        public void LieFeet() { LieFoot(_footL); LieFoot(_footR); }

        static void LieFoot(Transform foot)
        {
            if (foot == null) return;
            const float toe = 0.17f;                       // ankle to the ball of the foot
            Vector3 fwd = foot.forward; float y = foot.position.y;
            float room = Mathf.Clamp((y - 0.05f) / toe, -1f, 1f);
            if (-fwd.y <= room) return;
            // tip the toes up just enough to clear, about the ankle's own side-to-side axis
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            Vector3 want = flat.sqrMagnitude > 0.02f ? flat.normalized * Mathf.Sqrt(1f - room * room) - Vector3.up * room : -foot.up;
            foot.rotation = Quaternion.FromToRotation(fwd, want) * foot.rotation;
        }
    }
}
