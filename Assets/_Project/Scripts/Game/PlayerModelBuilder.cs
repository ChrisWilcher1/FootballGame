using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>Uniform colors for one team.</summary>
    public sealed class Uniform
    {
        public Material Jersey, Pants, Helmet, Mask, Skin, Socks, Shoes, Trim, Trim2;
        public bool HasHelmetArt;
        public Color NumberColor, JerseyColor;
        public Material Template;
        // flat colors for the rigged model's baked body texture
        public Color BodyJersey, BodyPants, BodySocks, BodyHelmet, BodyMask, BodyGloves, BodyShoes;
        // Dec 21 trims on the rigged model: sleeve, sock and collar bands, pants stripe, helmet stripe; the team for the helmet logo
        public Color BodyTrimA, BodyTrimB, BodyStripe, BodyStripeEdge;
        public TeamStyle Style;
        readonly Dictionary<int, Material> _numbers = new Dictionary<int, Material>();

        /// <summary>Jersey material with the number printed on it (cached per number).</summary>
        public Material NumberMaterial(int n)
        {
            if (_numbers.TryGetValue(n, out var m)) return m;
            // Dec 21: the saved alpha-blended material (Editor/PlayerMaterial) draws only the digits, so no patch shows
            // around the number in any light; without it, the old opaque number-on-jersey square
            var cut = Resources.Load<Material>("JerseyDigits");
            m = new Material(cut != null ? cut : Template);
            var tex = BlockDigits.NumberTexture(n.ToString(), NumberColor, JerseyColor, 128, cut != null);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
            _numbers[n] = m;
            return m;
        }

        static Material Tint(Material template, Color c, float smooth)
        {
            var m = new Material(template);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>Builds a uniform's materials by copying a URP Lit template (keeps the shader in builds).</summary>
        public static Uniform Make(Material template, Color jersey, Color pants, Color helmet, Color mask, Color number, Color skin)
        {
            return new Uniform
            {
                Jersey = Tint(template, jersey, 0.25f), Pants = Tint(template, pants, 0.3f), Helmet = Tint(template, helmet, 0.85f), Mask = Tint(template, mask, 0.6f),
                Skin = Tint(template, skin, 0.35f), Socks = Tint(template, jersey * 0.85f, 0.2f), Shoes = Tint(template, new Color(0.06f, 0.06f, 0.07f), 0.5f),
                Trim = Tint(template, mask, 0.3f), Trim2 = Tint(template, number, 0.3f),
                NumberColor = number, JerseyColor = jersey, Template = template,
                BodyJersey = jersey, BodyPants = pants, BodySocks = jersey * 0.85f, BodyHelmet = helmet, BodyMask = mask,
                BodyGloves = new Color(0.08f, 0.08f, 0.09f), BodyShoes = new Color(0.06f, 0.06f, 0.07f),
                BodyTrimA = mask, BodyTrimB = number, BodyStripe = mask, BodyStripeEdge = number
            };
        }

        /// <summary>
        /// A team's home (dark) or away (white) uniform from its league style: logo helmet with center stripe,
        /// sleeve, pants and sock stripes in the team's trim colors, and a colored face mask.
        /// </summary>
        public static Uniform ForTeam(Material template, TeamStyle s, bool home)
        {
            Color p = LogoPainter.C(s.Primary), sec = LogoPainter.C(s.Secondary), acc = LogoPainter.C(s.Accent);
            Color white = new Color(0.95f, 0.95f, 0.94f);
            Color lightPants = LogoPainter.Luma(sec) > 0.55f ? sec : new Color(0.9f, 0.9f, 0.88f);
            Color jersey = home ? p : white;
            Color pants = home ? (s.DarkPants ? p * 0.92f : lightPants) : (s.DarkPants ? lightPants : lightPants);
            if (!home && s.DarkPants) pants = p * 0.92f;
            Color number = home ? LogoPainter.Contrast(p, acc, sec, Color.white) : LogoPainter.Contrast(white, p, sec);
            Color trimA = home ? LogoPainter.Contrast(p, sec, acc, Color.white) : p;
            Color trimB = home ? LogoPainter.Contrast(trimA, acc, Color.white, sec) : sec;
            Color socks = home ? p * 0.85f : white * 0.95f;
            var u = new Uniform
            {
                Jersey = Tint(template, jersey, 0.28f), Pants = Tint(template, pants, 0.42f), Mask = Tint(template, LogoPainter.C(s.Mask), 0.55f),
                Socks = Tint(template, socks, 0.2f), Shoes = Tint(template, home ? new Color(0.06f, 0.06f, 0.07f) : new Color(0.92f, 0.92f, 0.92f), 0.5f),
                Trim = Tint(template, trimA, 0.3f), Trim2 = Tint(template, trimB, 0.3f),
                NumberColor = number, JerseyColor = jersey, Template = template, HasHelmetArt = true,
                BodyJersey = jersey, BodyPants = pants, BodySocks = socks, BodyHelmet = p, BodyMask = LogoPainter.C(s.Mask),
                BodyGloves = home ? new Color(0.08f, 0.08f, 0.09f) : new Color(0.9f, 0.9f, 0.9f),
                BodyShoes = home ? new Color(0.06f, 0.06f, 0.07f) : new Color(0.92f, 0.92f, 0.92f),
                BodyTrimA = trimA, BodyTrimB = trimB, Style = s
            };
            Color stripe = LogoPainter.Contrast(p, sec, acc, Color.white);
            Color edge = LogoPainter.Contrast(stripe, acc, p, Color.white);
            u.BodyStripe = stripe; u.BodyStripeEdge = edge;
            var helmet = new Material(template);
            var tex = LogoPainter.HelmetTexture(s, p, stripe, edge);
            if (helmet.HasProperty("_BaseMap")) helmet.SetTexture("_BaseMap", tex);
            if (helmet.HasProperty("_MainTex")) helmet.SetTexture("_MainTex", tex);
            if (helmet.HasProperty("_BaseColor")) helmet.SetColor("_BaseColor", Color.white);
            if (helmet.HasProperty("_Smoothness")) helmet.SetFloat("_Smoothness", 0.88f);
            if (helmet.HasProperty("_Metallic")) helmet.SetFloat("_Metallic", 0.15f);
            u.Helmet = helmet;
            return u;
        }

        static readonly Color[] SkinTones =
        {
            new Color(0.36f, 0.24f, 0.17f), new Color(0.45f, 0.3f, 0.2f), new Color(0.55f, 0.38f, 0.27f),
            new Color(0.68f, 0.5f, 0.37f), new Color(0.8f, 0.63f, 0.5f), new Color(0.88f, 0.72f, 0.6f), new Color(0.27f, 0.18f, 0.13f),
        };
        static readonly Dictionary<int, Material> SkinMats = new Dictionary<int, Material>();

        readonly Dictionary<(PlayerMeshAsset, int), Material> _body = new Dictionary<(PlayerMeshAsset, int), Material>();

        /// <summary>Skin tone index for a roster seed.</summary>
        public static int ToneCount => SkinTones.Length;
        /// <summary>A skin tone's color, for the career create-a-player swatches.</summary>
        public static Color ToneColor(int tone) => SkinTones[((tone % SkinTones.Length) + SkinTones.Length) % SkinTones.Length];
        public static int ToneFor(int seed) => (int)(((uint)seed * 2654435761u) >> 16) % SkinTones.Length;

        /// <summary>
        /// The rigged model's material in this uniform for one skin tone: a body texture baked from the model's part
        /// map (jersey, pants, socks, helmet, face mask, gloves, cleats in team colors, keeping the cloth shading)
        /// and its own skin texels tinted to the tone. Nothing of the generated texture's original paint is kept
        /// except skin, so no stray marks carry over. Baked at half size (512) for the phone.
        /// Dec 21 (graphics pass): with the detail map it also paints the uniform's trims (helmet center stripe and
        /// side logos, two-color sleeve and sock bands, collar, pants side stripe), darkens creases with the baked
        /// ambient occlusion, and stores smoothness in alpha (glossy shell and face mask, matte jersey) for the saved
        /// PlayerBody material (Editor/PlayerMaterial), which reads smoothness from the base map's alpha.
        /// </summary>
        public Material BodyMaterial(PlayerMeshAsset a, int tone)
        {
            if (_body.TryGetValue((a, tone), out var m) && m != null) return m;
            var parts = a.Parts.GetPixels32(); var skin = a.Skin.GetPixels32();
            var det = a.Detail != null && a.Detail.width == a.Parts.width && a.Detail.height == a.Parts.height ? a.Detail.GetPixels32() : null;
            int W = a.Parts.width, H = a.Parts.height, w = W / 2, h = H / 2;
            Color t = SkinTones[tone];
            var src = new Color32(158, 94, 66, 255);   // mean of the model's skin texels
            float kr = t.r * 255f / src.r, kg = t.g * 255f / src.g, kb = t.b * 255f / src.b;
            Color[] pal = { Color.white, BodyJersey, BodyPants, BodySocks, BodyHelmet, BodyMask, BodyGloves, BodyShoes };
            // trim id -> color (0: none; 7 unused; 8/9 the helmet logo, painted over the shell)
            Color[] trims = { Color.clear, BodyStripe, BodyStripeEdge, BodyTrimA, BodyTrimB, BodyTrimA, BodyTrimB, Color.clear, BodyHelmet, BodyHelmet };
            float[] smooth = { 0.36f, 0.08f, 0.22f, 0.08f, 0.86f, 0.62f, 0.2f, 0.4f };   // jersey and socks matte (Dec 21 review: plastic-looking shoulders)
            bool logo = det != null && Style != null;
            var logoPal = logo ? LogoPainter.Colors(Style) : default;
            float logoPx = 2f / 64f;   // the decal spans about 64 texels of the half-size bake
            var outPx = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0, sm = 0;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int i = (y * 2 + dy) * W + x * 2 + dx;
                            int part = Mathf.Min(parts[i].r / 32, 7);
                            float cr, cg, cb, s = smooth[part];
                            float sh = parts[i].g / 255f * 1.05f * 255f;
                            if (part == 0) { cr = skin[i].r * kr; cg = skin[i].g * kg; cb = skin[i].b * kb; }
                            else { var c = pal[part]; cr = c.r * sh; cg = c.g * sh; cb = c.b * sh; }
                            if (det != null)
                            {
                                var d = det[i];
                                int tid = d.g / 16;
                                if (tid > 0 && tid < trims.Length && tid != 7)
                                {
                                    var c = trims[tid];
                                    if (tid >= 8)
                                    {
                                        if (logo)
                                        {
                                            var lc = LogoPainter.Sample(Style, logoPal, d.b / 127.5f - 1f, d.a / 127.5f - 1f, logoPx);
                                            c = Color.Lerp(c, new Color(lc.r, lc.g, lc.b), lc.a);
                                        }
                                    }
                                    if (tid <= 2 || tid >= 8) s = 0.86f;
                                    cr = c.r * sh; cg = c.g * sh; cb = c.b * sh;
                                }
                                // baked ambient occlusion: creases under the pads, inside the helmet, between the legs
                                float ao = d.r / 255f;
                                float k = 1f - 0.55f * (1f - (0.25f + 0.75f * Mathf.Pow(ao, 0.8f)));
                                cr *= k; cg *= k; cb *= k;
                                s *= 0.5f + 0.5f * ao;   // no shine in the creases
                            }
                            r += cr; g += cg; b += cb; sm += s;
                        }
                    outPx[y * w + x] = new Color32((byte)Mathf.Clamp(r * 0.25f, 0, 255), (byte)Mathf.Clamp(g * 0.25f, 0, 255), (byte)Mathf.Clamp(b * 0.25f, 0, 255),
                                                   (byte)Mathf.Clamp(sm * 0.25f * 255f, 0, 255));
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "PlayerBody", wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
            tex.SetPixels32(outPx);
            tex.Apply(true, true);
            var folds = det != null && a.Normal != null ? Resources.Load<Material>("PlayerBodyFolds") : null;   // the same with a normal map (Editor/PlayerMaterial)
            var saved = folds != null ? folds : det != null ? Resources.Load<Material>("PlayerBody") : null;   // smoothness from alpha (keeps its shader variant on the phone)
            m = new Material(saved != null ? saved : Template);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", saved != null ? 1f : 0.32f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (folds != null) m.SetTexture("_BumpMap", a.Normal);
            _body[(a, tone)] = m;
            return m;
        }

        /// <summary>A skin tone for a player, varied by roster seed so a team isn't one color.</summary>
        public Material SkinFor(int seed, int tone = -1)
        {
            if (Skin != null && !HasHelmetArt) return Skin;
            int k = tone >= 0 ? tone % SkinTones.Length : ToneFor(seed);
            if (!SkinMats.TryGetValue(k, out var m) || m == null) { m = Tint(Template, SkinTones[k], 0.35f); SkinMats[k] = m; }
            return m;
        }
    }

    /// <summary>
    /// Procedural football player: helmet with face mask, shoulder pads, numbered jersey, pants, socks and
    /// cleats on a jointed body that <see cref="PlayerAnimator"/> poses. Stand-in for the rigged model.
    /// About 1.88 m tall with real football proportions (wide pads, narrow hips).
    /// </summary>
    public static class PlayerModelBuilder
    {
        /// <summary>Use the rigged model when its files are present (false: always the procedural stand-in).</summary>
        public static bool UseRiggedModel = true;

        /// <summary>The body for a position: three builds cover the field (uniforms, numbers and skin tones are painted on).</summary>
        public static PlayerBuild BuildFor(PositionGroup g) => g switch
        {
            PositionGroup.OL => PlayerBuild.Line, PositionGroup.DL => PlayerBuild.Line,
            PositionGroup.WR => PlayerBuild.Lean, PositionGroup.CB => PlayerBuild.Lean, PositionGroup.S => PlayerBuild.Lean,
            _ => PlayerBuild.Middle
        };

        /// <param name="tone">A fixed skin tone (career mode's created player), or -1 to vary it by roster seed.</param>
        public static GameObject Create(string name, Uniform u, int number, float bulk = 1f, int skinSeed = 0, int tone = -1, PlayerBuild build = PlayerBuild.Middle)
        {
            var asset = UseRiggedModel ? PlayerMeshAsset.Get(build) : null;
            if (asset != null) return CreateRigged(name, u, number, skinSeed, asset, tone);
            return CreateProcedural(name, u, number, bulk, skinSeed, tone);
        }

        /// <summary>
        /// The rigged player model: invisible rig pivots placed at the model's own joints (so the procedural
        /// animation keeps the body's real proportions), the skinned body following them, and the jersey numbers
        /// riding the chest bone.
        /// </summary>
        static GameObject CreateRigged(string name, Uniform u, int number, int skinSeed, PlayerMeshAsset a, int tone)
        {
            Vector3 J(string n) => a.Rest[a.Index(n)];
            var go = new GameObject(name);
            var rig = go.AddComponent<PlayerRig>();
            Vector3 hips = J("Hips"), spine = J("Spine02"), neck = J("neck");
            rig.HipHeight = hips.y;
            rig.Root = Pivot("Root", go.transform, Vector3.zero);
            rig.Pelvis = Pivot("Pelvis", rig.Root, new Vector3(0, hips.y, 0));
            foreach (int sgn in new[] { -1, 1 })
            {
                string side = sgn < 0 ? "Left" : "Right";
                Vector3 up = J(side + "UpLeg"), knee = J(side + "Leg"), arm = J(side + "Arm"), elbow = J(side + "ForeArm");
                var thigh = Pivot(sgn < 0 ? "ThighL" : "ThighR", rig.Pelvis, new Vector3(up.x, up.y - hips.y, 0));
                var shin = Pivot("Shin", thigh, new Vector3(0, -(knee - up).magnitude, 0));
                if (sgn < 0) { rig.ThighL = thigh; rig.ShinL = shin; } else { rig.ThighR = thigh; rig.ShinR = shin; }
                if (sgn < 0) rig.Torso = Pivot("Torso", rig.Pelvis, new Vector3(0, spine.y - hips.y, 0));
                var sh = Pivot(sgn < 0 ? "ArmL" : "ArmR", rig.Torso, new Vector3(arm.x, arm.y - spine.y, 0));
                var fore = Pivot("Forearm", sh, new Vector3(0, -(elbow - arm).magnitude, 0));
                if (sgn < 0) { rig.ArmL = sh; rig.ForearmL = fore; } else { rig.ArmR = sh; rig.ForearmR = fore; }
            }
            rig.Head = Pivot("Head", rig.Torso, new Vector3(0, neck.y - spine.y, 0));
            rig.Tone = tone >= 0 ? tone % Uniform.ToneCount : Uniform.ToneFor(skinSeed * 31 + number);
            PlayerSkin.Build(go, rig, a, u.BodyMaterial(a, rig.Tone));
            var chest = go.GetComponentInChildren<SkinnedMeshRenderer>().bones[a.Index("Spine01")];
            float cy = J("Spine01").y;
            if (a.Numbers != null)
                foreach (var m in NumberMeshes(a)) Decal(chest, u.NumberMaterial(number), m);
            else
            {
                Number(chest, u.NumberMaterial(number), new Vector3(0, 1.31f - cy, 0.152f), 180f, 0.22f);
                Number(chest, u.NumberMaterial(number), new Vector3(0, 1.33f - cy, -0.178f), 0f, 0.26f);
            }
            return go;
        }

        static readonly Dictionary<PlayerMeshAsset, Mesh[]> _numberMeshes = new Dictionary<PlayerMeshAsset, Mesh[]>();

        /// <summary>The number squares shaped to this body's chest and back, in the chest bone's space (made once per body).</summary>
        static Mesh[] NumberMeshes(PlayerMeshAsset a)
        {
            if (_numberMeshes.TryGetValue(a, out var done) && done[0] != null) return done;
            Vector3 bone = a.Rest[a.Index("Spine01")];
            var all = new Mesh[a.Numbers.Length];
            for (int k = 0; k < all.Length; k++)
            {
                var p = a.Numbers[k];
                int w = p.N + 1;
                var pos = new Vector3[w * w]; var uv = new Vector2[w * w]; var tris = new int[p.N * p.N * 6];
                for (int row = 0; row < w; row++)
                    for (int col = 0; col < w; col++)
                    {
                        float x = (float)col / p.N, y = 1f - (float)row / p.N;
                        pos[row * w + col] = new Vector3((x - 0.5f) * p.Width, p.Y + (y - 0.5f) * p.Height, p.Z[row * w + col]) - bone;
                        uv[row * w + col] = new Vector2(p.Front ? 1f - x : x, y);   // read from in front of him, his right is on the left
                    }
                int t = 0;
                for (int row = 0; row < p.N; row++)
                    for (int col = 0; col < p.N; col++)
                    {
                        int i = row * w + col, r = i + 1, d = i + w, e = d + 1;
                        if (p.Front) { tris[t++] = i; tris[t++] = d; tris[t++] = r; tris[t++] = r; tris[t++] = d; tris[t++] = e; }
                        else { tris[t++] = i; tris[t++] = r; tris[t++] = d; tris[t++] = r; tris[t++] = e; tris[t++] = d; }
                    }
                var m = new Mesh { name = "Number", vertices = pos, uv = uv, triangles = tris };
                m.RecalculateNormals(); m.RecalculateBounds();
                all[k] = m;
            }
            return _numberMeshes[a] = all;
        }

        static void Decal(Transform parent, Material m, Mesh mesh)
        {
            var g = new GameObject("Number");
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        static GameObject CreateProcedural(string name, Uniform u, int number, float bulk, int skinSeed, int tone)
        {
            var skin = u.SkinFor(skinSeed * 31 + number, tone);
            var go = new GameObject(name);
            var rig = go.AddComponent<PlayerRig>();
            rig.Tone = tone >= 0 ? tone % Uniform.ToneCount : Uniform.ToneFor(skinSeed * 31 + number);
            rig.Root = Pivot("Root", go.transform, Vector3.zero);
            rig.Pelvis = Pivot("Pelvis", rig.Root, new Vector3(0, rig.HipHeight, 0));
            float w = bulk;

            Part(PrimitiveType.Cube, "Hips", rig.Pelvis, new Vector3(0, 0, 0), new Vector3(0.36f * w, 0.22f, 0.25f * w), u.Pants);
            // legs
            foreach (int sgn in new[] { -1, 1 })
            {
                var thigh = Pivot(sgn < 0 ? "ThighL" : "ThighR", rig.Pelvis, new Vector3(0.1f * sgn * w, -0.05f, 0));
                Part(PrimitiveType.Capsule, "Thigh", thigh, new Vector3(0, -0.22f, 0), new Vector3(0.18f * w, 0.25f, 0.19f * w), u.Pants);
                var shin = Pivot("Shin", thigh, new Vector3(0, -0.45f, 0));
                Part(PrimitiveType.Capsule, "Calf", shin, new Vector3(0, -0.2f, 0), new Vector3(0.12f, 0.23f, 0.13f), u.Socks);
                Part(PrimitiveType.Cylinder, "SockStripe", shin, new Vector3(0, -0.12f, 0), new Vector3(0.127f, 0.018f, 0.137f), u.Trim);
                Part(PrimitiveType.Cube, "PantStripe", thigh, new Vector3(0.088f * sgn * w, -0.2f, 0), new Vector3(0.012f, 0.42f, 0.05f), u.Trim);
                Part(PrimitiveType.Cube, "Cleat", shin, new Vector3(0, -0.45f, 0.05f), new Vector3(0.11f, 0.08f, 0.27f), u.Shoes);
                if (sgn < 0) { rig.ThighL = thigh; rig.ShinL = shin; } else { rig.ThighR = thigh; rig.ShinR = shin; }
            }
            // torso, pads, numbers
            rig.Torso = Pivot("Torso", rig.Pelvis, new Vector3(0, 0.08f, 0));
            Part(PrimitiveType.Capsule, "Chest", rig.Torso, new Vector3(0, 0.24f, 0), new Vector3(0.42f * w, 0.28f, 0.3f * w), u.Jersey);
            Part(PrimitiveType.Cube, "Pads", rig.Torso, new Vector3(0, 0.46f, 0), new Vector3(0.64f * w, 0.17f, 0.38f * w), u.Jersey);
            Part(PrimitiveType.Sphere, "PadL", rig.Torso, new Vector3(-0.28f * w, 0.46f, 0), new Vector3(0.2f, 0.2f, 0.36f * w), u.Jersey);
            Part(PrimitiveType.Sphere, "PadR", rig.Torso, new Vector3(0.28f * w, 0.46f, 0), new Vector3(0.2f, 0.2f, 0.36f * w), u.Jersey);
            Number(rig.Torso, u.NumberMaterial(number), new Vector3(0, 0.27f, -0.158f * w), 0f, 0.27f * w);
            Number(rig.Torso, u.NumberMaterial(number), new Vector3(0, 0.27f, 0.158f * w), 180f, 0.24f * w);
            Number(rig.Torso, u.NumberMaterial(number), new Vector3(-0.39f * w, 0.47f, 0), 90f, 0.12f);
            Number(rig.Torso, u.NumberMaterial(number), new Vector3(0.39f * w, 0.47f, 0), -90f, 0.12f);
            // head and helmet
            rig.Head = Pivot("Head", rig.Torso, new Vector3(0, 0.56f, 0));
            Part(PrimitiveType.Cylinder, "Neck", rig.Head, new Vector3(0, 0.02f, 0), new Vector3(0.12f, 0.05f, 0.12f), skin);
            if (u.HasHelmetArt)
                MeshPart(LogoPainter.HelmetMesh(), "Helmet", rig.Head, new Vector3(0, 0.17f, -0.01f), new Vector3(0.29f, 0.29f, 0.33f), u.Helmet);
            else
            {
                Part(PrimitiveType.Sphere, "Helmet", rig.Head, new Vector3(0, 0.17f, -0.01f), new Vector3(0.29f, 0.29f, 0.33f), u.Helmet);
                Part(PrimitiveType.Cube, "Stripe", rig.Head, new Vector3(0, 0.3f, -0.01f), new Vector3(0.05f, 0.04f, 0.3f), u.Mask);
            }
            Part(PrimitiveType.Cube, "ChinStrap", rig.Head, new Vector3(0, 0.03f, 0.1f), new Vector3(0.1f, 0.03f, 0.06f), u.Mask);
            for (int i = 0; i < 3; i++)
                Part(PrimitiveType.Cube, "MaskBar", rig.Head, new Vector3(0, 0.09f + i * 0.045f, 0.16f), new Vector3(0.2f, 0.016f, 0.016f), u.Mask);
            Part(PrimitiveType.Cube, "MaskPost", rig.Head, new Vector3(0, 0.12f, 0.165f), new Vector3(0.016f, 0.1f, 0.016f), u.Mask);
            // arms
            foreach (int sgn in new[] { -1, 1 })
            {
                var arm = Pivot(sgn < 0 ? "ArmL" : "ArmR", rig.Torso, new Vector3(0.31f * sgn * w, 0.42f, 0));
                Part(PrimitiveType.Capsule, "UpperArm", arm, new Vector3(0, -0.15f, 0), new Vector3(0.12f * w, 0.16f, 0.12f * w), u.Jersey);
                Part(PrimitiveType.Cylinder, "Sleeve1", arm, new Vector3(0, -0.2f, 0), new Vector3(0.126f * w, 0.012f, 0.126f * w), u.Trim);
                Part(PrimitiveType.Cylinder, "Sleeve2", arm, new Vector3(0, -0.235f, 0), new Vector3(0.126f * w, 0.009f, 0.126f * w), u.Trim2);
                var fore = Pivot("Forearm", arm, new Vector3(0, -0.29f, 0));
                Part(PrimitiveType.Capsule, "Forearm", fore, new Vector3(0, -0.13f, 0), new Vector3(0.1f, 0.15f, 0.1f), skin);
                Part(PrimitiveType.Sphere, "Glove", fore, new Vector3(0, -0.29f, 0.01f), new Vector3(0.09f, 0.1f, 0.06f), u.Shoes);
                if (sgn < 0) { rig.ArmL = arm; rig.ForearmL = fore; } else { rig.ArmR = arm; rig.ForearmR = fore; }
            }
            return go;
        }

        static void MeshPart(Mesh mesh, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.receiveShadows = false;
        }

        static Transform Pivot(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = name == "Thigh" || name == "Chest" || name == "Helmet" || name == "Pads" ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static void Number(Transform parent, Material m, Vector3 pos, float yaw, float size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = "Number";
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            g.transform.localScale = new Vector3(size, size, 1);
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
