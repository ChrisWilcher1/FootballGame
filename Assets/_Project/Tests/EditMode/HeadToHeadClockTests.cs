using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Head-to-head (Dec 17): a play clock that calls a play for you, and a forfeit for sitting idle.</summary>
    public class HeadToHeadClockTests
    {
        static MatchSession Versus(uint seed) =>
            new MatchSession(new MatchSetup { Seed = seed, Home = 2, Away = 6, HomeSeed = 11, AwaySeed = 12, Difficulty = Difficulty.Pro, Human = 0, Versus = true });

        [Test]
        public void TheGameCallsAPlayWhenThePlayClockRunsOut()
        {
            var s = Versus(41);
            int limit = (int)((Match.CallLimit + 1) / MatchSession.Dt);
            bool sawCall = false, leftCall = false;
            for (int t = 0; t < limit * 12 && !leftCall; t++)
            {
                if (s.Match.Phase == Phase.PlayCall && (s.Match.NeedOffenseCall || s.Match.NeedDefenseCall))
                {
                    sawCall = true;
                    Assert.LessOrEqual(s.Match.CallClockLeft, Match.CallLimit);
                    Assert.GreaterOrEqual(s.Match.CallClockLeft, 0);
                }
                else if (sawCall && s.Match.Phase != Phase.PlayCall) leftCall = true;
                // both sides keep wiggling the stick: active, just never calling
                var wiggle = new MatchInput { MoveX = (t / 30) % 2 == 0 ? 0.5 : -0.5, Snap = s.Match.Phase == Phase.PreSnap && s.Match.PhaseT > 1 };
                s.Apply(new NetCommand { Kind = CmdKind.Input, Side = 0, Input = wiggle });
                s.Apply(new NetCommand { Kind = CmdKind.Input, Side = 1, Input = wiggle });
                s.Step();
                s.Match.Events.Clear();
            }
            Assert.IsTrue(sawCall, "a human call was owed");
            Assert.IsTrue(leftCall, "the play clock ran out and the game called the plays");
            Assert.AreEqual(-1, s.Match.ForfeitSide, "moving players never forfeit");
        }

        [Test]
        public void SittingIdleForfeitsTheGame()
        {
            var s = Versus(43);
            int cap = (int)(400 / MatchSession.Dt);
            for (int t = 0; t < cap && s.Match.Phase != Phase.Final; t++)
            {
                // home plays (moves every tick); away never touches the phone
                s.Apply(new NetCommand { Kind = CmdKind.Input, Side = 0, Input = new MatchInput { Auto = true, Snap = s.Match.Phase == Phase.PreSnap && s.Match.PhaseT > 1 } });
                if (s.Match.Phase == Phase.PlayCall && s.Match.NeedOffenseCall && s.Match.Poss == 0) s.Apply(new NetCommand { Kind = CmdKind.Offense, Side = 0, Id = Playbook.Plays[0].Id });
                if (s.Match.Phase == Phase.PlayCall && s.Match.NeedDefenseCall && s.Match.Poss == 1) s.Apply(new NetCommand { Kind = CmdKind.Defense, Side = 0, Id = DefenseCalls.Calls[0].Id });
                s.Step();
                s.Match.Events.Clear();
            }
            Assert.AreEqual(Phase.Final, s.Match.Phase, "the idle player's game ends");
            Assert.AreEqual(1, s.Match.ForfeitSide, "the idle side forfeits");
            Assert.AreEqual("FORFEIT", s.Match.WhyFinal);
        }

        [Test]
        public void OfflineGamesHaveNoClockAndNoForfeit()
        {
            var s = new MatchSession(new MatchSetup { Seed = 47, Home = 2, Away = 6, HomeSeed = 11, AwaySeed = 12, Difficulty = Difficulty.Pro, Human = 0 });
            for (int t = 0; t < (int)(120 / MatchSession.Dt); t++) { s.Step(); s.Match.Events.Clear(); }
            Assert.AreEqual(-1, s.Match.ForfeitSide);
            Assert.AreEqual(-1, s.Match.CallClockLeft);
        }
    }
}
