using System;
using System.Collections.Generic;
using FootballGame.Sim.Players;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 26 (Chris): the other team ran a fumble back for a touchdown and HIS team celebrated. The game asks the match who
    /// scored the moment the score is announced, before the points are on the board: it has to name the right side then.
    /// </summary>
    public class ScoringTeamTests
    {
        const double Dt = 1.0 / 60;

        static Match NewGame(int seed) =>
            new Match(League.Build(seed % League.Teams.Length, (uint)seed), League.Build((seed + 3) % League.Teams.Length, (uint)seed + 9), (uint)(seed * 77 + 1), Difficulty.Pro, -1);

        /// <summary>Plays on until the points go up and says who got them (-1: nobody).</summary>
        static int WhoGotThePoints(Match m, int h, int a)
        {
            for (int t = 0; t < 60 * 10; t++)
            {
                if (m.Score.H != h) return 0;
                if (m.Score.A != a) return 1;
                m.Tick(new MatchInput { Snap = true }, Dt); m.Events.Clear();
            }
            return -1;
        }

        [Test]
        public void ADefenderRunningItBackScoresForHisOwnTeam([Values(0, 1)] int offense)
        {
            var m = NewGame(5);
            int scored = -1; Player carrier = null;
            for (int t = 0; t < 60 * 60 * 30 && scored < 0 && m.Phase != Phase.Final; t++)
            {
                if (carrier == null && m.Phase == Phase.Live && m.Kick == KickKind.None && m.Conv == ConvType.None && m.Poss == offense && m.PlayT > 0.3 && m.Ball.Holder != null && m.Ball.Holder.Offense)
                {
                    // the ball is his, a step from the goal line he is running at
                    m.Ball.Holder.B.Carrying = false;
                    carrier = m.Def[5];
                    carrier.B.X = 0; carrier.B.Z = 0.1; carrier.B.Vx = 0; carrier.B.Vz = -7; carrier.B.Carrying = true;
                    m.Ball.Holder = carrier;
                }
                m.Tick(new MatchInput { Snap = true }, Dt);
                foreach (var e in m.Events)
                    if (carrier != null && e.Kind == EvKind.Score) { Assert.AreEqual("TOUCHDOWN!", e.Text); Assert.AreEqual(End.DefTouchdown, m.LastEnd); scored = m.ScoringTeam; }
                m.Events.Clear();
            }
            Assert.AreEqual(1 - offense, scored, "the touchdown belongs to the defense");
            Assert.AreEqual(carrier.TeamIdx, scored, "and to the team of the man with the ball: he is the one who dances");
            Assert.AreEqual(scored, WhoGotThePoints(m, m.Score.H, m.Score.A));
        }

        [Test]
        public void EveryScoreIsAnnouncedForTheTeamThatGetsThePoints()
        {
            var seen = new Dictionary<End, int>();
            for (int seed = 1; seed <= 16; seed++)
            {
                var m = NewGame(seed);
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    m.Tick(new MatchInput { Snap = true }, Dt);
                    int team = -1;
                    foreach (var e in m.Events) if (e.Kind == EvKind.Score) team = m.ScoringTeam;
                    m.Events.Clear();
                    if (team < 0) continue;
                    var how = m.LastEnd;
                    Assert.AreEqual(WhoGotThePoints(m, m.Score.H, m.Score.A), team, $"seed {seed}: {m.ResultText}");
                    seen[how] = seen.TryGetValue(how, out int n) ? n + 1 : 1;
                }
            }
            foreach (var k in seen) TestContext.WriteLine($"{k.Key}: {k.Value}");
            Assert.Greater(seen.TryGetValue(End.Touchdown, out int tds) ? tds : 0, 20);
            Assert.Greater(seen.TryGetValue(End.FieldGoal, out int fgs) ? fgs : 0, 0);
        }
    }
}
