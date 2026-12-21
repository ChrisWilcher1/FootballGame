using System.Collections.Generic;
using FootballGame.Presentation.Players;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>The falling bodies behind every tackle (Dec 21): whatever the hit, a man ends up lying on the turf, in one piece, and stays there.</summary>
    public class BodyPhysicsTests
    {
        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown] public void Clean() { foreach (var g in _made) Object.DestroyImmediate(g); _made.Clear(); }

        PlayerRig Rig()
        {
            var go = new GameObject("body test"); _made.Add(go);
            Transform P(string n, Transform p, float x, float y) { var t = new GameObject(n).transform; t.SetParent(p, false); t.localPosition = new Vector3(x, y, 0f); return t; }
            var r = go.AddComponent<PlayerRig>();
            r.HipHeight = 0.95f; r.Root = P("Root", go.transform, 0f, 0f); r.Pelvis = P("Pelvis", r.Root, 0f, 0.95f); r.Torso = P("Torso", r.Pelvis, 0f, 0.16f); r.Head = P("Head", r.Torso, 0f, 0.4f);
            r.ThighL = P("ThighL", r.Pelvis, -0.1f, -0.03f); r.ShinL = P("ShinL", r.ThighL, 0f, -0.4f); r.ThighR = P("ThighR", r.Pelvis, 0.1f, -0.03f); r.ShinR = P("ShinR", r.ThighR, 0f, -0.4f);
            r.ArmL = P("ArmL", r.Torso, -0.2f, 0.32f); r.ForearmL = P("ForearmL", r.ArmL, 0f, -0.28f); r.ArmR = P("ArmR", r.Torso, 0.2f, 0.32f); r.ForearmR = P("ForearmR", r.ArmR, 0f, -0.28f);
            return r;
        }

        [Test]
        public void EveryFallEndsLyingStillOnTheTurf()
        {
            var rng = new System.Random(5); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int still = 0; const int count = 60;
            for (int n = 0; n < count; n++)
            {
                var rig = Rig(); rig.Pelvis.rotation = Quaternion.Euler(R(-50f, 60f), R(0f, 360f), R(-40f, 40f));
                var b = new FallingBody(); var w = new BodyWorld(); w.Falling.Add(b);
                b.Begin(rig, new Vector3(R(-7f, 7f), 0f, R(-7f, 7f)), R(0f, 1f), n % 2 == 0);
                b.Home = rig.Pelvis.position; b.Leash = 9f;
                b.Hit(new Vector3(R(-6f, 6f), R(0f, 1f), R(-6f, 6f)), R(0f, 1f), R(0f, 1f), R(0f, 0.5f), 0.5f);
                for (int f = 0; f < 110; f++)
                {
                    w.Step(1f / 60f);
                    for (int i = 0; i < FallingBody.N; i++)
                    {
                        Assert.IsFalse(float.IsNaN(b.P[i].x + b.P[i].y + b.P[i].z), "a joint blew up");
                        Assert.Greater(b.P[i].y, 0.02f, "through the turf");
                        Assert.Less(b.P[i].y, 3f, "launched into the air");
                    }
                }
                float top = 0f; for (int i = 0; i < FallingBody.N; i++) top = Mathf.Max(top, b.P[i].y);
                if (top < 0.6f && b.Velocity.magnitude < 0.8f) still++;
                Vector3 thigh = b.P[FallingBody.KnL] - b.P[FallingBody.HipL];
                Assert.AreEqual(0.4f, thigh.magnitude, 0.06f, "his leg stretched");
            }
            Assert.GreaterOrEqual(still, count - 4, "men still up or rolling 1.8 s after going down");
        }

        [Test]
        public void StoppedShortStaysShort()
        {
            var rig = Rig(); var b = new FallingBody(); var w = new BodyWorld(); w.Falling.Add(b);
            b.Begin(rig, new Vector3(0f, 0f, 7f), 0.4f, true); b.Home = rig.Pelvis.position; b.Leash = 9f;
            b.PlaneZ = 0.9f; b.PlaneDir = 1;
            for (int f = 0; f < 90; f++) w.Step(1f / 60f);
            for (int i = 0; i < FallingBody.N; i++) Assert.Less(b.P[i].z, 1.15f, "slid over the goal line after he was ruled short");
        }
    }
}
