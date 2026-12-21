using System;
using System.Collections.Generic;
using FootballGame.Sim.Net;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

namespace FootballGame.Online
{
    /// <summary>
    /// The lockstep packets over Unity Relay: a Unity Transport driver bound to a relay allocation, one reliable,
    /// in-order pipe to the other phone. Updated once a frame from <see cref="TryReceive"/> (which the game calls every
    /// frame) or <see cref="Update"/>. Packets that don't fit the reliable window yet wait in a queue.
    /// </summary>
    public sealed class RelayLink : IMatchLink
    {
        const int MaxBacklog = 900;   // 15 s of ticks

        NetworkDriver _d;
        NetworkPipeline _pipe;
        NetworkConnection _c;
        readonly bool _host;
        readonly Queue<byte[]> _in = new Queue<byte[]>();
        readonly Queue<byte[]> _out = new Queue<byte[]>();
        int _frame = -1;

        public bool Connected { get; private set; }
        public bool Closed { get; private set; }
        public string Error { get; private set; }

        /// <summary>
        /// Every live link is updated once a frame by this, whoever else reads it: the relay needs its keep-alives and
        /// queued packets sent even while nothing reads the link (a scene loading, a phone already Ready waiting for the other).
        /// </summary>
        sealed class Pump : MonoBehaviour
        {
            public static readonly List<RelayLink> Live = new List<RelayLink>();
            static Pump _me;
            public static void Add(RelayLink l)
            {
                Live.Add(l);
                if (_me != null) return;
                var go = new GameObject("RelayPump");
                DontDestroyOnLoad(go);
                _me = go.AddComponent<Pump>();
            }
            void LateUpdate() { for (int i = Live.Count - 1; i >= 0; i--) Live[i].Tick(true); }
        }

        public RelayLink(RelayServerData relay, bool host)
        {
            _host = host;
            Pump.Add(this);
            var s = new NetworkSettings();
            s.WithRelayParameters(ref relay);
            s.WithNetworkConfigParameters(disconnectTimeoutMS: 10000);
            s.WithReliableStageParameters(windowSize: 64);
            _d = NetworkDriver.Create(s);
            _pipe = _d.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            if (_d.Bind(NetworkEndpoint.AnyIpv4) != 0) { Close("could not open the connection"); return; }
            if (host) { if (_d.Listen() != 0) Close("could not wait for the other phone"); }
            else _c = _d.Connect(relay.Endpoint);
        }

        public void Update() => Tick(false);

        /// <summary>Once a frame from readers; the end-of-frame pump always runs, so what was sent this frame goes out now.</summary>
        void Tick(bool endOfFrame)
        {
            if (Closed || !_d.IsCreated) return;
            if (!endOfFrame && _frame == Time.frameCount) return;
            _frame = Time.frameCount;
            _d.ScheduleUpdate().Complete();
            if (_host && !_c.IsCreated)
            {
                // nobody joined and the relay let the code go (the phone slept or the app was in the background)
                if (_d.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid) { Close(FootballGame.Game.OnlineSession.InviteExpired); return; }
                var c = _d.Accept();
                if (c.IsCreated) { _c = c; Connected = true; }
            }
            if (_c.IsCreated)
            {
                NetworkEvent.Type t;
                while (!Closed && (t = _d.PopEventForConnection(_c, out var reader, out _)) != NetworkEvent.Type.Empty)
                {
                    switch (t)
                    {
                        case NetworkEvent.Type.Connect: Connected = true; break;
                        case NetworkEvent.Type.Data:
                            var bytes = new NativeArray<byte>(reader.Length, Allocator.Temp);
                            reader.ReadBytes(bytes);
                            Unbatch(bytes.ToArray());
                            bytes.Dispose();
                            break;
                        case NetworkEvent.Type.Disconnect:
                            var reason = reader.Length > 0 ? (Unity.Networking.Transport.Error.DisconnectReason)reader.ReadByte() : default;
                            string why = reason.ToString();
                            Debug.LogWarning("Head-to-head (internet): relay disconnect, reason " + why);
                            Close(!Connected ? "no game found at that code" : reason == Unity.Networking.Transport.Error.DisconnectReason.ClosedByRemote ? LanMatch.LeftError : "connection lost");
                            break;
                    }
                }
            }
            Flush();
        }

        public void Send(byte[] packet)
        {
            if (Closed) return;
            if (packet.Length > MaxPacket) { Close("a packet was too big (" + packet.Length + " bytes)"); return; }
            _out.Enqueue(packet);
            if (_out.Count > MaxBacklog) Close("the connection stopped moving");
            // sent with everything else queued this frame, at the next update (end of frame at the latest)
        }

        public bool TryReceive(out byte[] packet)
        {
            Update();
            if (_in.Count > 0) { packet = _in.Dequeue(); return true; }
            packet = null;
            return false;
        }

        const int MaxPacket = 900, Batch = 1000;

        /// <summary>
        /// Everything queued goes out batched: as many packets as fit in one relay message (each with a 2-byte length),
        /// so a frame's inputs, hashes and calls cost one slot of the reliable window, not one each. When the window
        /// or the send queue is full, the rest waits for the next frame.
        /// </summary>
        void Flush()
        {
            if (!Connected || Closed || !_c.IsCreated) return;
            while (_out.Count > 0)
            {
                int size = 0, n = 0;
                foreach (var p in _out) { if (size + 2 + p.Length > Batch && n > 0) break; size += 2 + p.Length; n++; }
                if (_d.BeginSend(_pipe, _c, out var w, size) != 0) break;          // the reliable window is full: next frame
                var buf = new NativeArray<byte>(size, Allocator.Temp);
                int at = 0;
                for (int i = 0; i < n; i++)
                {
                    var p = _out.Dequeue();
                    buf[at++] = (byte)(p.Length & 0xFF); buf[at++] = (byte)(p.Length >> 8);
                    for (int k = 0; k < p.Length; k++) buf[at++] = p[k];
                    _sending.Add(p);
                }
                w.WriteBytes(buf);
                buf.Dispose();
                if (w.HasFailedWrites || _d.EndSend(w) < 0)
                {
                    if (w.HasFailedWrites) _d.AbortSend(w);
                    // put them back in front, in order, and try next frame
                    var rest = new List<byte[]>(_sending); rest.AddRange(_out); _out.Clear(); foreach (var p in rest) _out.Enqueue(p);
                    _sending.Clear();
                    if (++_failedSends > 300) Close("the connection stopped moving");
                    break;
                }
                _sending.Clear(); _failedSends = 0;
            }
        }

        readonly List<byte[]> _sending = new List<byte[]>();
        int _failedSends;

        void Unbatch(byte[] m)
        {
            int at = 0;
            while (at + 2 <= m.Length)
            {
                int len = m[at] | (m[at + 1] << 8); at += 2;
                if (len < 0 || at + len > m.Length) { Close("a garbled message"); return; }
                var p = new byte[len];
                Array.Copy(m, at, p, 0, len); at += len;
                _in.Enqueue(p);
            }
        }

        void Close(string why)
        {
            if (Closed) return;
            Closed = true; Error = why;
        }

        public void Dispose()
        {
            Pump.Live.Remove(this);
            Close("closed");
            if (!_d.IsCreated) return;
            if (_c.IsCreated) { _d.Disconnect(_c); _d.ScheduleUpdate().Complete(); }
            _d.Dispose();
        }
    }
}
