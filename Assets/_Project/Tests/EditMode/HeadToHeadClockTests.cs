using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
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

        /// <summary>Runs a game both CPUs play (calls included) until <paramref name="stop"/>.</summary>
        static bool RunUntil(MatchSession s, System.Func<Match, bool> stop, double snapAt = 1.2)
        {
            var r = new FootballGame.Sim.Core.SimRandom(5);
            for (int t = 0; t < (int)(3000 / MatchSession.Dt) && s.Match.Phase != Phase.Final; t++)
            {
                var m = s.Match;
                if (stop(m)) return true;
                if (m.NeedConvChoice) s.Apply(new NetCommand { Kind = CmdKind.Conv, Side = (byte)m.Poss, Id = "1" });
                if (m.NeedOffenseCall) s.Apply(new NetCommand { Kind = CmdKind.Offense, Side = (byte)m.Poss, Id = Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id });
                if (m.NeedDefenseCall) s.Apply(new NetCommand { Kind = CmdKind.Defense, Side = (byte)(1 - m.Poss), Id = DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id });
                var i = new MatchInput { Auto = true, Snap = m.Phase == Phase.PreSnap && m.PhaseT >= snapAt };
                s.Apply(new NetCommand { Kind = CmdKind.Input, Side = 0, Input = i });
                s.Apply(new NetCommand { Kind = CmdKind.Input, Side = 1, Input = i });
                s.Step(); m.Events.Clear();
            }
            return false;
        }

        [Test]
        public void TheTryIsTwoCallsWithAPlayClockEach()
        {
            var s = Versus(51);
            Assert.IsTrue(RunUntil(s, m => m.NeedConvChoice), "a touchdown was scored");
            for (int t = 0; t < (int)(8 / MatchSession.Dt); t++) { s.Step(); s.Match.Events.Clear(); }
            Assert.IsTrue(s.Match.NeedConvChoice);
            Assert.IsFalse(s.Match.NeedDefenseCall, "the defense waits to hear 1 or 2 points");
            s.Apply(new NetCommand { Kind = CmdKind.Conv, Side = (byte)s.Match.Poss, Id = "2" });
            Assert.IsTrue(s.Match.NeedOffenseCall, "the scorer calls the try");
            Assert.IsTrue(s.Match.NeedDefenseCall, "and the defense answers");
            Assert.AreEqual(Match.CallLimit, s.Match.CallClockLeft, 0.05, "with a full play clock");
        }

        [Test]
        public void AnOnlineGameEndsInATieAfterTheLastOvertime()
        {
            foreach (var (versus, period, final) in new[] { (true, Match.OnlineOvertimes, false), (true, Match.OnlineOvertimes + 1, true), (false, Match.OnlineOvertimes + 1, false) })
            {
                var m = new Match(League.Build(2, 11), League.Build(6, 12), 57, Difficulty.Pro, 0, versus);
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                AfterResult? next = new AfterResult { Score = m.Score, Ot = new OTState { Active = true, Period = period }, Next = NextKind.Drive, NextStart = 50 };
                typeof(Match).GetField("_after", F).SetValue(m, next);
                typeof(Match).GetMethod("NextAfterPlay", F).Invoke(m, null);
                Assert.AreEqual(final, m.Phase == Phase.Final, $"versus {versus}, overtime {period}");
                if (final) Assert.AreEqual("tie", m.WhyFinal);
            }
        }

        [Test]
        public void AKickFormationGivesTheDefenseTimeToChangeItsUnitRealOrFake()
        {
            foreach (var play in new[] { "punt", "fakepuntrun", "fg", "fakefgpass" })
            {
                var s = Versus(59);
                bool punt = play.Contains("punt");
                Assert.IsTrue(RunUntil(s, x => x.Phase == Phase.PlayCall && x.NeedOffenseCall && x.NeedDefenseCall && x.Conv == ConvType.None));
                var m = s.Match;
                m.SetSituation(4, punt ? 40 : 80, punt ? 48 : 88);
                byte off = (byte)m.Poss, def = (byte)(1 - m.Poss);
                s.Apply(new NetCommand { Kind = CmdKind.Offense, Side = off, Id = play });
                s.Apply(new NetCommand { Kind = CmdKind.Defense, Side = def, Id = punt ? "puntret" : "fgsafe" });
                while (m.Phase == Phase.PlayCall) s.Step();
                Assert.AreEqual(punt ? KickKind.Punt : KickKind.FieldGoal, m.LooksLike, play + ": the defense sees a kick formation");
                bool real = m.Kick != KickKind.None;
                s.Apply(new NetCommand { Kind = CmdKind.Input, Side = off, Input = real ? new MatchInput { KickGo = true, KickPower = 0.8 } : new MatchInput { Snap = true } });
                s.Step();
                s.Apply(new NetCommand { Kind = CmdKind.Input, Side = off, Input = new MatchInput() });
                int ticks = 1;
                while (m.Phase == Phase.PreSnap && ticks < 900)
                {
                    if (ticks == 180) { s.Apply(new NetCommand { Kind = CmdKind.Audible, Side = def, Id = punt ? "puntblock" : "fgblock" }); Assert.AreEqual(StMode.Block, m.Call.St, play + ": it checks into the block"); }
                    s.Step(); ticks++;
                }
                Assert.AreEqual(Match.KickLook, ticks * MatchSession.Dt, 0.1, play + ": the early kick or snap waits for the defense's look");
            }
        }

        [Test]
        public void AnEarlySnapWaitsUntilTheDefenseHasSeenTheFormation()
        {
            var s = Versus(53);
            Assert.IsTrue(RunUntil(s, m => m.Phase == Phase.PreSnap && m.Kick == KickKind.None));
            var m0 = s.Match;
            s.Apply(new NetCommand { Kind = CmdKind.Input, Side = (byte)m0.Poss, Input = new MatchInput { Snap = true } });
            s.Step();
            s.Apply(new NetCommand { Kind = CmdKind.Input, Side = (byte)m0.Poss, Input = new MatchInput() });
            Assert.AreEqual(Phase.PreSnap, m0.Phase);
            int ticks = 0;
            while (m0.Phase == Phase.PreSnap && ticks < 600) { s.Step(); ticks++; }
            Assert.AreEqual(Match.SetTime, ticks * MatchSession.Dt, 0.1, "the early tap snaps it as soon as both teams are set");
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
