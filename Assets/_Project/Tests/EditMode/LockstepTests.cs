using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;

namespace FootballGame.Tests
{
    /// <summary>Online head-to-head by lockstep over a loopback link with real delay: both phones see the same game.</summary>
    public class LockstepTests
    {
        static MatchSetup Setup(uint seed) => new MatchSetup { Seed = seed, Home = 1, Away = 5, HomeSeed = 21, AwaySeed = 22, Difficulty = Difficulty.Pro };

        /// <summary>A scripted player that only sees its own phone's copy of the match.</summary>
        static void Bot(LockstepPeer p, SimRandom r, ref MatchInput stick)
        {
            var m = p.Match; int side = p.Side;
            bool off = side == m.Poss;
            if (off && m.NeedConvChoice) p.Call(CmdKind.Conv, r.Next() < 0.6 ? "1" : "2");
            else if (off && m.NeedOffenseCall)
                p.Call(CmdKind.Offense, m.Down == 4 && m.CanPunt && r.Next() < 0.6 ? "punt" : Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id);
            if (!off && m.NeedDefenseCall) p.Call(CmdKind.Defense, DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id);
            if (m.TickNo % 20 == 0) { stick.MoveX = r.Range(-1, 1); stick.MoveZ = r.Range(-0.3, 1); stick.Turbo = r.Next() < 0.4; }
            var inp = stick;
            bool kicker = m.Kick == KickKind.Kickoff ? !off : off;
            if (m.Phase == Phase.PreSnap && kicker && m.PhaseT > 1.0 && r.Next() < 0.04) inp.Snap = true;
            if (m.Phase == Phase.Live && off) { double x = r.Next(); if (x < 0.012) inp.PassX = true; else if (x < 0.02) inp.PassZ = true; else if (x < 0.025) inp.Action = true; }
            if (m.Phase == Phase.Live && !off && r.Next() < 0.03) inp.Action = true;
            if (_auto) inp = new MatchInput { Auto = true, Snap = inp.Snap };   // the CPU moves "my" player: real football, real scores
            p.Local(inp);
        }

        static bool _auto;
        static int[] _snaps = new int[2];

        static (LockstepPeer a, LockstepPeer b, LoopbackLink la) Play(uint seedA, uint seedB, int latency, int delay, int maxTicks = 60 * 60 * 40, bool adaptive = true)
        {
            var (la, lb) = LoopbackLink.Pair(latency);
            var a = new LockstepPeer(Setup(seedA), 0, la, delay) { Adaptive = adaptive };
            var b = new LockstepPeer(Setup(seedB), 1, lb, delay) { Adaptive = adaptive };
            var r = new[] { new SimRandom(seedA * 3 + 1), new SimRandom(seedA * 7 + 5) };
            var sticks = new MatchInput[2];
            _snaps = new int[2];
            for (int wall = 0; wall < maxTicks && (a.Match.Phase != Phase.Final || b.Match.Phase != Phase.Final); wall++)
            {
                Bot(a, r[0], ref sticks[0]); Bot(b, r[1], ref sticks[1]);
                a.Pump(1); b.Pump(1);   // one tick per frame at most, like the game
                foreach (var e in a.Match.Events) if (e.Kind == EvKind.Snap) _snaps[0]++;
                foreach (var e in b.Match.Events) if (e.Kind == EvKind.Snap) _snaps[1]++;
                a.Match.Events.Clear(); b.Match.Events.Clear();
                la.Advance();
                if (a.DesyncTick >= 0 || b.DesyncTick >= 0) break;
            }
            _lastLinks = (la, lb);
            return (a, b, la);
        }

        static (LoopbackLink a, LoopbackLink b) _lastLinks;

