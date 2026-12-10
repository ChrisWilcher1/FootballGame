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
                            _in.Enqueue(bytes.ToArray());
                            bytes.Dispose();
                            break;
                        case NetworkEvent.Type.Disconnect:
                            string why = reader.Length > 0 ? ((Unity.Networking.Transport.Error.DisconnectReason)reader.ReadByte()).ToString() : "?";
                            Debug.LogWarning("Head-to-head (internet): relay disconnect, reason " + why);
                            Close(Connected ? "the other phone left" : "no game found at that code");
                            break;
                    }
                }
            }
            Flush();
        }

        public void Send(byte[] packet)
        {
            if (Closed) return;
            _out.Enqueue(packet);
            if (_out.Count > MaxBacklog) { Close("the connection stopped moving"); return; }
            Flush();
        }

        public bool TryReceive(out byte[] packet)
        {
            Update();
            if (_in.Count > 0) { packet = _in.Dequeue(); return true; }
            packet = null;
            return false;
        }

        void Flush()
        {
            if (!Connected || Closed || !_c.IsCreated) return;
            while (_out.Count > 0)
            {
                var p = _out.Peek();
                if (_d.BeginSend(_pipe, _c, out var w) != 0) break;          // the reliable window is full: next frame
                var na = new NativeArray<byte>(p, Allocator.Temp);
                w.WriteBytes(na);
                na.Dispose();
                if (w.HasFailedWrites) { _d.AbortSend(w); Close("a packet was too big"); return; }
                if (_d.EndSend(w) < 0) break;
                _out.Dequeue();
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
