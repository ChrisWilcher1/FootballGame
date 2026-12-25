using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Gameplay pass 2 (Dec 14): defense plays its assignment when the stick is let go, tap-to-select, catch choices,
    /// swat / pick, the real hit stick, and the wire format that carries the new inputs.
    /// </summary>
    public class GameplayPass2Tests
    {
        static Match NewMatch(uint seed) => new Match(League.Build(1, seed), League.Build(4, seed + 9), seed, human: 0);

        /// <summary>
        /// Plays until stop() says so or the game ends. Each tick: calls the human's plays (offense: off, defense: def),
        /// snaps and kicks automatically, and asks input() for the human's live-play input.
        /// </summary>
        static void Play(Match m, string off, string def, Func<Match, MatchInput> input, Func<Match, bool> stop, int maxTicks = 60 * 60 * 40)
        {
            for (int i = 0; i < maxTicks && m.Phase != Phase.Final; i++)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) m.ChooseOffense(off);
                if (m.NeedDefenseCall) m.ChooseDefense(def);
                var inp = default(MatchInput);
                if (m.Phase == Phase.PreSnap && m.PhaseT > 0.6) inp.Snap = true;
                else if (m.Phase == Phase.Live) inp = input(m);
                m.Tick(inp, 1.0 / 60);
                if (stop(m)) return;
                m.Events.Clear();
            }
        }

        [Test]
        public void NewInputsSurviveTheWire()
        {
            var i = new MatchInput { MoveX = 0.5, Catch = 3, Pick = true, Select = 7, Action = true };
            var q = InputCodec.Quantize(i);
            Assert.AreEqual(3, q.Catch); Assert.IsTrue(q.Pick); Assert.AreEqual(7, q.Select); Assert.IsTrue(q.Action);
            Assert.AreEqual(0.5, q.MoveX, 1e-3);
            // a version-2 packet (16 bytes, no catch / pick / select word) still reads, with those left off
            var buf = new byte[InputCodec.Size]; InputCodec.Write(i, buf, 0);
            var old = new byte[InputCodec.SizeV2]; Array.Copy(buf, old, old.Length);
            var r = InputCodec.Read(old, 0);
            Assert.AreEqual(0, r.Catch); Assert.IsFalse(r.Pick); Assert.AreEqual(0, r.Select); Assert.IsTrue(r.Action);
        }

        [Test]
        public void LettingGoOfTheStickOnDefensePlaysTheAssignment()
        {
            var m = NewMatch(77);
            double moved = 0; int plays = 0; double x0 = 0, z0 = 0; bool tracking = false;
            Play(m, "curl", "cover2", _ => default, mm =>
            {
                if (!mm.HumanOnDefense || mm.Kick != KickKind.None) { tracking = false; return false; }
                if (mm.Phase == Phase.Live && !tracking && mm.PlayT < 0.05) { tracking = true; x0 = mm.Ctrl.B.X; z0 = mm.Ctrl.B.Z; }
                if (tracking && mm.Phase == Phase.Live && mm.PlayT >= 1.5)
                {
                    moved += SimMath.Hypot(mm.Ctrl.B.X - x0, mm.Ctrl.B.Z - z0); plays++; tracking = false;
                }
                return plays >= 4;
            });
            Assert.GreaterOrEqual(plays, 4, "the human played defense");   // quicker big-hit tackles: some seeds see only 5 long plays
            Assert.Greater(moved / plays, 2.5, "a defender with no stick input drops into coverage or rushes instead of standing still");
        }

        [Test]
        public void TappingADefenderTakesHim()
        {
            var m = NewMatch(31);
            bool done = false;
            for (int i = 0; i < 60 * 60 * 20 && !done; i++)
            {
                if (m.NeedOffenseCall) m.ChooseOffense("curl");
                if (m.NeedDefenseCall) m.ChooseDefense("cover1");
                var inp = default(MatchInput);
                if (m.Phase == Phase.PreSnap && m.HumanOnDefense && m.Kick == KickKind.None && m.PhaseT > 0.3)
                {
                    var want = m.Ctrl == m.D(DefRole.S) ? DefRole.CBX : DefRole.S;
                    inp.Select = (int)want + 1;
                    m.Tick(inp, 1.0 / 60);
                    Assert.AreSame(m.D(want), m.Ctrl, "the tapped defender is the one controlled");
                    done = true;
                }
                else { if (m.Phase == Phase.PreSnap && m.PhaseT > 0.6) inp.Snap = true; m.Tick(inp, 1.0 / 60); }
                m.Events.Clear();
            }
            Assert.IsTrue(done, "reached a defensive snap");
        }

        /// <summary>Throws to X on every pass and holds a catch choice while the ball is in the air; returns the receivers' speeds just after the catch.</summary>
        static List<double> CatchSpeeds(int mode, uint seed, out int catches, out Dictionary<string, int> texts)
        {
            var m = NewMatch(seed);
            var speeds = new List<double>(); int c = 0;
            var tx = new Dictionary<string, int>();
            Play(m, "curl", "zone", mm =>
            {
                var inp = default(MatchInput);
                if (!mm.HumanOnOffense) return inp;
                if (mm.Ball.Holder == mm.QB && !mm.Thrown && mm.PlayT > 1.2) inp.PassX = true;
                if (mm.Ball.Fl != null) inp.Catch = mode;
                return inp;
            }, mm =>
            {
                foreach (var e in mm.Events)
                    if (e.Kind == EvKind.Catch && mm.HumanOnOffense && mm.Ball.Holder != null)
                    {
                        c++; speeds.Add(mm.Ball.Holder.B.Speed);
                        tx[e.Text] = tx.TryGetValue(e.Text, out int n) ? n + 1 : 1;
                    }
                return c >= 12;
            });
            catches = c; texts = tx;
            return speeds;
        }

        [Test]
        public void SecureCatchGivesUpMomentumInStrideKeepsIt()
        {
            // pooled over several games: one game's handful of catches swings with timing changes elsewhere (snap delays)
            var secure = new List<double>(); var stride = new List<double>();
            int a = 0, b = 0; Dictionary<string, int> tx = null;
            foreach (uint seed in new uint[] { 101, 202, 303, 404 })
            {
                secure.AddRange(CatchSpeeds(2, seed, out int a1, out _));
                stride.AddRange(CatchSpeeds(3, seed, out int b1, out tx));
                a += a1; b += b1;
            }
            Assert.GreaterOrEqual(a, 15); Assert.GreaterOrEqual(b, 15);
            double sa = 0, sb = 0; foreach (var v in secure) sa += v; foreach (var v in stride) sb += v;
            sa /= secure.Count; sb /= stride.Count;
            TestContext.WriteLine($"speed after a secure catch {sa:0.00} yd/s, in stride {sb:0.00}; texts {string.Join(", ", tx.Keys)}");
            Assert.Less(sa, sb * 0.75, "a possession catch tucks it away; a catch in stride keeps running");
        }

        static Dictionary<string, int> DefenseEvents(uint seed, Func<Match, MatchInput> input, int plays)
        {
            var m = NewMatch(seed);
            m.AutoSwitchOnThrow = true;   // Dec 20: off in the game; this test needs the man at the catch point to swat it
            var tx = new Dictionary<string, int>(); int n = 0; bool wasLive = false;
            Play(m, "curl", "cover2", input, mm =>
            {
                foreach (var e in mm.Events) { string k = e.Kind + ":" + e.Text; tx[k] = tx.TryGetValue(k, out int v) ? v + 1 : 1; }
                bool live = mm.Phase == Phase.Live;
                if (wasLive && !live && mm.HumanOnDefense) n++;
                wasLive = live;
                return n >= plays;
            });
            return tx;
        }

        [Test]
        public void PickAndSwatBothHappen()
        {
            var pick = DefenseEvents(5, mm => new MatchInput { Pick = mm.HumanOnDefense && mm.Ball.Fl != null }, 80);
            // about four swats in 80 snaps, so one run in twenty or so has none: three runs, one is enough
            int swats = 0;
            foreach (uint seed in new uint[] { 5, 6, 7 }) swats += Get(DefenseEvents(seed, mm => new MatchInput { Action = mm.HumanOnDefense && mm.Ball.Fl != null }, 80), "Big:SWATTED!");
            int Get(Dictionary<string, int> d, string k) => d.TryGetValue(k, out int v) ? v : 0;
            TestContext.WriteLine($"pick: {Get(pick, "Turnover:PICKED OFF!")} picks, {Get(pick, "Toast:WENT FOR THE PICK!")} misses; swat: {swats} swats");
            Assert.Greater(Get(pick, "Turnover:PICKED OFF!") + Get(pick, "Toast:WENT FOR THE PICK!"), 0, "going for the pick happens");
            Assert.Greater(swats, 0, "swatting happens");
        }

        [Test]
        public void HitStickLandsBigHitsAndSometimesWhiffs()
        {
            var t = DefenseEvents(9, mm => new MatchInput { Action = mm.HumanOnDefense && mm.Ball.Holder != null && mm.Ball.Holder.Offense, HitStick = true }, 80);
            int Get(string k) => t.TryGetValue(k, out int v) ? v : 0;
            TestContext.WriteLine($"big hits {Get("Hit:BIG HIT!")}, whiffs {Get("Toast:WHIFFED!")}");
            Assert.Greater(Get("Hit:BIG HIT!") + Get("Toast:WHIFFED!"), 0, "the hit stick gets used");
        }
    }
}