        static void AutoBot(LockstepPeer p, SimRandom r)
        {
            var m = p.Match; bool off = p.Side == m.Poss;
            if (off && m.NeedConvChoice) p.Call(CmdKind.Conv, "1");
            else if (off && m.NeedOffenseCall) p.Call(CmdKind.Offense, Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id);
            if (!off && m.NeedDefenseCall) p.Call(CmdKind.Defense, DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id);
            bool kicker = m.Kick == KickKind.Kickoff ? !off : off;
            p.Local(new MatchInput { Auto = true, Snap = m.Phase == Phase.PreSnap && kicker && m.PhaseT > 1.2 });
        }

        /// <summary>Dec 28 (Chris: the other player must not see the throw coming): the screen shows the aiming ring, its color, the
        /// power meter and the receiver markers only where HumanOnOffense holds, and that is one phone at a time.</summary>
        [Test]
        public void OnlyTheOffensesPhoneShowsTheAiming()
        {
            var (la, lb) = LoopbackLink.Pair(2);
            var a = new LockstepPeer(Setup(11), 0, la, 3); var b = new LockstepPeer(Setup(11), 1, lb, 3);
            var r = new[] { new SimRandom(3), new SimRandom(4) };
            int[] checkedFor = new int[2];
            for (int i = 0; i < 60 * 60 * 20 && (checkedFor[0] < 300 || checkedFor[1] < 300); i++)
            {
                AutoBot(a, r[0]); AutoBot(b, r[1]); a.Pump(1); b.Pump(1); la.Advance();
                foreach (var p in new[] { a, b })
                {
                    var m = p.Match; m.Events.Clear();
                    if (m.Phase != Phase.Live || !m.CanThrow) continue;
                    Assert.AreEqual(p.Side == m.Poss, m.HumanOnOffense, "phone " + p.Side + " with side " + m.Poss + " on offense");
                    checkedFor[p.Side]++;
                }
            }
            Assert.That(checkedFor[0], Is.GreaterThanOrEqualTo(300)); Assert.That(checkedFor[1], Is.GreaterThanOrEqualTo(300));
        }

        [Test]
        public void ATapWaitsWhileTheOtherPhoneIsLateAndCountsOnce()
        {
            var (la, lb) = LoopbackLink.Pair(1);
            var a = new LockstepPeer(Setup(5), 0, la, 3) { Adaptive = false };
            a.Pump(1);   // the first ticks are filled in for both sides
            Assert.IsTrue(a.CanSend);
            // the other phone never answers: this one runs out of ticks it can fill
            for (int i = 0; i < 20; i++) { a.Local(new MatchInput()); a.Pump(1); }
            Assert.IsFalse(a.CanSend, "taps are kept for later instead of sent into nothing");
            Assert.IsFalse(a.Local(new MatchInput { Snap = true }));

            // the lead grows by three ticks at once: the tap is in the first of them only
            var (lc, ld) = LoopbackLink.Pair(0);
            var c = new LockstepPeer(Setup(5), 0, lc, 3);
            c.Pump(1);
            ld.Send(new byte[] { (byte)'D', 0, 0, 0, 0, 6 });
            c.Pump(0);
            while (ld.TryReceive(out _)) { }
            Assert.IsTrue(c.Local(new MatchInput { Switch = true, MoveX = 1 }));
            int sent = 0, taps = 0, moves = 0;
            while (ld.TryReceive(out var p))
            {
                var buf = new byte[InputCodec.Size]; System.Array.Copy(p, 6, buf, 0, buf.Length);
                var inp = InputCodec.Read(buf, 0);
                sent++; if (inp.Switch) taps++; if (inp.MoveX > 0.9) moves++;
            }
            Assert.AreEqual(4, sent, "the tick that was due, and three more"); Assert.AreEqual(1, taps, "one tap switches once"); Assert.AreEqual(4, moves, "the stick stays held");
        }

