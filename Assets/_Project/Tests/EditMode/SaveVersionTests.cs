using System.Collections.Generic;
using System.IO;
using FootballGame.Game;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>
    /// The rules version (Match.RulesVersion) and each kind of saved file, one by one: a half-finished game (ResumeStore)
    /// must be refused after a rules change; a career save holds results, not inputs, and must not care. Tapes and match
    /// logs are in TackleTimingTests.
    /// </summary>
    public class SaveVersionTests
    {
        static string Dir => Path.Combine(Application.temporaryCachePath, "save_version_test");

        [SetUp] public void Use() { Directory.CreateDirectory(Dir); ResumeStore.PathOverride = Dir; CareerSession.PathOverride = Path.Combine(Dir, "career.json"); ResumeStore.Clear(); CareerSession.Delete(); }
        [TearDown] public void Drop() { ResumeStore.Clear(); CareerSession.Delete(); ResumeStore.PathOverride = null; CareerSession.PathOverride = null; }

        static MatchTape Tape()
        {
            var tape = new MatchTape(); var m = new Match(League.Build(2, 4), League.Build(5, 9), 1, human: 0);
            for (int i = 0; i < 30; i++) tape.Tick(m, default, 1.0 / 60);
            return tape;
        }

        static void SetRules(int rules)
        {
            string f = Path.Combine(Dir, "resume.tape"); var b = File.ReadAllBytes(f);
            Assert.AreEqual(Match.RulesVersion, b[4], "where the rules number is");
            b[4] = (byte)rules; File.WriteAllBytes(f, b);
        }

        [Test]
        public void AHalfFinishedGameResumesOnlyUnderItsOwnRules()
        {
            var info = new ResumeInfo { Seed = 1, Home = 2, Away = 5, Build = ResumeStore.BuildId, Ticks = 30 };
            ResumeStore.Save(info, Tape());
            Assert.IsTrue(ResumeStore.Load(out var back, out var tape), "this build's own game comes back"); Assert.AreEqual(30, tape.Ticks); Assert.AreEqual(1u, back.Seed);
            foreach (int rules in new[] { 1, 2, Match.RulesVersion + 1 })
            {
                ResumeStore.Save(info, Tape()); SetRules(rules);
                Assert.IsFalse(ResumeStore.Load(out _, out tape), $"rules {rules} is refused even if the build matches"); Assert.IsNull(tape);
                Assert.IsFalse(ResumeStore.Has, "and not offered again");
            }
            info.Build = "an older build"; ResumeStore.Save(info, Tape());
            Assert.IsNull(ResumeStore.Peek(), "no RESUME card for another build's game"); Assert.IsFalse(ResumeStore.Load(out _, out _));
        }

        [Test]
        public void ACareerDoesNotDependOnTheRulesVersion()
        {
            var p = new CreatedPlayer { First = "Save", Last = "Test", Number = 21, Pos = CareerPos.WR, Skin = 2 };
            var s = CareerRules.NewCareer(p, new Dictionary<Rating, int> { { CareerRules.KeyRatings(CareerPos.WR)[0], 6 } }, 4242, 2);
            CareerRules.RecordGame(s, 21, 14, null);
            CareerSession.Save = s; CareerSession.Write();
            string file = File.ReadAllText(CareerSession.PathOverride);
            Assert.IsFalse(file.Contains("\"Rules\""), "no simulation rules number in a career");
            // a half-finished career game from other rules is dropped; the career next to it is not touched
            ResumeStore.Save(new ResumeInfo { Career = true, Build = ResumeStore.BuildId, Squad = ResumeStore.SquadOf(s) }, Tape()); SetRules(2);
            Assert.IsFalse(ResumeStore.Load(out _, out _));
            Assert.AreEqual(file, File.ReadAllText(CareerSession.PathOverride));
            CareerSession.Save = null;
            var back = CareerSession.Load();
            Assert.IsNotNull(back); Assert.AreEqual(1, back.Games); Assert.AreEqual(file, JsonUtility.ToJson(back), "loaded whole");
            Assert.IsNotNull(CareerRules.Next(back), "and the next game is ready");
        }
    }
}
