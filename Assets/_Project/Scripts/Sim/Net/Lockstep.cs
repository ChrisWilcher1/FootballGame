using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FootballGame.Sim.Matches;

namespace FootballGame.Sim.Net
{
    /// <summary>
    /// A reliable, ordered message pipe to the other player (a socket, a relay, or the loopback below). The
    /// lockstep peer only needs to send and receive whole packets; how they travel is the transport's business.
    /// </summary>
    public interface INetLink
    {
        void Send(byte[] packet);
        bool TryReceive(out byte[] packet);
    }

    /// <summary>
    /// Two linked ends in one process, with a delay in ticks: what a test (or a local two-phone rehearsal) uses
    /// instead of the network. <see cref="Advance"/> moves the shared clock one tick.
    /// </summary>
    public sealed class LoopbackLink : INetLink
    {
        sealed class Wire { public int Now; }
        readonly Wire _wire;
        readonly Queue<(int at, byte[] data)> _inbox = new Queue<(int, byte[])>();
        LoopbackLink _other;
        public int Latency;
        public int Sent, Bytes;

        LoopbackLink(Wire w, int latency) { _wire = w; Latency = latency; }

        public static (LoopbackLink a, LoopbackLink b) Pair(int latencyTicks)
        {
            var w = new Wire();
            var a = new LoopbackLink(w, latencyTicks); var b = new LoopbackLink(w, latencyTicks);
            a._other = b; b._other = a;
            return (a, b);
        }

        public void Send(byte[] packet) { _other._inbox.Enqueue((_wire.Now + Latency, packet)); Sent++; Bytes += packet.Length; }

        public bool TryReceive(out byte[] packet)
        {
            if (_inbox.Count > 0 && _inbox.Peek().at <= _wire.Now) { packet = _inbox.Dequeue().data; return true; }
            packet = null; return false;
        }

        /// <summary>One tick of wall time passes for both ends.</summary>
        public void Advance() => _wire.Now++;
    }

    /// <summary>
    /// Online head-to-head by deterministic lockstep: both phones run the same match; each sends only its own
    /// stick, buttons and play calls, stamped <see cref="Delay"/> ticks ahead, and a tick runs once both sides'
    /// input for it has arrived. A state fingerprint goes across every <see cref="MatchLog.CheckEvery"/> ticks,
    /// so a desync is caught (and the tick it started) instead of two players silently seeing different games.
    /// The match runs through <see cref="MatchSession"/>, so the finished game is also a replayable log.
    /// </summary>
    public sealed class LockstepPeer
    {
        const byte PInput = (byte)'I', PHash = (byte)'H', PDelay = (byte)'D', PRematch = (byte)'R';
        /// <summary>The most input delay the game will grow to (200 ms).</summary>
        public const int MaxDelay = 12;
        const int Window = 60, LateToGrow = 2, CalmToShrink = 10;

        sealed class Frame
        {
            public MatchInput Input;
            public readonly List<(CmdKind kind, string id)> Calls = new List<(CmdKind, string)>();
        }

        public readonly MatchSession Session;
        public readonly int Side;
        /// <summary>
        /// How many ticks ahead this side stamps its input. It starts where the handshake put it and adapts: each side
        /// watches how early the other's input arrives and, when it comes too late to run on time, asks the other side
        /// to stamp further ahead (and, after a long calm stretch with room to spare, less far, never under the start).
        /// Either side's lead is its own business, so a change never makes the two games differ.
        /// </summary>
        public int Delay { get; private set; }
        public readonly int StartDelay;
        /// <summary>Tests only: keep the delay fixed.</summary>
        public bool Adaptive = true;
        int _arrivals, _late, _minMargin = int.MaxValue, _calm, _asked;
        readonly INetLink _link;
        readonly Dictionary<int, Frame>[] _frames = { new Dictionary<int, Frame>(), new Dictionary<int, Frame>() };
        readonly List<(CmdKind, string)> _calls = new List<(CmdKind, string)>();
        readonly Dictionary<int, ulong> _mine = new Dictionary<int, ulong>(), _theirs = new Dictionary<int, ulong>();
        int _stamped;   // the last tick this side has sent input for

        /// <summary>The first tick whose fingerprints didn't match (-1 while the two games agree).</summary>
        public int DesyncTick { get; private set; } = -1;
        /// <summary>Times <see cref="Pump"/> could not run the next tick because the other side's input hadn't arrived.</summary>
        public int Stalls { get; private set; }
        public int Checked { get; private set; }
        /// <summary>Pumps in a row that found nothing to run (the other phone is late or gone).</summary>
        public int Waiting { get; private set; }

