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

        public static void Apply(Transform parent, VenueStyle v, Camera cam, Material glow)
        {
            bool roofed = v.Roof == RoofKind.Dome || v.Roof == RoofKind.Translucent;
            var look = LookFor(v.Sky);
            if (v.Roof == RoofKind.Dome)
            {
                // indoors: even, slightly cool light from the roof rigs, straight down
                look.Sun = new Color(1f, 0.98f, 0.95f); look.SunPitch = 78f; look.SunYaw = -20f; look.SunI = 1.35f; look.Shadow = 0.55f;
                look.AmbSky = new Color(0.5f, 0.52f, 0.58f); look.AmbEq = new Color(0.36f, 0.37f, 0.4f); look.AmbGround = new Color(0.12f, 0.15f, 0.12f);
            }
            else if (v.Roof == RoofKind.Translucent)
            {
                // daylight through the roof panels: soft, bright, weak shadows
                look.Sun = new Color(1f, 0.97f, 0.92f); look.SunPitch = 70f; look.SunI = 1.3f; look.Shadow = 0.4f;
                look.AmbSky = new Color(0.66f, 0.68f, 0.72f); look.AmbEq = new Color(0.46f, 0.47f, 0.5f);
            }

            Light key = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { key = l; break; }
            if (key != null)
            {
                key.color = look.Sun;
                key.intensity = look.SunI;
                key.shadowStrength = look.Shadow;
                key.transform.rotation = Quaternion.Euler(look.SunPitch, look.SunYaw, 0f);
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
            if (!roofed) Sky(parent, v, look, glow);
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
                        Sun = new Color(1f, 0.72f, 0.48f), SunPitch = 24f, SunYaw = -60f, SunI = 1.2f, Shadow = 0.75f,
                        AmbSky = new Color(0.45f, 0.42f, 0.55f), AmbEq = new Color(0.42f, 0.32f, 0.3f), AmbGround = new Color(0.1f, 0.1f, 0.09f),
                    };
                case SkyKind.Overcast:
                    return new Look
                    {
                        Zenith = new Color(0.5f, 0.53f, 0.58f), Horizon = new Color(0.72f, 0.74f, 0.76f), Ground = new Color(0.3f, 0.31f, 0.32f),
                        Sun = new Color(0.92f, 0.94f, 0.98f), SunPitch = 60f, SunYaw = -30f, SunI = 1.05f, Shadow = 0.3f,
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

        static void Sky(Transform parent, VenueStyle v, Look look, Material glow)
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
            var tex = Panorama(v, look);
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
        static Texture2D Panorama(VenueStyle v, Look look)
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
                        float cloudAmt = v.Sky == SkyKind.Overcast ? 0.55f : night ? 0.08f : 0.35f;
                        Color cloudCol = night ? new Color(0.12f, 0.13f, 0.18f) : dusk ? new Color(1f, 0.7f, 0.55f) : new Color(0.97f, 0.97f, 0.98f);
                        c = Color.Lerp(c, cloudCol, Mathf.Clamp01((cl - 0.25f) * 3f) * cloudAmt * Mathf.Clamp01(elev / 4f));
                        if (night && R() < 0.0009f && elev > 15f) c = new Color(0.8f, 0.82f, 0.9f);   // a few stars
                        // the backdrop
                        if (kind[x] != 0 && elev < land[x])
                        {
                            c = landCol;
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
