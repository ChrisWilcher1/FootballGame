using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using FootballGame.Sim.Players;

namespace FootballGame.Sim.Net
{
    /// <summary>
    /// A TCP connection carrying whole packets (4-byte length, then the bytes). Never blocks the caller on reads:
    /// <see cref="TryReceive"/> only takes what has already arrived. Nagle is off so small input packets go at once.
    /// </summary>
    /// <summary>A live link to the other phone that can drop: closed means the other phone left or the line died.</summary>
    public interface IMatchLink : INetLink, IDisposable
    {
        bool Closed { get; }
        string Error { get; }
    }

    public sealed class TcpLink : IMatchLink
    {
        readonly TcpClient _c;
        readonly NetworkStream _s;
        readonly List<byte> _buf = new List<byte>();
        readonly byte[] _chunk = new byte[4096];
        public bool Closed { get; private set; }
        public string Error { get; private set; }

        public TcpLink(TcpClient c) { _c = c; _c.NoDelay = true; _s = c.GetStream(); }

        public void Send(byte[] packet)
        {
            if (Closed) return;
            try
            {
                var head = BitConverter.GetBytes(packet.Length);
                var all = new byte[4 + packet.Length];
                head.CopyTo(all, 0); packet.CopyTo(all, 4);
                _s.Write(all, 0, all.Length);
            }
            catch (Exception e) { Close(e.Message); }
        }

        /// <summary>Takes in what has arrived, without handing any of it out: this is where a closed line shows up.</summary>
        public void Fill()
        {
            if (Closed) return;
            try
            {
                while (_s.DataAvailable)
                {
                    int n = _s.Read(_chunk, 0, _chunk.Length);
                    if (n <= 0) { Close(LanMatch.LeftError); break; }
                    for (int i = 0; i < n; i++) _buf.Add(_chunk[i]);
                }
                if (!Closed && _c.Client.Poll(0, SelectMode.SelectRead) && _c.Available == 0 && _buf.Count < 4) Close(LanMatch.LeftError);
            }
            catch (Exception e) { Close(e.Message); }
        }

        public bool TryReceive(out byte[] packet)
        {
            packet = null;
            if (Closed) return false;
            Fill();
            if (_buf.Count < 4) return false;
            int len = BitConverter.ToInt32(new[] { _buf[0], _buf[1], _buf[2], _buf[3] }, 0);
            if (len < 0 || len > 1 << 20) { Close("bad packet"); return false; }
            if (_buf.Count < 4 + len) return false;
            packet = _buf.GetRange(4, len).ToArray();
            _buf.RemoveRange(0, 4 + len);
            return true;
        }

        void Close(string why) { if (Closed) return; Closed = true; Error = why; try { _c.Close(); } catch { } }
        public void Dispose() => Close("closed");
    }

    /// <summary>
    /// Invite codes for a game on the same Wi-Fi: the host's local IPv4 address as 7 letters and digits that are
    /// easy to read out (no 0/O or 1/I), shown as "ABCD-EFG".
    /// </summary>
    public static class InviteCode
    {
        const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // 32 symbols, 5 bits each

        public static string FromAddress(IPAddress a)
        {
            var b = a.GetAddressBytes();
            if (b.Length != 4) throw new ArgumentException("IPv4 only");
            ulong v = ((ulong)b[0] << 24) | ((ulong)b[1] << 16) | ((ulong)b[2] << 8) | b[3];
            var c = new char[7];
            for (int i = 6; i >= 0; i--) { c[i] = Alphabet[(int)(v & 31)]; v >>= 5; }
            return new string(c, 0, 4) + "-" + new string(c, 4, 3);
        }

        public static bool TryParse(string code, out IPAddress a)
        {
            a = null;
            if (code == null) return false;
            ulong v = 0; int n = 0;
            foreach (char ch in code.ToUpperInvariant())
            {
                if (ch == '-' || ch == ' ') continue;
                int k = Alphabet.IndexOf(ch);
                if (k < 0) return false;
                v = (v << 5) | (uint)k; n++;
            }
            if (n != 7 || v > uint.MaxValue) return false;
            a = new IPAddress(new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v });
            return true;
        }

