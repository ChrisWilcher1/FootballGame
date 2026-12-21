using FootballGame.Game.Art;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootballGame.Game
{
    /// <summary>
    /// Time of day and what lies past the stands: sets the key light (sun or stadium lights), the ambient light and
    /// the camera's clear color for the venue's sky, and wraps the stadium in a painted sky panorama (gradient,
    /// clouds, and the backdrop: a city skyline, red mesas, hills or open water) on an inward-facing sphere.
    /// </summary>
    public static class VenueAtmosphere
    {
        const float Y = PlayerView.YardsToMeters;
        public const float SkyRadius = 330f;   // meters; the camera's far plane is pushed past it

        struct Look { public Color Zenith, Horizon, Ground, Sun, AmbSky, AmbEq, AmbGround; public float SunPitch, SunYaw, SunI, Shadow; }

        /// <summary>The key light's pitch and yaw (degrees) at this venue, as <see cref="Apply"/> sets them.</summary>
        public static void SunAngles(VenueStyle v, out float pitch, out float yaw)
        {
            var look = LookFor(v.Sky);
            pitch = look.SunPitch; yaw = look.SunYaw;
            if (v.Roof == RoofKind.Dome) { pitch = 78f; yaw = -20f; }
            else if (v.Roof == RoofKind.Translucent) pitch = 70f;
        }

        public static void Apply(Transform parent, VenueStyle v, Camera cam, Material glow, Material lit, Weather weather = default)
        {
            bool roofed = v.Roof == RoofKind.Dome || v.Roof == RoofKind.Translucent;
            var look = LookFor(v.Sky);
            if (v.Roof == RoofKind.Dome)
            {
                // indoors: even, slightly cool light from the roof rigs, straight down
                look.Sun = new Color(1f, 0.98f, 0.95f); look.SunPitch = 78f; look.SunYaw = -20f; look.SunI = 1.35f; look.Shadow = 0.72f;   // Dec 21: deeper shadows indoors so players aren't flat
                look.AmbSky = new Color(0.5f, 0.52f, 0.58f); look.AmbEq = new Color(0.36f, 0.37f, 0.4f); look.AmbGround = new Color(0.12f, 0.15f, 0.12f);
            }
            else if (v.Roof == RoofKind.Translucent)
            {
                // daylight through the roof panels: soft, bright, weak shadows
                look.Sun = new Color(1f, 0.97f, 0.92f); look.SunPitch = 70f; look.SunI = 1.3f; look.Shadow = 0.4f;
                look.AmbSky = new Color(0.66f, 0.68f, 0.72f); look.AmbEq = new Color(0.46f, 0.47f, 0.5f);
            }

            if (weather.Falling) Foul(ref look, v.Sky == SkyKind.Night, weather);

            Light key = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { key = l; break; }
            if (key != null)
            {
                key.color = look.Sun;
                key.intensity = look.SunI;
                key.shadowStrength = look.Shadow;
                key.transform.rotation = Quaternion.Euler(look.SunPitch, look.SunYaw, 0f);
                RenderSettings.sun = key;   // the main (shadowed) light, not the broadcast fill
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.AmbSky;
            RenderSettings.ambientEquatorColor = look.AmbEq;
            RenderSettings.ambientGroundColor = look.AmbGround;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = roofed ? new Color(0.04f, 0.045f, 0.06f) : look.Horizon;
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, SkyRadius * 1.9f);
            }
            if (!roofed) Sky(parent, v, look, glow, weather);
            if (lit != null) Surroundings(parent, v, look, glow, lit, weather);
        }

        /// <summary>Rain and snow: a low flat sky, softer shadows, and light that comes from all around instead of one side.</summary>
        static void Foul(ref Look look, bool night, Weather w)
        {
            bool snow = w.Kind == WeatherKind.Snow;
            float a = w.Amount;
            if (night)
            {
                // the stadium's light caught in what is falling: the sky glows instead of going black
                look.Horizon = snow ? new Color(0.2f, 0.21f, 0.25f) : new Color(0.12f, 0.135f, 0.17f);
                look.Zenith = snow ? new Color(0.075f, 0.08f, 0.1f) : new Color(0.03f, 0.035f, 0.05f);
                look.SunI *= 0.92f;
                look.Shadow *= 0.8f;
                look.AmbSky *= 1.1f; look.AmbEq *= 1.12f;
                return;
            }
            float dark = snow ? 0.98f : Mathf.Lerp(0.82f, 0.66f, a);
            look.Zenith *= dark; look.Horizon *= snow ? 1.04f : Mathf.Lerp(0.9f, 0.74f, a); look.Ground *= dark;
            look.SunI *= snow ? 0.8f : Mathf.Lerp(0.82f, 0.68f, a);
            look.Shadow *= 0.55f;
            look.AmbSky *= snow ? 1.08f : 0.94f; look.AmbEq *= snow ? 1.08f : 0.94f;
            if (snow) look.AmbGround = new Color(0.32f, 0.33f, 0.36f);   // light thrown back up by the white ground
        }

        // ------------------------------------------------------------------ the ground and what stands on it

        /// <summary>
        /// Everything outside the bowl, for the flyover and blimp shots: the ground out to the sky (a plaza and
        /// parking right around the stadium, then water, desert, grass or city), and the backdrop in 3D: a
        /// downtown of towers with windows, red flat-topped mesas, or rolling hills. Lit by the venue's light.
        /// </summary>
        static void Surroundings(Transform parent, VenueStyle v, Look look, Material glow, Material lit, Weather weather)
        {
            var root = new GameObject("Surroundings").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(0f, 0f, 50f * Y);
            uint seed = 4242u + (uint)v.Name.Length * 977u;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }

            Color outer = v.Backdrop == Backdrop.Water ? new Color(0.09f, 0.2f, 0.29f)
                        : v.Backdrop == Backdrop.Mesas ? new Color(0.74f, 0.56f, 0.38f)
                        : v.Backdrop == Backdrop.Hills ? new Color(0.2f, 0.3f, 0.15f)
                        : v.Backdrop == Backdrop.Skyline ? new Color(0.36f, 0.36f, 0.37f)
                        : new Color(0.26f, 0.34f, 0.22f);
            Color Out(Color c, float share) => weather.Kind == WeatherKind.Snow ? Color.Lerp(c, new Color(0.7f, 0.73f, 0.78f), share)
                                             : weather.Kind == WeatherKind.Rain ? c * 0.75f : c;
            if (v.Backdrop != Backdrop.Water) outer = Out(outer, 0.75f);
            else if (weather.Falling) outer = Color.Lerp(outer, new Color(0.13f, 0.15f, 0.17f), 0.7f) * (v.Sky == SkyKind.Night ? 0.3f : 0.8f);   // no blue sky to reflect
            Disc(root, "Ground", SkyRadius * 1.02f, -0.3f, Mat(lit, outer, v.Backdrop == Backdrop.Water ? 0.85f : 0.05f, null));
            // the stadium's own grounds: asphalt plaza and parking with painted bays
            Disc(root, "Plaza", v.Backdrop == Backdrop.Water ? 125f : 150f, -0.15f, Mat(lit, Out(new Color(0.3f, 0.3f, 0.32f), 0.5f), weather.Kind == WeatherKind.Rain ? 0.55f : 0.1f, ParkingTexture()), 10f);

            switch (v.Backdrop)
            {
                case Backdrop.Skyline:
                case Backdrop.Water:
                {
                    // downtown: a cluster of towers behind the far end (across the water for a harbor)
                    var windows = new Material(glow);
                    var wt = WindowTexture(v.Sky);
                    windows.SetTexture("_BaseMap", wt);
                    if (windows.HasProperty("_BaseColor")) windows.SetColor("_BaseColor", Color.white);
                    float dir = v.Backdrop == Backdrop.Water ? 0f : 35f, spread = v.Backdrop == Backdrop.Water ? 80f : 200f;
                    if (v.Backdrop == Backdrop.Water)
                    {
                        // downtown stands on its own shore across the harbor, not on the water
                        var land = Mat(lit, new Color(0.24f, 0.24f, 0.26f), 0.1f, null);
                        var shore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        shore.name = "Downtown";
                        Object.Destroy(shore.GetComponent<Collider>());
                        shore.transform.SetParent(root, false);
                        shore.transform.localPosition = new Vector3(0f, -0.18f, 250f);
                        shore.transform.localScale = new Vector3(330f, 0.01f, 150f);
                        shore.GetComponent<MeshRenderer>().sharedMaterial = land;
                        shore.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    for (int i = 0; i < 40; i++)
                    {
                        float a = (dir + (R() - 0.5f) * spread) * Mathf.Deg2Rad;
                        float r = 190f + R() * 110f;
                        float w = 16f + R() * 22f, d = 16f + R() * 22f;
                        float h = Mathf.Lerp(30f, 170f, R() * R()) * (1.2f - Mathf.Abs(Mathf.Repeat(a * Mathf.Rad2Deg - dir + 180f, 360f) - 180f) / spread);
                        h = Mathf.Max(24f, h);
                        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        b.name = "Tower";
                        Object.Destroy(b.GetComponent<Collider>());
                        b.transform.SetParent(root, false);
                        b.transform.localPosition = new Vector3(Mathf.Sin(a) * r, h * 0.5f, Mathf.Cos(a) * r);
                        b.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg + (R() - 0.5f) * 20f, 0f);
                        b.transform.localScale = new Vector3(w, h, d);
                        var mr = b.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = windows;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        var pb = new MaterialPropertyBlock();
                        pb.SetVector("_BaseMap_ST", new Vector4(Mathf.Round(w / 4f), Mathf.Round(h / 4f), R(), R()));
                        mr.SetPropertyBlock(pb);
                    }
                    break;
                }
                case Backdrop.Mesas:
                {
                    var rock = Mat(lit, new Color(0.7f, 0.36f, 0.22f), 0.05f, StrataTexture());
                    if (rock.HasProperty("_Cull")) rock.SetFloat("_Cull", 0f);   // generated mesh: safe from either side
                    for (int i = 0; i < 9; i++)
                    {
                        float a = (i / 9f * 360f + R() * 25f) * Mathf.Deg2Rad, r = 215f + R() * 55f;
                        float w = 50f + R() * 50f, h = 22f + R() * 40f;
                        var m = new GameObject("Mesa");
                        m.transform.SetParent(root, false);
                        m.transform.localPosition = new Vector3(Mathf.Sin(a) * r, -0.5f, Mathf.Cos(a) * r);
                        m.transform.localScale = new Vector3(w, h, w * (0.45f + R() * 0.5f));
                        m.transform.localRotation = Quaternion.Euler(0f, R() * 180f, 0f);
                        m.AddComponent<MeshFilter>().sharedMesh = MesaMesh(R() * 100f);
                        var mr = m.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = rock;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    break;
                }
                case Backdrop.Hills:
                {
                    var grass = Mat(lit, Out(new Color(0.17f, 0.27f, 0.13f), 0.65f), 0.05f, null);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (i / 10f * 360f + R() * 20f) * Mathf.Deg2Rad, r = 235f + R() * 40f;
                        float w = 150f + R() * 90f, h = 10f + R() * 16f;
                        var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        hill.name = "Hill";
                        Object.Destroy(hill.GetComponent<Collider>());
                        hill.transform.SetParent(root, false);
                        hill.transform.localPosition = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                        hill.transform.localScale = new Vector3(w, h * 2f, w * 0.7f);
                        var mr = hill.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = grass;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    break;
                }
            }
        }

        /// <summary>
        /// A unit mesa (1 across, 1 tall): an irregular flat top on near-vertical cliffs that stand on a wide talus
        /// slope. The strata texture runs with height, so the rock bands wrap the cliffs horizontally.
        /// </summary>
        static Mesh MesaMesh(float noiseSeed)
        {
            const int N = 28;
            // profile from the ground up: (radius scale, height)
            var prof = new[] { (1f, 0f), (0.72f, 0.28f), (0.6f, 0.36f), (0.56f, 0.97f), (0.53f, 1f), (0f, 1f) };
            var verts = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            for (int p = 0; p < prof.Length; p++)
                for (int s = 0; s <= N; s++)
                {
                    float phi = s / (float)N * Mathf.PI * 2f;
                    float wob = 0.82f + 0.36f * Mathf.PerlinNoise(noiseSeed + Mathf.Cos(phi) * 1.3f, noiseSeed + Mathf.Sin(phi) * 1.3f);
                    float rr = prof[p].Item1 * 0.5f * (p == 0 ? 0.5f + wob * 0.6f : wob);
                    verts.Add(new Vector3(Mathf.Cos(phi) * rr, prof[p].Item2, Mathf.Sin(phi) * rr));
                    uv.Add(new Vector2(s / (float)N * 6f, prof[p].Item2 * 3f));
                }
            for (int p = 0; p < prof.Length - 1; p++)
                for (int s = 0; s < N; s++)
                {
                    int a = p * (N + 1) + s, b = a + 1, c = a + N + 1, d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            var mesh = new Mesh { name = "Mesa" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static Material Mat(Material lit, Color c, float smooth, Texture2D tex)
        {
            var m = new Material(lit);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static void Disc(Transform root, string name, float radius, float y, Material m, float tiles = 0f)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            d.name = name;
            Object.Destroy(d.GetComponent<Collider>());
            d.transform.SetParent(root, false);
            d.transform.localPosition = new Vector3(0f, y - 0.01f, 0f);
            d.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            var mr = d.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (tiles > 0f)
            {
                var pb = new MaterialPropertyBlock();
                pb.SetVector("_BaseMap_ST", new Vector4(tiles, tiles, 0, 0));
                mr.SetPropertyBlock(pb);
            }
        }

        /// <summary>Tower faces, one tile = four floors by four bays: lit offices at night, glass by day.</summary>
        static Texture2D WindowTexture(SkyKind sky)
        {
            const int S = 64;
            var px = new Color32[S * S];
            uint seed = 31337;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            Color frame = sky == SkyKind.Night ? new Color(0.03f, 0.035f, 0.05f) : sky == SkyKind.Dusk ? new Color(0.16f, 0.13f, 0.18f)
                        : sky == SkyKind.Overcast ? new Color(0.42f, 0.44f, 0.47f) : new Color(0.36f, 0.4f, 0.47f);
            for (int cy = 0; cy < 4; cy++)
                for (int cx = 0; cx < 4; cx++)
                {
                    float k = R();
                    Color win = sky == SkyKind.Night ? (k < 0.14f ? new Color(1f, 0.86f, 0.6f) * (0.6f + 0.3f * R()) : k < 0.28f ? new Color(0.75f, 0.85f, 1f) * (0.55f + 0.3f * R()) : new Color(0.04f, 0.05f, 0.08f))
                              : sky == SkyKind.Dusk ? (k < 0.35f ? new Color(1f, 0.8f, 0.5f) * 0.8f : new Color(0.45f, 0.3f, 0.35f))
                              : sky == SkyKind.Overcast ? new Color(0.58f, 0.62f, 0.66f) * (0.9f + 0.1f * k)
                              : new Color(0.52f, 0.64f, 0.78f) * (0.85f + 0.2f * k);
                    for (int y = 0; y < 16; y++)
                        for (int x = 0; x < 16; x++)
                        {
                            bool glass = x >= 2 && x < 14 && y >= 3 && y < 13;
                            px[(cy * 16 + y) * S + cx * 16 + x] = glass ? win : frame;
                        }
                }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        /// <summary>Asphalt with rows of white parking bays.</summary>
        static Texture2D ParkingTexture()
        {
            const int S = 128;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.1f, y * 0.1f);
                    bool line = (y % 64 < 40 && x % 10 == 0) || y % 64 == 40 || y % 64 == 0;
                    px[y * S + x] = line ? new Color(0.85f, 0.85f, 0.82f) : new Color(n, n, n);
                }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        /// <summary>Layered rock bands for the mesas.</summary>
        static Texture2D StrataTexture()
        {
            const int S = 64;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float band = 0.82f + 0.18f * Mathf.Sin(y * 0.6f + Mathf.PerlinNoise(x * 0.1f, y * 0.05f) * 3f);
                    px[y * S + x] = new Color(band, band * 0.97f, band * 0.94f);
                }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        static Look LookFor(SkyKind sky)
        {
            switch (sky)
            {
                case SkyKind.Night:
                    return new Look
                    {
                        Zenith = new Color(0.01f, 0.015f, 0.04f), Horizon = new Color(0.05f, 0.07f, 0.13f), Ground = new Color(0.02f, 0.025f, 0.035f),
                        Sun = new Color(0.94f, 0.97f, 1f), SunPitch = 62f, SunYaw = -30f, SunI = 1.45f, Shadow = 0.7f,
                        AmbSky = new Color(0.34f, 0.38f, 0.5f), AmbEq = new Color(0.26f, 0.28f, 0.33f), AmbGround = new Color(0.08f, 0.1f, 0.08f),
                    };
                case SkyKind.Dusk:
                    return new Look
                    {
                        Zenith = new Color(0.12f, 0.12f, 0.3f), Horizon = new Color(0.98f, 0.55f, 0.3f), Ground = new Color(0.1f, 0.08f, 0.1f),
                        // Dec 21: the low sun left the field in the stands' shadow and the whole venue dark; a little
                        // higher and brighter, with more sky fill, so it still reads as golden hour but you can see the game
                        Sun = new Color(1f, 0.76f, 0.54f), SunPitch = 33f, SunYaw = -60f, SunI = 1.55f, Shadow = 0.65f,
                        AmbSky = new Color(0.6f, 0.56f, 0.68f), AmbEq = new Color(0.56f, 0.44f, 0.4f), AmbGround = new Color(0.15f, 0.14f, 0.12f),
                    };
                case SkyKind.Overcast:
                    return new Look
                    {
                        Zenith = new Color(0.5f, 0.53f, 0.58f), Horizon = new Color(0.72f, 0.74f, 0.76f), Ground = new Color(0.3f, 0.31f, 0.32f),
                        Sun = new Color(0.94f, 0.95f, 0.98f), SunPitch = 60f, SunYaw = -30f, SunI = 1.2f, Shadow = 0.45f,   // Dec 21: a bit more sun through the clouds
                        AmbSky = new Color(0.62f, 0.64f, 0.68f), AmbEq = new Color(0.45f, 0.46f, 0.48f), AmbGround = new Color(0.14f, 0.16f, 0.13f),
                    };
                default:
                    return new Look
                    {
                        Zenith = new Color(0.18f, 0.38f, 0.75f), Horizon = new Color(0.68f, 0.8f, 0.92f), Ground = new Color(0.36f, 0.34f, 0.3f),
                        Sun = new Color(1f, 0.95f, 0.85f), SunPitch = 50f, SunYaw = -35f, SunI = 1.6f, Shadow = 0.85f,
                        AmbSky = new Color(0.55f, 0.62f, 0.75f), AmbEq = new Color(0.38f, 0.4f, 0.42f), AmbGround = new Color(0.14f, 0.17f, 0.12f),
                    };
            }
        }

        // ------------------------------------------------------------------ sky panorama

        const float ElevMin = -12f, ElevMax = 90f;   // degrees covered by the texture's v

        static void Sky(Transform parent, VenueStyle v, Look look, Material glow, Weather weather)
        {
            const int Seg = 64, Rings = 24;
            var verts = new Vector3[(Seg + 1) * (Rings + 1)];
            var uv = new Vector2[verts.Length];
            for (int r = 0; r <= Rings; r++)
            {
                float vv = r / (float)Rings;
                float e = Mathf.Lerp(ElevMin, ElevMax, vv) * Mathf.Deg2Rad;
                for (int s = 0; s <= Seg; s++)
                {
                    float u = s / (float)Seg, phi = u * Mathf.PI * 2f;
                    verts[r * (Seg + 1) + s] = new Vector3(Mathf.Cos(e) * Mathf.Sin(phi), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(phi)) * SkyRadius;
                    uv[r * (Seg + 1) + s] = new Vector2(u, vv);
                }
            }
            var tris = new int[Seg * Rings * 6];
            int k = 0;
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Seg; s++)
                {
                    int i0 = r * (Seg + 1) + s, i1 = i0 + 1, i2 = i0 + Seg + 1, i3 = i2 + 1;
                    tris[k++] = i0; tris[k++] = i2; tris[k++] = i1;
                    tris[k++] = i1; tris[k++] = i2; tris[k++] = i3;
                }
            var mesh = new Mesh { name = "SkyDome", vertices = verts, uv = uv, triangles = tris };
            mesh.RecalculateBounds();
            var go = new GameObject("Sky");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, 50f * Y);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var m = new Material(glow);
            var tex = Panorama(v, look, weather);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>The sky texture: u runs around the stadium (u = 0 behind the far end zone), v from below the
        /// horizon to straight up. Backdrop silhouettes are painted in at the horizon.</summary>
        static Texture2D Panorama(VenueStyle v, Look look, Weather weather)
        {
            const int W = 2048, H = 512;
            var px = new Color32[W * H];
            float horizonV = (0f - ElevMin) / (ElevMax - ElevMin);
            bool night = v.Sky == SkyKind.Night, dusk = v.Sky == SkyKind.Dusk;
            uint seed = 99991;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }

            // skyline and hill profiles: height in degrees of elevation for each column
            var land = new float[W];
            var kind = new byte[W];     // 0 none, 1 building, 2 hill/mesa
            var winSeed = new uint[W];
            if (v.Backdrop == Backdrop.Skyline || v.Backdrop == Backdrop.Water)
            {
                // downtown cluster centered behind the far end (u = 0), thinning out around the sides
                int x = 0;
                while (x < W)
                {
                    int w = 10 + (int)(R() * 26);
                    float u = x / (float)W, du = Mathf.Min(u, 1f - u);       // distance from the far end
                    float dense = Mathf.Clamp01(1f - du * (v.Backdrop == Backdrop.Water ? 3.2f : 2.2f));
                    float h = R() < dense ? (1.2f + R() * R() * 9f) * (0.4f + dense) : 0.4f + R() * 0.6f;
                    uint ws = (uint)(R() * 1e6f);
                    for (int i = 0; i < w && x + i < W; i++) { land[x + i] = h; kind[x + i] = 1; winSeed[x + i] = ws; }
                    x += w + (R() < 0.3f ? (int)(R() * 6) : 0);
                }
            }
            else if (v.Backdrop == Backdrop.Mesas || v.Backdrop == Backdrop.Hills)
            {
                bool mesa = v.Backdrop == Backdrop.Mesas;
                float ph1 = R() * 6.28f, ph2 = R() * 6.28f;
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W * Mathf.PI * 2f;
                    float h = 2.2f + 1.4f * Mathf.Sin(u * 3f + ph1) + 0.8f * Mathf.Sin(u * 7f + ph2) + 0.3f * Mathf.Sin(u * 23f);
                    if (mesa) h = h > 2.6f ? 2.6f + (h - 2.6f) * 0.08f + 1.8f : h * 0.6f;   // flat tops, steep sides
                    land[x] = Mathf.Max(0.2f, h); kind[x] = 2;
                }
            }

            Color landCol = v.Backdrop == Backdrop.Mesas ? new Color(0.66f, 0.33f, 0.2f)
                          : v.Backdrop == Backdrop.Hills ? new Color(0.14f, 0.2f, 0.14f)
                          : new Color(0.28f, 0.32f, 0.38f);
            if (night) landCol = Color.Lerp(landCol, look.Zenith, 0.85f);
            else if (dusk) landCol = Color.Lerp(landCol, new Color(0.18f, 0.12f, 0.2f), 0.6f);
            else if (v.Sky == SkyKind.Overcast) landCol = Color.Lerp(landCol, look.Horizon, 0.45f);
            Color water = night ? new Color(0.03f, 0.05f, 0.09f) : dusk ? new Color(0.5f, 0.32f, 0.3f) : new Color(0.16f, 0.3f, 0.42f);

            for (int y = 0; y < H; y++)
            {
                float vv = (y + 0.5f) / H, elev = Mathf.Lerp(ElevMin, ElevMax, vv);
                for (int x = 0; x < W; x++)
                {
                    Color c;
                    if (elev < 0f)
                    {
                        c = v.Backdrop == Backdrop.Water ? Color.Lerp(water, water * 0.6f, -elev / 12f) : look.Ground;
                        // city lights reflected on the water at night
                        if (v.Backdrop == Backdrop.Water && night && kind[x] == 1 && land[x] > 2f && ((x * 7 + y * 13) % 11) < 2) c = Color.Lerp(c, new Color(0.9f, 0.75f, 0.45f), 0.35f);
                    }
                    else
                    {
                        float t = Mathf.Pow(Mathf.Clamp01(elev / 50f), 0.6f);
                        c = Color.Lerp(look.Horizon, look.Zenith, t);
                        // clouds: soft streaks by day, faint by night
                        float cl = Mathf.PerlinNoise(x * 0.006f, y * 0.03f) * Mathf.PerlinNoise(x * 0.017f + 3f, y * 0.05f);
                        float cloudAmt = v.Sky == SkyKind.Overcast ? (weather.Falling ? 0.3f : 0.55f) : night ? (weather.Falling ? 0.3f : 0.08f) : 0.35f;
                        Color cloudCol = night ? new Color(0.12f, 0.13f, 0.18f) : dusk ? new Color(1f, 0.7f, 0.55f) : new Color(0.97f, 0.97f, 0.98f);
                        c = Color.Lerp(c, cloudCol, Mathf.Clamp01((cl - 0.25f) * 3f) * cloudAmt * Mathf.Clamp01(elev / 4f));
                        if (night && !weather.Falling && R() < 0.0009f && elev > 15f) c = new Color(0.8f, 0.82f, 0.9f);   // a few stars
                        // the stadium's own light hanging in the night air: a warm haze low over the rim
                        if (night) c += (weather.Falling ? new Color(0.17f, 0.16f, 0.15f) : new Color(0.11f, 0.09f, 0.06f)) * Mathf.Pow(Mathf.Clamp01(1f - elev / 22f), 2f);
                        // the backdrop
                        if (kind[x] != 0 && elev < land[x])
                        {
                            c = weather.Falling ? Color.Lerp(landCol, look.Horizon, 0.35f + 0.3f * weather.Amount) : landCol;   // half lost in the murk
                            if (kind[x] == 1)
                            {
                                // building faces: lit windows at night and dusk, glints by day
                                int wy = (int)(elev * 9f), wx = x;
                                uint h = (uint)(wx / 3) * 2654435761u ^ (uint)wy * 40503u ^ winSeed[x];
                                bool window = (wx % 3) != 0 && (wy % 2) == 0;
                                if (window && (night || dusk) && (h >> 28) < 6) c = new Color(1f, 0.85f, 0.55f) * (dusk ? 0.75f : 0.9f);
                                else if (window && !night && !dusk) c = Color.Lerp(c, look.Horizon, 0.18f);
                            }
                            else if (v.Backdrop == Backdrop.Mesas)
                                c *= 0.85f + 0.3f * Mathf.PerlinNoise(x * 0.05f, elev * 0.8f);   // rock strata
                        }
                    }
                    px[y * W + x] = c;
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.Apply(true, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }
    }
}
