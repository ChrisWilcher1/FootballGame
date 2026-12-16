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
                var tex = LogoPainter.Texture(s, 64);
                Assert.Greater(tex.GetPixel(32, 32).a, 0.9f, s.Name);
                Assert.Less(tex.GetPixel(0, 63).a, 0.1f, s.Name);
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