        /// <summary>
        /// The code in whatever the player pasted: just the code, or the whole invite message (the code after the
        /// word CODE). Six letters and digits for an internet game, seven for the same Wi-Fi; null when there's none.
        /// </summary>
        public static string Find(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            if (text.Length > 2000) text = text.Substring(0, 2000);
            var t = text.ToUpperInvariant();
            var whole = Bare(t.Trim());
            if (whole != null) return whole;
            for (int at = t.IndexOf("CODE", StringComparison.Ordinal); at >= 0; at = t.IndexOf("CODE", at + 4, StringComparison.Ordinal))
            {
                int i = at + 4;
                while (i < t.Length && (t[i] == ':' || char.IsWhiteSpace(t[i]))) i++;
                int j = i;
                while (j < t.Length && (t[j] == '-' || IsCodeChar(t[j]))) j++;
                var c = Bare(t.Substring(i, j - i));
                if (c != null) return c;
            }
            return null;
        }

        static bool IsCodeChar(char c) => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9';

        /// <summary>The text with its dashes and spaces out, if what's left is exactly a code.</summary>
        static string Bare(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s)
            {
                if (c == '-' || c == ' ') continue;
                if (!IsCodeChar(c) || sb.Length == 7) return null;
                sb.Append(c);
            }
            return sb.Length >= 6 ? sb.ToString() : null;
        }

        /// <summary>This phone's address on the local network (the first private IPv4 address), or null.</summary>
        public static IPAddress LocalAddress()
        {
            // the interface the phone would use to reach the network first (Wi-Fi), then any private address
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPEndPoint(IPAddress.Parse("10.255.255.255"), 1));   // no packet is sent; this only picks the outgoing interface
                    if (s.LocalEndPoint is IPEndPoint ep && IsPrivate(ep.Address)) return ep.Address;
                }
            }
            catch { }
            try
            {
                foreach (var a in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (a.AddressFamily == AddressFamily.InterNetwork && IsPrivate(a)) return a;
            }
            catch { }
            return null;
        }

        static bool IsPrivate(IPAddress a)
        {
            var b = a.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168);
        }
    }

    /// <summary>
    /// Setting up a head-to-head game between two phones: the host listens and shows an invite code; the guest
    /// types it and connects. They check they run the same version, the host measures the round trip with a few
    /// pings and picks the input delay from it, sends the match setup, and both start a <see cref="LockstepPeer"/>.
    /// Call <see cref="Poll"/> every frame; nothing here blocks.
    /// </summary>
    public sealed class LanMatch : IDisposable
    {
        public const int Port = 47777;
        public const int ProtocolVersion = 5;   // 5: players' own teams; 2: the guest's team in Hello, rematches; 3: the build in Hello; 4: the player's id and name
        /// <summary>
        /// Which build this phone runs (set by the game from its build stamp; 0 = unknown). Two builds can play the
        /// same inputs differently, so a game between them would fall out of sync: the handshake says so up front.
        /// </summary>
        public static int BuildId;
        /// <summary><see cref="IMatchLink.Error"/> when the other phone closed the game itself (not a dropped connection).</summary>
        public const string LeftError = "the other phone left";
        const byte PHello = (byte)'V', PPing = (byte)'P', PPong = (byte)'Q', PStart = (byte)'S', PTeam = (byte)'T';
        const int Pings = 6;

        public enum State { Hosting, Connecting, Handshake, Ready, Failed }
        public State Now { get; private set; }
        public string Status { get; private set; } = "";
        public string Code { get; private set; }
        public LockstepPeer Peer { get; private set; }
        public int RttMs { get; private set; }
        public bool IsHost { get; private set; }
        /// <summary>The team this phone's player picked (the guest's goes to the host in Hello; -1 = whatever the host set).</summary>
        public int MyTeam = -1;
        /// <summary>
        /// This player's own team, written down (<see cref="MatchSetup.ReadTeam"/>), when the game is between own teams
        /// instead of League ones. Both phones must bring one. With it goes the account, so the server can pair the reports.
        /// </summary>
        public byte[] MyOwnTeam;
        public string MyAccount = "";
        public byte[] TheirOwnTeam { get; private set; }
        public string TheirAccount { get; private set; } = "";
        byte[][] _theirParts;
        /// <summary>A few hundred bytes a packet: the relay takes no large ones.</summary>
        const int PartSize = 700, MostParts = 40, OwnTeamMark = 254;

        /// <summary>What the other phone is told about this player: a name and an id for the record between them (0 = a stranger, tell nothing).</summary>
        public string MyName = "";
        public ulong MyId;
        /// <summary>The same from the other phone, as it sent it (clean the name before showing it).</summary>
        public string TheirName { get; private set; } = "";
        public ulong TheirId { get; private set; }

        TcpListener _listener;
        TcpClient _client;
        IMatchLink _link;
        MatchSetup _setup;
        /// <summary>For a game over the internet: called first on every <see cref="Poll"/> to drive the outside connection.</summary>
        public Action Driver;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        readonly List<long> _rtts = new List<long>();
        long _pingSent = -1;
        IAsyncResult _connecting;

        LanMatch(bool host) { IsHost = host; }

        /// <summary>Host a game on this network. The setup (teams, seed, difficulty) is the host's; the host plays home.</summary>
        public static LanMatch Host(MatchSetup setup, int port = Port, IPAddress bindTo = null)
        {
            var m = new LanMatch(true) { _setup = setup };
            try
            {
                m._listener = new TcpListener(bindTo ?? IPAddress.Any, port);
                m._listener.Start();
                var me = bindTo != null && !bindTo.Equals(IPAddress.Any) ? bindTo : InviteCode.LocalAddress();
                if (me == null) { m.Fail("This phone isn't on Wi-Fi"); return m; }
                m.Code = InviteCode.FromAddress(me);
                m.Now = State.Hosting; m.Status = "WAITING FOR YOUR OPPONENT";
            }
            catch (Exception e) { m.Fail("Could not host: " + e.GetType().Name + ": " + e.Message); }
            return m;
        }

        /// <summary>Join a game from its invite code.</summary>
        public static LanMatch Join(string code, int port = Port)
        {
            var m = new LanMatch(false);
            if (!InviteCode.TryParse(code, out var addr)) { m.Fail(string.IsNullOrWhiteSpace(code) ? "Type or paste your friend's code first" : "That code doesn't look right · Check it and try again"); return m; }
            try
            {
                m._client = new TcpClient(AddressFamily.InterNetwork);
                m._connecting = m._client.BeginConnect(addr, port, null, null);
                m.Now = State.Connecting; m.Status = "CONNECTING";
            }
            catch (Exception e) { m.Fail("Could not connect: " + e.Message); }
            return m;
        }

        /// <summary>
        /// A handshake over a link that something else connects (internet play through a relay): starts hosting or
        /// connecting with no socket of its own; call <see cref="Attach"/> once the link is up.
        /// </summary>
        public static LanMatch Pending(bool host, MatchSetup setup, string status)
            => new LanMatch(host) { _setup = setup, Now = host ? State.Hosting : State.Connecting, Status = status };

        /// <summary>
        /// Two phones looking for each other: which of them hosts is settled only while they look. Allowed until a
        /// link is attached.
        /// </summary>
        public void SetRole(bool host, MatchSetup setup)
        {
            if (_link != null || Now == State.Failed) return;
            IsHost = host; _setup = setup; Now = host ? State.Hosting : State.Connecting;
        }

        public void SetCode(string code) => Code = code;
        public void SetStatus(string status) { if (Now != State.Failed) Status = status; }
        public void FailWith(string why) => Fail(why);

        /// <summary>The outside link is connected: shake hands over it exactly as on the same Wi-Fi.</summary>
        public void Attach(IMatchLink link)
        {
            if (Now == State.Failed) { link.Dispose(); return; }
            _link = link;
            Introduce();
            Now = State.Handshake; Status = "CONNECTED · CHECKING THE LINE";
            if (IsHost) SendPing();
        }

        public void Poll()
        {
            try { Driver?.Invoke(); if (Now != State.Failed) Step(); }
            catch (Exception e) { Fail(e.Message); }
        }

        void Step()
        {
            switch (Now)
            {
                case State.Hosting:
                    if (_listener != null && _listener.Pending())
                    {
                        _link = new TcpLink(_listener.AcceptTcpClient());
                        _listener.Stop(); _listener = null;
                        Introduce();
                        Now = State.Handshake; Status = "CONNECTED · CHECKING THE LINE";
                        SendPing();
                    }
                    break;
                case State.Connecting:
                    if (_connecting == null) break;
                    if (_connecting.IsCompleted)
                    {
                        _client.EndConnect(_connecting);
                        _link = new TcpLink(_client);
                        Introduce();
                        Now = State.Handshake; Status = "CONNECTED · CHECKING THE LINE";
                    }
                    else if (_clock.ElapsedMilliseconds > 8000) Fail("No game found at that code");
                    break;
                case State.Handshake:
                    while (Now == State.Handshake && _link.TryReceive(out var p)) Handle(p);
                    if (_link.Closed) Fail("Connection lost: " + _link.Error);
                    break;
            }
        }

        void Introduce()
        {
            Send(Hello());
            if (MyOwnTeam == null) return;
            var id = System.Text.Encoding.UTF8.GetBytes(MyAccount ?? "");
            int idLen = Math.Min(id.Length, 64), parts = (MyOwnTeam.Length + PartSize - 1) / PartSize;
            for (int i = 0; i < parts; i++)
            {
                int n = Math.Min(PartSize, MyOwnTeam.Length - i * PartSize);
                var b = new byte[4 + idLen + n];
                b[0] = PTeam; b[1] = (byte)i; b[2] = (byte)parts; b[3] = (byte)idLen;
                Array.Copy(id, 0, b, 4, idLen); Array.Copy(MyOwnTeam, i * PartSize, b, 4 + idLen, n);
                Send(b);
            }
        }

        void ReadPart(byte[] p)
        {
            int i = p.Length > 4 ? p[1] : 255, parts = p.Length > 4 ? p[2] : 0, idLen = p.Length > 4 ? p[3] : 0;
            if (MyOwnTeam == null || TheirOwnTeam != null || parts == 0 || parts > MostParts || i >= parts || 4 + idLen >= p.Length || p.Length > 4 + idLen + PartSize) { Fail("The other phone's team could not be read"); return; }
            if (_theirParts == null) _theirParts = new byte[parts][];
            if (_theirParts.Length != parts) { Fail("The other phone's team could not be read"); return; }
            _theirParts[i] = new byte[p.Length - 4 - idLen];
            Array.Copy(p, 4 + idLen, _theirParts[i], 0, _theirParts[i].Length);
            if (Array.Exists(_theirParts, x => x == null)) return;
            var all = new List<byte>(); foreach (var x in _theirParts) all.AddRange(x);
            try { if (MatchSetup.ReadTeam?.Invoke(all.ToArray()) == null) throw new FormatException("nothing reads it"); }
            catch (FormatException) { Fail("The other phone's team could not be read"); return; }
            TheirAccount = System.Text.Encoding.UTF8.GetString(p, 4, idLen);
            TheirOwnTeam = all.ToArray();
            if (_waiting) Go();
        }

        byte[] Hello()
        {
            var name = System.Text.Encoding.UTF8.GetBytes(MyId == 0 ? "" : MyName ?? "");
            int n = Math.Min(name.Length, 48);
            var b = new byte[16 + n];
            b[0] = PHello; b[1] = ProtocolVersion; b[2] = (byte)(MyOwnTeam != null ? OwnTeamMark : MyTeam < 0 ? 255 : MyTeam);
            BitConverter.GetBytes(BuildId).CopyTo(b, 3);
            BitConverter.GetBytes(MyId).CopyTo(b, 7);
            b[15] = (byte)n; Array.Copy(name, 0, b, 16, n);
            return b;
        }

        void SendPing() { _pingSent = _clock.ElapsedTicks; Send(new[] { PPing }); }

        void Handle(byte[] p)
        {
            switch (p[0])
            {
                case PHello:
                    if (p.Length < 7 || p[1] != ProtocolVersion || BitConverter.ToInt32(p, 3) != BuildId)
                    {
                        // stay on the line: the other phone reads this one's Hello and says the same thing
                        Fail("The two phones have different versions of the game · Update both", false);
                        break;
                    }
                    if ((p[2] == OwnTeamMark) != (MyOwnTeam != null)) { Fail("One of you is playing My Team and the other isn't", false); break; }
                    if (p.Length >= 16)
                    {
                        TheirId = BitConverter.ToUInt64(p, 7);
                        TheirName = System.Text.Encoding.UTF8.GetString(p, 16, Math.Min(p[15], p.Length - 16));
                    }
                    // the guest plays the team they picked, unless it's the host's own
                    if (IsHost && p.Length >= 3 && p[2] < FootballGame.Sim.Teams.League.Teams.Length && p[2] != _setup.Home) _setup.Away = p[2];
                    break;
                case PTeam: ReadPart(p); break;
                case PPing: Send(new[] { PPong }); break;
                case PPong:
                    if (!IsHost || _pingSent < 0) break;
                    _rtts.Add((_clock.ElapsedTicks - _pingSent) * 1000 / Stopwatch.Frequency);
                    if (_rtts.Count < Pings) { SendPing(); break; }
                    _rtts.Sort();
                    RttMs = (int)_rtts[_rtts.Count / 2];
                    if (MyOwnTeam != null && TheirOwnTeam == null) _waiting = true; else Go();
                    break;
                case PStart:
                    if (IsHost) break;
                    var (setup, d, rtt) = ReadStart(p);
                    RttMs = rtt;
                    if (MyOwnTeam != null)
                    {
                        if (TheirOwnTeam == null) { Fail("The other phone's team could not be read"); break; }
                        setup.HomeTeam = TheirOwnTeam; setup.AwayTeam = MyOwnTeam;
                    }
                    Begin(setup, 1, d);
                    break;
            }
        }

        bool _waiting;   // the line is measured, and the guest's team is still on its way
        void Go()
        {
            _waiting = false;
            if (MyOwnTeam != null) { _setup.HomeTeam = MyOwnTeam; _setup.AwayTeam = TheirOwnTeam; }
            int delay = DelayFor(RttMs);
            Send(StartPacket(_setup, delay));
            Begin(_setup, 0, delay);
        }

        /// <summary>Input delay in ticks for a round trip: one way plus a margin, never under 3 or over 12 (200 ms).</summary>
        public static int DelayFor(int rttMs) => Math.Max(3, Math.Min(12, (int)Math.Ceiling(rttMs / 2.0 / (1000.0 / 60)) + 2));

        void Begin(MatchSetup setup, int side, int delay)
        {
            Peer = new LockstepPeer(setup, side, _link, delay);
            Now = State.Ready; Status = $"READY · {RttMs} MS";
        }

        byte[] StartPacket(MatchSetup s, int delay)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(PStart); w.Write(s.Seed); w.Write(s.Home); w.Write(s.Away); w.Write(s.HomeSeed); w.Write(s.AwaySeed);
                w.Write((int)s.Difficulty); w.Write(delay); w.Write(RttMs);
                return ms.ToArray();
            }
        }

        static (MatchSetup, int, int) ReadStart(byte[] p)
        {
            using (var r = new BinaryReader(new MemoryStream(p)))
            {
                r.ReadByte();
                var s = new MatchSetup { Seed = r.ReadUInt32(), Home = r.ReadInt32(), Away = r.ReadInt32(), HomeSeed = r.ReadUInt32(), AwaySeed = r.ReadUInt32(), Difficulty = (Difficulty)r.ReadInt32() };
                int delay = r.ReadInt32(), rtt = r.ReadInt32();
                return (s, delay, rtt);
            }
        }

        void Send(byte[] p) => _link?.Send(p);

        void Fail(string why, bool hangUp = true)
        {
            if (Now == State.Failed) return;
            Now = State.Failed; Status = why.ToUpperInvariant();
            try { _listener?.Stop(); } catch { }
            if (hangUp) _link?.Dispose();
        }

        /// <summary>The link, for a live game (closed means the other phone left).</summary>
        public IMatchLink Link => _link;

        /// <summary>
        /// Has the other phone gone? Works even when nothing reads the link (after a rematch request this game stops
        /// reading, so the next game's packets wait their turn).
        /// </summary>
        public bool LinkClosed { get { (_link as TcpLink)?.Fill(); return _link == null || _link.Closed; } }

        /// <summary>Both phones asked for a rematch: the next game over the same connection.</summary>
        public void Rematch() { if (Peer != null && Peer.RematchReady) Peer = Peer.Rematch(); }

        /// <summary>Called on <see cref="Dispose"/> (an internet game frees its relay connection here).</summary>
        public Action OnDispose;

        public void Dispose()
        {
            var d = OnDispose; OnDispose = null;
            try { d?.Invoke(); } catch { }
            try { _listener?.Stop(); } catch { }
            _link?.Dispose();
            try { _client?.Close(); } catch { }
        }
    }
}