        [Test]
        public void TwoPhonesPlayTheSameGame()
        {
            foreach (var (lat, delay, adaptive) in new[] { (2, 3, true), (6, 3, false), (6, 3, true), (10, 4, true) })
            {
                // twelve minutes of wall time: what matters is that the two phones never disagree, not who wins
                const int wall = 60 * 60 * 12;
                var (a, b, link) = Play(77, 77, lat, delay, wall, adaptive);
                var m = a.Match;
                TestContext.WriteLine($"latency {lat} delay {delay}{(adaptive ? " adaptive" : " fixed")} -> {a.Delay}/{b.Delay}: speed {100.0 * m.TickNo / wall:0}%, {m.Phase}, half {m.Half} clock {m.Clock:0.0} running {m.ClockRunning}, {m.Score.H}-{m.Score.A} after {m.TickNo}/{b.Match.TickNo} ticks; snaps {_snaps[0]}/{_snaps[1]}; stalls {a.Stalls}/{b.Stalls}; checks {a.Checked}/{b.Checked}; {link.Sent} packets, {link.Bytes} bytes from home");
                Assert.AreEqual(-1, a.DesyncTick); Assert.AreEqual(-1, b.DesyncTick);
                Assert.Greater(a.Checked, 100, "fingerprints were compared all along");
                Assert.Greater(_snaps[0], 20, "plays were run");
                Assert.LessOrEqual(System.Math.Abs(_snaps[0] - _snaps[1]), 1, "both phones saw the same plays (one may be a tick behind)");
                // each phone's record replays to the same state
                if (m.Phase != Phase.Final) a.Session.Finish();
                var bytes = a.Session.Log.ToBytes();
                Assert.AreEqual(-1, MatchSession.Replay(MatchLog.FromBytes(bytes)).firstBadTick);
                if (lat > delay && adaptive)
                {
                    // a game may end before the wall time runs out, so speed is judged by how rarely a phone had to wait
                    Assert.Less(a.Stalls, wall / 50, "the delay grew to cover the latency, so the game runs at (nearly) full speed");
                    Assert.GreaterOrEqual(a.Delay, System.Math.Min(LockstepPeer.MaxDelay, lat + 1));
                }
                else if (lat > delay) Assert.Greater(a.Stalls + b.Stalls, 0, "more latency than input delay means waiting");
                else Assert.LessOrEqual(a.Stalls, delay, "latency under the input delay only waits while the first inputs travel");
            }
        }

        [Test]
        public void ADesyncIsCaught()
        {
            // two phones that built different games (a different seed) must notice at the first fingerprint
            var (a, b, _) = Play(77, 78, 2, 3, 60 * 30);
            TestContext.WriteLine($"desync at {a.DesyncTick}/{b.DesyncTick}");
            Assert.AreEqual(MatchLog.CheckEvery, a.DesyncTick >= 0 ? a.DesyncTick : b.DesyncTick);
        }

        [Test]
        public void EachPhoneMayFollowItsOwnSide()
        {
            // the game builds each phone's match with Human = that phone's side; the sim must still play identically
            foreach (bool same in new[] { true, false })
            {
                LockstepPeer.SameHumanOnBothPhones = same;
                try
                {
                    var (a, b, _) = Play(91, 91, 2, 3, 60 * 60 * 4);
                    TestContext.WriteLine($"Human same on both phones = {same}: {a.Match.TickNo} ticks, checks {a.Checked}, desync {a.DesyncTick}/{b.DesyncTick}, snaps {_snaps[0]}/{_snaps[1]}");
                    Assert.AreEqual(-1, a.DesyncTick, $"same={same}"); Assert.AreEqual(-1, b.DesyncTick, $"same={same}");
                    Assert.Greater(a.Checked, 100);
                    Assert.AreEqual(same ? 0 : 1, b.Match.Human);
                }
                finally { LockstepPeer.SameHumanOnBothPhones = false; }
            }
        }

