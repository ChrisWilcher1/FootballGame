using System.Collections.Generic;
using System.Linq;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Blocks, pressures, stuffed runs, tackles beaten, contested catches and scrambles are counted for the men who did them,
    /// and agree with the box score. That counting changes nothing in the play is what the stored answers in
    /// <see cref="DeterminismTests"/> check.
    /// </summary>
    public class WorkTests
    {
        static WorkLine Of(Match m, IEnumerable<RosterSpot> men) { var w = new WorkLine(); foreach (var s in men) w.Add(m.Stats.WorkOf(s)); return w; }
        static StatLine Box(Match m, IEnumerable<RosterSpot> men) { var l = new StatLine(); foreach (var s in men) l.Add(m.Stats.For(s)); return l; }

        [Test]
        public void TheWorkIsCountedAndAgreesWithTheBoxScore()
        {
            var all = new WorkLine(); var line = new WorkLine(); int missed = 0, broke = 0;
            for (int g = 0; g < 24; g++)   // 24 games: in 8 there was sometimes no scramble at all
            {
                var teams = new[] { League.Build(g % 6, (uint)(g * 7 + 1)), League.Build((g + 3) % 6, (uint)(g * 13 + 5)) };
                var m = new Match(teams[0], teams[1], (uint)(1000 + g * 77), human: -1);
                for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) m.Tick(default, 1.0 / 60);
                Assert.AreEqual(Phase.Final, m.Phase, "game finished");
                for (int s = 0; s < 2; s++)
                {
                    var offense = teams[s].Offense.Append(teams[s].TightEnd).ToArray();   // the tight end comes in for a receiver
                    var off = Of(m, offense); var def = Of(m, teams[s].Defense); var box = Box(m, offense); var theirs = Box(m, teams[1 - s].Defense);
                    foreach (var spot in offense)
                    {
                        var w = m.Stats.WorkOf(spot); var b = m.Stats.For(spot);
                        Assert.LessOrEqual(w.PassHeld, w.PassBlocks); Assert.LessOrEqual(w.RunHeld, w.RunBlocks); Assert.LessOrEqual(w.Opened, w.RunHeld);
                        Assert.LessOrEqual(w.PassBlocks + w.RunBlocks, m.Totals[s].Plays, "one block a play at most");
                        Assert.LessOrEqual(w.Contested, b.Rec, "contested catches are catches"); Assert.LessOrEqual(w.Scrambles, b.Car, "scrambles are runs");
                        Assert.AreEqual(0, w.Pressures + w.Stuffs, "the offense doesn't rush or stuff");
                    }
                    Assert.AreEqual(0, def.PassBlocks + def.RunBlocks + def.Contested + def.Scrambles + def.Broken + def.Moves, "nor does the defense block");
                    Assert.LessOrEqual(def.Stuffs, Box(m, teams[s].Defense).Tkl, "a stuffed run is a tackle");
                    missed += theirs.Miss; broke += off.Broken + off.Moves;
                    all.Add(off); all.Add(def);
                    for (int i = 0; i <= (int)OffRole.RG; i++) line.Add(m.Stats.WorkOf(teams[s].Offense[i]));
                }
            }
            // the rest of the missed tackles are on men running back an interception
            Assert.That(broke, Is.InRange(missed * 0.9, missed), "every tackle beaten is somebody's miss");
            TestContext.WriteLine($"a team a game: pass blocks {all.PassBlocks / 48.0:F1} held {all.PassHeld / 48.0:F1}, run blocks {all.RunBlocks / 48.0:F1} held {all.RunHeld / 48.0:F1} opened {all.Opened / 48.0:F1}, pressures {all.Pressures / 48.0:F1}, stuffs {all.Stuffs / 48.0:F1}, broken {all.Broken / 48.0:F1}, moves {all.Moves / 48.0:F1}, contested {all.Contested / 48.0:F1}, scrambles {all.Scrambles / 48.0:F1}");
            foreach (var (what, n) in new[] { ("held pass blocks", all.PassHeld), ("held run blocks", all.RunHeld), ("opened runs", all.Opened), ("pressures", all.Pressures), ("stuffs", all.Stuffs), ("broken tackles", all.Broken), ("moves", all.Moves), ("contested catches", all.Contested), ("scrambles", all.Scrambles) })
                Assert.Greater(n, 0, what + " are counted");
            Assert.Greater(line.PassBlocks + line.RunBlocks, (all.PassBlocks + all.RunBlocks) / 2, "the line does most of the blocking");
            Assert.Less(line.PassHeld, line.PassBlocks, "some blocks are beaten"); Assert.Less(line.RunHeld, line.RunBlocks);
        }
    }
}
