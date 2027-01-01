using FootballGame.Game.Art;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>What the rest of the match needs to know about the bowl it is played in.</summary>
    public struct StadiumInfo
    {
        public float Top;        // yards: height of the rim of the highest deck
        public float RoofTop;    // yards: highest point of the roof (Top when there is none)
        public float HaloY;      // yards: where a center-hung board hangs
        public float Outer;      // yards from the sideline wall to the back of the stands
    }

    /// <summary>
    /// Builds a team's home venue around the field from its <see cref="VenueStyle"/>: a padded wall, a raked
    /// two- or three-deck seating bowl packed with a generated crowd (mostly home colors), a suite level with lit
    /// windows, LED ribbons between decks, and the roof that sets the venue apart: open with light banks, a shade
    /// canopy, a retractable roof with its trusses, or a full dome (dark, or translucent and full of daylight).
    /// A horseshoe leaves one end low and open to the view beyond. Primitives and one generated mesh, cheap on a phone.
    /// </summary>
    public static class StadiumBuilder
    {
        const float Y = PlayerView.YardsToMeters;
        const float EndZ0 = -22f, EndZ1 = 122f;

        /// <summary>One raked tier: inner edge at (off0, h0) from the wall, outer edge at (off1, h1).</summary>
        struct Tier { public string Name; public float Off0, H0, Off1, H1, Ext; public int Mat; }
        const int Crowd = 0, Suites = 1, Ribbon = 2, Concrete = 3;

        public static float SideX => (float)Field.HalfWidth + 12f;

        public static StadiumInfo Build(Transform parent, Material template, Material wall, Material glow, VenueStyle v, Color home, Color away)
        {
            var root = new GameObject("Stadium").transform;
            root.SetParent(parent, false);
            float sideX = SideX;
            bool three = v.Decks >= 3;
            bool lit = v.Sky == SkyKind.Night || v.Sky == SkyKind.Dusk || v.Roof == RoofKind.Dome;

            var mats = new Material[4];
            bool one = v.Decks <= 1;
            Material CrowdMat(CrowdKind k)
            {
                var cm = new Material(template);
                // a touch over white: fans are lit by the stadium lights from the front, not by the key light's angle
                Tex(cm, CrowdTexture(home, away, Hex(v.Seats), k), new Color(1.18f, 1.18f, 1.18f));
                if (cm.HasProperty("_Smoothness")) cm.SetFloat("_Smoothness", 0f);
                return cm;
            }
            mats[Crowd] = CrowdMat(one ? CrowdKind.Single : CrowdKind.Lower);
            var upperCrowd = one ? mats[Crowd] : CrowdMat(CrowdKind.Upper);
            Material bankCrowd = null;
            mats[Suites] = new Material(glow);
            Tex(mats[Suites], SuiteTexture(lit), Color.white);
            mats[Ribbon] = new Material(glow);
            Tex(mats[Ribbon], null, Color.Lerp(home, Color.white, 0.25f));
            mats[Concrete] = new Material(template);
            Tex(mats[Concrete], PanelTexture(), Hex(v.Concrete));
            var facade = new Material(lit ? glow : template);
            Tex(facade, FacadeTexture(lit, Hex(v.Concrete), home), Color.white);
            Material crown = null;
            if (lit) { crown = new Material(glow); Tex(crown, null, Color.Lerp(home, Color.white, 0.2f) * 1.8f); }
            if (facade.HasProperty("_Smoothness")) facade.SetFloat("_Smoothness", 0.25f);
            if (mats[Concrete].HasProperty("_Smoothness")) mats[Concrete].SetFloat("_Smoothness", 0.15f);
            var pad = new Material(wall);
            Tex(pad, null, Color.Lerp(home, Color.black, 0.55f));

            Tier[] tiers = one
                ? new[]
                {
                    // a small ground (career mode's lower leagues): one raked deck and a concrete rim, no suites
                    new Tier { Name = "LowerDeck", Off0 = 0.5f, H0 = 1.6f, Off1 = 17f, H1 = 9.5f, Mat = Crowd },
                    new Tier { Name = "Rim", Off0 = 17f, H0 = 9.2f, Off1 = 17.5f, H1 = 11f, Ext = 1f, Mat = Concrete },
                }
                : three
                ? new[]
                {
                    new Tier { Name = "LowerDeck", Off0 = 0.5f, H0 = 1.6f, Off1 = 20f, H1 = 12.5f, Mat = Crowd },
                    new Tier { Name = "Suites", Off0 = 20f, H0 = 12.4f, Off1 = 20.6f, H1 = 18f, Ext = 4f, Mat = Suites },
                    new Tier { Name = "Ribbon", Off0 = 20.2f, H0 = 18f, Off1 = 20.6f, H1 = 20f, Ext = 4f, Mat = Ribbon },
                    new Tier { Name = "MiddleDeck", Off0 = 20f, H0 = 20f, Off1 = 30f, H1 = 27f, Ext = 6f, Mat = Crowd },
                    new Tier { Name = "Ribbon2", Off0 = 29.8f, H0 = 27f, Off1 = 30.2f, H1 = 29f, Ext = 6f, Mat = Ribbon },
                    new Tier { Name = "UpperDeck", Off0 = 29f, H0 = 29f, Off1 = 54f, H1 = 52f, Ext = 14f, Mat = Crowd },
                    new Tier { Name = "Rim", Off0 = 54f, H0 = 51.5f, Off1 = 54.5f, H1 = 55f, Ext = 16f, Mat = Concrete },
                }
                : new[]
                {
                    new Tier { Name = "LowerDeck", Off0 = 0.5f, H0 = 1.6f, Off1 = 22f, H1 = 14f, Mat = Crowd },
                    new Tier { Name = "Suites", Off0 = 22f, H0 = 13.9f, Off1 = 22.6f, H1 = 20f, Ext = 4f, Mat = Suites },
                    new Tier { Name = "Ribbon", Off0 = 22.2f, H0 = 20f, Off1 = 22.6f, H1 = 22f, Ext = 4f, Mat = Ribbon },
                    new Tier { Name = "UpperDeck", Off0 = 22f, H0 = 22f, Off1 = 46f, H1 = 42f, Ext = 12f, Mat = Crowd },
                    new Tier { Name = "Rim", Off0 = 46f, H0 = 41.5f, Off1 = 46.5f, H1 = 45f, Ext = 14f, Mat = Concrete },
                };
            float top = one ? 11f : three ? 55f : 45f, outer = one ? 17.5f : three ? 54.5f : 46.5f;
            var info = new StadiumInfo { Top = top, RoofTop = top, HaloY = top - 8f, Outer = outer };
            bool horseshoe = v.Bowl == BowlKind.Horseshoe;

            // four sides: center, outward direction, half-length
            // the stands run on into the corners and cross there; one deck is only this deep, so any longer would stick out past the outer wall
            float corner = one ? outer : 30f;
            float sideHalf = (EndZ1 - EndZ0) * 0.5f + corner, endHalf = sideX + corner;
            var sides = new[]
            {
                (c: new Vector3(sideX, 0, 50), d: Vector3.right, half: sideHalf, open: false),
                (c: new Vector3(-sideX, 0, 50), d: Vector3.left, half: sideHalf, open: false),
                (c: new Vector3(0, 0, EndZ1), d: Vector3.forward, half: endHalf, open: horseshoe),
                (c: new Vector3(0, 0, EndZ0), d: Vector3.back, half: endHalf, open: false),
            };
            // a shade canopy puts the stands under it in shadow
            Material Shaded(Material m)
            {
                var sm = new Material(m);
                if (sm.HasProperty("_BaseColor")) sm.SetColor("_BaseColor", sm.GetColor("_BaseColor") * new Color(0.58f, 0.6f, 0.68f));
                return sm;
            }
            Material shadedLower = null, shadedUpper = null;
            if (v.ShadeCanopy) { shadedLower = Shaded(mats[Crowd]); shadedUpper = Shaded(upperCrowd); }
            for (int si = 0; si < sides.Length; si++)
            {
                var s = sides[si];
                Vector3 lat = Vector3.Cross(Vector3.up, s.d);
                Box(root, "Wall", s.c + Vector3.up * 0.75f, lat * s.half * 2f + s.d * 0.6f + Vector3.up * 1.5f, pad);
                if (s.open)
                {
                    // the open end of a horseshoe: a low bank of seats, a plaza and the big board on legs
                    if (bankCrowd == null) bankCrowd = CrowdMat(CrowdKind.Single);
                    Slope(root, "EndBank", s.c, s.d, lat, s.half - 8f, 0.5f, 1.6f, 14f, 8f, bankCrowd, false, true);
                    Slope(root, "EndBankRail", s.c, s.d, lat, s.half - 8f, 14f, 7.9f, 14.3f, 9.2f, mats[Concrete]);
                    Box(root, "Plaza", s.c + s.d * 30f + Vector3.up * 0.3f, lat * (s.half * 2f) + s.d * 32f + Vector3.up * 0.6f, mats[Concrete]);
                    continue;
                }
                foreach (var t in tiers)
                {
                    Vector3 c = s.c;
                    float half = s.half + t.Ext;
                    if (horseshoe && s.d.x != 0f)
                    {
                        // sidelines of a horseshoe stop at the open end instead of running past it
                        float zMin = 50f - half, zMax = EndZ1 + 6f + t.Ext * 0.2f;
                        c.z = (zMin + zMax) * 0.5f; half = (zMax - zMin) * 0.5f;
                    }
                    var tm = mats[t.Mat];
                    bool crowd = t.Mat == Crowd;
                    if (crowd && t.Name == "UpperDeck") tm = upperCrowd;
                    if (crowd && si == 0 && v.ShadeCanopy) tm = t.Name == "UpperDeck" ? shadedUpper : shadedLower;
                    Slope(root, t.Name, c, s.d, lat, half, t.Off0, t.H0, t.Off1, t.H1, tm, false, crowd);
                }
                // the outside of the stadium: a facade from the ground to the rim behind the top row
                {
                    Vector3 fc = s.c + s.d * (outer + 0.4f);
                    float len = s.d.x != 0f ? (EndZ1 - EndZ0) + outer * 2f + 2f : (sideX + outer + 1f) * 2f;
                    if (horseshoe && s.d.x != 0f)
                    {
                        float zMin = EndZ0 - outer - 1f, zMax = EndZ1 + 6f;
                        fc.z = (zMin + zMax) * 0.5f; len = zMax - zMin;
                    }
                    fc.y = top * 0.5f;
                    var size = s.d.x != 0f ? new Vector3(0.8f, top, len) : new Vector3(len, top, 0.8f);
                    Box(root, "Facade", fc, size, facade, new Vector2(len / 14f, 1f));
                    // an LED crown along the top of the outside, in the home color, at night
                    if (crown != null)
                    {
                        var cc = fc + s.d * 0.45f; cc.y = top - 1.6f;
                        var csz = s.d.x != 0f ? new Vector3(0.1f, 0.9f, len) : new Vector3(len, 0.9f, 0.1f);
                        Box(root, "Crown", cc, csz, crown);
                    }
                }
                if (horseshoe && s.d.x != 0f)
                {
                    // the stand's open end: the same facade, with the concourse levels showing
                    float zEnd = EndZ1 + 6f;
                    StandEnd(root, s.c.x, s.d.x, zEnd + 0.4f, tiers, outer, top, facade);
                }
            }

            switch (v.Roof)
            {
                case RoofKind.Open:
                    if (v.ShadeCanopy)
                    {
                        // cantilevered shade roof over the +x sideline, from the rim out over the lower deck
                        var s = sides[0];
                        Vector3 lat = Vector3.Cross(Vector3.up, s.d);
                        Slope(root, "ShadeRoof", s.c, s.d, lat, s.half + 10f, outer + 2f, top + 2f, 6f, top + 6f, mats[Concrete], true);
                        for (int k = -3; k <= 3; k++)
                            Box(root, "ShadeMast", s.c + s.d * (outer + 2f) + Vector3.forward * (k * 26f) + Vector3.up * (top + 9f), new Vector3(1.2f, 18f, 1.2f), mats[Concrete]);
                        info.RoofTop = top + 18f;
                    }
                    LightBanks(root, sideX, outer, top, lit, glow, mats[Concrete], horseshoe);
                    break;
                case RoofKind.Retractable:
                    Retractable(root, sideX, outer, top, lit, glow, mats[Concrete], ref info);
                    break;
                default:
                    Dome(root, sideX, outer, top, v.Roof == RoofKind.Translucent, glow, v, ref info);
                    break;
            }
            return info;
        }

        /// <summary>
        /// Where the venue's roofing throws shade on the field in a day game (0 lit .. 1 in shadow), for the field
        /// painter; null when nothing does. Only a shade canopy reaches the field: the rim of an open bowl's stands
        /// is too far back for the afternoon sun to carry its shadow past the sideline.
        /// </summary>
        public static System.Func<float, float, float> FieldShade(VenueStyle v)
        {
            float? at = FieldShadeEdge(v);
            if (at == null) return null;
            float edge = at.Value;
            return (x, z) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - edge) / 4f + 0.5f));
        }

        /// <summary>Yards across from midfield where that shade begins (it covers everything to the +x side); null for none.</summary>
        public static float? FieldShadeEdge(VenueStyle v)
        {
            if (v == null || !v.ShadeCanopy || v.Roof != RoofKind.Open || v.Sky != SkyKind.Day) return null;
            VenueAtmosphere.SunAngles(v, out float pitch, out float yaw);
            float top = v.Decks <= 1 ? 11f : v.Decks >= 3 ? 55f : 45f;
            float sinYaw = Mathf.Sin(yaw * Mathf.Deg2Rad), cot = 1f / Mathf.Tan(pitch * Mathf.Deg2Rad);
            if (sinYaw >= -0.05f) return null;                     // the sun is behind the canopy's own side
            return SideX + 6f + (top + 6f) * cot * sinYaw;   // where the canopy's inner edge lands on the ground
        }

        // ------------------------------------------------------------------ roofs

        /// <summary>Banks of lights on the rim over both sidelines (and the ends of a bowl); lit at night, gray steel by day.</summary>
        static void LightBanks(Transform root, float sideX, float outer, float top, bool lit, Material glow, Material steel, bool horseshoe)
        {
            var face = LampMaterial(glow, lit);
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < 4; k++)
                {
                    float z = 2f + k * 32f;
                    var bank = new GameObject("LightBank").transform;
                    bank.SetParent(root, false);
                    bank.localPosition = new Vector3(sx * (sideX + outer - 2f), top + 5f, z) * Y;
                    bank.localRotation = Quaternion.Euler(0f, 0f, sx * 28f);   // tilted down toward the field
                    Box(bank, "Frame", Vector3.zero, new Vector3(1.2f, 6f, 24f), steel);
                    Box(bank, "Lamps", new Vector3(-sx * 0.65f, 0f, 0f), new Vector3(0.15f, 5f, 22.5f), face, new Vector2(12f, 3f));
                    Box(root, "Mast", new Vector3(sx * (sideX + outer - 1f), top + 1f, z), new Vector3(0.8f, 4f, 0.8f), steel);
                }
            if (!horseshoe)
                foreach (float z in new[] { EndZ0 - 40f, EndZ1 + 40f })
                {
                    float sz = z < 50f ? -1f : 1f;
                    var bank = new GameObject("LightBankEnd").transform;
                    bank.SetParent(root, false);
                    bank.localPosition = new Vector3(0f, top + 5f, z) * Y;
                    bank.localRotation = Quaternion.Euler(-sz * 28f, 0f, 0f);
                    Box(bank, "Frame", Vector3.zero, new Vector3(30f, 6f, 1.2f), steel);
                    Box(bank, "Lamps", new Vector3(0f, 0f, -sz * 0.65f), new Vector3(28f, 5f, 0.15f), face, new Vector2(14f, 3f));
                }
        }

        /// <summary>A face of stadium lamps: rows of round fixtures in a dark frame. At night the lamps are pushed
        /// past white so the post-processing bloom gives them a halo; by day they are pale glass.</summary>
        static Material LampMaterial(Material glow, bool lit)
        {
            var m = new Material(glow);
            Tex(m, LampTexture(lit), lit ? new Color(2.6f, 2.55f, 2.4f) : new Color(0.75f, 0.77f, 0.8f));
            return m;
        }

        static Texture2D LampTexture(bool lit)
        {
            const int S = 32;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x - S * 0.5f + 0.5f, dy = y - S * 0.5f + 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy) / (S * 0.5f);
                    Color c = new Color(0.1f, 0.1f, 0.11f);                       // housing
                    if (r < 0.82f) c = lit ? Color.Lerp(Color.white, new Color(0.85f, 0.85f, 0.8f), r) : Color.Lerp(new Color(0.78f, 0.82f, 0.86f), new Color(0.5f, 0.54f, 0.58f), r);
                    else if (r < 0.92f) c = new Color(0.35f, 0.36f, 0.38f);       // rim
                    px[y * S + x] = c;
                }
            return Finish(px, S, S, TextureWrapMode.Repeat);
        }

        /// <summary>Fixed roof over the stands on all four sides, two huge trusses across the field carrying the
        /// rolling panels (parked open over the end zones), and a ring of lights along the opening.</summary>
        static void Retractable(Transform root, float sideX, float outer, float top, bool lit, Material glow, Material steel, ref StadiumInfo info)
        {
            float y = top + 6f, inner = 4f;
            float zA = EndZ0 - inner, zB = EndZ1 + inner;   // the opening runs from end stand to end stand
            float xIn = sideX + inner, xOut = sideX + outer + 4f;
            float zOut0 = EndZ0 - outer - 4f, zOut1 = EndZ1 + outer + 4f;
            // fixed roof ring: two sides and two ends
            foreach (float sx in new[] { -1f, 1f })
                Box(root, "RoofSide", new Vector3(sx * (xIn + xOut) * 0.5f, y, 50f), new Vector3(xOut - xIn, 1.4f, zOut1 - zOut0), steel);
            Box(root, "RoofEndN", new Vector3(0f, y, (zOut0 + zA) * 0.5f), new Vector3(xIn * 2f, 1.4f, zA - zOut0), steel);
            Box(root, "RoofEndS", new Vector3(0f, y, (zB + zOut1) * 0.5f), new Vector3(xIn * 2f, 1.4f, zOut1 - zB), steel);
            // ribs across the fixed roof so it reads as structure, not one slab
            for (float z = zOut0 + 10f; z < zOut1 - 5f; z += 18f)
                foreach (float sx in new[] { -1f, 1f })
                    Box(root, "RoofRib", new Vector3(sx * (xIn + xOut) * 0.5f, y + 1.3f, z), new Vector3(xOut - xIn, 1.2f, 1.4f), steel);
            for (float x = -xIn + 9f; x < xIn - 4f; x += 18f)
                foreach (float z in new[] { (zOut0 + zA) * 0.5f, (zB + zOut1) * 0.5f })
                    Box(root, "RoofRib", new Vector3(x, y + 1.3f, z), new Vector3(1.4f, 1.2f, zA - zOut0), steel);
            // the two trusses spanning the field, each an arch of three pieces
            foreach (float z in new[] { 22f, 78f })
            {
                Box(root, "TrussChord", new Vector3(0f, y + 12f, z), new Vector3(xIn * 1.2f, 2.2f, 3f), steel);
                foreach (float sx in new[] { -1f, 1f })
                {
                    var leg = Box(root, "TrussLeg", new Vector3(sx * xIn * 0.8f, y + 6f, z), new Vector3(2.2f, 14f, 3f), steel);
                    leg.transform.localRotation = Quaternion.Euler(0f, 0f, sx * 38f);
                }
            }
            // the panels, rolled back over the end stands
            foreach (float z in new[] { EndZ0 - 8f, EndZ1 + 8f })
                Box(root, "RollPanel", new Vector3(0f, y + 3f, z), new Vector3(xIn * 2f, 1.2f, 22f), steel);
            // lights along the edge of the opening
            if (lit)
            {
                foreach (float sx in new[] { -1f, 1f })
                    Box(root, "RingLight", new Vector3(sx * (xIn + 0.2f), y - 1f, 50f), new Vector3(0.4f, 0.8f, zB - zA), glow);
                Box(root, "RingLightN", new Vector3(0f, y - 1f, zA - 0.2f), new Vector3(xIn * 2f, 0.8f, 0.4f), glow);
                Box(root, "RingLightS", new Vector3(0f, y - 1f, zB + 0.2f), new Vector3(xIn * 2f, 0.8f, 0.4f), glow);
            }
            info.RoofTop = y + 14f;
            info.HaloY = y - 4f;
        }

        /// <summary>A full roof: a rounded-rectangle shell (superellipse rings) springing from the rim, seen from inside
        /// as a dark dome with catwalk lights, or as translucent panels glowing with daylight.</summary>
        static void Dome(Transform root, float sideX, float outer, float top, bool translucent, Material glow, VenueStyle v, ref StadiumInfo info)
        {
            float ax = sideX + outer + 6f, az = (EndZ1 - EndZ0) * 0.5f + outer + 6f, cz = 50f;
            float baseY = top + 1f, rise = top * 0.55f;
            const int Seg = 96, Rings = 14;
            var verts = new Vector3[(Seg + 1) * (Rings + 1)];
            var uv = new Vector2[verts.Length];
            for (int r = 0; r <= Rings; r++)
            {
                float t = r / (float)Rings;                         // 0 at the base, 1 at the crown
                float a = Mathf.Cos(t * Mathf.PI * 0.5f);            // ring scale
                float h = baseY + rise * Mathf.Sin(t * Mathf.PI * 0.5f);
                for (int s = 0; s <= Seg; s++)
                {
                    float phi = s / (float)Seg * Mathf.PI * 2f;
                    float c = Mathf.Cos(phi), sn = Mathf.Sin(phi);
                    // superellipse n = 4: close to the rectangle of the stands, with rounded corners
                    float x = ax * Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c)) * 1.04f;
                    float z = az * Mathf.Sign(sn) * Mathf.Sqrt(Mathf.Abs(sn)) * 1.04f;
                    verts[r * (Seg + 1) + s] = new Vector3(x * a, h, cz + z * a) * Y;
                    uv[r * (Seg + 1) + s] = new Vector2(s / (float)Seg * 8f, t);
                }
            }
            var tris = new int[Seg * Rings * 6];
            int k = 0;
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Seg; s++)
                {
                    int i0 = r * (Seg + 1) + s, i1 = i0 + 1, i2 = i0 + Seg + 1, i3 = i2 + 1;
                    // wound to face inward (down toward the field)
                    tris[k++] = i0; tris[k++] = i1; tris[k++] = i2;
                    tris[k++] = i1; tris[k++] = i3; tris[k++] = i2;
                }
            var mesh = new Mesh { name = "DomeShell", vertices = verts, uv = uv, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Dome");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var m = new Material(glow);
            Tex(m, DomeTexture(translucent, Hex(v.Concrete)), Color.white);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // seen from inside, and from the blimp outside
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // the dome sits on a ring wall closing the gap above the rim
            var ring = new Material(glow);
            Tex(ring, null, Color.Lerp(Hex(v.Concrete), Color.black, translucent ? 0.2f : 0.55f));
            foreach (float sx in new[] { -1f, 1f })
                Box(root, "DomeWall", new Vector3(sx * (sideX + outer), top - 2f, 50f), new Vector3(1f, 8f, az * 2f), ring);
            foreach (float z in new[] { EndZ0 - outer, EndZ1 + outer })
                Box(root, "DomeWall", new Vector3(0f, top - 2f, z), new Vector3(ax * 2f, 8f, 1f), ring);
            info.RoofTop = baseY + rise;
            info.HaloY = baseY + rise * 0.35f;
        }

        // ------------------------------------------------------------------ pieces

        /// <summary>The end of a stand seen from the open side: a wall cut to the stand's own profile (it follows
        /// the rake of each deck up to the rim), not a rectangle rising from the field wall.</summary>
        static void StandEnd(Transform root, float cx, float dx, float z, Tier[] tiers, float outer, float top, Material m)
        {
            var pts = new System.Collections.Generic.List<Vector2>();
            foreach (var t in tiers) { pts.Add(new Vector2(t.Off0, t.H0)); pts.Add(new Vector2(t.Off1, t.H1)); }
            pts.Add(new Vector2(outer, top));
            pts.Sort((a, b) => a.x.CompareTo(b.x));
            // keep the profile rising: each point at least as high as the one before
            for (int i = 1; i < pts.Count; i++) if (pts[i].y < pts[i - 1].y) pts[i] = new Vector2(pts[i].x, pts[i - 1].y);
            var verts = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < pts.Count; i++)
            {
                float x = cx + dx * pts[i].x;
                verts.Add(new Vector3(x, pts[i].y, z) * Y); uv.Add(new Vector2(pts[i].x / 14f, pts[i].y / top));
                verts.Add(new Vector3(x, 0f, z) * Y); uv.Add(new Vector2(pts[i].x / 14f, 0f));
            }
            for (int i = 0; i < pts.Count - 1; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                // both windings: seen from the field and from outside
                tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
                tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c);
            }
            var mesh = new Mesh { name = "StandEnd" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("StandEnd");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A raked strip: inner edge at (off0, h0) from the side's center line, outer edge at (off1, h1).</summary>
        static void Slope(Transform root, string name, Vector3 c, Vector3 d, Vector3 lat, float half, float off0, float h0, float off1, float h1, Material m, bool twoSided = false, bool fitV = false)
        {
            Vector3 a = c + d * off0 + Vector3.up * h0, b = c + d * off1 + Vector3.up * h1;
            Vector3 e = b - a;
            float len = e.magnitude;
            Vector3 n = (Vector3.up * (off1 - off0) - d * (h1 - h0)).normalized; // faces the field
            for (int side = 0; side < (twoSided ? 2 : 1); side++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = name;
                Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root, false);
                q.transform.localPosition = (a + b) * 0.5f * Y;
                q.transform.localRotation = Quaternion.LookRotation(side == 0 ? -n : n, e.normalized);
                q.transform.localScale = new Vector3(half * 2f * Y, len * Y, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null)
                {
                    // per-strip tiling: about 50 seats by 40 rows per tile
                    var inst = new MaterialPropertyBlock();
                    r.GetPropertyBlock(inst);
                    inst.SetVector("_BaseMap_ST", new Vector4(half * 2f / 50f, fitV ? 1f : Mathf.Max(1f, len / 40f), 0, 0));
                    r.SetPropertyBlock(inst);
                }
            }
        }

        static GameObject Box(Transform parent, string name, Vector3 posYd, Vector3 sizeYd, Material m, Vector2 tiles = default)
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
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null)
            {
                // panels about 10 yards across on the big faces (a cube's top face maps x and z)
                if (tiles == default) tiles = new Vector2(Mathf.Max(1f, Mathf.Abs(sizeYd.x) / 10f), Mathf.Max(1f, Mathf.Abs(sizeYd.z) / 10f));
                var pb = new MaterialPropertyBlock();
                r.GetPropertyBlock(pb);
                pb.SetVector("_BaseMap_ST", new Vector4(tiles.x, tiles.y, 0, 0));
                r.SetPropertyBlock(pb);
            }
            return c;
        }

        static void Tex(Material m, Texture2D t, Color c)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static Color Hex(uint rgb) => LogoPainter.C(rgb);

        // ------------------------------------------------------------------ textures

        /// <summary>
        /// One 50-yard run of a deck (tiles across, fills the deck top to bottom): a parapet at the front, rows of
        /// seats split into sections by stepped aisles with handrails, and fans in mostly home colors with plenty of
        /// dark and neutral jackets (real crowds read muted, not as confetti). Each section has its own mix, and a few
        /// are away-fan blocks. Lower decks get two vomitory tunnels and the shade under the deck above; upper decks
        /// thin out toward the top rows so the seat color shows.
        /// </summary>
        static Texture2D CrowdTexture(Color home, Color away, Color seatColor, CrowdKind kind)
        {
            const int W = 1024, H = 512, SeatW = 11, Aisle = 14, Seats = 22, Sec = Seats * SeatW + Aisle, RowH = 16, Parapet = 10;
            var px = new Color32[W * H];
            uint seed = 12345u + (uint)kind * 7919u;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            Color seat = Color.Lerp(seatColor, Color.black, 0.12f), seatBack = Color.Lerp(seatColor, Color.black, 0.4f);
            Color tread = new Color(0.36f, 0.37f, 0.39f), riser = new Color(0.16f, 0.16f, 0.18f);
            Color stair = new Color(0.55f, 0.56f, 0.58f), stairEdge = new Color(0.32f, 0.33f, 0.35f), rail = new Color(0.12f, 0.12f, 0.13f);
            Color homeLight = Color.Lerp(home, Color.white, 0.35f), homeDark = Color.Lerp(home, Color.black, 0.35f);
            Color[] neutrals = { new Color(0.12f, 0.12f, 0.13f), new Color(0.2f, 0.24f, 0.36f), new Color(0.55f, 0.55f, 0.57f), new Color(0.5f, 0.4f, 0.3f), new Color(0.92f, 0.92f, 0.9f), new Color(0.92f, 0.92f, 0.9f) };
            int rows = (H - Parapet) / RowH;
            bool lower = kind != CrowdKind.Upper;
            bool overhang = kind == CrowdKind.Lower;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int sx = x % Sec;
                    Color c;
                    if (y < Parapet) c = y >= Parapet - 2 ? rail : Color.Lerp(new Color(0.42f, 0.43f, 0.45f), new Color(0.3f, 0.31f, 0.33f), y / (float)Parapet);
                    else if (sx >= Sec - Aisle)
                    {
                        // aisle: concrete steps (two per row), a dark nosing on each, a handrail down the middle
                        int ry = (y - Parapet) % (RowH / 2);
                        int ax = sx - (Sec - Aisle);
                        c = ry < 2 ? stairEdge : stair;
                        if (ax == Aisle / 2 || ax == Aisle / 2 - 1) c = rail;
                    }
                    else
                    {
                        int ry = (y - Parapet) % RowH;
                        c = ry < 1 ? riser : ry < 3 ? tread : (sx % SeatW) < 1 ? seatBack : seat;
                    }
                    px[y * W + x] = c;
                }
            int sections = W / Sec;
            for (int s = 0; s < sections; s++)
            {
                // the section's own mix: mostly home, sometimes an away block, sometimes a "color rush" of one shade
                float roll = R();
                float pHome = roll < 0.1f ? 0.25f : roll < 0.25f ? 0.82f : 0.62f;
                float pAway = roll < 0.1f ? 0.55f : 0.1f;
                for (int row = rows - 1; row >= 0; row--)   // back rows first: the fans in front cover them
                {
                    float t = row / (float)(rows - 1);   // 0 front .. 1 back
                    float empty = 0.05f + (kind == CrowdKind.Upper ? Mathf.Clamp01((t - 0.65f) / 0.35f) * 0.3f : 0f);
                    for (int k = 0; k < Seats; k++)
                    {
                        int x0 = s * Sec + k * SeatW, y0 = Parapet + row * RowH + 2;
                        if (R() < empty) continue;
                        float p = R();
                        Color shirt = p < pHome ? (R() < 0.75f ? home : R() < 0.5f ? homeLight : homeDark)
                                    : p < pHome + pAway ? away
                                    : neutrals[(int)(R() * neutrals.Length) % neutrals.Length];
                        shirt *= 0.9f + R() * 0.2f;
                        Color skin = Color.Lerp(new Color(0.3f, 0.19f, 0.13f), new Color(0.92f, 0.75f, 0.62f), R());
                        bool standing = R() < 0.35f;
                        int lift = standing ? 2 : 0, jx = (int)(R() * 3f) - 1;
                        int bodyH = 7 + (int)(R() * 3f);
                        for (int yy = 0; yy < bodyH; yy++) for (int xx = 1; xx < SeatW - 1; xx++) Set(px, W, H, x0 + xx + jx, y0 + lift + yy, shirt * (yy < 1 ? 0.8f : 1f));
                        int hy = y0 + lift + bodyH;
                        for (int yy = 0; yy < 4; yy++) for (int xx = 3; xx < SeatW - 3; xx++) Set(px, W, H, x0 + xx + jx, hy + yy, skin);
                        if (R() < 0.18f) for (int xx = 3; xx < SeatW - 3; xx++) Set(px, W, H, x0 + xx + jx, hy + 3, R() < 0.5f ? shirt : neutrals[0]);   // cap
                        if (standing && R() < 0.2f)
                            for (int yy = 0; yy < 5; yy++) { Set(px, W, H, x0 + 1 + jx, hy + yy, skin); Set(px, W, H, x0 + SeatW - 2 + jx, hy + yy, skin); }   // arms up
                    }
                }
            }
            if (lower)
            {
                // two vomitory tunnels per run, centered on an aisle a third of the way up
                foreach (int aisleIdx in new[] { 0, 2 })
                {
                    int cx = aisleIdx * Sec + Sec - Aisle / 2, half = SeatW * 4;
                    int yb = Parapet + RowH * (rows / 3), yt = yb + RowH * 5;
                    for (int y = yb - 3; y < yt + 4; y++)
                        for (int x = cx - half - 4; x < cx + half + 4; x++)
                        {
                            bool inside = x >= cx - half && x < cx + half && y >= yb && y < yt;
                            Color c = inside ? Color.Lerp(new Color(0.02f, 0.02f, 0.025f), new Color(0.1f, 0.1f, 0.11f), (y - yb) / (float)(yt - yb))
                                             : (y >= yt + 2 ? rail : new Color(0.46f, 0.47f, 0.49f));
                            Set(px, W, H, (x + W) % W, y, c);
                        }
                }
            }
            if (overhang)
            {
                // the deck above shades the back rows
                for (int y = 0; y < H; y++)
                {
                    float t = y / (float)H;
                    float m = Mathf.Lerp(1f, 0.64f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.62f) / 0.38f)));
                    if (m >= 0.999f) continue;
                    for (int x = 0; x < W; x++)
                    {
                        var c = (Color)px[y * W + x];
                        px[y * W + x] = new Color(c.r * m, c.g * m, c.b * m * 1.04f);
                    }
                }
            }
            return Finish(px, W, H, TextureWrapMode.Repeat);
        }

        enum CrowdKind { Lower, Upper, Single }

        /// <summary>The suite level: a band of glass boxes, lit warm inside at night, darker glass by day.</summary>
        static Texture2D SuiteTexture(bool lit)
        {
            const int W = 256, H = 64;
            var px = new Color32[W * H];
            uint seed = 777;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            Color frame = new Color(0.12f, 0.13f, 0.15f);
            for (int b = 0; b < W / 16; b++)
            {
                float on = R();
                Color glass = lit ? Color.Lerp(new Color(0.55f, 0.45f, 0.3f), new Color(0.95f, 0.82f, 0.6f), on)
                                  : Color.Lerp(new Color(0.18f, 0.24f, 0.3f), new Color(0.32f, 0.4f, 0.48f), on);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        bool mullion = x < 1 || y < 6 || y > H - 8 || (y > 30 && y < 33);
                        px[y * W + b * 16 + x] = mullion ? frame : glass;
                    }
            }
            return Finish(px, W, H, TextureWrapMode.Repeat);
        }

        /// <summary>Inside of the roof: radial ribs and rings, a catwalk ring of lights (dark dome) or bright fabric panels.</summary>
        static Texture2D DomeTexture(bool translucent, Color structure)
        {
            const int W = 256, H = 256;
            var px = new Color32[W * H];
            // translucent: pale sky-blue panels (daylight coming through) between white ribs
            Color panel = translucent ? new Color(0.7f, 0.82f, 0.93f) : Color.Lerp(structure, new Color(0.08f, 0.1f, 0.14f), 0.7f);
            Color rib = translucent ? new Color(0.97f, 0.97f, 0.98f) : Color.Lerp(structure, Color.black, 0.35f);
            for (int y = 0; y < H; y++)
            {
                float t = y / (float)H;   // 0 base .. 1 crown
                for (int x = 0; x < W; x++)
                {
                    Color c = panel;
                    if (translucent)
                    {
                        // brighter toward the crown, with soft cloud shadows drifting over the panels
                        c = Color.Lerp(c, Color.white, 0.25f * t);
                        c *= 0.9f + 0.1f * Mathf.PerlinNoise(x * 0.03f, y * 0.05f);
                    }
                    else c *= 0.75f + 0.35f * t;
                    bool ribX = x % 32 < 2, ribY = y % 32 < 2;
                    if (ribX || ribY) c = rib;
                    // catwalk ring of lights partway up a dark dome
                    if (!translucent && y > 70 && y < 76 && (x % 8) < 4) c = new Color(1.4f, 1.35f, 1.2f);
                    px[y * W + x] = c;
                }
            }
            return Finish(px, W, H, TextureWrapMode.Repeat);
        }

        /// <summary>Structure: precast panels with joints and a little weathering (tinted by the venue's color).</summary>
        static Texture2D PanelTexture()
        {
            const int S = 128;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = 0.9f + 0.12f * Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                    bool joint = x % 64 < 2 || y % 32 < 2;
                    float g = joint ? 0.62f : n;
                    px[y * S + x] = new Color(g, g, g);
                }
            return Finish(px, S, S, TextureWrapMode.Repeat);
        }

        /// <summary>
        /// The outside of the bowl, ground to rim (one tile = 14 yards across): a stone plinth with gates, then a
        /// glass curtain wall between concrete piers with the concourse floors showing through, a metal fascia, a
        /// band in the home color and a dark cap. Glass reflects the sky by day and glows warm at night.
        /// </summary>
        static Texture2D FacadeTexture(bool lit, Color concrete, Color accent)
        {
            const int W = 128, H = 512;
            var px = new Color32[W * H];
            uint seed = 4242;
            float R() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            var panelOn = new float[64];
            for (int i = 0; i < panelOn.Length; i++) panelOn[i] = R();
            Color stone = Color.Lerp(concrete, new Color(0.2f, 0.2f, 0.22f), 0.55f);
            Color metal = Color.Lerp(concrete, new Color(0.82f, 0.84f, 0.87f), 0.6f);
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)H;
                for (int x = 0; x < W; x++)
                {
                    float n = 0.92f + 0.1f * Mathf.PerlinNoise(x * 0.06f, y * 0.03f);
                    Color c;
                    bool glows = false;
                    if (v < 0.1f)
                    {
                        // plinth with a wide gate in the middle of each bay
                        bool gate = x > 76 && x < 120 && v < 0.075f;
                        glows = gate;
                        c = gate ? (lit ? new Color(0.85f, 0.7f, 0.45f) * (0.6f + 0.4f * v / 0.075f) : new Color(0.08f, 0.09f, 0.1f))
                                 : stone * n * ((y % 12) < 1 ? 0.8f : 1f);
                    }
                    else if (v < 0.115f) c = new Color(0.14f, 0.14f, 0.15f);
                    else if (v < 0.88f)
                    {
                        bool pier = x % 64 < 9;
                        if (pier) c = concrete * n * (x % 64 < 2 ? 0.82f : 1.04f);
                        else
                        {
                            bool slab = Mathf.Abs(v - 0.33f) < 0.012f || Mathf.Abs(v - 0.55f) < 0.012f || Mathf.Abs(v - 0.77f) < 0.012f;
                            bool mullion = (x % 64 - 9) % 11 == 0 || y % 22 == 0;
                            int panel = ((x / 11) * 7 + y / 22) % panelOn.Length;
                            if (slab) c = Color.Lerp(concrete, Color.black, 0.25f);
                            else if (mullion) c = new Color(0.24f, 0.25f, 0.27f);
                            else if (lit)
                            {
                                glows = true;
                                // the concourse behind the glass: warm light, brighter near each floor's ceiling
                                float floorT = Mathf.Repeat((v - 0.115f) / 0.22f, 1f);
                                c = Color.Lerp(new Color(0.55f, 0.42f, 0.26f), new Color(1f, 0.86f, 0.6f), floorT) * (panelOn[panel] < 0.12f ? 0.45f : 1f);
                            }
                            else
                            {
                                // sky reflected in the glass: darker low, paler toward the top, a little variation per pane
                                c = Color.Lerp(new Color(0.2f, 0.27f, 0.34f), new Color(0.55f, 0.66f, 0.76f), v) * (0.9f + 0.15f * panelOn[panel]);
                            }
                        }
                    }
                    else if (v < 0.96f) c = metal * n * ((x % 32) < 1 || y % 20 < 1 ? 0.85f : 1f);
                    else if (v < 0.985f) { c = accent; glows = true; }
                    else c = new Color(0.16f, 0.16f, 0.18f);
                    // at night the facade is drawn unlit: structure in silhouette against its own glowing glass
                    if (lit && !glows) c *= 0.3f;
                    px[y * W + x] = c;
                }
            }
            return Finish(px, W, H, TextureWrapMode.Repeat);
        }

        static Texture2D Finish(Color32[] px, int w, int h, TextureWrapMode wrap)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.Apply(true, true);
            tex.wrapMode = wrap;
            tex.anisoLevel = 4;
            return tex;
        }

        static void Set(Color32[] px, int w, int h, int x, int y, Color c) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c; }
    }
}