        [Test]
        public void InviteCodesRoundTrip()
        {
            foreach (var ip in new[] { "192.168.1.23", "10.0.0.5", "172.20.10.2", "127.0.0.1", "192.168.254.254" })
            {
                var code = InviteCode.FromAddress(IPAddress.Parse(ip));
                Assert.AreEqual(8, code.Length, code); Assert.AreEqual('-', code[4]);
                Assert.IsTrue(InviteCode.TryParse(code, out var back), code);
                Assert.AreEqual(ip, back.ToString());
                Assert.IsTrue(InviteCode.TryParse(code.ToLowerInvariant().Replace("-", " "), out back), "typed loosely");
                Assert.AreEqual(ip, back.ToString());
            }
            Assert.IsFalse(InviteCode.TryParse("ABC", out _));
            Assert.IsFalse(InviteCode.TryParse("ABCD-EF0", out _), "0 is not in the code alphabet");
            Assert.AreEqual(3, LanMatch.DelayFor(10));
            Assert.AreEqual(5, LanMatch.DelayFor(80));
            Assert.AreEqual(12, LanMatch.DelayFor(900));
        }

        [Test]
        public void TwoGamesPlayOverARealSocket()
        {
            const int port = 47911;
            var setup = Setup(55);
            using (var host = LanMatch.Host(setup, port, IPAddress.Loopback))
            {
                Assert.AreEqual(LanMatch.State.Hosting, host.Now, host.Status);
                using (var guest = LanMatch.Join(host.Code, port))
                {
                    var sw = Stopwatch.StartNew();
                    while ((host.Now != LanMatch.State.Ready || guest.Now != LanMatch.State.Ready) && sw.ElapsedMilliseconds < 8000
                           && host.Now != LanMatch.State.Failed && guest.Now != LanMatch.State.Failed)
                    { host.Poll(); guest.Poll(); System.Threading.Thread.Sleep(1); }
                    TestContext.WriteLine($"host {host.Now} '{host.Status}' code {host.Code}; guest {guest.Now} '{guest.Status}'; rtt {host.RttMs} ms; delay {host.Peer?.Delay}");
                    Assert.AreEqual(LanMatch.State.Ready, host.Now); Assert.AreEqual(LanMatch.State.Ready, guest.Now);
                    var a = host.Peer; var b = guest.Peer;
                    Assert.AreEqual(0, a.Side); Assert.AreEqual(1, b.Side);
                    Assert.AreEqual(a.Delay, b.Delay);
                    var r = new[] { new SimRandom(5), new SimRandom(6) };
                    var sticks = new MatchInput[2];
                    sw.Restart();
                    while (a.Match.TickNo < 60 * 60 * 2 && sw.ElapsedMilliseconds < 60000)
                    {
                        Bot(a, r[0], ref sticks[0]); Bot(b, r[1], ref sticks[1]);
                        a.Pump(); b.Pump();
                        a.Match.Events.Clear(); b.Match.Events.Clear();
                        if (a.DesyncTick >= 0 || b.DesyncTick >= 0 || host.Link.Closed || guest.Link.Closed) break;
                    }
                    TestContext.WriteLine($"over TCP: {a.Match.TickNo}/{b.Match.TickNo} ticks in {sw.ElapsedMilliseconds} ms, checks {a.Checked}/{b.Checked}, stalls {a.Stalls}/{b.Stalls}");
                    Assert.IsFalse(host.Link.Closed, host.Link.Error); Assert.IsFalse(guest.Link.Closed, guest.Link.Error);
                    Assert.AreEqual(-1, a.DesyncTick); Assert.AreEqual(-1, b.DesyncTick);
                    Assert.Greater(a.Checked, 60);
                    Assert.AreEqual(setup.Seed, b.Session.Log.Setup.Seed, "the guest plays the host's game");
                }
            }
        }

        /// <summary>An outside link (what the internet relay hands over), wrapped so the handshake can see it close.</summary>
        sealed class OutsideLink : IMatchLink
        {
            public readonly LoopbackLink L;
            public OutsideLink(LoopbackLink l) { L = l; }
            public bool Closed { get; set; }
            public string Error => Closed ? "closed" : null;
            public void Send(byte[] p) => L.Send(p);
            public bool TryReceive(out byte[] p) => L.TryReceive(out p);
            public void Dispose() => Closed = true;
        }

