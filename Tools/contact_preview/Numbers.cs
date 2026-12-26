// numbers <seed> <seconds>: how far the jersey numbers stand off the cloth through real plays, centimeters
using System; using System.Collections.Generic; using System.Linq;
using FootballGame.Presentation.Players; using FootballGame.Sim.Matches; using UnityEngine;

public static class Numbers
{
    sealed class Spot { public Vector3 V; public BoneWeight W; public Vector3 P; public BoneWeight[] C; public Vector3[] Q; public float Fx, Fy; }

    static Vector3 Skin(Vector3 v, BoneWeight b, Vector3[] bp, Quaternion[] br, Matrix4x4[] bind)
    {
        Vector3 p = default;
        void A(int k, float w) { if (w > 0) p += (bp[k] + br[k] * (v + bind[k].T)) * w; }
        A(b.boneIndex0, b.weight0); A(b.boneIndex1, b.weight1); A(b.boneIndex2, b.weight2); A(b.boneIndex3, b.weight3);
        return p;
    }

    public static void Run(uint seed, float seconds)
    {
        var builds = new[] { PlayerBuild.Line, PlayerBuild.Middle, PlayerBuild.Lean };
        var spots = builds.Select(b => Spots(PlayerMeshAsset.Get(b))).ToArray();
        var bent = builds.Select(_ => new List<float>()).ToArray(); var stiff = builds.Select(_ => new List<float>()).ToArray();
        var st = new Stage(seed); int frames = 0;
        for (int i = 0; frames < seconds * 6 && i < 60 * 600; i++)
        {
            st.Step();
            if (i % 10 != 0 || st.M.Phase != Phase.Live && st.M.Phase != Phase.PreSnap && st.M.Phase != Phase.Dead) continue;
            frames++;
            foreach (var v in st.Views)
            {
                var s = v.Rig.gameObject.GetComponent<PlayerSkin>().Renderer();
                int k = Array.FindIndex(builds, b => PlayerMeshAsset.Get(b).Mesh == s.sharedMesh); if (k < 0) continue;
                var bp = s.bones.Select(b => b.position).ToArray(); var br = s.bones.Select(b => b.rotation).ToArray(); var bind = s.sharedMesh.bindposes;
                int chest = PlayerMeshAsset.Get(builds[k]).Index("Spine01");
                float lowBent = 9, lowStiff = 9;
                foreach (var q in spots[k])
                {
                    var cloth = Skin(q.V, q.W, bp, br, bind);
                    Vector3 P(int j) => Skin(q.Q[j], q.C[j], bp, br, bind);
                    Vector3 p0 = P(0), p1 = P(1), p2 = P(2), p3 = P(3);
                    var at = Vector3.Lerp(Vector3.Lerp(p0, p1, q.Fx), Vector3.Lerp(p2, p3, q.Fx), q.Fy);
                    var n = Vector3.Cross(p1 - p0, p2 - p0).normalized; if (Vector3.Dot(n, br[chest] * new Vector3(0, 0, q.V.z)) < 0) n = n * -1f;
                    lowBent = Mathf.Min(lowBent, Vector3.Dot(at - cloth, n) * 100f);
                    var old = bp[chest] + br[chest] * (q.P + bind[chest].T);
                    lowStiff = Mathf.Min(lowStiff, Vector3.Dot(old - cloth, br[chest] * new Vector3(0, 0, Mathf.Sign(q.V.z))) * 100f);
                }
                bent[k].Add(lowBent); stiff[k].Add(lowStiff);
            }
        }
        for (int k = 0; k < 3; k++)
        {
            string S(List<float> l) { l.Sort(); return $"worst {l[0],6:0.00}  p5 {l[l.Count / 20],6:0.00}  median {l[l.Count / 2],6:0.00}  sunk over 0.3 cm in {100f * l.Count(x => x < -0.3f) / l.Count,5:0.0}% of frames"; }
            Console.WriteLine($"{builds[k],-6} {spots[k].Length} points  bends with the jersey: {S(bent[k])}\n                   fixed to the chest:   {S(stiff[k])}");
        }
    }

    // the cloth's own points that lie under a number, with the square of the number over each
    static Spot[] Spots(PlayerMeshAsset a)
    {
        var all = new List<Spot>(); var v = a.Mesh.vertices; var meshes = a.NumberMeshes();
        for (int k = 0; k < meshes.Length; k++)
        {
            var p = a.Numbers[k]; int w = p.N + 1; var m = meshes[k];
            for (int i = 0; i < v.Length; i++)
            {
                float x = (v[i].x / p.Width + 0.5f) * p.N, y = (0.5f - (v[i].y - p.Y) / p.Height) * p.N;
                if (x < 0 || y < 0 || x >= p.N || y >= p.N) continue;
                int c = (int)x, r = (int)y, j = r * w + c; float fx = x - c, fy = y - r;
                var idx = new[] { j, j + 1, j + w, j + w + 1 }; var q = idx.Select(t => m.vertices[t]).ToArray();
                var at = Vector3.Lerp(Vector3.Lerp(q[0], q[1], fx), Vector3.Lerp(q[2], q[3], fx), fy);
                float gap = (at.z - v[i].z) * (p.Front ? 1 : -1);
                if (gap > 0.03f) continue;   // the other side of him, or cloth under cloth
                all.Add(new Spot { V = v[i], W = a.Mesh.boneWeights[i], P = at, Q = q, C = idx.Select(t => m.boneWeights[t]).ToArray(), Fx = fx, Fy = fy });
            }
        }
        return all.ToArray();
    }
}
