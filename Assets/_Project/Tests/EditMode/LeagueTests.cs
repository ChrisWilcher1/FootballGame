using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>The original league, its generated logos, helmets and play diagrams.</summary>
    public class LeagueTests
    {
        [Test]
        public void AllTeamsBuildWithUniqueIdentity()
        {
            var abbrs = new HashSet<string>();
            for (int i = 0; i < League.Teams.Length; i++)
            {
                var t = League.Build(i, 7u + (uint)i);
                Assert.IsNotNull(t.Style);
                Assert.AreEqual(7, t.Offense.Length);
                Assert.AreEqual(7, t.Defense.Length);
                Assert.IsTrue(abbrs.Add(t.Abbr), "duplicate abbreviation " + t.Abbr);
                foreach (char c in t.Style.Mono + t.Style.Name.ToUpperInvariant())
                    Assert.IsTrue(BlockFont.Inside(c, 0.5f, 0.5f) || c == ' ' || HasGlyph(c), "no glyph for " + c);
            }
        }

        static bool HasGlyph(char c)
        {
            for (float u = 0.1f; u < 1f; u += 0.2f)
                for (float v = 0.07f; v < 1f; v += 0.14f)
                    if (BlockFont.Inside(c, u, v)) return true;
            return false;
        }

        [Test]
        public void LogosHaveOpaqueCenterAndClearCorners()
        {
            foreach (var s in League.Teams)
            {
                // the painted fallback is 64 px when asked; the mascot emblems come at their own size (512 px)
                var tex = LogoPainter.Texture(s, 64);
                int w = tex.width, h = tex.height;
                float center = 0f;
                for (int j = -2; j <= 2; j++)
                    for (int i = -2; i <= 2; i++)
                        center = Mathf.Max(center, tex.GetPixel(w / 2 + i * w / 40, h / 2 + j * h / 40).a);
                Assert.Greater(center, 0.9f, s.Name);
                Assert.Less(tex.GetPixel(0, h - 1).a, 0.1f, s.Name);
            }
        }

        [Test]
        public void HelmetMeshFacesOutward()
        {
            var m = LogoPainter.HelmetMesh();
            var v = m.vertices; var n = m.normals;
            int outward = 0;
            for (int i = 0; i < v.Length; i++) if (Vector3.Dot(v[i], n[i]) > 0) outward++;
            Assert.Greater(outward, v.Length * 0.95f);
        }

        [Test]
        public void EveryPlayAndCallHasADiagram()
        {
            foreach (var p in Playbook.Plays) Assert.IsNotNull(PlayArt.Offense(p), p.Id);
            foreach (var c in DefenseCalls.Calls) Assert.IsNotNull(PlayArt.Defense(c), c.Id);
        }
    }
}