        /// <summary>Tests only: build both phones' match with Human = 0 (the old way) instead of each phone's own side.</summary>
        public static bool SameHumanOnBothPhones;

        public LockstepPeer(MatchSetup setup, int side, INetLink link, int delay = 3)
        {
            // both phones build the same match with both sides human; Human is this phone's side, which only
            // decides whose input it sends and what the screen follows (the sim reads each side's input in that
            // side's own context, so it plays identically on both phones; LockstepTests check exactly that)
            setup.Versus = true; setup.Human = SameHumanOnBothPhones ? 0 : side;
            Session = new MatchSession(setup);
            Side = side & 1; Delay = StartDelay = Math.Max(1, delay); _asked = Delay; _link = link;
            // the first Delay ticks run on empty input from both sides: nobody could have pressed anything yet
            for (int t = 1; t <= Delay; t++) for (int s = 0; s < 2; s++) _frames[s][t] = new Frame();
            _stamped = Delay;
        }

        public Match Match => Session.Match;

        /// <summary>This phone asked for a rematch (after it, this game sends nothing more).</summary>
        public bool WantRematch { get; private set; }
        /// <summary>The other phone asked for a rematch. Everything it sends after that belongs to the next game, so this game stops reading.</summary>
        public bool TheyWantRematch { get; private set; }
        public bool RematchReady => WantRematch && TheyWantRematch;

        public void AskRematch()
        {
            if (WantRematch) return;
            WantRematch = true;
            _link.Send(new byte[] { PRematch, 0, 0, 0, 0 });
        }

        /// <summary>
        /// The next game over the same connection, once both asked: same teams and sides, a new seed both phones
        /// work out the same way, the delay the two agreed at the handshake.
        /// </summary>
        public LockstepPeer Rematch()
        {
            if (!RematchReady) throw new InvalidOperationException("both phones must ask for the rematch");
            return new LockstepPeer(NextSetup(Session.Log.Setup), Side, _link, StartDelay) { Adaptive = Adaptive };
        }

        public static MatchSetup NextSetup(MatchSetup s)
        {
            s.Seed = s.Seed * 1664525u + 1013904223u;
            s.HomeSeed = s.HomeSeed * 22695477u + 1u;
            s.AwaySeed = s.AwaySeed * 22695477u + 7u;
            return s;
        }

        /// <summary>A play call (or try choice) from this side; it goes out with the next input.</summary>
        public void Call(CmdKind kind, string id)
        {
            if (kind == CmdKind.Input) return;
            // the latest pick of each kind wins: tapping cards (or a bot calling every frame) while waiting never piles up
            _calls.RemoveAll(c => c.Item1 == kind);
            _calls.Add((kind, id));
        }

        /// <summary>Would <see cref="Local"/> take an input now? While it won't, taps should be kept for when it will.</summary>
        public bool CanSend => !WantRematch && _stamped < Match.TickNo + Delay;

        /// <summary>
        /// This side's input for the next free tick (Delay ahead of the match). Returns false, and sends nothing,
        /// when this side is already Delay ticks ahead: the match is waiting on the other player.
        /// </summary>
        public bool Local(in MatchInput input)
        {
            if (!CanSend) return false;
            // after the delay grew, the gap is filled with the held stick and TURBO; a tap (and a play call) counts once
            bool first = true;
            do
            {
                int tick = ++_stamped;
                var f = new Frame { Input = InputCodec.Quantize(first ? input : new MatchInput { MoveX = input.MoveX, MoveZ = input.MoveZ, Turbo = input.Turbo, Auto = input.Auto }) };
                if (first) { f.Calls.AddRange(_calls); _calls.Clear(); first = false; }
                _frames[Side][tick] = f;
                _link.Send(InputPacket(tick, (byte)Side, f));
            } while (_stamped < Match.TickNo + Delay);
            return true;
        }

