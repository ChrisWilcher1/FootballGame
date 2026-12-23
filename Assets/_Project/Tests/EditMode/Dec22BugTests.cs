using System;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Bugs found by playing thousands of random plays (Dec 22): each of these happened in the game before.</summary>
    public class Dec22BugTests
    {
        const double Dt = 1.0 / 60;

        static Match NewGame(int seed, int human) =>
            new Match(League.Build(seed % League.Teams.Length, (uint)seed), League.Build((seed + 3) % League.Teams.Length, (uint)seed + 9), (uint)(seed * 77 + 1), Difficulty.Pro, human);

        static void Calls(Match m, Random r)
        {
            if (m.NeedConvChoice) m.ChooseConversion(false);
            if (m.NeedOffenseCall) m.ChooseOffense(Playbook.Plays[r.Next(Playbook.Plays.Length)].Id);
            if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[r.Next(DefenseCalls.Calls.Length)].Id);
        }

        [Test]
        public void APressStaysOnThePlayItWasMadeOn()
        {
            int pressed = 0, plays = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var m = NewGame(seed, 0); var r = new Random(seed);
                int play = 0; bool live = false;
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    Calls(m, r);
                    bool odd = play % 2 == 1;
                    var i = new MatchInput { Snap = true, Pick = odd && m.Phase == Phase.Live && m.Ball.Fl != null };
                    if (i.Pick) pressed++;
                    m.Tick(i, Dt);
                    foreach (var e in m.Events) if (e.Text == "WENT FOR THE PICK!") Assert.IsTrue(odd, $"seed {seed}: he went for a pick nobody pressed on this play");
                    m.Events.Clear();
                    if (m.Phase == Phase.Live && !live) { play++; plays++; }
                    live = m.Phase == Phase.Live;
                }
            }
            Assert.Greater(pressed, 100); Assert.Greater(plays, 200);
        }

        [Test]
        public void AManDownWithTheBallEndsThePlay_AndHandoffsAreClose()
        {
            int handoffs = 0;
            for (int seed = 1; seed <= 24; seed++)
            {
                var m = NewGame(seed, seed % 2); var r = new Random(seed); MatchInput stick = default;
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    Calls(m, r);
                    if (r.Next(20) == 0) { double a = r.NextDouble() * 6.283; stick.MoveX = Math.Cos(a); stick.MoveZ = Math.Sin(a); }
                    var i = stick;
                    i.Snap = true; i.Dive = r.Next(12) == 0; i.Action = r.Next(12) == 0; i.Pick = r.Next(12) == 0; i.PassX = r.Next(40) == 0; i.PassZ = r.Next(40) == 0;
                    var had = m.Ball.Holder; bool wasLive = m.Phase == Phase.Live, wasHanded = m.Handed, pitch = m.PitchU >= 0;
                    m.Tick(i, Dt); m.Events.Clear();
                    if (m.Phase != Phase.Live || !wasLive) continue;
                    var h = m.Ball.Holder;
                    Assert.IsFalse(h != null && h == had && h.B.Down, $"seed {seed} tick {m.TickNo}: {h?.Label} is on the ground with the ball and the play is still going");
                    if (m.Ball.Loose && m.Ball.LooseT > 0.6) Assert.Less(Math.Abs(m.Ball.X), FootballGame.Sim.Core.Field.HalfWidth + 1.5, "a loose ball over the sideline is dead (an incomplete pass is over in 0.55 s anyway)");
                    if (m.Handed && !wasHanded && !pitch && m.Kick == KickKind.None && m.Play.Fake == FakeKind.None && !m.QB.B.Down)
                    {
                        handoffs++;
                        double gap = Math.Sqrt(Math.Pow(h.B.X - m.QB.B.X, 2) + Math.Pow(h.B.Z - m.QB.B.Z, 2));
                        // backed up on his own goal line the back starts behind the end line: leave those out
                        if (m.Los > 8 && m.Play.Id != "draw") Assert.Less(gap, 2.3, $"seed {seed}: {m.Play.Id} handed across {gap:0.0} yards");
                    }
                }
            }
            Assert.Greater(handoffs, 100);
        }

        [Test]
        public void Overtime_ALeadAfterBothTeamsHadTheBallWins()
        {
            var (ot, first, _) = ArcadeRules.Overtime(0, new Score { H = 14, A = 14 });
            // the away side scores a touchdown and the point; the home side answers with a field goal only
            var a = ArcadeRules.After(new AfterInput { Off = first, Conv = ConvType.One, ConvGood = true, Score = new Score { H = 14, A = 21 }, Ot = ot });
            Assert.IsFalse(a.Final);
            var b = ArcadeRules.After(new AfterInput { Off = 1 - first, End = PossEnd.FG, Score = a.Score, Ot = a.Ot });
            Assert.IsTrue(b.Final, "21-17 after a possession each is a win, not another overtime");
            Assert.AreEqual("ot_final", b.Why);
        }

        [Test]
        public void Career_ArrivalScenesHappenOncePerLeague()
        {
            var s = CareerRules.NewCareer(new CreatedPlayer { Pos = CareerPos.WR }, null, 77);
            s.TierNo = 3; s.League = CareerRules.NewLeague(3, s.Season, s.Seed);
            var good = new StatLine { Tgt = 6, Rec = 5, RecYd = 90, RecTd = 1 };
            for (int season = 0; season < 3; season++)
            {
                int dinners = 0;
                while (CareerRules.Next(s) != null)
                {
                    CareerRules.RecordGame(s, 21, 14, good);
                    if (s.HasStory && s.Story.Id == "arc_pro_0") dinners++;
                    CareerRise.ApplyStory(s, 0);
                }
                Assert.AreEqual(season == 0 ? 1 : 0, dinners, "rookie dinner, pro season " + (season + 1));
                CareerRules.NextSeason(s);
            }
        }
    }
}
