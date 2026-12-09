using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Pro stadium blockout around the field: padded wall, a raked two-deck seating bowl packed with a
    /// generated crowd (mostly home colors), a lit LED ribbon between decks, a roof rim and four light banks.
    /// Gives the venue its scale and atmosphere until the modeled stadiums arrive.
    /// </summary>
    public static class StadiumBuilder
    {
        const float Y = PlayerView.YardsToMeters;

        public static void Build(Transform parent, Material template, Material wall, Material glow, Color home, Color away)
        {
            var root = new GameObject("Stadium").transform;
            root.SetParent(parent, false);
            float hw = (float)Field.HalfWidth;
            float sideX = hw + 12f, endZ0 = -22f, endZ1 = 122f;
            var crowd = new Material(template);
            var tex = CrowdTexture(home, away);
            if (crowd.HasProperty("_BaseMap")) crowd.SetTexture("_BaseMap", tex);
            if (crowd.HasProperty("_BaseColor")) crowd.SetColor("_BaseColor", Color.white);
            if (crowd.HasProperty("_Smoothness")) crowd.SetFloat("_Smoothness", 0f);
            var ribbon = new Material(glow);
            if (ribbon.HasProperty("_BaseColor")) ribbon.SetColor("_BaseColor", Color.Lerp(home, Color.white, 0.25f));

            // four sides: center (x,z), outward direction, half-length of the side
            var sides = new[]
            {
                (c: new Vector3(sideX, 0, 50), d: Vector3.right, half: (endZ1 - endZ0) * 0.5f + 30f),
                (c: new Vector3(-sideX, 0, 50), d: Vector3.left, half: (endZ1 - endZ0) * 0.5f + 30f),
                (c: new Vector3(0, 0, endZ1), d: Vector3.forward, half: sideX + 30f),
                (c: new Vector3(0, 0, endZ0), d: Vector3.back, half: sideX + 30f),
            };
            foreach (var s in sides)
            {
                Vector3 lat = Vector3.Cross(Vector3.up, s.d);
                // wall
                Box(root, "Wall", s.c + Vector3.up * 0.75f, lat * s.half * 2f + s.d * 0.6f + Vector3.up * 1.5f, wall);
                // lower deck, ribbon, upper deck, roof rim
                Slope(root, "LowerDeck", s.c, s.d, lat, s.half, 0.5f, 1.6f, 24f, 15f, crowd);
                Slope(root, "Ribbon", s.c, s.d, lat, s.half, 22f, 15.2f, 22.4f, 18.6f, ribbon);
                Slope(root, "UpperDeck", s.c, s.d, lat, s.half + 12f, 21f, 19f, 44f, 38f, crowd);
                Slope(root, "Rim", s.c, s.d, lat, s.half + 14f, 44f, 38f, 44.5f, 44f, wall);
                Slope(root, "Canopy", s.c, s.d, lat, s.half + 16f, 47f, 45f, 36f, 47f, wall);
            }
            // light banks on the canopy corners
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in new[] { 5f, 95f })
                    Box(root, "LightBank", new Vector3(sx * (sideX + 34f), 49f, z), new Vector3(1f, 4f, 22f), glow);
        }

        /// <summary>A raked strip: inner edge at (off0, h0) from the side's center line, outer edge at (off1, h1).</summary>
        static void Slope(Transform root, string name, Vector3 c, Vector3 d, Vector3 lat, float half, float off0, float h0, float off1, float h1, Material m)
        {
            Vector3 a = c + d * off0 + Vector3.up * h0, b = c + d * off1 + Vector3.up * h1;
            Vector3 e = b - a;
            float len = e.magnitude;
            Vector3 n = (Vector3.up * (off1 - off0) - d * (h1 - h0)).normalized; // faces the field
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(root, false);
            q.transform.localPosition = (a + b) * 0.5f * Y;
            q.transform.localRotation = Quaternion.LookRotation(-n, e.normalized);
            q.transform.localScale = new Vector3(half * 2f * Y, len * Y, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null)
            {
                // per-strip tiling: about 50 seats by 40 rows per tile
                var inst = new MaterialPropertyBlock();
                r.GetPropertyBlock(inst);
                inst.SetVector("_BaseMap_ST", new Vector4(half * 2f / 50f, len / 40f, 0, 0));
                r.SetPropertyBlock(inst);
            }
        }

        static void Box(Transform parent, string name, Vector3 posYd, Vector3 sizeYd, Material m)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = name;
            Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localPosition = posYd * Y;
            c.transform.localScale = new Vector3(Mathf.Abs(sizeYd.x), Mathf.Abs(sizeYd.y), Mathf.Abs(sizeYd.z)) * Y;
            var r = c.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Rows of seats with fans: shirts mostly in home colors, some away, some random; a few empty seats.</summary>
        static Texture2D CrowdTexture(Color home, Color away)
        {
            const int S = 512, cw = 8, rh = 8;
            var px = new Color32[S * S];
            uint seed = 12345;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            Color seat = new Color(0.16f, 0.17f, 0.2f), step = new Color(0.1f, 0.1f, 0.12f);
            for (int i = 0; i < px.Length; i++) px[i] = ((i / S) % rh) < 2 ? step : seat;
            for (int row = 0; row < S / rh; row++)
                for (int col = 0; col < S / cw; col++)
                {
                    if (R() < 0.08f) continue; // empty seat
                    float k = R();
                    Color shirt = k < 0.6f ? home : k < 0.75f ? away : k < 0.85f ? Color.white : new Color(R(), R(), R());
                    shirt *= 0.75f + R() * 0.35f;
                    Color skin = Color.Lerp(new Color(0.35f, 0.22f, 0.15f), new Color(0.95f, 0.78f, 0.65f), R());
                    int x0 = col * cw + (int)(R() * 2), y0 = row * rh + 2;
                    for (int y = 0; y < 4; y++) for (int x = 1; x < cw - 1; x++) Set(px, S, x0 + x, y0 + y, shirt);
                    for (int y = 4; y < 6; y++) for (int x = 2; x < cw - 2; x++) Set(px, S, x0 + x, y0 + y, skin);
                }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.Apply(true, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 4;
            return tex;
        }

        static void Set(Color32[] px, int s, int x, int y, Color c) { if (x >= 0 && x < s && y >= 0 && y < s) px[y * s + x] = c; }
    }
}
