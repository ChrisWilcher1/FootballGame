using System;
using System.Collections.Generic;
using System.Linq;
using FootballGame.Sim.Career;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Jan 2027 (Chris: one formation with a tight end): he comes in for the Z receiver, lines up next to the guard, blocks the
    /// front on runs and goes out on passes. A team without one plays exactly as before.
    /// </summary>
    public class TightEndTests
    {
        const double Dt = 1.0 / 60;
        static readonly MatchInput Snap = new MatchInput { Snap = true, Auto = true };
        static readonly OffPlay[] Te = Playbook.Plays.Where(Playbook.NeedsTe).ToArray();

        static Match Drill(uint seed, bool run, bool has = true)
        {
            var h = League.Build((int)(seed % 10), seed); var a = League.Build((int)((seed + 3) % 10), seed + 5);
            if (!has) h.TightEnd = null;
            return new Match(h, a, seed, new DrillMode { Kind = run ? DrillKind.Run : DrillKind.Pass, Reps = DrillMode.NoLimit }, human: 0);
        }

        /// <summary>One snap of a play: atSnap at the lineup, each on every live tick. Gives the yards gained.</summary>
        static double One(Match m, string play, string call, Action lineup = null, Action each = null)
        {
            bool live = false, lined = false;
            for (int i = 0; i < 60 * 60; i++)
            {
                if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(play); m.ChooseDefense(call); }
                m.Tick(Snap, Dt); m.Events.Clear();
                if (m.Phase == Phase.PreSnap && !lined) { lined = true; lineup?.Invoke(); }
                if (m.Phase == Phase.Live) { live = true; each?.Invoke(); }
                else if (live) return m.Drill.LastGain;
            }
            Assert.Fail(play + " never ended"); return 0;
        }

        [Test]
        public void EveryTeamHasATightEndWhoIsNobodyElse()
        {
            for (int i = 0; i < League.Teams.Length; i++)
            {
                var t = League.Build(i, 0); var te = t.TightEnd;
                Assert.AreEqual(PositionGroup.TE, te.Group, t.Name);
                Assert.IsFalse(t.Offense.Concat(t.Defense).Any(p => p.Number == te.Number || p.Name == te.Name), t.Name + ": " + te.Name + " " + te.Number);
                Assert.AreEqual(te.Name, League.Build(i, 99).TightEnd.Name, "the same man every game");
                Assert.That(te.Overall, Is.InRange(60, 92), t.Name);
            }
        }

        [Test]
        public void HeComesInForTheReceiverAndGoesOutAgain()
        {
            var m = Drill(7, true); var t = m.Teams[0]; var z = m.O(OffRole.Z);
            One(m, "teoff", "zone", () =>
            {
                Assert.AreSame(t.TightEnd, z.Spot); Assert.AreSame(t.TightEnd.Athlete, z.B.Athlete); Assert.AreEqual("TE", z.Label);
                Assert.AreEqual(2.45, Math.Abs(z.B.X - m.Bx), 0.01); Assert.Less(Math.Sign(z.B.X - m.Bx) * Math.Sign(m.O(OffRole.X).B.X - m.Bx), 0, "on the side away from X");
            });
            One(m, "zone", "zone", () => { Assert.AreSame(t.Offense[(int)OffRole.Z], z.Spot); Assert.AreSame(t.Offense[(int)OffRole.Z].Athlete, z.B.Athlete); Assert.AreEqual("WR", z.Label); });
        }

        [Test]
        public void HeIsNeverOnTheFieldOutsideHisFormation()
        {
            for (uint seed = 1; seed <= 6; seed++)
            {
                var m = new Match(League.Build((int)seed, 1), League.Build((int)seed + 3, 2), seed, human: -1); int his = 0;
                for (int i = 0; i < 60 * 60 * 40 && m.Phase != Phase.Final; i++)
                {
                    m.Tick(default, Dt); m.Events.Clear();
                    if (m.Phase != Phase.PreSnap && m.Phase != Phase.Live || m.Play == null) continue;
                    bool inHis = m.Kick == KickKind.None && Playbook.NeedsTe(m.Play); if (inHis) his++;
                    Assert.AreEqual(inHis, m.O(OffRole.Z).Spot == m.Teams[m.O(OffRole.Z).TeamIdx].TightEnd, m.Play.Id + " " + m.Kick);
                }
                Assert.Greater(his, 0, "the computer uses the formation");
            }
        }

        [Test]
        public void ATeamWithoutOneIsNeverOfferedHisPlays()
        {
            Assert.AreEqual(6, Te.Length);
            foreach (var down in new[] { 1, 2, 3 })
                foreach (var los in new[] { 20.0, 50, 85, 97 })
                {
                    var s = new CallSituation { Down = down, Los = los, ToGo = 8 };
                    foreach (var p in Te) Assert.IsFalse(PlayCaller.Fits(p, s), p.Id);
                }
            var m = Drill(3, true, has: false);
            Assert.IsFalse(m.CallSit().HasTe);
            One(m, "teoff", "zone", () => Assert.AreSame(m.Teams[0].Offense[(int)OffRole.Z], m.O(OffRole.Z).Spot, "called anyway: the receiver plays there"));
        }

        [Test]
        public void HisPlaysDontChangeHowOftenATeamRuns()
        {
            foreach (OffScheme k in Enum.GetValues(typeof(OffScheme)))
                foreach (var (down, los, togo) in new[] { (1, 30.0, 20.0), (2, 45.0, 5.0), (3, 60.0, 12.0), (1, 97.0, 3.0), (2, 85.0, 15.0) })
                {
                    var without = new CallSituation { Down = down, Los = los, ToGo = togo }; var with = without; with.HasTe = true;
                    foreach (PlayCat c in Enum.GetValues(typeof(PlayCat)))
                        Assert.AreEqual(Playbook.Plays.Where(p => p.Cat == c).Sum(p => PlayCaller.Weight(p, without, k)), Playbook.Plays.Where(p => p.Cat == c).Sum(p => PlayCaller.Weight(p, with, k)), 1e-9, $"{k} {c} {down} and {togo} at {los}");
                }
        }

        [Test]
        public void HeBlocksTheFrontOnRunsAndTheCornerKeepsTheEdge()
        {
            int snaps = 0, front = 0; var yards = new Dictionary<string, double> { ["teoff"] = 0, ["teweak"] = 0 };
            foreach (var play in new[] { "teoff", "teweak" })
                foreach (var call in new[] { "zone", "cover2", "rush3", "cover1", "man", "firezone" })
                    for (uint seed = 1; seed <= 8; seed++)
                    {
                        var m = Drill(seed * 7 + 1, true); bool big = false; snaps++;
                        yards[play] += One(m, play, call, null, () => { if (m.O(OffRole.Z).Eng is Player d && d.DRole <= DefRole.LB) big = true; });
                        if (big) front++;
                    }
            Assert.Greater(front, snaps / 3, "he blocks linemen and backers");
            foreach (var kv in yards) Assert.That(kv.Value / (snaps / 2), Is.InRange(1.5, 11), kv.Key + " yards a run");   // about 4 and 6 over 2,000 snaps; 8 to 11 before the corner kept the edge
        }

        [Test]
        public void ThePasserFindsHim()
        {
            int toHim = 0, thrown = 0;
            foreach (var play in new[] { "testick", "tecorner", "teseam", "teboot" })
                for (uint seed = 1; seed <= 10; seed++)
                {
                    var m = Drill(seed * 5 + 2, false); Player to = null;
                    One(m, play, seed % 2 == 0 ? "zone" : "cover1", null, () => { if (m.Thrown && to == null) to = m.Target; });
                    if (to != null) { thrown++; if (to.ORole == OffRole.Z) toHim++; }
                }
            Assert.Greater(toHim, thrown / 5); Assert.Less(toHim, thrown * 9 / 10);
        }

        [Test]
        public void ACareerTightEndIsHisTeamsTightEnd()
        {
            var s = CareerRules.NewCareer(new CreatedPlayer { First = "Sam", Last = "Reed", Number = 88, Pos = CareerPos.TE }, null, 5);
            int me = Array.FindIndex(s.League.Teams.ToArray(), t => t.Me); var team = CareerTeams.Build(s, me, 1);
            Assert.AreSame(CareerTeams.MySpot(s, team), team.TightEnd);
            s = CareerRules.NewCareer(new CreatedPlayer { First = "Sam", Last = "Reed", Number = 88, Pos = CareerPos.RB }, null, 5);
            team = CareerTeams.Build(s, me, 1);
            Assert.AreEqual(PositionGroup.TE, team.TightEnd.Group); Assert.AreNotEqual(88, team.TightEnd.Number);
        }
    }
}
