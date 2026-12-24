using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 20 (Chris: "punt return, punt block, punt safe man, field goal block, field goal safe zone ... fake field
    /// goal and fake punt, run and pass plays ... the ability to audible on offense and defense"):
    /// the special teams calls, blocked kicks, the four fakes, and audibles on both sides of the ball.
    /// Writes Logs/special_teams_report.txt.
    /// </summary>
    public class SpecialTeamsTests
    {
        const double Dt = 1.0 / 60;
        static readonly MatchInput Go = new MatchInput { Snap = true, Auto = true };
        static readonly MatchInput Wait = new MatchInput { Auto = true };

        static Match Vs(uint seed) => new Match(League.Build(1, seed), League.Build(6, seed + 5), seed, Difficulty.Pro, 0, true);

        /// <summary>Plays on (everything automatic) until both sides are asked for a call between plays.</summary>
        static bool ToCall(Match m)
        {
            for (int t = 0; t < 60 * 60 * 3; t++)
            {
                if (m.Phase == Phase.Final) return false;
                if (m.NeedConvChoice) m.ChooseConversion(false);
                else if (m.Phase == Phase.PlayCall && m.NeedOffenseCall && m.NeedDefenseCall && m.Conv == ConvType.None) return true;
                else if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense("curl"); if (m.NeedDefenseCall) m.ChooseDefense("zone"); }
                m.Tick(Go, Go, Dt);
                m.Events.Clear();
            }
            return false;
        }

        /// <summary>Calls both sides and ticks once: the teams line up (pre-snap).</summary>
        static void LineUp(Match m, string off, string def)
        {
            m.ChooseOffense(off);
            m.ChooseDefense(def);
            m.Tick(Wait, Wait, Dt);
            m.Events.Clear();
        }

        /// <summary>Snaps and plays it out to the whistle.</summary>
        static void PlayOut(Match m)
        {
            for (int t = 0; t < 60 * 40 && m.Phase == Phase.PreSnap; t++) { m.Tick(Go, Go, Dt); m.Events.Clear(); }
            for (int t = 0; t < 60 * 40 && m.Phase == Phase.Live; t++) { m.Tick(Go, Go, Dt); m.Events.Clear(); }
        }

        static string Positions(Match m)
        {
            var sb = new StringBuilder();
            foreach (var p in m.All) sb.Append($"{p.B.X:F3},{p.B.Z:F3};");
            return sb.ToString();
        }

        [Test]
        public void FakesLineUpExactlyLikeTheKick()
        {
            foreach (var (kick, fakes, los) in new[] { ("punt", new[] { "fakepuntrun", "fakepuntpass" }, 38.0), ("fg", new[] { "fakefgrun", "fakefgpass" }, 72.0) })
                foreach (var def in new[] { "zone", "puntret", "puntblock", "puntsafe", "fgblock", "fgsafe" })
                    foreach (var fake in fakes)
                    {
                        var a = Vs(77); var b = Vs(77);
                        Assert.IsTrue(ToCall(a)); Assert.IsTrue(ToCall(b));
                        a.SetSituation(4, los, los + 6, 3.2); b.SetSituation(4, los, los + 6, 3.2);
                        LineUp(a, kick, def); LineUp(b, fake, def);
                        Assert.AreEqual(Phase.PreSnap, a.Phase); Assert.AreEqual(Phase.PreSnap, b.Phase);
                        Assert.AreNotEqual(KickKind.None, a.Kick);
                        Assert.AreEqual(KickKind.None, b.Kick, "a fake is a normal play");
                        Assert.AreEqual(a.Kick, b.LooksLike, "a fake shows the kick");
                        Assert.AreEqual(a.Call.Id, b.Call.Id, "the same unit takes the field");
                        Assert.AreEqual(Positions(a), Positions(b), $"{fake} vs {def} lines up like the {kick}");
                    }
        }

        [Test]
        public void SpecialTeamsCallsMapToTheKick()
        {
            Assert.AreEqual("puntret", DefenseCalls.ForKick(DefenseCalls.ById("zone"), FakeKind.Punt).Id);
            Assert.AreEqual("fgrush", DefenseCalls.ForKick(DefenseCalls.ById("blitz"), FakeKind.FieldGoal).Id);
            Assert.AreEqual("fgblock", DefenseCalls.ForKick(DefenseCalls.ById("puntblock"), FakeKind.FieldGoal).Id);
            Assert.AreEqual("puntsafe", DefenseCalls.ForKick(DefenseCalls.ById("fgsafe"), FakeKind.Punt).Id);
            Assert.AreEqual("puntblock", DefenseCalls.ById("puntblock").Id);
            // the play callers: special teams only on 4th down, and only for a kick that's possible
            var third = new CallSituation { Down = 3, Los = 30, ToGo = 8, CanPunt = true };
            var fourth = new CallSituation { Down = 4, Los = 30, ToGo = 8, CanPunt = true, FourthKick = FakeKind.Punt };
            Assert.AreEqual(0, PlayCaller.DefWeight(DefenseCalls.ById("puntret"), third, DefScheme.Balanced));
            Assert.Greater(PlayCaller.DefWeight(DefenseCalls.ById("puntret"), fourth, DefScheme.Balanced), 1);
            Assert.AreEqual(0, PlayCaller.DefWeight(DefenseCalls.ById("fgblock"), fourth, DefScheme.Balanced), "no field goal unit out of range");
            Assert.AreEqual(0, PlayCaller.DefWeight(DefenseCalls.ById("fgrush"), fourth, DefScheme.Balanced), "the plain rush isn't a call");
            var picks = PlayCaller.CoachDefPicks(fourth, DefScheme.Balanced, null);
            Assert.IsTrue(picks.Exists(id => DefenseCalls.ById(id).Kick == FakeKind.Punt), "the coach suggests a punt unit on 4th and long");
        }

        [Test]
        public void OffenseAudiblesAtTheLine()
        {
            var m = Vs(31);
            Assert.IsTrue(ToCall(m));
            m.SetSituation(1, 30, 40);
            LineUp(m, "slant", "cover2");
            Assert.IsTrue(m.CanOffAudible);
            Assert.IsTrue(m.CanAudible);
            m.OffAudible("power");
            Assert.AreEqual("power", m.Play.Id);
            Assert.AreEqual("cover2", m.Call.Id, "the defense keeps its call");
            Assert.AreEqual(m.Los - 1.6, m.QB.B.Z, 1e-6, "lined up in the new formation (TIGHT)");
            Assert.AreEqual(Phase.PreSnap, m.Phase);
            // flipped
            m.OffAudible("power!");
            Assert.AreEqual("power", m.Play.Id);
            // through the online log as well
            var s = new MatchSession(new MatchSetup { Seed = 5, Home = 1, Away = 6, HomeSeed = 5, AwaySeed = 10, Human = 0, Versus = true });
            Assert.IsTrue(ToCall(s.Match));
            s.Match.SetSituation(2, 50, 56);
            Assert.IsTrue(s.Apply(new NetCommand { Kind = CmdKind.Offense, Side = (byte)s.Match.Poss, Id = "mesh" }));
            Assert.IsTrue(s.Apply(new NetCommand { Kind = CmdKind.Defense, Side = (byte)(1 - s.Match.Poss), Id = "zone" }));
            s.Step();
            Assert.IsTrue(s.Apply(new NetCommand { Kind = CmdKind.OffAudible, Side = (byte)s.Match.Poss, Id = "dive" }));
            Assert.AreEqual("dive", s.Match.Play.Id);
            // no audible out of a fake
            var f = Vs(32);
            Assert.IsTrue(ToCall(f));
            f.SetSituation(4, 40, 46);
            LineUp(f, "fakepuntpass", "zone");
            Assert.IsFalse(f.CanOffAudible);
        }

        [Test]
        public void DefenseAudiblesBetweenSpecialTeamsUnits()
        {
            var m = Vs(41);
            Assert.IsTrue(ToCall(m));
            m.SetSituation(4, 35, 44);
            LineUp(m, "punt", "puntret");
            Assert.AreEqual(KickKind.Punt, m.Kick);
            Assert.IsTrue(m.CanAudible, "the defense can check out of its punt unit");
            Assert.IsFalse(m.CanOffAudible, "the punt team can't");
            m.Audible("puntblock");
            Assert.AreEqual("puntblock", m.Call.Id);
            Assert.AreEqual(m.Los + 1.0, m.D(DefRole.LB).B.Z, 1e-6, "the backers walk up to the line");
            m.Audible("cover2");
            Assert.AreEqual("puntret", m.Call.Id, "a normal call against a punt is the return unit");
            PlayOut(m);
            Assert.AreNotEqual(Phase.Live, m.Phase);
        }

        [Test]
        public void BlocksAndFakesPlayOut()
        {
            var rep = new StringBuilder();
            var block = new Dictionary<string, (int n, int blocked)>();
            foreach (var (kick, defs, los) in new[] { ("punt", new[] { "puntret", "puntblock", "puntsafe" }, 34.0), ("fg", new[] { "zone", "fgblock", "fgsafe" }, 74.0) })
                foreach (var def in defs)
                {
                    int n = 0, blocked = 0, scores = 0;
                    var res = new Dictionary<string, int>();
                    uint seed = 500;
                    var m = Vs(seed);
                    while (n < 160)
                    {
                        if (!ToCall(m)) { m = Vs(++seed); continue; }
                        m.SetSituation(4, los, los + 7, (n % 3 - 1) * 3.0);
                        LineUp(m, kick, def);
                        PlayOut(m);
                        n++;
                        if (m.Blocked) { blocked++; res[m.ResultText] = res.TryGetValue(m.ResultText, out var c) ? c + 1 : 1; if (m.LastEnd == End.DefTouchdown || m.LastEnd == End.Safety) scores++; }
                    }
                    block[kick + "/" + def] = (n, blocked);
                    rep.AppendLine($"{kick} vs {def}: {blocked}/{n} blocked ({100.0 * blocked / n:F1}%), {scores} scored off the block; " + string.Join(", ", res));
                }
            Assert.AreEqual(0, block["punt/puntsafe"].blocked, "the safe unit doesn't block punts");
            Assert.AreEqual(0, block["fg/fgsafe"].blocked, "the safe unit doesn't block kicks");
            Assert.Greater(block["punt/puntblock"].blocked, block["punt/puntret"].blocked, "the block unit blocks more punts");
            Assert.Greater(block["fg/fgblock"].blocked, block["fg/zone"].blocked, "the block unit blocks more kicks");
            Assert.That(block["punt/puntblock"].blocked / (double)block["punt/puntblock"].n, Is.InRange(0.04, 0.25));
            Assert.That(block["fg/fgblock"].blocked / (double)block["fg/fgblock"].n, Is.InRange(0.04, 0.25));

            // the fakes: converted, gain, against each unit
            var conv = new Dictionary<string, double>();
            foreach (var (fake, defs, los) in new[] { ("fakepuntrun", new[] { "puntret", "puntblock", "puntsafe" }, 40.0), ("fakepuntpass", new[] { "puntret", "puntblock", "puntsafe" }, 40.0),
                                                      ("fakefgrun", new[] { "fgrush", "fgblock", "fgsafe" }, 72.0), ("fakefgpass", new[] { "fgrush", "fgblock", "fgsafe" }, 72.0) })
                foreach (var def in defs)
                {
                    int n = 0, made = 0; double gain = 0;
                    uint seed = 900;
                    var m = Vs(seed);
                    while (n < 240)   // 60 tries put a fake that converts 88% over the 95% line by luck
                    {
                        if (!ToCall(m)) { m = Vs(++seed); continue; }
                        m.SetSituation(4, los, los + 5);
                        int poss = m.Poss;
                        LineUp(m, fake, def);
                        Assert.AreEqual(KickKind.None, m.Kick);
                        PlayOut(m);
                        n++;
                        bool td = m.LastEnd == End.Touchdown;
                        bool first = td || (m.Down == 1 && m.Poss == poss && !m.ResultText.Contains("TURNOVER") && !m.ResultText.Contains("INTERCEPTION"));
                        if (first) made++;
                        gain += td ? 100 - los : m.LastGain;
                    }
                    conv[fake + "/" + def] = made / (double)n;
                    rep.AppendLine($"{fake} vs {def}: converted {made}/{n} ({100.0 * made / n:F0}%), avg gain {gain / n:F1}");
                }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/special_teams_report.txt", rep.ToString());
            TestContext.WriteLine(rep.ToString());
            foreach (var kv in conv) Assert.Less(kv.Value, 0.95, kv.Key + " isn't a sure thing");
            Assert.Greater(conv["fakepuntrun/puntblock"] + conv["fakepuntpass/puntblock"], conv["fakepuntrun/puntsafe"] + conv["fakepuntpass/puntsafe"], "punt safe stops fakes better than punt block");
            Assert.Greater(conv["fakefgrun/fgblock"] + conv["fakefgpass/fgblock"], conv["fakefgrun/fgsafe"] + conv["fakefgpass/fgsafe"], "FG safe stops fakes better than FG block");
            // the safe unit's middle linebacker is what stops this one: about 1.5% with nobody on him, about 20% with a man on him
            Assert.That(conv["fakefgrun/fgsafe"], Is.InRange(0.05, 0.35), "a gamble against FG safe, neither hopeless nor a good bet");
        }
    }
}