        [Test]
        public void AnInternetLinkShakesHandsLikeTheSameWiFi()
        {
            var setup = Setup(77);
            var (la, lb) = LoopbackLink.Pair(4);
            var host = LanMatch.Pending(true, setup, "GETTING AN INVITE CODE");
            var guest = LanMatch.Pending(false, default, "FINDING THE GAME");
            int driven = 0;
            host.Driver = () => driven++;
            host.SetCode("K3XQ7P");
            host.Poll(); guest.Poll();
            Assert.AreEqual(LanMatch.State.Hosting, host.Now); Assert.AreEqual(LanMatch.State.Connecting, guest.Now);
            Assert.AreEqual("K3XQ7P", host.Code);
            Assert.AreEqual(1, driven, "the relay connection is driven from Poll");
            host.Attach(new OutsideLink(la)); guest.Attach(new OutsideLink(lb));
            for (int i = 0; i < 400 && (host.Now != LanMatch.State.Ready || guest.Now != LanMatch.State.Ready); i++) { host.Poll(); guest.Poll(); la.Advance(); }
            Assert.AreEqual(LanMatch.State.Ready, host.Now, host.Status); Assert.AreEqual(LanMatch.State.Ready, guest.Now, guest.Status);
            Assert.AreEqual(0, host.Peer.Side); Assert.AreEqual(1, guest.Peer.Side);
            Assert.AreEqual(host.Peer.Delay, guest.Peer.Delay);
            Assert.AreEqual(setup.Seed, guest.Peer.Session.Log.Setup.Seed, "the guest plays the host's game");
            bool freed = false; host.OnDispose = () => freed = true;
            host.Dispose(); guest.Dispose();
            Assert.IsTrue(freed, "leaving frees the relay connection");
        }

        [Test]
        public void AFriendWhoAsksForARematchThenLeavesIsNoticed()
        {
            const int port = 47791;
            using (var host = LanMatch.Host(Setup(79), port, IPAddress.Loopback))
            using (var guest = LanMatch.Join(host.Code, port))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while ((host.Now != LanMatch.State.Ready || guest.Now != LanMatch.State.Ready) && sw.ElapsedMilliseconds < 8000) { host.Poll(); guest.Poll(); System.Threading.Thread.Sleep(1); }
                Assert.AreEqual(LanMatch.State.Ready, host.Now, host.Status); Assert.AreEqual(LanMatch.State.Ready, guest.Now, guest.Status);
                guest.Peer.AskRematch();
                sw.Restart();
                while (!host.Peer.TheyWantRematch && sw.ElapsedMilliseconds < 5000) { host.Peer.Pump(0); System.Threading.Thread.Sleep(1); }
                Assert.IsTrue(host.Peer.TheyWantRematch);
                Assert.IsFalse(host.LinkClosed, "still on the line");
                guest.Dispose();
                sw.Restart();
                while (!host.LinkClosed && sw.ElapsedMilliseconds < 5000) { host.Peer.Pump(0); System.Threading.Thread.Sleep(1); }
                Assert.IsTrue(host.LinkClosed, "the host notices");
                Assert.AreEqual(LanMatch.LeftError, host.Link.Error);
            }
        }

