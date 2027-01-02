using System.Linq;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>Jan 1: real faces behind the mask that yell and grin when a team celebrates.</summary>
    public class PlayerFacesTests
    {
        static readonly PlayerBuild[] Bodies = { PlayerBuild.Line, PlayerBuild.Middle, PlayerBuild.Lean };

        static GameObject Man(PlayerBuild b, int tone) =>
            PlayerModelBuilder.Create("man", Uniform.Make(new Material(Shader.Find("Universal Render Pipeline/Lit")), Color.blue, Color.white, Color.blue, Color.gray, Color.white, Color.white), 24, 1f, 3, tone, b);

        [Test]
        public void EveryBodyHasAFaceThatYellsAndSmiles()
        {
            foreach (var b in Bodies)
            {
                var a = PlayerMeshAsset.Get(b);
                Assert.IsNotNull(a.Face, b + " has no face file");
                var m = a.Face.Mesh;
                Assert.AreEqual(2, m.blendShapeCount); Assert.AreEqual(2, a.Mesh.blendShapeCount, "the chin cup follows the jaw");
                Assert.Less(m.triangles.Length / 3, 2400);
                var uv = m.uv; var bones = m.boneWeights; int head = a.Index("Head");
                for (int i = 0; i < uv.Length; i++) if (uv[i].x < 2.75f) { Assert.AreEqual(head, bones[i].boneIndex0); Assert.AreEqual(1f, bones[i].weight0); }
                // helmet, cage and face turn as one hard piece: none of it bends when he looks up out of a stance
                var at = a.Mesh.vertices; var skin = a.Mesh.boneWeights;
                for (int i = 0; i < at.Length; i++)
                    if (at[i].y > 1.64f && Mathf.Abs(at[i].x) < 0.17f) { Assert.AreEqual(head, skin[i].boneIndex0, b + " helmet bends at " + at[i]); Assert.AreEqual(1f, skin[i].weight0, 1e-4f, b + " helmet bends at " + at[i]); }
                // cushions fill the helmet beside the face: at eye height nothing is open between the cheek and the shell
                float eyes = m.vertices.Where((v, i) => uv[i].x <= 1f).Average(v => v.y);
                foreach (float side in new[] { -1f, 1f })
                {
                    float cheek = m.vertices.Where((v, i) => uv[i].x <= 1f && Mathf.Abs(v.y - eyes) < 0.03f).Max(v => v.x * side);
                    var pad = m.vertices.Where((v, i) => uv[i].x > 1.5f && uv[i].x < 2.75f && v.x * side > 0f && Mathf.Abs(v.y - eyes) < 0.03f).Select(v => v.x * side).ToArray();
                    Assert.Less(pad.Min(), cheek, b + " cushion starts on the cheek"); Assert.Greater(pad.Max(), 0.095f, b + " cushion reaches the shell");
                }
                var dv = new Vector3[m.vertexCount]; var dn = new Vector3[m.vertexCount]; var dt = new Vector3[m.vertexCount];
                m.GetBlendShapeFrameVertices(FaceShape.Yell, 0, dv, dn, dt);
                Assert.That(dv.Min(v => v.y), Is.InRange(-0.02f, -0.012f), "the jaw drops");
                // the cage is stiff: nothing out in front of the face moves with the jaw
                var body = a.Mesh.vertices; var bv = new Vector3[body.Length]; var bn = new Vector3[body.Length]; var bt = new Vector3[body.Length];
                a.Mesh.GetBlendShapeFrameVertices(FaceShape.Yell, 0, bv, bn, bt);
                float nose = m.vertices.Max(v => v.z);
                for (int i = 0; i < body.Length; i++)
                    if (body[i].z > nose + 0.05f || body[i].y < 1.5f) Assert.AreEqual(0f, bv[i].magnitude, 1e-5f);
            }
            Assert.IsNull(PlayerMeshAsset.Get(PlayerBuild.Classic).Face, "the old body keeps its own face");
        }

        [Test]
        public void EverySkinToneGetsAFaceAndTheTeamsAreMixed()
        {
            for (int tone = 0; tone < Uniform.ToneCount; tone++)
                foreach (int seed in new[] { 0, 1, 2, 57, -9, 12345, int.MinValue, int.MaxValue }) Assert.That(PlayerFace.ManFor(tone, seed), Is.InRange(0, 3));
            Assert.AreEqual(4, Enumerable.Range(0, 200).Select(s => PlayerFace.ManFor(Uniform.ToneFor(s), s)).Distinct().Count());
        }

        [Test]
        public void HeYellsThenGrinsThenCalmsDown()
        {
            foreach (var b in Bodies)
            {
                var go = Man(b, 2);
                try
                {
                    var rig = go.GetComponent<PlayerRig>();
                    Assert.IsNotNull(rig.Face, "the face shader or a picture is missing");
                    var r = go.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name == "Face");
                    void Run(float seconds, bool celebrating) { for (float t = 0f; t < seconds; t += 1f / 60f) rig.Face.Tick(1f / 60f, celebrating); }
                    Run(1f, false);
                    Assert.AreEqual(Expression.Calm, rig.Face.Showing); Assert.IsFalse(r.HasPropertyBlock());
                    rig.Face.Cheer(); Run(1f, true);
                    Assert.AreEqual(Expression.Yell, rig.Face.Showing); Assert.AreEqual(100f, r.GetBlendShapeWeight(FaceShape.Yell), 0.01f);
                    Run(1.5f, true);
                    Assert.AreEqual(Expression.Smile, rig.Face.Showing);
                    Assert.AreEqual(100f, r.GetBlendShapeWeight(FaceShape.Smile), 0.01f); Assert.AreEqual(0f, r.GetBlendShapeWeight(FaceShape.Yell), 0.01f);
                    Run(1f, false);
                    Assert.AreEqual(Expression.Calm, rig.Face.Showing); Assert.AreEqual(0f, r.GetBlendShapeWeight(FaceShape.Smile), 0.01f);
                    Assert.IsFalse(r.HasPropertyBlock(), "calm men share one material");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void EveryCelebrationOpensOnHisFace()
        {
            foreach (var k in new[] { Dances.Kind.Floss, Dances.Kind.CWalk })
            {
                Dances.Shot(k, 0f, out var near, out var look);
                Assert.Less((near - Dances.Face).magnitude, 1e-4f, "his face first"); Assert.Greater(look.y, 1.5f);
                Dances.Shot(k, 2.5f, out var far, out _);
                Assert.Greater(new Vector2(far.x, far.z).magnitude, 3.3f, "then the whole dance");
            }
            Assert.AreEqual(0f, Dances.Open(0.5f)); Assert.AreEqual(1f, Dances.Open(2f), 1e-4f);
        }
    }
}
