// A small software renderer: the game's real player mesh, skinned by the real PlayerSkin bones, on a lined field.
using System;
using System.IO;
using FootballGame.Presentation.Players;
using UnityEngine;

public sealed class Raster
{
    public readonly int W, H; readonly byte[] _rgb; readonly float[] _z;
    readonly byte[] _parts; readonly int _ps;
    Vector3 _cp, _cr, _cu, _cf; float _f;
    static readonly Vector3 Sun = new Vector3(-0.35f, 0.85f, -0.4f).normalized;
    Vector3[] _w = new Vector3[0]; Vector3[] _n = new Vector3[0];

    /// <summary>partsRaw: the part map's red channel as raw bytes (square), or null for one flat color.</summary>
    public Raster(int w, int h, string partsRaw) { W = w; H = h; _rgb = new byte[w * h * 3]; _z = new float[w * h]; if (File.Exists(partsRaw)) { _parts = File.ReadAllBytes(partsRaw); _ps = (int)Math.Sqrt(_parts.Length); } }

    public void Begin(Vector3 cam, Vector3 look, float fov)
    {
        _cp = cam; _cf = (look - cam).normalized; _cr = Vector3.Cross(Vector3.up, _cf).normalized; _cu = Vector3.Cross(_cf, _cr);
        _f = H * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; _z[i] = 1e9f;
                var d = _cf * _f + _cr * (x - W * 0.5f) + _cu * (H * 0.5f - y);
                byte r = 120, g = 150, b = 185;
                if (d.y < -1e-3f)
                {
                    float t = -_cp.y / d.y; var p = _cp + d * t; float yd = 0.9144f;
                    float zy = p.z / yd, m5 = Mathf.Abs(Mathf.Repeat(zy + 2.5f, 5f) - 2.5f), m1 = Mathf.Abs(Mathf.Repeat(zy + 0.5f, 1f) - 0.5f);
                    bool dark = Mathf.Repeat(zy, 10f) < 5f;
                    r = (byte)(dark ? 58 : 66); g = (byte)(dark ? 112 : 124); b = (byte)(dark ? 52 : 58);
                    if (m5 < 0.06f || m1 < 0.05f && Mathf.Abs(Mathf.Abs(p.x) - 3f) < 0.3f) { r = 215; g = 222; b = 212; }
                }
                _rgb[i * 3] = r; _rgb[i * 3 + 1] = g; _rgb[i * 3 + 2] = b;
            }
    }

    static readonly Color3[] Home = { new Color3(150, 105, 80), new Color3(28, 52, 120), new Color3(205, 208, 212), new Color3(28, 52, 120), new Color3(225, 225, 228), new Color3(60, 62, 66), new Color3(235, 235, 235), new Color3(30, 30, 32) };
    static readonly Color3[] Away = { new Color3(110, 72, 50), new Color3(232, 232, 232), new Color3(170, 30, 36), new Color3(232, 232, 232), new Color3(170, 30, 36), new Color3(60, 62, 66), new Color3(30, 30, 30), new Color3(235, 235, 235) };
    struct Color3 { public float R, G, B; public Color3(float r, float g, float b) { R = r; G = g; B = b; } }

    bool Project(Vector3 p, out float x, out float y, out float z)
    {
        var d = p - _cp; z = Vector3.Dot(d, _cf); x = y = 0; if (z < 0.2f) return false;
        x = W * 0.5f + Vector3.Dot(d, _cr) / z * _f; y = H * 0.5f - Vector3.Dot(d, _cu) / z * _f; return true;
    }

    public void Body(SkinnedMeshRenderer s, bool home, bool ringed)
    {
        var m = s.sharedMesh; int nv = m.vertices.Length;
        if (_w.Length < nv) { _w = new Vector3[nv]; _n = new Vector3[nv]; }
        var bp = new Vector3[s.bones.Length]; var br = new Quaternion[s.bones.Length];
        for (int i = 0; i < bp.Length; i++) { bp[i] = s.bones[i].position; br[i] = s.bones[i].rotation; }
        for (int i = 0; i < nv; i++)
        {
            var b = m.boneWeights[i]; var v = m.vertices[i]; var n = m.normals[i];
            Vector3 p = default, q = default;
            void A(int k, float w) { if (w <= 0) return; p += (bp[k] + br[k] * (v + m.bindposes[k].T)) * w; q += br[k] * n * w; }
            A(b.boneIndex0, b.weight0); A(b.boneIndex1, b.weight1); A(b.boneIndex2, b.weight2); A(b.boneIndex3, b.weight3);
            _w[i] = p; _n[i] = q;
        }
        var pal = home ? Home : Away;
        for (int pass = 0; pass < 2; pass++)
            for (int t = 0; t < m.triangles.Length; t += 3)
            {
                int a = m.triangles[t], b = m.triangles[t + 1], c = m.triangles[t + 2];
                Vector3 A = _w[a], B = _w[b], C = _w[c];
                if (pass == 0) { A = Shade(A); B = Shade(B); C = Shade(C); }
                if (!Project(A, out float x0, out float y0, out float z0) || !Project(B, out float x1, out float y1, out float z1) || !Project(C, out float x2, out float y2, out float z2)) continue;
                float area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0); if (Mathf.Abs(area) < 1e-6f) continue;
                if (pass == 1 && area < 0) continue;
                Color3 col = default; float l = 1;
                if (pass == 1)
                {
                    var uv = (m.uv[a] + m.uv[b] + m.uv[c]) / 3f; int part = 1;
                    if (_parts != null) { int ux = Mathf.Clamp((int)(uv.x * _ps), 0, _ps - 1), uy = Mathf.Clamp((int)((1 - uv.y) * _ps), 0, _ps - 1); part = Mathf.Clamp(_parts[uy * _ps + ux] / 32, 0, 7); }
                    col = pal[part]; l = 0.45f + 0.65f * Mathf.Max(0, Vector3.Dot(((_n[a] + _n[b] + _n[c]) / 3f).normalized, Sun));
                }
                int xa = Math.Max(0, (int)Mathf.Min(x0, Mathf.Min(x1, x2))), xb = Math.Min(W - 1, (int)Mathf.Max(x0, Mathf.Max(x1, x2)) + 1), ya = Math.Max(0, (int)Mathf.Min(y0, Mathf.Min(y1, y2))), yb = Math.Min(H - 1, (int)Mathf.Max(y0, Mathf.Max(y1, y2)) + 1);
                for (int y = ya; y <= yb; y++)
                    for (int x = xa; x <= xb; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float w0 = ((x1 - px) * (y2 - py) - (x2 - px) * (y1 - py)) / area, w1 = ((x2 - px) * (y0 - py) - (x0 - px) * (y2 - py)) / area, w2 = 1 - w0 - w1;
                        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                        int i = y * W + x;
                        if (pass == 0) { if (_z[i] > 1e8f && _rgb[i * 3 + 2] < 250) { _rgb[i * 3] = (byte)(_rgb[i * 3] * 0.55f); _rgb[i * 3 + 1] = (byte)(_rgb[i * 3 + 1] * 0.55f); _rgb[i * 3 + 2] = (byte)(_rgb[i * 3 + 2] * 0.55f); _z[i] = 5e7f; } continue; }
                        float z = 1f / (w0 / z0 + w1 / z1 + w2 / z2); if (z >= _z[i]) continue;
                        _z[i] = z; _rgb[i * 3] = (byte)Mathf.Min(255, col.R * l); _rgb[i * 3 + 1] = (byte)Mathf.Min(255, col.G * l); _rgb[i * 3 + 2] = (byte)Mathf.Min(255, col.B * l);
                    }
            }
    }
    static Vector3 Shade(Vector3 p) { var q = p - Sun * (p.y / Sun.y); q.y = 0.002f; return q; }

    public void Ball(Vector3 c)
    {
        if (!Project(c, out float x, out float y, out float z)) return; float r = 0.1f / z * _f;
        for (int j = (int)(y - r); j <= y + r; j++) for (int i = (int)(x - r); i <= x + r; i++)
            { if (i < 0 || j < 0 || i >= W || j >= H || (i - x) * (i - x) + (j - y) * (j - y) > r * r) continue; int k = j * W + i; if (z - 0.08f > _z[k]) continue; _rgb[k * 3] = 130; _rgb[k * 3 + 1] = 70; _rgb[k * 3 + 2] = 30; }
    }

    public void Write(Stream s) => s.Write(_rgb, 0, _rgb.Length);
}
