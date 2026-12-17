using System.Collections.Generic;
using FootballGame.Sim.Career;
using UnityEngine;

namespace FootballGame.Game.Art
{
    /// <summary>
    /// Career cast portraits: photo headshots from Resources/Portraits when present, else the drawn fallback below.
    /// Simple broadcast-graphic head-and-shoulders portraits for the career cast (C1): a colored backdrop, shoulders
    /// in a shirt or polo, a head in one of four skin tones and one of five hair shapes. Drawn once per look and cached.
    /// </summary>
    public static class PortraitPainter
    {
        static readonly Color[] Skins = { new Color(0.96f, 0.80f, 0.66f), new Color(0.82f, 0.62f, 0.45f), new Color(0.58f, 0.40f, 0.27f), new Color(0.36f, 0.24f, 0.16f) };
        static readonly Color[] Hairs = { new Color(0.08f, 0.06f, 0.05f), new Color(0.32f, 0.2f, 0.1f), new Color(0.55f, 0.55f, 0.55f), new Color(0.75f, 0.58f, 0.3f), new Color(0.12f, 0.1f, 0.1f) };
        static readonly Color[] Shirts = { new Color(0.13f, 0.2f, 0.42f), new Color(0.45f, 0.1f, 0.12f), new Color(0.15f, 0.35f, 0.22f), new Color(0.2f, 0.2f, 0.24f), new Color(0.42f, 0.32f, 0.1f), new Color(0.3f, 0.18f, 0.45f) };
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        // Photo portraits (Resources/Portraits/{set}_{skin}.bytes = round 256 px PNG): one face per role, gender and skin tone.
        static readonly HashSet<string> Women = new HashSet<string> { "Dana", "Tasha", "Monique", "Jenna", "Priya", "Keisha", "Lena" };
        static readonly Dictionary<string, Sprite> Photos = new Dictionary<string, Sprite>();

        /// <summary>The portrait set for a cast member: role look plus gender ("player_m" for the rival and opposing stars, "player_b" for you).</summary>
        public static string PhotoSet(CastMember m)
        {
            string role;
            switch (m.Role)
            {
                case "coach": role = "coach"; break;
                case "poscoach": role = "pos"; break;
                case "reporter": role = "rep"; break;
                case "agent": role = "agent"; break;
                case "you": return "player_b";   // a second set, so you never share a face with the star you face
                default: return "player_m";      // rival, opposing stars
            }
            return role + (m.First != null && Women.Contains(m.First) ? "_f" : "_m");
        }

        static Sprite Photo(CastMember m)
        {
            string path = "Portraits/" + PhotoSet(m) + "_" + (Mathf.Abs(m.Skin) % 4);
            if (Photos.TryGetValue(path, out var s)) return s;
            // stored as PNG bytes (.bytes) so the repo needs no Git LFS for them
            var raw = Resources.Load<TextAsset>(path);
            s = null;
            if (raw != null)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                if (tex.LoadImage(raw.bytes, true)) s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            Photos[path] = s;
            return s;
        }

        public static Sprite Sprite(CastMember m, int size = 128)
        {
            if (m == null) return null;
            var photo = Photo(m);
            if (photo != null) return photo;
            string key = m.Role + m.Skin + "_" + m.Hair + "_" + m.Shirt + "_" + size;
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            Color skin = Skins[Mathf.Abs(m.Skin) % Skins.Length], hair = Hairs[Mathf.Abs(m.Hair) % Hairs.Length], shirt = Shirts[Mathf.Abs(m.Shirt) % Shirts.Length];
            Color bg0 = Color.Lerp(shirt, Color.black, 0.55f), bg1 = Color.Lerp(shirt, Color.white, 0.12f);
            bool coach = m.Role == "coach" || m.Role == "poscoach", cap = m.Role == "coach";
            float R = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;   // v = 0 at the bottom
                    // round badge
                    float dc = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(R, R));
                    float a = Mathf.Clamp01(R - dc);
                    if (a <= 0) { px[y * size + x] = Color.clear; continue; }
                    Color c = Color.Lerp(bg0, bg1, v);
                    // shoulders
                    float sh = (u - 0.5f) * (u - 0.5f) / 0.16f + (v - 0.02f) * (v - 0.02f) / 0.12f;
                    if (sh < 1 && v < 0.36f) c = coach ? Color.Lerp(shirt, Color.white, 0.08f) : Color.Lerp(shirt, Color.black, 0.15f);
                    // collar / neck
                    if (Mathf.Abs(u - 0.5f) < 0.075f && v > 0.24f && v < 0.38f) c = Color.Lerp(skin, Color.black, 0.15f);
                    if (coach && Mathf.Abs(u - 0.5f) < 0.11f && v > 0.25f && v < 0.3f) c = Color.white;
                    // head
                    float hx = (u - 0.5f) / 0.17f, hy = (v - 0.53f) / 0.21f;
                    float hd = hx * hx + hy * hy;
                    if (hd < 1) c = Color.Lerp(skin, Color.black, Mathf.Clamp01((u - 0.5f) * 0.6f));
                    // ears
                    if (((u - 0.33f) * (u - 0.33f) + (v - 0.52f) * (v - 0.52f)) < 0.0012f || ((u - 0.67f) * (u - 0.67f) + (v - 0.52f) * (v - 0.52f)) < 0.0012f) c = Color.Lerp(skin, Color.black, 0.1f);
                    // hair
                    int style = Mathf.Abs(m.Hair) % 5;
                    bool hairPx = false;
                    if (hd < 1.08f)
                    {
                        if (style == 0) hairPx = hy > 0.45f;                         // short crop
                        else if (style == 1) hairPx = hy > 0.3f && hd > 0.5f || hy > 0.62f; // fuller
                        else if (style == 2) hairPx = hy > 0.55f && Mathf.Abs(hx) > 0.35f;  // receding
                        else if (style == 3) hairPx = hy > 0.38f || (Mathf.Abs(hx) > 0.82f && hy > -0.2f); // longer sides
                        else hairPx = hy > 0.7f;                                     // buzz
                    }
                    if (hairPx) c = hair;
                    // a cap for the head coach
                    if (cap && hy > 0.42f && hd < 1.15f) c = Color.Lerp(shirt, Color.black, 0.25f);
                    if (cap && hy > 0.36f && hy < 0.5f && hx > -1.1f && hx < 1.5f) c = Color.Lerp(shirt, Color.black, 0.35f);
                    // eyes
                    if (Mathf.Abs(hy - 0.08f) < 0.07f && (Mathf.Abs(hx + 0.36f) < 0.09f || Mathf.Abs(hx - 0.36f) < 0.09f)) c = new Color(0.08f, 0.07f, 0.07f);
                    // mouth
                    if (Mathf.Abs(hy + 0.48f) < 0.04f && Mathf.Abs(hx) < 0.28f) c = Color.Lerp(skin, Color.black, 0.45f);
                    c.a = a;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            Cache[key] = s;
            return s;
        }
    }
}
