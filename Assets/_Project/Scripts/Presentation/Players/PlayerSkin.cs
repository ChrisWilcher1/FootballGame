using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>
    /// The rigged player model (made with Meshy, rest pose baked, Unity space, meters) loaded from
    /// Resources/Players/player_fgs.bytes. One shared mesh; each player gets its own bone transforms.
    /// File layout (little endian): "FGS1", bones, verts, indices; per bone: name (u8 length + utf8), parent (i32),
    /// rest position (3 f32); then positions, normals (3 f32 each), uvs (2 f32), bone indices (4 u8),
    /// weights (4 f32) per vertex; then u16 triangle indices.
    /// </summary>
    public sealed class PlayerMeshAsset
    {
        public string[] Names;
        public int[] Parents;
        public Vector3[] Rest;
        public Mesh Mesh;
        public Texture2D Parts, Skin;   // part map (R = part * 32, G = cloth shade) and skin texels
        /// <summary>
        /// Dec 21 detail map (same UV layout, baked offline by Tools/player_detail): R = ambient occlusion, G = trim id * 16
        /// (1 helmet stripe, 2 stripe edge, 3 trim A band/collar, 4 trim B band, 5 pants stripe, 6 pants stripe edge,
        /// 8/9 helmet logo right/left), B,A = the logo decal's x,y (-1..1) on the helmet sides. Null on old data.
        /// </summary>
        public Texture2D Detail;

        static PlayerMeshAsset _cached;
        static bool _tried;

        /// <summary>The model, or null if its files are missing (the procedural body is used then).</summary>
        public static PlayerMeshAsset Get()
        {
            if (_tried) return _cached;
            _tried = true;
            var data = Resources.Load<TextAsset>("Players/player_fgs");
            var parts = Resources.Load<TextAsset>("Players/player_parts");
            var skin = Resources.Load<TextAsset>("Players/player_skin");
            if (data == null || parts == null || skin == null) return null;
            try { _cached = Parse(data.bytes); }
            catch (System.Exception e) { Debug.LogWarning("Player model failed to load: " + e.Message); return null; }
            _cached.Parts = LoadTex(parts.bytes, false);
            _cached.Skin = LoadTex(skin.bytes, true);
            var detail = Resources.Load<TextAsset>("Players/player_detail");
            if (detail != null) _cached.Detail = LoadTex(detail.bytes, false);
            return _cached;
        }

        static Texture2D LoadTex(byte[] png, bool srgb)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, !srgb);
            t.LoadImage(png, false);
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
            return a;
        }

        public int Index(string name) => System.Array.IndexOf(Names, name);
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
        /// <summary>Knee to ankle on this body, meters.</summary>
        public float ShinLength { get; private set; }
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
            s._footL = bones[a.Index("LeftFoot")]; s._footR = bones[a.Index("RightFoot")];
            int tl = a.Index("LeftToeBase"), tr = a.Index("RightToeBase");
            if (tl >= 0 && tr >= 0) { s._toeL = bones[tl]; s._toeR = bones[tr]; }
            s.ShinLength = (R("LeftFoot") - R("LeftLeg")).magnitude;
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
            Ankle(_footL, _toeL, _rig.AnkleL, _rig.ToeL); Ankle(_footR, _toeR, _rig.AnkleR, _rig.ToeR);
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
