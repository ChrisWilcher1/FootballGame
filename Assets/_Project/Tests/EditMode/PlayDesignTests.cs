using System;
using System.Linq;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 27 (Chris: "the blockers have to block the way that the play is designed. And also blockers need to anticipate
    /// blitzes"; "a double reverse run"; "it can be trick passes too"): who goes where up front, and the plays on which the
    /// ball changes hands more than once.
    /// </summary>
    public class PlayDesignTests
    {
        const double Dt = 1.0 / 60;
        static readonly MatchInput Snap = new MatchInput { Snap = true, Auto = true };

        static Match Drill(uint seed, string play, Action<TeamInfo, TeamInfo> tune = null)
        {
            var h = League.Build((int)(seed % 10), seed); var a = League.Build((int)((seed + 3) % 10), seed + 5);
            tune?.Invoke(h, a);
            return new Match(h, a, seed, new DrillMode { Kind = Playbook.ById(play).Type == PlayType.Pass ? DrillKind.Pass : DrillKind.Run, Reps = DrillMode.NoLimit }, human: 0);
        }

        /// <summary>Runs snaps of one play against one call; each is called every tick while the play is on, done when it ends.</summary>
        static void Play(Match m, string play, string call, int snaps, Action start, Action<double> each, Action done = null)
        {
            int n = 0; bool live = false;
            for (int i = 0; i < 60 * 60 * 30 && n < snaps; i++)
            {
                if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense(play); m.ChooseDefense(call); }
                m.Tick(Snap, Dt);
                if (m.Phase == Phase.Live) { if (!live) { live = true; start?.Invoke(); } each?.Invoke(m.PlayT); }
                else if (live) { live = false; n++; done?.Invoke(); }
                m.Events.Clear();
            }
            Assert.AreEqual(snaps, n, "every snap was played");
        }

        static double Side(Match m) => m.Flip * m.Play.Side;

        [Test]
        public void OnAScreenTheLineMovesOverInFrontOfTheBack()
        {
            int thrown = 0, toBack = 0, caught = 0; double front = 0;
            foreach (var call in new[] { "zone", "cover2", "blitz", "overload" })
            {
                var m = Drill(31, "screen"); bool was = false, got = false;
                Play(m, "screen", call, 25, () => was = got = false, t =>
                {
                    var rb = m.O(OffRole.RB);
                    if (m.Thrown && !was) { was = true; thrown++; if (m.Target == rb) toBack++; }
                    if (was && !got && m.Ball.Holder == rb)
                    {
                        got = true; caught++;
                        front += m.Off.Take(3).Count(o => !o.B.Down && o.B.Z > rb.B.Z && Math.Abs(o.B.X - rb.B.X) < 6);
                    }
                });
            }
            Assert.Greater(toBack, thrown * 0.85, "the screen goes to the back");
            Assert.Greater(caught, 60);
            Assert.Greater(front / caught, 2.0, "linemen out in front of him when he catches it");
        }

        [Test]
        public void TheBackSideGuardPullsOnCounterAndPower()
        {
            foreach (var play in new[] { "counter", "power" })
            {
                int across = 0; bool seen = false; var m = Drill(12, play);
                Play(m, play, "cover2", 20, () => seen = false, t =>
                {
                    var g = m.O(m.Play.Side > 0 ? OffRole.RG : OffRole.LG);
                    if (!seen && t < 1.8 && (g.B.X - m.Bx) * Side(m) > 1.5) { seen = true; across++; }
                });
                Assert.GreaterOrEqual(across, 16, play + ": the guard comes around to the side the run goes");
            }
        }

        [Test]
        public void HeStaysHomeWhenTheBlitzIsRead()
        {
            int Pulls(int aw)
            {
                int across = 0;
                var m = Drill(12, "power", (h, a) => h.Offense[(int)OffRole.C].Athlete.Ratings.Set(Rating.AWR, aw));
                Play(m, "power", "cbfire", 30, () => { if (m.O(m.Play.Side > 0 ? OffRole.RG : OffRole.LG).Front == FrontJob.Lead) across++; }, null);
                return across;
            }
            int sharp = Pulls(99), poor = Pulls(50);
            Assert.LessOrEqual(sharp, 6, "a sharp center sees the corner coming and calls the pull off");
            Assert.Greater(poor, sharp + 5, "a poor one misses it more often");
        }

        [Test]
        public void ASharpCenterReadsMoreBlitzersThanAPoorOneAndNeverADropper()
        {
            double Read(int aw)
            {
                int blitz = 0, read = 0;
                var m = Drill(5, "curl", (h, a) => h.Offense[(int)OffRole.C].Athlete.Ratings.Set(Rating.AWR, aw));
                Play(m, "curl", "blitz", 60, () =>
                {
                    foreach (var d in m.Def)
                    {
                        if (d.Job.Type != JobType.Rush) Assert.IsFalse(d.BlitzRead, "he isn't coming");
                        else if (d.Job.Blitz) { blitz++; if (d.BlitzRead) read++; }
                    }
                }, null);
                return (double)read / blitz;
            }
            Assert.That(Read(50), Is.InRange(0.2, 0.5));
            Assert.Greater(Read(99), 0.85);
        }

        [TestCase("jet")]
        [TestCase("reverse")]
        [TestCase("dblreverse")]
        [TestCase("hbpass")]
        [TestCase("flicker")]
        [TestCase("wrpass")]
        public void TheBallGoesFromHandToHandTheWayTheTrickPlayIsDrawn(string play)
        {
            var chain = Playbook.ById(play).Chain; int whole = 0, step = 0; Player last = null;
            var m = Drill(8, play);
            Play(m, play, "cover2", 25, () => { step = 0; last = m.QB; }, t =>
            {
                var h = m.Ball.Holder;
                if (h == null || h == last || !h.Offense || m.Thrown) return;
                last = h;
                if (step < chain.Length)
                {
                    Assert.AreSame(m.O(chain[step].To), h, "the next man in the chain gets it");
                    if (++step == chain.Length) whole++;
                }
            });
            Assert.GreaterOrEqual(whole, 20, "it nearly always gets to the last man");
        }

        [Test]
        public void ADoubleReverseIsOneCarryForTheLastMan()
        {
            var m = Drill(8, "dblreverse"); int[] before = null; int checkedN = 0;
            int[] Cars() => m.Off.Select(o => m.Stats.For(o.Spot).Car).ToArray();
            Play(m, "dblreverse", "cover2", 15, () => before = Cars(), null, () =>
            {
                var now = Cars(); Assert.AreEqual(1, now.Sum() - before.Sum(), "one carry");
                if (!m.Exchanging && now[(int)OffRole.Z] > before[(int)OffRole.Z]) checkedN++;
            });
            Assert.GreaterOrEqual(checkedN, 11, "and it is the receiver's who ran it");
        }

        [Test]
        public void TheBackThrowsTheHalfbackPassWithHisOwnArm()
        {
            double Miss(int acc)
            {
                int n = 0; double miss = 0;
                for (uint seed = 1; seed <= 4; seed++)
                {
                    var m = Drill(seed, "hbpass", (h, a) => h.Offense[(int)OffRole.RB].Athlete.Ratings.Set(Rating.ACC, acc)); bool was = false;
                    Play(m, "hbpass", "zone", 30, () => was = false, t =>
                    {
                        var f = m.Ball.Fl; if (was || !m.Thrown || f == null || f.Away) return;
                        was = true; n++; miss += Math.Sqrt((f.Ex - f.Ix) * (f.Ex - f.Ix) + (f.Ez - f.Iz) * (f.Ez - f.Iz));
                    });
                    Assert.AreEqual(0, m.Stats.For(m.QB.Spot).Att, "the quarterback throws none of them");
                    Assert.Greater(m.Stats.For(m.O(OffRole.RB).Spot).Att, 20, "he throws it most of the time");
                }
                return miss / n;
            }
            double sharp = Miss(95), usual = Miss(48), poor = Miss(30);
            Assert.Less(sharp, usual * 0.7, "a back with a quarterback's arm puts it closer to where he aims");
            Assert.Less(usual, poor);
        }

        [Test]
        public void APersonCanRunAndThrowTheTrickPass()
        {
            int threw = 0;
            for (uint seed = 1; seed <= 8; seed++)
            {
                var m = Drill(seed, "hbpass"); bool live = false; double got = -1;
                for (int i = 0; i < 3000 && !(live && m.Phase != Phase.Live); i++)
                {
                    if (m.Phase == Phase.PlayCall) { if (m.NeedOffenseCall) m.ChooseOffense("hbpass"); m.ChooseDefense("cover2"); }
                    var inp = new MatchInput { Snap = !live };
                    if (live && m.Exchanging) { inp.MoveX = 1; inp.MoveZ = 1; inp.PassX = i % 7 == 0; }   // a thumb on the stick and a tap too early do no harm
                    if (m.CanThrow && m.Ball.Holder == m.O(OffRole.RB))
                    {
                        if (got < 0) { got = m.PlayT; Assert.AreSame(m.O(OffRole.RB), m.CtrlOf(0), "you are the back now"); }
                        inp.PassX = m.PlayT > got + 0.4 && i % 5 == 0;
                    }
                    m.Tick(inp, Dt); if (m.Phase == Phase.Live) live = true;
                    if (m.Thrown && threw < (int)seed) { threw++; break; }
                }
            }
            Assert.GreaterOrEqual(threw, 6, "the pass gets off");
        }

        [Test]
        public void TheComputerKeepsTrickPlaysForTheRightTime()
        {
            int trick = 0, n = 0; var rng = new SimRandom(77);
            foreach (OffScheme k in Enum.GetValues(typeof(OffScheme)))
                for (int down = 1; down <= 3; down++)
                    for (int i = 0; i < 1500; i++)
                    {
                        var p = Playbook.ById(PlayCaller.CpuCall(new CallSituation { Down = down, Los = 35, ToGo = 15 }, k, rng.Next(), null)); n++;
                        if (p.Cat == PlayCat.Trick) trick++;
                    }
            Assert.That((double)trick / n, Is.InRange(0.01, 0.06), "a surprise, not a habit");
            foreach (var p in Playbook.Plays.Where(p => p.Cat == PlayCat.Trick))
            {
                Assert.IsFalse(PlayCaller.Fits(p, new CallSituation { Down = 1, Los = 97, ToGo = 3 }), p.Id + " at the goal line");
                Assert.IsFalse(PlayCaller.Fits(p, new CallSituation { Down = 1, Los = 6, ToGo = 44 }), p.Id + " backed up");
                Assert.IsFalse(PlayCaller.Fits(p, new CallSituation { Down = 4, Los = 48, ToGo = 2 }), p.Id + " on 4th and short");
            }
        }
    }
}