        [Test]
        public void FriendsTradeNamesAndStrangersDont()
        {
            foreach (bool friends in new[] { true, false })
            {
                var (la, lb) = LoopbackLink.Pair(2);
                var host = LanMatch.Pending(false, default, ""); var guest = LanMatch.Pending(true, default, "");
                host.SetRole(true, Setup(80)); guest.SetRole(false, default);   // settled while they looked
                Assert.AreEqual(LanMatch.State.Hosting, host.Now); Assert.AreEqual(LanMatch.State.Connecting, guest.Now);
                host.MyName = "CHRIS"; guest.MyName = "DAVE É";
                if (friends) { host.MyId = 11; guest.MyId = 12; }
                host.Attach(new OutsideLink(la)); guest.Attach(new OutsideLink(lb));
                for (int i = 0; i < 400 && (host.Now != LanMatch.State.Ready || guest.Now != LanMatch.State.Ready); i++) { host.Poll(); guest.Poll(); la.Advance(); }
                Assert.AreEqual(LanMatch.State.Ready, host.Now, host.Status); Assert.AreEqual(LanMatch.State.Ready, guest.Now, guest.Status);
                Assert.AreEqual(0, host.Peer.Side); Assert.AreEqual(1, guest.Peer.Side);
                Assert.AreEqual(friends ? "DAVE É" : "", host.TheirName); Assert.AreEqual(friends ? "CHRIS" : "", guest.TheirName);
                Assert.AreEqual(friends ? 12ul : 0ul, host.TheirId); Assert.AreEqual(friends ? 11ul : 0ul, guest.TheirId);
                host.Dispose(); guest.Dispose();
            }
        }

        [Test]
        public void TwoDifferentBuildsSaySoInsteadOfFallingOutOfSync()
        {
            int was = LanMatch.BuildId;
            var (la, lb) = LoopbackLink.Pair(4);
            try
            {
                var host = LanMatch.Pending(true, Setup(78), "");
                var guest = LanMatch.Pending(false, default, "");
                LanMatch.BuildId = 1; host.Attach(new OutsideLink(la));
                LanMatch.BuildId = 2; guest.Attach(new OutsideLink(lb));
                for (int i = 0; i < 100; i++)
                {
                    LanMatch.BuildId = 1; host.Poll();
                    LanMatch.BuildId = 2; guest.Poll();
                    la.Advance();
                }
                Assert.AreEqual(LanMatch.State.Failed, host.Now); Assert.AreEqual(LanMatch.State.Failed, guest.Now);
                StringAssert.Contains("DIFFERENT VERSIONS", host.Status); StringAssert.Contains("DIFFERENT VERSIONS", guest.Status);
                host.Dispose(); guest.Dispose();
            }
            finally { LanMatch.BuildId = was; }
        }

        [Test]
        public void PastingAnInviteFindsItsCode()
        {
            foreach (var internet in new[] { true, false })
            {
                string code = internet ? "K3XQ7P" : "ABCD-EFG";
                var text = FootballGame.Game.OnlineSession.InviteText(code, internet);
                Assert.AreEqual(code.Replace("-", ""), InviteCode.Find(text), text);
                Assert.AreEqual(code.Replace("-", ""), InviteCode.Find("Chris: " + text + "\nsee you there"));
            }
            Assert.AreEqual("K3XQ7P", InviteCode.Find(" k3xq7p\n"));
            Assert.AreEqual("ABCDEFG", InviteCode.Find("abcd-efg"));
            Assert.IsNull(InviteCode.Find("want to play some football tonight?"));
            Assert.IsNull(InviteCode.Find("what's the code"));
            Assert.IsNull(InviteCode.Find("")); Assert.IsNull(InviteCode.Find(null));
        }

        [Test]
        public void InternetAndWiFiCodesAreToldApart()
        {
            Assert.IsTrue(FootballGame.Game.OnlineSession.IsInternetCode("k3x q7p"));
            Assert.IsFalse(FootballGame.Game.OnlineSession.IsInternetCode("ABCD-EFG"));
            Assert.AreEqual("K3XQ7P", FootballGame.Game.OnlineSession.Clean(" k3x-q7p "));
        }
    