        /// <summary>Reads what arrived and runs every tick both sides have input for. Returns the ticks run.</summary>
        public int Pump(int maxTicks = int.MaxValue)
        {
            while (!TheyWantRematch && _link.TryReceive(out var p)) Read(p);
            int ran = 0;
            while (Match.Phase != Phase.Final && ran < maxTicks)
            {
                int next = Match.TickNo + 1;
                if (!_frames[0].TryGetValue(next, out var f0) || !_frames[1].TryGetValue(next, out var f1)) { if (ran == 0) { Stalls++; Waiting++; } break; }
                Waiting = 0;
                _frames[0].Remove(next); _frames[1].Remove(next);
                // same order on both phones: home's calls, away's calls, then both inputs
                foreach (var (k, id) in f0.Calls) Session.Apply(new NetCommand { Side = 0, Kind = k, Id = id });
                foreach (var (k, id) in f1.Calls) Session.Apply(new NetCommand { Side = 1, Kind = k, Id = id });
                Session.Apply(new NetCommand { Side = 0, Kind = CmdKind.Input, Input = f0.Input });
                Session.Apply(new NetCommand { Side = 1, Kind = CmdKind.Input, Input = f1.Input });
                Session.Step();
                ran++;
                if (Match.TickNo % MatchLog.CheckEvery == 0)
                {
                    ulong h = Match.StateHash();
                    _mine[Match.TickNo] = h;
                    _link.Send(HashPacket(Match.TickNo, h));
                    Compare(Match.TickNo);
                }
            }
            if (Match.Phase == Phase.Final && Session.Log.EndTick == 0) Session.Finish();
            return ran;
        }

        /// <summary>
        /// The other side's input for a tick arrived <paramref name="margin"/> ticks before this phone needs it;
        /// <paramref name="late"/> when this phone had already stopped to wait for it. Every <see cref="Window"/>
        /// arrivals, ask the other side to stamp further ahead if inputs came late, or a tick less after a long calm
        /// with room to spare.
        /// </summary>
        void Arrived(int margin, bool late)
        {
            if (!Adaptive) return;
            _arrivals++;
            if (late) _late++;
            _minMargin = Math.Min(_minMargin, margin);
            if (_arrivals < Window) return;
            int want = _asked;
            if (_late >= LateToGrow) { want = Math.Min(MaxDelay, _asked + (_late > Window / 4 ? 2 : 1)); _calm = 0; }
            else if (_minMargin >= 3) { if (++_calm >= CalmToShrink) { want = Math.Max(StartDelay, _asked - 1); _calm = 0; } }
            else _calm = 0;
            _arrivals = 0; _late = 0; _minMargin = int.MaxValue;
            if (want != _asked) { _asked = want; _link.Send(new byte[] { PDelay, 0, 0, 0, 0, (byte)want }); }
        }

        void Compare(int tick)
        {
            if (!_mine.TryGetValue(tick, out var a) || !_theirs.TryGetValue(tick, out var b)) return;
            _mine.Remove(tick); _theirs.Remove(tick);
            Checked++;
            if (a != b && DesyncTick < 0) DesyncTick = tick;
        }

        void Read(byte[] p)
        {
            using (var r = new BinaryReader(new MemoryStream(p)))
            {
                byte type = r.ReadByte();
                int tick = r.ReadInt32();
                if (type == PRematch) { TheyWantRematch = true; return; }
                if (type == PHash) { _theirs[tick] = r.ReadUInt64(); Compare(tick); return; }
                if (type == PDelay) { if (Adaptive) Delay = Math.Max(StartDelay, Math.Min(MaxDelay, (int)r.ReadByte())); return; }
                if (type != PInput) throw new InvalidDataException("unknown packet");
                int side = r.ReadByte() & 1;
                var f = new Frame { Input = InputCodec.Read(r.ReadBytes(InputCodec.Size), 0) };
                int n = r.ReadByte();
                for (int i = 0; i < n; i++) f.Calls.Add(((CmdKind)r.ReadByte(), r.ReadString()));
                if (tick > Match.TickNo) _frames[side][tick] = f;
                if (side != Side) Arrived(tick - Match.TickNo, Waiting >= 1);   // late: this phone had already stopped to wait for it
            }
        }

        static byte[] InputPacket(int tick, byte side, Frame f)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(PInput); w.Write(tick); w.Write(side);
                var buf = new byte[InputCodec.Size]; InputCodec.Write(f.Input, buf, 0); w.Write(buf);
                w.Write((byte)f.Calls.Count);
                foreach (var (k, id) in f.Calls) { w.Write((byte)k); w.Write(id ?? ""); }
                return ms.ToArray();
            }
        }

        static byte[] HashPacket(int tick, ulong h)
        {
            var b = new byte[13];
            b[0] = PHash;
            BitConverter.GetBytes(tick).CopyTo(b, 1);
            BitConverter.GetBytes(h).CopyTo(b, 5);
            return b;
        }
    }
}
