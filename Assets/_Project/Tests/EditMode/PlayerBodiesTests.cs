using System.Linq;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Players;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>Dec 26: three bodies picked by position, all on the skeleton the animation was built for.</summary>
    public class PlayerBodiesTests
    {
        static readonly PlayerBuild[] New = { PlayerBuild.Line, PlayerBuild.Middle, PlayerBuild.Lean };

        [Test]
        public void EveryBodyHasTheSameSkeletonMapsAndNumbers()
        {
            var old = PlayerMeshAsset.Get(PlayerBuild.Classic);
            Assert.IsNotNull(old);
            Assert.AreEqual(3, New.Select(b => PlayerMeshAsset.Get(b)).Distinct().Count(), "a body file is missing");
            foreach (var b in New)
            {
                var a = PlayerMeshAsset.Get(b);
                Assert.AreNotSame(old, a, b + " fell back to the old body");
                CollectionAssert.AreEqual(old.Names, a.Names); CollectionAssert.AreEqual(old.Parents, a.Parents);
                for (int i = 0; i < a.Rest.Length; i++)
                    Assert.Less(Vector3.Distance(old.Rest[i], a.Rest[i]), 0.16f, $"{b} {a.Names[i]}");
                Assert.IsNotNull(a.Normal); Assert.IsNotNull(a.Detail);
                Assert.AreEqual(a.Parts.Length, a.Detail.Length); Assert.AreEqual(a.Parts.Length, a.Skin.Length); Assert.AreEqual(a.Parts.Length, a.MapSize * a.MapSize);
                Assert.Less(a.Mesh.triangles.Length / 3, 15000);
                Assert.AreEqual(2, a.Numbers.Length);
                foreach (var w in a.Mesh.boneWeights) Assert.AreEqual(1f, w.weight0 + w.weight1 + w.weight2 + w.weight3, 0.01f);
            }
        }

        [Test]
        public void NumbersSitJustOutsideTheJersey()
        {
            foreach (var b in New)
            {
                var a = PlayerMeshAsset.Get(b);
                var v = a.Mesh.vertices;
                foreach (var p in a.Numbers)
                {
                    int mid = (p.N / 2) * (p.N + 1) + p.N / 2;
                    float side = p.Front ? 1f : -1f;
                    float jersey = v.Where(q => q.z * side > 0f && Mathf.Abs(q.x) < 0.05f && Mathf.Abs(q.y - p.Y) < 0.05f).Max(q => q.z * side);
                    float off = p.Z[mid] * side - jersey;
                    Assert.That(off, Is.InRange(-0.004f, 0.03f), $"{b} front={p.Front}");
                }
            }
        }

        [Test]
        public void NumbersBendWithTheJersey()
        {
            foreach (var b in New)
            {
                var a = PlayerMeshAsset.Get(b);
                // bent forward 50 degrees at the waist and twisted, the way a lineman sets
                var world = new Matrix4x4[a.Names.Length];
                for (int i = 0; i < world.Length; i++)
                {
                    int up = a.Parents[i];
                    var turn = a.Names[i] == "Spine02" ? Quaternion.Euler(25f, 0f, 0f) : a.Names[i] == "Spine01" ? Quaternion.Euler(25f, 20f, 0f) : a.Names[i] == "Spine" ? Quaternion.Euler(-15f, 10f, 0f) : Quaternion.identity;
                    world[i] = (up >= 0 ? world[up] : Matrix4x4.identity) * Matrix4x4.TRS(up >= 0 ? a.Rest[i] - a.Rest[up] : a.Rest[i], turn, Vector3.one);
                }
                Vector3 Skin(Vector3 v, BoneWeight w) =>
                    world[w.boneIndex0].MultiplyPoint3x4(v - a.Rest[w.boneIndex0]) * w.weight0 + world[w.boneIndex1].MultiplyPoint3x4(v - a.Rest[w.boneIndex1]) * w.weight1 +
                    world[w.boneIndex2].MultiplyPoint3x4(v - a.Rest[w.boneIndex2]) * w.weight2 + world[w.boneIndex3].MultiplyPoint3x4(v - a.Rest[w.boneIndex3]) * w.weight3;
                var cloth = a.Mesh.vertices; var cw = a.Mesh.boneWeights;
                foreach (var m in a.NumberMeshes())
                {
                    var pos = m.vertices; var nw = m.boneWeights;
                    Assert.AreEqual(pos.Length, nw.Length);
                    int near = 0;
                    for (int i = 0; i < cloth.Length; i++)
                    {
                        // a point of cloth right under a point of the number stays under it
                        int j = -1; float best = 0.012f;
                        for (int k = 0; k < pos.Length; k++) { float d = (pos[k] - cloth[i]).magnitude; if (d < best) { best = d; j = k; } }
                        if (j < 0) continue;
                        near++;
                        Assert.Less(Mathf.Abs((Skin(pos[j], nw[j]) - Skin(cloth[i], cw[i])).magnitude - best), 0.006f, $"{b} {m.name} point {j}");
                    }
                    Assert.GreaterOrEqual(near, 12, "the number lies on the jersey");
                }
            }
        }

        [Test]
        public void PositionsPickTheirBuild()
        {
            Assert.AreEqual(PlayerBuild.Line, PlayerModelBuilder.BuildFor(PositionGroup.OL));
            Assert.AreEqual(PlayerBuild.Line, PlayerModelBuilder.BuildFor(PositionGroup.DL));
            foreach (var g in new[] { PositionGroup.QB, PositionGroup.RB, PositionGroup.TE, PositionGroup.LB }) Assert.AreEqual(PlayerBuild.Middle, PlayerModelBuilder.BuildFor(g));
            foreach (var g in new[] { PositionGroup.WR, PositionGroup.CB, PositionGroup.S }) Assert.AreEqual(PlayerBuild.Lean, PlayerModelBuilder.BuildFor(g));
        }

        [Test]
        public void SkinTonesAreMixedOnEveryUnit()
        {
            for (int t = 0; t < 2; t++)
                for (int unit = 0; unit < 2; unit++)
                    for (int n = 10; n < 80; n += 7)
                        Assert.GreaterOrEqual(Enumerable.Range(0, 7).Select(s => Uniform.ToneFor((t * 97 + unit * 13 + s) * 31 + n + s * 3)).Distinct().Count(), 3);
        }

        [Test]
        public void ShouldersNeverSnapAsAnArmPassesOverhead()
        {
            foreach (float side in new[] { -1f, 1f })
                foreach (float roll in new[] { 0f, 20f, 40f })
                {
                    Vector3 hang = new Vector3(side * 0.25f, -1f, 0f).normalized;
                    var last = Quaternion.identity;
                    for (float lift = 0f; lift <= 200f; lift += 2f)
                    {
                        var half = PlayerSkin.HalfTurn(Quaternion.Euler(-lift, 0f, side * roll), hang);
                        if (lift > 0f) Assert.Less(Quaternion.Angle(last, half), 12f, $"roll {roll}, arm lifted {lift}");
                        Assert.Greater((half * hang).z + (half * hang).x * side, -0.01f, $"roll {roll}, arm lifted {lift}: the shoulder goes behind his back");
                        last = half;
                    }
                }
        }

        [Test]
        public void SleevesStayOnRaisedArms()
        {
            foreach (PlayerBuild b in new[] { PlayerBuild.Line, PlayerBuild.Middle, PlayerBuild.Lean })
            {
                var a = PlayerMeshAsset.Get(b);
                int arm = a.Index("LeftArm"), pad = a.Index("LeftPad"), fore = a.Index("LeftForeArm");
                Assert.Greater(pad, 0);
                var up = Quaternion.Euler(-168f, 0f, -20f); var half = PlayerSkin.HalfTurn(up, (a.Rest[fore] - a.Rest[arm]).normalized);
                var v = a.Mesh.vertices; var w = a.Mesh.boneWeights; Vector3 joint = a.Rest[arm];
                int sleeve = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    float Of(int bone) => (w[i].boneIndex0 == bone ? w[i].weight0 : 0f) + (w[i].boneIndex1 == bone ? w[i].weight1 : 0f) + (w[i].boneIndex2 == bone ? w[i].weight2 : 0f) + (w[i].boneIndex3 == bone ? w[i].weight3 : 0f);
                    Vector3 d = v[i] - joint;
                    if (Of(pad) < 0.5f || Of(fore) > 0.01f || d.magnitude < 0.04f) continue;
                    sleeve++;
                    float body = 1f - Of(arm) - Of(pad);
                    Vector3 moved = up * d * Of(arm) + half * d * Of(pad) + d * body;
                    Assert.Greater(moved.magnitude, 0.6f * d.magnitude, $"{b}: cloth at {v[i]} folds into the shoulder");
                }
                Assert.Greater(sleeve, 100, b + " has a sleeve on the shoulder bone");
            }
        }
    }
}
