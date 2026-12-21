using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game.Art
{
    /// <summary>
    /// Paints a pro football field into one texture at load: mowed stripes every five yards, sidelines and end
    /// lines, yard lines, hash marks, block yard numbers, team-colored end zones and a midfield logo disc, then
    /// lays it on a single quad (one draw call instead of hundreds of line quads). Adds yellow slingshot goal posts.
    /// The turf shader (Resources/Shaders/Turf.shader) grows the grass on it: then the texture holds only flat colors
    /// with the white paint in its alpha, and blades, mowing stripes, wear, wet and snow are drawn per pixel, sharp
    /// from any distance. Without the shader everything is painted into the texture, as before.
    /// </summary>
    public static class FieldPainter
    {
        const float Y = PlayerView.YardsToMeters;
        const float X0 = -32f, X1 = 32f, Z0 = -14f, Z1 = 114f; // painted area, yards

        public static void Build(Transform parent, Material template, Material postMat, TeamStyle home, TeamStyle away, bool turf = false, int texW = 1024, int texH = 2048, VenueStyle venue = null, Weather weather = default)
        {
            var shader = Resources.Load<Shader>("Shaders/Turf");
            bool grown = shader != null && shader.isSupported;
            if (!grown) Debug.LogWarning("[FootballGame] no turf shader; the field is painted flat");
            var tex = Paint(texW, texH, home, away, turf, StadiumBuilder.FieldShade(venue), grown);
            var m = grown ? TurfMaterial(shader, parent, tex, turf, venue, weather) : new Material(template);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);

            var root = new GameObject("Field").transform;
            root.SetParent(parent, false);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "PaintedField";
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(root, false);
            q.transform.localPosition = new Vector3((X0 + X1) * 0.5f * Y, 0f, (Z0 + Z1) * 0.5f * Y);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3((X1 - X0) * Y, (Z1 - Z0) * Y, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // surround (track/apron) beyond the painted area
            var apron = GameObject.CreatePrimitive(PrimitiveType.Quad);
            apron.name = "Apron";
            Object.Destroy(apron.GetComponent<Collider>());
            apron.transform.SetParent(root, false);
            apron.transform.localPosition = new Vector3(0, -0.01f, 50 * Y);
            apron.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            apron.transform.localScale = new Vector3(110 * Y, 190 * Y, 1f);
            var am = new Material(template);
            if (grown)
            {
                // the same grass, a shade deeper, with nothing painted on it
                am = TurfMaterial(shader, parent, Flat(BorderGrass(turf)), turf, venue, weather);
            }
            else if (am.HasProperty("_BaseColor")) am.SetColor("_BaseColor", turf ? new Color(0.09f, 0.3f, 0.14f) : new Color(0.1f, 0.27f, 0.12f));
            apron.GetComponent<MeshRenderer>().sharedMaterial = am;

            GoalPost(root, -10f, -1, postMat);
            GoalPost(root, 110f, 1, postMat);
        }

        static Material TurfMaterial(Shader shader, Transform field, Texture2D tex, bool turf, VenueStyle venue, Weather w)
        {
            var m = new Material(shader) { name = "Turf" };
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_BladeMap", TurfMaps.Blades);
            m.SetTexture("_NoiseMap", TurfMaps.Noise);
            m.SetMatrix("_WorldToField", Matrix4x4.Scale(Vector3.one / Y) * field.worldToLocalMatrix);
            m.SetVector("_FieldHalf", new Vector4((float)Field.HalfWidth, (float)Field.HashHalf, StadiumBuilder.FieldShadeEdge(venue) ?? 1000f, Seed(venue)));
            // synthetic turf is even: faint stripes, short blades, no bare soil
            m.SetVector("_Mow", turf ? new Vector4(0.09f, 0f) : new Vector4(0.24f, 0.05f));
            m.SetFloat("_Blade", turf ? 0.55f : 0.8f);
            m.SetFloat("_Patch", turf ? 0.08f : 0.34f);
            m.SetFloat("_Wear", turf ? 0f : w.Kind == WeatherKind.Rain ? 0.85f : 0.6f);
            m.SetFloat("_Bump", turf ? 0.35f : 0.5f);
            m.SetFloat("_Wet", w.Kind == WeatherKind.Rain ? Mathf.Lerp(0.6f, 1f, w.Amount) : w.Kind == WeatherKind.Snow ? 0.25f : 0f);
            m.SetFloat("_Snow", w.Kind == WeatherKind.Snow ? Mathf.Lerp(0.3f, 0.52f, w.Amount) : 0f);
            return m;
        }

        /// <summary>Moves the wear, wet and snow patches around, so no two stadiums share them.</summary>
        static float Seed(VenueStyle v)
        {
            uint h = 2166136261u;
            foreach (char c in v != null ? v.Name : "") h = unchecked((h ^ c) * 16777619u);
            return (h >> 8 & 0xFFFF) / 65536f;
        }

        static Color BorderGrass(bool turf) => turf ? new Color(0.11f, 0.36f, 0.17f, 0f) : new Color(0.12f, 0.33f, 0.14f, 0f);

        static Texture2D Flat(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply(false, true);
            return t;
        }

        static Texture2D Paint(int W, int H, TeamStyle home, TeamStyle away, bool turf, System.Func<float, float, float> shade, bool grown)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels32(Pixels(W, H, home, away, turf, shade, grown));
            tex.Apply(true, true); // no longer readable: frees the CPU copy
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            return tex;
        }

        /// <summary>The painted field. grown: flat grass color with the white paint in alpha, for the turf shader.</summary>
        public static Color32[] Pixels(int W, int H, TeamStyle home, TeamStyle away, bool turf, System.Func<float, float, float> shade, bool grown)
        {
            Color homeEz = LogoPainter.C(home.Primary), awayEz = LogoPainter.C(away.Primary);
            var homePal = LogoPainter.Colors(home);
            string homeName = home.Name.ToUpperInvariant(), awayName = away.Name.ToUpperInvariant();
            float hH = Mathf.Min(5.6f, 44f / BlockFont.Aspect(homeName)), hW = hH * BlockFont.Aspect(homeName);
            float aH = Mathf.Min(5.6f, 44f / BlockFont.Aspect(awayName)), aW = aH * BlockFont.Aspect(awayName);
            Color homeTxt = LogoPainter.Contrast(homeEz, Color.white, LogoPainter.C(home.Secondary)), awayTxt = LogoPainter.Contrast(awayEz, Color.white, LogoPainter.C(away.Secondary));
            Color homeOut = LogoPainter.Contrast(homeTxt, LogoPainter.C(home.Secondary), LogoPainter.C(home.Accent), Color.black);
            Color awayOut = LogoPainter.Contrast(awayTxt, LogoPainter.C(away.Secondary), LogoPainter.C(away.Accent), Color.black);
            var px = new Color32[W * H];
            float hw = (float)Field.HalfWidth, hash = (float)Field.HashHalf;
            float ypx = (X1 - X0) / W, zpx = (Z1 - Z0) / H; // yards per pixel
            // natural grass: mowed stripes every five yards; synthetic turf: an even, bluer green with faint stripes
            Color grassA = new Color(0.17f, 0.45f, 0.18f), grassB = new Color(0.14f, 0.39f, 0.15f), border = new Color(0.12f, 0.33f, 0.14f);
            if (turf) { grassA = new Color(0.13f, 0.44f, 0.2f); grassB = new Color(0.125f, 0.42f, 0.195f); border = new Color(0.11f, 0.36f, 0.17f); }
            if (grown) grassA = grassB = Color.Lerp(grassA, grassB, 0.5f);   // the shader mows the stripes
            float grain = grown ? 0f : turf ? 0.03f : 0.07f;
            Color white = new Color(0.97f, 0.97f, 0.95f);
            uint seed = 2166136261;
            for (int j = 0; j < H; j++)
            {
                float z = Z0 + (j + 0.5f) * zpx;
                for (int i = 0; i < W; i++)
                {
                    float x = X0 + (i + 0.5f) * ypx;
                    float ax = Mathf.Abs(x);
                    Color c;
                    bool inField = ax <= hw && z >= -10 && z <= 110;
                    if (!inField) c = border;
                    else if (z < 0) c = homeEz;
                    else if (z > 100) c = awayEz;
                    else c = ((int)Mathf.Floor(z / 5f) & 1) == 0 ? grassA : grassB;
                    // grain noise
                    seed = seed * 1664525u + 1013904223u;
                    float n = ((seed >> 9) & 0xFF) / 255f - 0.5f;
                    c *= 1f + n * grain;
                    if (!grown && !turf && inField && z >= 0 && z <= 100)
                    {
                        // natural grass: a faint cross cut every five yards across the field (the checkerboard a
                        // grounds crew mows in), clumpy color, and wear between the hashes that is worst at midfield
                        c *= ((int)Mathf.Floor((x + 50f) / 5.33f) & 1) == 0 ? 1.025f : 0.985f;
                        c *= 0.95f + 0.1f * Mathf.PerlinNoise(x * 0.9f + 7f, z * 0.9f);
                        float lane = Mathf.Clamp01(1f - Mathf.Abs(x) / (hash + 3f));
                        float mid = Mathf.Clamp01(1f - Mathf.Abs(z - 50f) / 45f);
                        float wear = lane * lane * (0.35f + 0.65f * mid) * Mathf.Clamp01(Mathf.PerlinNoise(x * 0.35f, z * 0.22f) * 1.6f - 0.35f);
                        c = Color.Lerp(c, new Color(0.34f, 0.36f, 0.2f), wear * 0.3f);
                    }

                    float paint = 0f;
                    // six-foot white border outside the sidelines and end lines
                    if ((ax > hw && ax <= hw + 2f && z >= -12f && z <= 112f) || ((z < -10f && z >= -12f) || (z > 110f && z <= 112f)) && ax <= hw + 2f) paint = 1f;
                    if (inField && z >= 0 && z <= 100)
                    {
                        // yard lines every 5, goal lines doubled
                        float m5 = Mathf.Abs(z - Mathf.Round(z / 5f) * 5f);
                        float lw = (Mathf.Round(z) == 0 || Mathf.Round(z) == 100) ? 0.22f : 0.11f;
                        paint = Mathf.Max(paint, Cover(m5, lw * 0.5f, zpx));
                        // hash marks every yard: inbound hashes and sideline hashes
                        float m1 = Mathf.Abs(z - Mathf.Round(z));
                        if (m1 < 0.06f + zpx)
                        {
                            float hcov = Cover(m1, 0.055f, zpx);
                            if (Mathf.Abs(ax - hash) < 0.33f) paint = Mathf.Max(paint, hcov);
                            if (ax > hw - 0.67f) paint = Mathf.Max(paint, hcov);
                        }
                        // yard numbers, bottoms toward the sideline, centered 12 yards in
                        int yl = Mathf.RoundToInt(z / 10f) * 10;
                        if (yl >= 10 && yl <= 90 && Mathf.Abs(z - yl) < 2.2f && ax > hw - 13.2f && ax < hw - 10.6f)
                        {
                            string num = (yl <= 50 ? yl : 100 - yl).ToString();
                            float v = (hw - 10.8f - ax) / 2f;   // 0 at the bottom (sideline side), 1 at the top
                            float u = (z - (yl - 1.9f)) / 3.8f;
                            if (x < 0) u = 1f - u;
                            paint = Mathf.Max(paint, BlockDigits.Coverage(num, u, v, zpx / 3.8f, ypx / 2f));
                        }
                    }
                    // end zone lettering: bottoms toward the goal line, readable from the field
                    if (inField && z < 0)
                    {
                        float u = (-x) / hW + 0.5f, v = ((-5f + hH * 0.5f) - z) / hH;
                        if (BlockFont.NearText(homeName, u, v, 0.18f / hW, 0.18f / hH))
                        {
                            c = homeOut;
                            c = Color.Lerp(c, homeTxt, BlockFont.TextCoverage(homeName, u, v, ypx / hW, zpx / hH));
                        }
                    }
                    else if (inField && z > 100)
                    {
                        float u = x / aW + 0.5f, v = (z - (105f - aH * 0.5f)) / aH;
                        if (BlockFont.NearText(awayName, u, v, 0.18f / aW, 0.18f / aH))
                        {
                            c = awayOut;
                            c = Color.Lerp(c, awayTxt, BlockFont.TextCoverage(awayName, u, v, ypx / aW, zpx / aH));
                        }
                    }
                    // midfield logo
                    if (inField && Mathf.Abs(x) < 6f && Mathf.Abs(z - 50f) < 6f)
                    {
                        var lc = LogoPainter.Sample(home, homePal, x / 5.5f, (z - 50f) / 5.5f, ypx / 5.5f);
                        if (lc.a > 0f) { c = Color.Lerp(c, new Color(lc.r, lc.g, lc.b), lc.a); paint *= 1f - lc.a; }
                    }
                    if (grown)
                    {
                        c.a = paint;
                        px[j * W + i] = c;
                        continue;
                    }
                    c = Color.Lerp(c, white, paint);
                    if (shade != null)
                    {
                        // the shadow of the stands or a canopy: cooler and darker (sky light only)
                        float sh = shade(x, z);
                        if (sh > 0f) c = Color.Lerp(c, new Color(c.r * 0.5f, c.g * 0.53f, c.b * 0.64f), sh);
                    }
                    px[j * W + i] = c;
                }
            }
            return px;
        }

        /// <summary>Antialiased coverage of a line of half-width hw at distance d, pixel size p.</summary>
        static float Cover(float d, float hw, float p) => Mathf.Clamp01((hw - d) / p + 0.5f);

        /// <summary>NFL-style single-post goal: post behind the end line, gooseneck, 10 ft crossbar, tall uprights.</summary>
        static void GoalPost(Transform parent, float zLine, int dir, Material m)
        {
            float half = (float)Field.GoalPostHalf, bar = (float)Field.CrossbarHeight;
            float back = zLine + dir * 2.2f;
            Bar(parent, new Vector3(0, bar * 0.45f, back), new Vector3(0.22f, bar * 0.9f, 0.22f), m);               // base post
            Bar(parent, new Vector3(0, bar * 0.9f, (back + zLine) * 0.5f), new Vector3(0.2f, 0.2f, 2.3f), m);        // gooseneck
            Bar(parent, new Vector3(0, bar * 0.95f, zLine), new Vector3(0.2f, bar * 0.1f + 0.2f, 0.2f), m);
            Bar(parent, new Vector3(0, bar, zLine), new Vector3(half * 2, 0.14f, 0.14f), m);                          // crossbar
            Bar(parent, new Vector3(-half, bar + 5f, zLine), new Vector3(0.11f, 10f, 0.11f), m);                     // uprights
            Bar(parent, new Vector3(half, bar + 5f, zLine), new Vector3(0.11f, 10f, 0.11f), m);
            // padding at the base
            Bar(parent, new Vector3(0, 1.0f, back), new Vector3(0.6f, 2f, 0.6f), m);
        }

        static void Bar(Transform parent, Vector3 posYd, Vector3 sizeYd, Material m)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localPosition = posYd * Y;
            c.transform.localScale = sizeYd * Y;
            c.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
    }
}
