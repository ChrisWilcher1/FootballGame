using System.IO;
using UnityEngine;

namespace FootballGame.Presentation.Players
{
    public enum Expression { Calm, Yell, Smile }

    /// <summary>
    /// The face mesh of one body (Resources/Players/&lt;build&gt;_face.bytes, made by Tools/player_faces): a smooth patch laid over
    /// the old face inside the helmet, with a yell and a smile as blend shapes, and what closes the gaps around it: cushions from
    /// each cheek to the shell (uv x = 2 to 2.5) and the dark inside of the collar (3 to 3.5). Every face picture shares its layout.
    /// File: "FAC1", points, indices; positions, normals, uvs; u16 triangles; offsets and normal changes for the yell, then
    /// the smile; then how the body under it makes room (see <see cref="Fit"/>).
    /// </summary>
    public sealed class FaceShape
    {
        /// <summary>Blend shapes, on the face and on the body (the chin cup rides down with the jaw).</summary>
        public const int Yell = 0, Smile = 1;
        static readonly string[] Names = { "Yell", "Smile" };

        public Mesh Mesh;
        int[] _under; float[] _jaw, _sink;
        float _dropAlways, _dropYell, _dropSmile;

        /// <summary>Null when the body has no face file (the old single body).</summary>
        public static FaceShape Load(string file)
        {
            var data = Resources.Load<TextAsset>(file + "_face");
            if (data == null) return null;
            try { return Parse(data.bytes); }
            catch (System.Exception e) { Debug.LogWarning("Player face failed to load: " + e.Message); return null; }
        }

        static FaceShape Parse(byte[] bytes)
        {
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (new string(br.ReadChars(4)) != "FAC1") throw new IOException("bad header");
            int nv = br.ReadInt32(), ni = br.ReadInt32();
            Vector3[] Vectors() { var v = new Vector3[nv]; for (int i = 0; i < nv; i++) v[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()); return v; }
            var m = new Mesh { name = "Face" };
            m.vertices = Vectors(); m.normals = Vectors();
            var uv = new Vector2[nv]; for (int i = 0; i < nv; i++) uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            m.uv = uv;
            var tris = new int[ni]; for (int i = 0; i < ni; i++) tris[i] = br.ReadUInt16();
            m.triangles = tris;
            foreach (string s in Names) { var dv = Vectors(); var dn = Vectors(); m.AddBlendShapeFrame(s, 100f, dv, dn, null); }
            m.RecalculateBounds();
            int k = br.ReadInt32();
            var f = new FaceShape { Mesh = m, _under = new int[k], _jaw = new float[k], _sink = new float[k] };
            f._dropAlways = br.ReadSingle(); f._dropYell = br.ReadSingle(); f._dropSmile = br.ReadSingle();
            for (int i = 0; i < k; i++) { f._under[i] = br.ReadInt32(); f._jaw[i] = br.ReadSingle(); f._sink[i] = br.ReadSingle(); }
            return f;
        }

        /// <summary>Binds the face to the head bone (the inside of the collar moves with the jersey around it) and makes room on the body: the old face goes in behind it, and the chin cup follows the jaw.</summary>
        public void Fit(Mesh body, int head)
        {
            var uv = Mesh.uv;
            var w = new BoneWeight[uv.Length];
            var at = Mesh.vertices; var cloth = body.vertices; var bones = body.boneWeights;
            for (int i = 0; i < w.Length; i++)
            {
                w[i] = new BoneWeight { boneIndex0 = head, weight0 = 1f };
                if (uv[i].x < 2.75f) continue;
                float near = float.MaxValue;
                for (int k = 0; k < cloth.Length; k++) { float d = (cloth[k] - at[i]).sqrMagnitude; if (d < near) { near = d; w[i] = bones[k]; } }
            }
            Mesh.boneWeights = w; Mesh.bindposes = body.bindposes;
            Mesh.UploadMeshData(false);
            var v = body.vertices;
            Vector3 Jaw(int i, float drop) => new Vector3(0f, -drop, -0.25f * drop) * _jaw[i];
            for (int i = 0; i < _under.Length; i++) v[_under[i]] += Jaw(i, _dropAlways) + Vector3.back * _sink[i];
            body.vertices = v;
            for (int s = 0; s < Names.Length; s++)
            {
                var d = new Vector3[v.Length];
                for (int i = 0; i < _under.Length; i++) d[_under[i]] = Jaw(i, (s == Yell ? _dropYell : _dropSmile) - _dropAlways);
                body.AddBlendShapeFrame(Names[s], 100f, d, null, null);
            }
        }
    }

    /// <summary>
    /// A player's face: one of four men by skin tone, calm while he plays, yelling and grinning when he celebrates. Changing
    /// expression moves the jaw and cheeks and fades one picture into the next. Look only.
    /// </summary>
    public sealed class PlayerFace : MonoBehaviour
    {
        const float Change = 0.24f;     // seconds from one expression to the next
        static readonly string[] Men = { "A", "B", "C", "D" };
        // who can wear each skin tone (Uniform.SkinTones); the picture is tinted to the man's own arms and neck
        static readonly int[][] ByTone = { new[] { 1, 0 }, new[] { 0, 1 }, new[] { 0, 1, 3 }, new[] { 3, 0 }, new[] { 2, 3 }, new[] { 2 }, new[] { 1, 0 } };
        static readonly Color32[] MeanSkin = { new Color32(180, 123, 94, 255), new Color32(149, 105, 86, 255), new Color32(201, 146, 131, 255), new Color32(199, 138, 111, 255) };
        static readonly Texture2D[] _maps = new Texture2D[12];
        static readonly Material[] _mats = new Material[4 * 7];
        static readonly int FromId = Shader.PropertyToID("_BaseMap"), ToId = Shader.PropertyToID("_NextMap"), MixId = Shader.PropertyToID("_Mix"), TintId = Shader.PropertyToID("_Tint");
        static MaterialPropertyBlock _block;

