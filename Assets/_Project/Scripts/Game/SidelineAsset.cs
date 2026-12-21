using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The sideline's people and props (Resources/Sideline/sideline.bytes, baked by Tools/sideline). Little endian:
    /// "SDL1", count; per mesh: name, kind (0 person, 1 prop), vertices, indices, shapes; positions (3 i16, 1/8000 m),
    /// normals (3 i8), palette slot (u8), ambient occlusion (u8), indices (u16); per shape: name, position deltas
    /// (3 i16), normal deltas (3 i8, 1/63). A vertex's uv points into a small palette texture: u = the slot (jersey,
    /// skin, khaki...), v = how open it is to the sky. One material per color set draws everything.
    /// </summary>
    public static class SidelineAsset
    {
        /// <summary>Same order as SLOTS in Tools/sideline/mesh.py.</summary>
        public enum Slot
        {
            Jersey, Pants, Socks, Helmet, Mask, Gloves, Shoes, Number, TrimA, TrimB, Stripe, Primary, Secondary, Accent,
            White, Black, Charcoal, Gray, Silver, Khaki, Orange, Yellow, Red, Blue, Skin, Lips, HairDark, HairBrown, HairGray,
            Navy, Glass, Leather, Wood, Clear, Screen, TeamDark
        }
        public const int PaletteW = 64, PaletteH = 16;

        static Dictionary<string, Mesh> _meshes;

        /// <summary>A person or prop by name, or null when the file is missing.</summary>
        public static Mesh Get(string name)
        {
            if (_meshes == null)
            {
                _meshes = new Dictionary<string, Mesh>();
                var data = Resources.Load<TextAsset>("Sideline/sideline");
                if (data != null)
                {
                    try { Parse(data.bytes); }
                    catch (System.Exception e) { Debug.LogWarning("Sideline failed to load: " + e.Message); _meshes.Clear(); }
                    Resources.UnloadAsset(data);
                }
            }
            return _meshes.TryGetValue(name, out var m) ? m : null;
        }

        static void Parse(byte[] bytes)
        {
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (new string(br.ReadChars(4)) != "SDL1") throw new IOException("bad header");
            int count = br.ReadInt32();
            string Str() => System.Text.Encoding.UTF8.GetString(br.ReadBytes(br.ReadByte()));
            Vector3[] P(int n) { var a = new Vector3[n]; for (int i = 0; i < n; i++) a[i] = new Vector3(br.ReadInt16() / 8000f, br.ReadInt16() / 8000f, br.ReadInt16() / 8000f); return a; }
            Vector3[] N(int n, float k) { var a = new Vector3[n]; for (int i = 0; i < n; i++) a[i] = new Vector3(br.ReadSByte() / k, br.ReadSByte() / k, br.ReadSByte() / k); return a; }
            for (int c = 0; c < count; c++)
            {
                string name = Str();
                bool person = br.ReadByte() == 0;
                int nv = br.ReadInt32(), ni = br.ReadInt32(), ns = br.ReadInt32();
                var pos = P(nv); var nrm = N(nv, 127f);
                var slot = br.ReadBytes(nv); var shade = br.ReadBytes(nv);
                var uv = new Vector2[nv];
                for (int i = 0; i < nv; i++)
                    uv[i] = new Vector2((slot[i] + 0.5f) / PaletteW, (0.5f + shade[i] / 255f * (PaletteH - 1)) / PaletteH);
                var tris = new int[ni];
                for (int i = 0; i < ni; i++) tris[i] = br.ReadUInt16();
                var m = new Mesh { name = name, vertices = pos, normals = nrm, uv = uv, triangles = tris };
                for (int s = 0; s < ns; s++)
                {
                    string sn = Str();
                    var dp = P(nv); var dn = N(nv, 63f);
                    m.AddBlendShapeFrame(sn, 100f, dp, dn, null);
                }
                m.RecalculateBounds();
                if (person) m.UploadMeshData(false);
                _meshes[name] = m;
            }
        }

        static readonly Dictionary<Slot, Color> Fixed = new Dictionary<Slot, Color>
        {
            { Slot.White, new Color(0.9f, 0.9f, 0.88f) }, { Slot.Black, new Color(0.06f, 0.06f, 0.07f) }, { Slot.Charcoal, new Color(0.16f, 0.17f, 0.19f) },
            { Slot.Gray, new Color(0.46f, 0.48f, 0.51f) }, { Slot.Silver, new Color(0.7f, 0.72f, 0.74f) }, { Slot.Khaki, new Color(0.68f, 0.59f, 0.44f) },
            { Slot.Orange, new Color(1f, 0.4f, 0.05f) }, { Slot.Yellow, new Color(0.88f, 0.8f, 0.1f) }, { Slot.Red, new Color(0.72f, 0.12f, 0.15f) },
            { Slot.Blue, new Color(0.13f, 0.32f, 0.68f) }, { Slot.HairDark, new Color(0.09f, 0.07f, 0.06f) }, { Slot.HairBrown, new Color(0.27f, 0.17f, 0.11f) },
            { Slot.HairGray, new Color(0.5f, 0.49f, 0.47f) }, { Slot.Navy, new Color(0.09f, 0.13f, 0.24f) }, { Slot.Glass, new Color(0.1f, 0.18f, 0.3f) },
            { Slot.Leather, new Color(0.44f, 0.22f, 0.1f) }, { Slot.Wood, new Color(0.52f, 0.37f, 0.21f) }, { Slot.Clear, new Color(0.7f, 0.76f, 0.8f) },
            { Slot.Screen, new Color(0.75f, 0.88f, 1f) },
        };

        /// <summary>
        /// The palette for one team's people (or the neutral ones: the home team's colors on their props) and one skin
        /// tone. Columns are slots, rows run from tucked-away (dark) to open (full color); alpha is the smoothness.
        /// dim takes everything down a little so the sideline stays behind the seven men in play.
        /// </summary>
        public static Texture2D Palette(Uniform u, Color primary, Color secondary, Color accent, Color skin, float dim)
        {
            var px = new Color[PaletteW * PaletteH];
            for (int c = 0; c < PaletteW; c++)
            {
                var s = (Slot)c;
                Color col = Color.gray; float smooth = 0.12f;
                if (Fixed.TryGetValue(s, out var f)) col = f;
                switch (s)
                {
                    case Slot.Jersey: col = u.BodyJersey; smooth = 0.08f; break;
                    case Slot.Pants: col = u.BodyPants; smooth = 0.2f; break;
                    case Slot.Socks: col = u.BodySocks; smooth = 0.08f; break;
                    case Slot.Helmet: col = u.BodyHelmet; smooth = 0.8f; break;
                    case Slot.Stripe: col = u.BodyStripe; smooth = 0.8f; break;
                    case Slot.Mask: col = u.BodyMask; smooth = 0.55f; break;
                    case Slot.Gloves: col = u.BodyGloves; break;
                    case Slot.Shoes: col = u.BodyShoes; smooth = 0.35f; break;
                    case Slot.Number: col = u.NumberColor; break;
                    case Slot.TrimA: col = u.BodyTrimA; break;
                    case Slot.TrimB: col = u.BodyTrimB; break;
                    case Slot.Primary: col = primary; break;
                    case Slot.Secondary: col = secondary; break;
                    case Slot.Accent: col = accent; break;
                    case Slot.TeamDark: col = Color.Lerp(primary, Color.black, 0.45f); smooth = 0.5f; break;
                    case Slot.Skin: col = skin; smooth = 0.3f; break;
                    case Slot.Lips: col = Color.Lerp(skin, new Color(0.45f, 0.2f, 0.18f), 0.4f); break;
                    case Slot.Silver: case Slot.Gray: smooth = 0.5f; break;
                    case Slot.Glass: case Slot.Screen: smooth = 0.85f; break;
                    case Slot.Leather: case Slot.Orange: smooth = 0.3f; break;
                }
                for (int r = 0; r < PaletteH; r++)
                {
                    float k = Mathf.Lerp(0.42f, 1f, r / (PaletteH - 1f)) * dim;
                    px[r * PaletteW + c] = new Color(col.r * k, col.g * k, col.b * k, smooth);
                }
            }
            var t = new Texture2D(PaletteW, PaletteH, TextureFormat.RGBA32, false) { name = "SidelinePalette", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }
    }
}
