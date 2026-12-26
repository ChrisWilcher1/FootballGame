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
                Assert.AreEqual(a.Parts.width, a.Detail.width); Assert.AreEqual(a.Parts.width, a.Skin.width);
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
                    float jersey = v.Where(q => Mathf.Abs(q.x) < 0.03f && Mathf.Abs(q.y - p.Y) < 0.03f).Select(q => p.Front ? q.z : -q.z).Max();
                    float off = (p.Front ? p.Z[mid] : -p.Z[mid]) - jersey;
                    Assert.That(off, Is.InRange(-0.004f, 0.03f), $"{b} front={p.Front}");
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
    }
}