        SkinnedMeshRenderer _face, _body;
        int _man;
        Expression _from, _to;
        float _mix = 1f, _clock, _offset;
        bool _plain = true, _celebrating;

        /// <summary>What he is showing, or turning to.</summary>
        public Expression Showing => _to;

        public static int ManFor(int tone, int seed) { var men = ByTone[tone]; return men[(int)((uint)(seed * 7 + tone) % men.Length)]; }

        static Texture2D Map(int man, Expression e)
        {
            int k = man * 3 + (int)e;
            if (_maps[k] != null) return _maps[k];
            var data = Resources.Load<TextAsset>("Players/face_" + Men[man] + "_" + e.ToString().ToLowerInvariant());
            if (data == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, false) { name = "Face" };
            t.LoadImage(data.bytes, true);
            t.wrapMode = TextureWrapMode.Clamp; t.anisoLevel = 4;
            return _maps[k] = t;
        }

        static Material MaterialFor(int man, int tone, Color skin)
        {
            int k = man * 7 + tone;
            if (_mats[k] != null) return _mats[k];
            var shader = Resources.Load<Shader>("Shaders/Face");
            if (shader == null || !shader.isSupported) return null;
            foreach (Expression e in System.Enum.GetValues(typeof(Expression))) if (Map(man, e) == null) return null;   // all three now, so a touchdown never waits for a file
            var m = new Material(shader) { name = "PlayerFace" };
            Color want = skin.linear, have = ((Color)MeanSkin[man]).linear;
            m.SetVector(TintId, new Vector4(want.r / have.r, want.g / have.g, want.b / have.b, 1f));
            m.SetTexture(FromId, Map(man, Expression.Calm)); m.SetTexture(ToId, Map(man, Expression.Calm)); m.SetFloat(MixId, 0f);
            return _mats[k] = m;
        }

        /// <summary>Gives a player his face. Null when the body or the phone has none.</summary>
        public static PlayerFace Build(GameObject go, SkinnedMeshRenderer body, PlayerMeshAsset a, int tone, Color skin, int seed)
        {
            if (a.Face == null) return null;
            int man = ManFor(tone, seed);
            var mat = MaterialFor(man, tone, skin);
            if (mat == null) return null;
            var g = new GameObject("Face");
            g.transform.SetParent(body.transform.parent, false);
            var r = g.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = a.Face.Mesh;
            r.bones = body.bones; r.rootBone = body.rootBone; r.localBounds = body.localBounds;
            r.quality = SkinQuality.Bone4;
            r.updateWhenOffscreen = false;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // the helmet around it casts it already
            r.receiveShadows = true;
            var f = go.AddComponent<PlayerFace>();
            f._face = r; f._body = body; f._man = man; f._offset = (uint)(seed * 13) % 10 * 0.12f;
            return f;
        }

        /// <summary>Starts the celebration over with the yell (the camera just came to him).</summary>
        public void Cheer() { _celebrating = true; _clock = -_offset; }

        /// <summary>Once a drawn frame. Celebrating, he yells, then grins, and round again; each man at his own time.</summary>
        public void Tick(float dt, bool celebrating)
        {
            _clock = celebrating && _celebrating ? _clock + dt : 0f;
            _celebrating = celebrating;
            Set(celebrating ? At(_clock + _offset) : Expression.Calm, dt);
        }

        /// <summary>The expression this long into a celebration.</summary>
        public static Expression At(float t) => t % 3.6f < 1.7f ? Expression.Yell : Expression.Smile;

        /// <summary>Turns to an expression; one change is finished before the next begins.</summary>
        public void Set(Expression e, float dt)
        {
            if (_mix >= 1f)
            {
                if (e == _to) { if (_to != Expression.Calm || _plain) return; }
                else { _from = _to; _to = e; _mix = 0f; }
            }
            _mix = Mathf.Min(1f, _mix + dt / Change);
            float k = _mix * _mix * (3f - 2f * _mix);
            for (int s = 0; s < 2; s++)
            {
                float w = 100f * (((int)_from == s + 1 ? 1f - k : 0f) + ((int)_to == s + 1 ? k : 0f));
                _face.SetBlendShapeWeight(s, w); _body.SetBlendShapeWeight(s, w);
            }
            _plain = _to == Expression.Calm && _mix >= 1f;
            if (_plain) { _face.SetPropertyBlock(null); return; }   // back with everybody else's calm face
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetTexture(FromId, Map(_man, _from)); _block.SetTexture(ToId, Map(_man, _to)); _block.SetFloat(MixId, k);
            _face.SetPropertyBlock(_block);
        }
    }
}
