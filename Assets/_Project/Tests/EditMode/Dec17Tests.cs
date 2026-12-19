using System;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 17 list: kicks fielded in the end zone are live (stand still to kneel), the human calls his own fair catch,
    /// the carrier dive, defensive audibles, the human keeps his man after a pick, and the new input bit on the wire.
    /// </summary>
    public class Dec17Tests
    {
        const double Dt = 1.0 / 60;
        static Match Human(uint seed) => new Match(League.Build(1, seed), League.Build(6, seed + 5), seed, human: 0);

        static void Calls(Match m, string off = "curl")
        {
            if (m.Phase != Phase.PlayCall) return;
            if (m.NeedConvChoice) m.ChooseConversion(false);
            if (m.NeedOffenseCall) m.ChooseOffense(off);
            if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[0].Id);
        }

        [Test]
        public void DiveSurvivesTheWireAndTape()
        {
            Assert.IsTrue(InputCodec.Quantize(new MatchInput { Dive = true }).Dive);
            Assert.IsFalse(InputCodec.Quantize(new MatchInput { Slide = true, Pick = true }).Dive);
            Assert.IsTrue(InputCodec.Quantize(new MatchInput { Dive = true, Slide = true }).Slide);
        }

        /// <summary>A kickoff the human fields in his end zone: nothing happens at the catch; standing still he takes a knee.</summary>
        [Test]
        public void EndZoneCatchIsLiveAndKneelsWhenStill()
        {
            int fielded = 0, kneels = 0, ranOut = 0;
            for (uint g = 0; g < 10 && (kneels == 0 || ranOut == 0); g++)
            {
                var m = Human(300 + g * 13);
                bool run = g % 2 == 1;
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    Calls(m);
                    bool ours = m.Kick == KickKind.Kickoff && m.Poss == 0;
                    var inp = new MatchInput { Snap = true, Auto = !ours };
                    var r = m.Returner;
                    if (ours && m.Phase == Phase.Live && m.Ball.Holder == r && r != null && run) inp.MoveZ = 1;
                    bool before = ours && m.Phase == Phase.Live && m.Ball.Holder == null;
                    m.Tick(inp, Dt);
                    if (before && m.Ball.Holder == r && r != null && r.B.Z < 0)
                    {
                        fielded++;
                        Assert.AreEqual(Phase.Live, m.Phase, "a kick fielded in the end zone is not an instant touchback");
                        Assert.IsTrue(m.ReturnerInEndZone);
                        double t0 = m.PlayT;
                        while (m.Phase == Phase.Live && m.PlayT - t0 < 6) { m.Tick(new MatchInput { MoveZ = run ? 1 : 0 }, Dt); m.Events.Clear(); }
                        if (!run && m.LastEnd == End.Touchback) { kneels++; Assert.GreaterOrEqual(m.PlayT - t0, Match.KneelAfter - 0.05, "he waits before he kneels"); }
                        if (run && m.ResultText != "TOUCHBACK") ranOut++;
                    }
                    m.Events.Clear();
                }
            }
            Assert.Greater(fielded, 0, "some kickoffs come down in the end zone");
            Assert.Greater(kneels, 0, "standing still in the end zone takes a knee");
            Assert.Greater(ranOut, 0, "running it out is a return");
        }

        /// <summary>Chris (Dec 17): running out the back of the end zone with a kickoff ends the play at once (touchback).</summary>
        [Test]
        public void OutTheBackOfTheEndZoneIsATouchback()
        {
            int outs = 0;
            for (uint g = 0; g < 12 && outs < 2; g++)
            {
                var m = Human(300 + g * 13);
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final && outs < 2; t++)
                {
                    Calls(m);
                    bool ours = m.Kick == KickKind.Kickoff && m.Poss == 0;
                    var r = m.Returner;
                    bool before = ours && m.Phase == Phase.Live && m.Ball.Holder == null;
                    m.Tick(new MatchInput { Snap = true, Auto = !ours }, Dt);
                    if (before && m.Ball.Holder == r && r != null && r.B.Z < 0)
                    {
                        double t0 = m.PlayT, minZ = 0;
                        while (m.Phase == Phase.Live && m.PlayT - t0 < 6) { m.Tick(new MatchInput { MoveZ = -1, Turbo = true }, Dt); minZ = Math.Min(minZ, r.B.Z); m.Events.Clear(); }
                        Assert.AreNotEqual(Phase.Live, m.Phase, "the play ends");
                        Assert.Greater(minZ, -FootballGame.Sim.Core.Field.EndZoneDepth - 0.6, "he never gets far past the end line");
                        Assert.AreEqual("TOUCHBACK", m.ResultText);
                        outs++;
                    }
                    m.Events.Clear();
                }
            }
            Assert.Greater(outs, 0, "some kickoffs come down in the end zone");
        }

        /// <summary>A human punt returner is never fair caught for him: only his FAIR CATCH call does it.</summary>
        [Test]
        public void HumanCallsHisOwnFairCatch()
        {
            int punts = 0, fairs = 0, called = 0;
            for (uint g = 0; g < 12 && punts < 6; g++)
            {
                var m = Human(900 + g * 31);
                bool call = g % 2 == 0;
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    Calls(m);
                    bool ours = m.Kick == KickKind.Punt && m.Poss == 1;
                    var inp = new MatchInput { Snap = true, Auto = !ours };
                    if (ours && call && m.Phase == Phase.Live && m.Kicked && m.Ball.Holder == null) inp.Catch = 2;
                    m.Tick(inp, Dt);
                    foreach (var e in m.Events) if (e.Kind == EvKind.Whistle && ours) { punts++; if (m.ResultText == "FAIR CATCH") { fairs++; if (call) called++; } }
                    m.Events.Clear();
                }
            }
            Assert.Greater(punts, 0, "the CPU punts to the human");
            Assert.AreEqual(fairs, called, "no fair catch the human didn't call");
        }

        [Test]
        public void CarrierDiveEndsThePlayAFewYardsOn()
        {
            int dives = 0;
            for (uint g = 0; g < 4 && dives < 3; g++)
            {
                var m = Human(50 + g);
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final && dives < 3; t++)
                {
                    Calls(m, "dive");
                    bool off = m.Poss == 0 && m.Kick == KickKind.None && m.Conv == ConvType.None;
                    var inp = new MatchInput { Snap = true, Auto = !off };
                    var h = m.Ball.Holder;
                    if (off && m.Phase == Phase.Live && h != null && h == m.Ctrl && h != m.QB && m.PlayT > 1.3 && h.WrapBy == null) inp.Dive = true;
                    double z0 = h != null ? h.B.Z : 0;
                    m.Tick(inp, Dt);
                    if (inp.Dive && h != null && h.DiveT >= 0)
                    {
                        dives++;
                        double t0 = m.PlayT;
                        while (m.Phase == Phase.Live && m.PlayT - t0 < 2) { m.Tick(default, Dt); m.Events.Clear(); }
                        Assert.AreNotEqual(Phase.Live, m.Phase, "the dive ends the play");
                        Assert.Less(m.PlayT - t0, Match.DiveTime + 0.1);
                        if (m.LastEnd == End.Tackled) Assert.Greater(m.Los, z0 - 0.5, "he is spotted where he lands, ahead of where he left his feet");
                    }
                    m.Events.Clear();
                }
            }
            Assert.Greater(dives, 0);
        }

        [Test]
        public void DefenseAudibleRealignsBeforeTheSnap()
        {
            var m = Human(7);
            int checks = 0;
            for (int t = 0; t < 60 * 60 * 10 && checks < 4; t++)
            {
                Calls(m);
                bool def = m.Poss == 1 && m.Kick == KickKind.None;
                if (def && m.CanAudible && m.PhaseT > 0.3)
                {
                    var from = m.Call;
                    var to = DefenseCalls.Calls[(Array.IndexOf(DefenseCalls.Calls, from) + 3) % DefenseCalls.Calls.Length];
                    var ctrl = m.Ctrl;
                    m.Audible(to.Id);
                    Assert.AreSame(to, m.Call);
                    for (int i = 0; i < m.Def.Length; i++) Assert.AreEqual(to.Jobs[i].Type, m.Def[i].Job.Type);
                    Assert.AreSame(ctrl, m.Ctrl, "the human keeps his man");
                    checks++;
                    while (m.Phase == Phase.PreSnap) { m.Tick(new MatchInput { Auto = true }, Dt); m.Events.Clear(); }
                    Assert.AreSame(to, m.Call, "the audible is the call that is played");
                }
                m.Tick(new MatchInput { Snap = true, Auto = !def }, Dt);
                m.Events.Clear();
            }
            Assert.Greater(checks, 0);
        }

        /// <summary>A teammate picks it off: the human still has the man he was playing; SWITCH takes the ball.</summary>
        [Test]
        public void HumanKeepsHisManAfterAPick()
        {
            int picks = 0;
            for (uint g = 0; g < 120 && picks < 2; g++)   // 120: the Dec 18 ratings and tackling passes made picks rarer in these seeds
            {
                var m = Human(1200 + g * 17);
                for (int t = 0; t < 60 * 60 * 30 && m.Phase != Phase.Final; t++)
                {
                    Calls(m);
                    bool def = m.Poss == 1 && m.Kick == KickKind.None;
                    var before = def ? m.Ctrl : null;
                    m.Tick(new MatchInput { Snap = true, Auto = !def }, Dt);
                    foreach (var e in m.Events)
                        if (e.Text == "PICKED OFF!" && def && before != null && m.Ball.Holder != before && !before.B.Down)
                        {
                            picks++;
                            Assert.AreSame(before, m.Ctrl, "no automatic switch to the man who picked it");
                            m.Events.Clear();
                            m.Tick(new MatchInput { Switch = true }, Dt);
                            if (m.Phase == Phase.Live) Assert.AreSame(m.Ball.Holder, m.Ctrl, "SWITCH takes the ball carrier");
                            break;
                        }
                    m.Events.Clear();
                }
            }
            Assert.Greater(picks, 0, "the CPU throws a pick to a defender the human isn't playing");
        }
    
        /// <summary>Dec 17 (item 14): mash SWITCH and tap defenders through whole games, kicks and turnovers included:
        /// the human never ends up with a man from the other team.</summary>
        [Test]
        public void SwitchNeverTakesTheOtherTeam()
        {
            int switches = 0;
            for (uint g = 0; g < 4; g++)
            {
                var m = Human(77 + g);
                var rng = new Random((int)g);
                for (int t = 0; t < 60 * 60 * 40 && m.Phase != Phase.Final; t++)
                {
                    if (m.Phase == Phase.PlayCall)
                    {
                        if (m.NeedConvChoice) m.ChooseConversion(false);
                        if (m.NeedOffenseCall) m.ChooseOffense(rng.Next(2) == 0 ? "curl" : "dive");
                        if (m.NeedDefenseCall) m.ChooseDefense(DefenseCalls.Calls[rng.Next(DefenseCalls.Calls.Length)].Id);
                    }
                    var inp = new MatchInput { Snap = true, MoveX = rng.NextDouble() * 2 - 1, MoveZ = rng.NextDouble() * 2 - 1, Action = rng.NextDouble() < 0.04 };
                    if (rng.NextDouble() < 0.06) { inp.Switch = true; switches++; }
                    if (rng.NextDouble() < 0.02) inp.Select = rng.Next(1, 8);
                    m.Tick(inp, Dt);
                    var c = m.Ctrl;
                    if (c != null && (m.Phase == Phase.Live || m.Phase == Phase.PreSnap))
                        Assert.AreEqual(0, c.TeamIdx, $"the human controls a man from the other team ({m.Phase}, kick {m.Kick})");
                    m.Events.Clear();
                }
            }
            Assert.Greater(switches, 100);
        }

        /// <summary>Item 16: every career game goes in the game log (week, score, your line, both box scores).</summary>
        [Test]
        public void CareerGamesGoInTheGameLog()
        {
            var save = FootballGame.Sim.Career.CareerRules.NewCareer(new FootballGame.Sim.Career.CreatedPlayer { First = "Sam", Last = "Reed", Pos = FootballGame.Sim.Career.CareerPos.QB }, null, 5);
            var line = new FootballGame.Sim.Matches.StatLine { Att = 10, Comp = 7, PassYd = 90, PassTd = 1 };
            var box = new FootballGame.Sim.Career.TeamBox { Name = "Us" };
            FootballGame.Sim.Career.CareerRules.RecordGame(save, 21, 14, line, 0, 0, box, new FootballGame.Sim.Career.TeamBox { Name = "Them" });
            FootballGame.Sim.Career.CareerRules.RecordGame(save, 7, 10, line);
            var log = FootballGame.Sim.Career.CareerRules.SeasonLog(save);
            Assert.AreEqual(2, log.Count);
            Assert.AreEqual(1, log[0].Week); Assert.AreEqual(2, log[1].Week);
            Assert.AreEqual(21, log[0].Us); Assert.AreEqual(14, log[0].Them);
            Assert.AreEqual(90, log[0].Mine.PassYd);
            Assert.AreSame(box, log[0].UsBox);
            line.PassYd = 500;
            Assert.AreEqual(90, log[0].Mine.PassYd, "the log keeps its own copy of the line");
        }

        /// <summary>Dec 17: no quarterback on the kick return team (a corner stands in), and he's back for the first snap.</summary>
        [Test]
        public void NoQuarterbackOnKickReturns()
        {
            var m = Human(11);
            bool sawKick = false, sawSnap = false;
            for (int t = 0; t < 60 * 60 * 8 && !(sawKick && sawSnap); t++)
            {
                Calls(m);
                m.Tick(new MatchInput { Snap = true, Auto = true }, Dt);
                m.Events.Clear();
                if (m.Phase != Phase.PreSnap) continue;
                var qbSpot = m.Teams[m.Poss].Offense[(int)OffRole.QB];
                if (m.Kick == KickKind.Kickoff) { sawKick = true; Assert.AreNotSame(qbSpot, m.QB.Spot, "a corner returns kicks, not the QB"); }
                else if (m.Kick == KickKind.None) { sawSnap = true; Assert.AreSame(qbSpot, m.QB.Spot, "the QB is back for the snap"); }
            }
            Assert.IsTrue(sawKick && sawSnap);
        }
}
}