        [Test]
        public void AWholeGamePlaysToTheFinalWhistleOnBothPhones()
        {
            _auto = true;
            try
            {
                int points = 0;
                foreach (var (lat, delay) in new[] { (2, 3), (7, 3), (9, 3) }) // 9 ticks = 150 ms each way: the plan's Phase 6 gate
                {
                    var (a, b, _) = Play(31, 31, lat, delay, 60 * 60 * 20);
                    var m = a.Match; var n = b.Match;
                    TestContext.WriteLine($"latency {lat} delay {delay} -> {a.Delay}/{b.Delay}: {m.Phase}/{n.Phase} after {m.TickNo}/{n.TickNo} ticks, {m.Score.H}-{m.Score.A} / {n.Score.H}-{n.Score.A}, overtime {m.Ot.Active} period {m.Ot.Period}, snaps {_snaps[0]}/{_snaps[1]}, checks {a.Checked}/{b.Checked}, stalls {a.Stalls}/{b.Stalls}");
                    Assert.AreEqual(-1, a.DesyncTick); Assert.AreEqual(-1, b.DesyncTick);
                    Assert.AreEqual(Phase.Final, m.Phase, "the game ends"); Assert.AreEqual(Phase.Final, n.Phase, "on both phones");
                    Assert.AreEqual(m.Score.H, n.Score.H); Assert.AreEqual(m.Score.A, n.Score.A);
                    Assert.IsTrue(m.Score.H != m.Score.A || m.Ot.Period > Match.OnlineOvertimes, "someone wins, or it is level after the last overtime");
                    // one game in fifty ends 0-0 (Dec 28: 4 of 160, 2 of 160 before), so the points are counted over all three
                    points += m.Score.H + m.Score.A;
                    Assert.Greater(_snaps[0], 20, "it was really played"); Assert.Greater(_snaps[1], 20);
                    Assert.AreEqual(-1, MatchSession.Replay(MatchLog.FromBytes(a.Session.Log.ToBytes())).firstBadTick, "the game replays from its log");
                    Assert.AreEqual(-1, MatchSession.Replay(MatchLog.FromBytes(b.Session.Log.ToBytes())).firstBadTick, "and from the other phone's log");

                    // a rematch over the same link: one phone asks, later the other; the new game starts in step
                    var (la, lb) = (_lastLinks.a, _lastLinks.b);
                    b.AskRematch();
                    for (int i = 0; i < 30; i++) { a.Pump(0); b.Pump(0); la.Advance(); }
                    Assert.IsTrue(a.TheyWantRematch); Assert.IsFalse(a.RematchReady);
                    a.AskRematch();
                    for (int i = 0; i < 30 && !b.RematchReady; i++) { a.Pump(0); b.Pump(0); la.Advance(); }
                    Assert.IsTrue(a.RematchReady); Assert.IsTrue(b.RematchReady);
                    var a2 = a.Rematch(); var b2 = b.Rematch();
                    Assert.AreEqual(a2.Session.Log.Setup.Seed, b2.Session.Log.Setup.Seed);
                    Assert.AreNotEqual(a.Session.Log.Setup.Seed, a2.Session.Log.Setup.Seed);
                    var rr = new[] { new SimRandom(1), new SimRandom(2) };
                    for (int w = 0; w < 60 * 60 * 3; w++)
                    {
                        AutoBot(a2, rr[0]); AutoBot(b2, rr[1]);
                        a2.Pump(1); b2.Pump(1); a2.Match.Events.Clear(); b2.Match.Events.Clear();
                        la.Advance();
                        if (a2.DesyncTick >= 0 || b2.DesyncTick >= 0) break;
                    }
                    TestContext.WriteLine($"  rematch: {a2.Match.TickNo}/{b2.Match.TickNo} ticks, {a2.Match.Score.H}-{a2.Match.Score.A}, checks {a2.Checked}/{b2.Checked}");
                    Assert.AreEqual(-1, a2.DesyncTick); Assert.AreEqual(-1, b2.DesyncTick);
                    Assert.Greater(a2.Match.TickNo, 60 * 60 * 2, "the rematch runs");
                    Assert.Greater(a2.Checked, 60);
                }
                Assert.Greater(points, 0, "points were scored");
            }
            finally { _auto = false; }
        }
    }
}
