using System;
using System.Collections.Generic;
using System.IO;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Net
{
    public enum CmdKind : byte { Input = 0, Offense = 1, Defense = 2, Conv = 3, Audible = 4, OffAudible = 5, Timeout = 6 }

    /// <summary>
    /// One thing a player did, stamped with the tick it applies on: the stick and buttons for that tick, or a play
    /// call, defense call or try choice between plays. A game is fully described by its setup plus these commands.
    /// </summary>
    public struct NetCommand
    {
        public int Tick;
        public byte Side;          // 0 home, 1 away
        public CmdKind Kind;
        public MatchInput Input;   // Kind == Input (already quantized)
        public string Id;          // Offense / Defense: the play or call id; Conv: "1" or "2"
    }

    /// <summary>How a game was set up: everything needed to rebuild the same match on another machine.</summary>
    public struct MatchSetup
    {
        public uint Seed;
        public int Home, Away;            // League team indices
        public uint HomeSeed, AwaySeed;   // roster seeds
        public Difficulty Difficulty;
        public int Human;                 // the local human side (-1 CPU only)
        public bool Versus;               // both sides human (online head-to-head)
        /// <summary>The players' own teams instead of League ones, as the mode that owns them wrote them down; null for League teams.</summary>
        public byte[] HomeTeam, AwayTeam;
        /// <summary>Reads such a team (filled in by that mode). The same bytes always make the same team; it throws FormatException when they are damaged.</summary>
        public static Func<byte[], TeamInfo> ReadTeam;
        public bool OwnTeams => HomeTeam != null && AwayTeam != null;

        public Match Build()
        {
            return new Match(OwnTeams ? Own(HomeTeam) : League.Build(Home, HomeSeed), OwnTeams ? Own(AwayTeam) : League.Build(Away, AwaySeed), Seed, Difficulty, Versus && Human < 0 ? 0 : Human, Versus);
        }

        static TeamInfo Own(byte[] team) => ReadTeam != null ? ReadTeam(team) : throw new FormatException("this build can't read a player's own team");
    }

    /// <summary>
    /// A game's setup and every command, plus a state fingerprint every <see cref="CheckEvery"/> ticks. Saved after
    /// online games so a result can be replayed and proved; the same format carries a session over the network.
    /// Inputs are stored only when they change, so a whole game is a few kilobytes.
    /// </summary>
    public sealed class MatchLog
    {
        public const int Version = 5;   // 5: the players' own teams; 2: two-player flag; 3: 18-byte inputs (catch, pick, select); 4: the rules version
        /// <summary>The simulation rules it was played under; <see cref="MatchSession.Replay"/> needs the same ones.</summary>
        public int Rules { get; private set; } = Match.RulesVersion;
        public const int CheckEvery = 60;
        public MatchSetup Setup;
        public readonly List<NetCommand> Commands = new List<NetCommand>();
        public readonly List<(int Tick, ulong Hash)> Checks = new List<(int, ulong)>();
        public int EndTick;
        public ulong EndHash;

        public byte[] ToBytes()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)'F'); w.Write((byte)'G'); w.Write((byte)'L'); w.Write((byte)Version);
                w.Write(Rules);
                w.Write(Setup.Seed); w.Write(Setup.Home); w.Write(Setup.Away); w.Write(Setup.HomeSeed); w.Write(Setup.AwaySeed);
                w.Write((int)Setup.Difficulty); w.Write(Setup.Human); w.Write(Setup.Versus);
                w.Write(Commands.Count);
                var buf = new byte[InputCodec.Size];
                foreach (var c in Commands)
                {
                    w.Write(c.Tick); w.Write(c.Side); w.Write((byte)c.Kind);
                    if (c.Kind == CmdKind.Input) { InputCodec.Write(c.Input, buf, 0); w.Write(buf); }
                    else w.Write(c.Id ?? "");
                }
                w.Write(Checks.Count);
                foreach (var (t, hsh) in Checks) { w.Write(t); w.Write(hsh); }
                w.Write(EndTick); w.Write(EndHash);
                w.Write(Setup.OwnTeams);   // at the end, so everything before it is where it was in version 4
                if (Setup.OwnTeams) foreach (var t in new[] { Setup.HomeTeam, Setup.AwayTeam }) { w.Write(t.Length); w.Write(t); }
                return ms.ToArray();
            }
        }

        public static MatchLog FromBytes(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (r.ReadByte() != 'F' || r.ReadByte() != 'G' || r.ReadByte() != 'L') throw new InvalidDataException("not a match log");
                int v = r.ReadByte();
                if (v > Version) throw new InvalidDataException("match log from a newer version");
                var log = new MatchLog { Rules = v >= 4 ? r.ReadInt32() : 1 };
                log.Setup = new MatchSetup
                {
                    Seed = r.ReadUInt32(), Home = r.ReadInt32(), Away = r.ReadInt32(), HomeSeed = r.ReadUInt32(), AwaySeed = r.ReadUInt32(),
                    Difficulty = (Difficulty)r.ReadInt32(), Human = r.ReadInt32(),
                };
                if (v >= 2) log.Setup.Versus = r.ReadBoolean();
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    var c = new NetCommand { Tick = r.ReadInt32(), Side = r.ReadByte(), Kind = (CmdKind)r.ReadByte() };
                    if (c.Kind == CmdKind.Input) c.Input = InputCodec.Read(r.ReadBytes(v >= 3 ? InputCodec.Size : InputCodec.SizeV2), 0);
                    else c.Id = r.ReadString();
                    log.Commands.Add(c);
                }
                int k = r.ReadInt32();
                for (int i = 0; i < k; i++) log.Checks.Add((r.ReadInt32(), r.ReadUInt64()));
                log.EndTick = r.ReadInt32(); log.EndHash = r.ReadUInt64();
                if (v >= 5 && r.ReadBoolean()) { log.Setup.HomeTeam = r.ReadBytes(r.ReadInt32()); log.Setup.AwayTeam = r.ReadBytes(r.ReadInt32()); }
                return log;
            }
        }
    }

    /// <summary>
    /// Runs a match from commands: the one place both a live online game and a replay feed the simulation, so they
    /// can't drift apart. Commands for a tick are applied in the order they arrived, then the tick runs. Recording
    /// is on by default: everything applied lands in <see cref="Log"/>.
    /// </summary>
    public sealed class MatchSession
    {
        public const double Dt = 1.0 / 60;
        public readonly Match Match;
        public readonly MatchLog Log = new MatchLog();
        readonly MatchInput[] _held = new MatchInput[2];   // the last input from each side: it holds until it changes
        readonly MatchInput[] _logged = new MatchInput[2];

        public MatchSession(MatchSetup setup)
        {
            Log.Setup = setup;
            Match = setup.Build();
        }

        /// <summary>Apply one command now (it belongs to the coming tick).</summary>
        public bool Apply(NetCommand c)
        {
            c.Tick = Match.TickNo + 1;
            switch (c.Kind)
            {
                case CmdKind.Input:
                    c.Input = InputCodec.Quantize(c.Input);
                    _held[c.Side & 1] = c.Input;
                    if (InputCodec.Same(c.Input, _logged[c.Side & 1])) return true;   // nothing new to record
                    _logged[c.Side & 1] = c.Input;
                    break;
                case CmdKind.Offense: if (!Match.NeedOffenseCall) return false; Match.ChooseOffense(c.Id); break;
                case CmdKind.Defense: if (!Match.NeedDefenseCall) return false; Match.ChooseDefense(c.Id); break;
                case CmdKind.Conv: if (!Match.NeedConvChoice) return false; Match.ChooseConversion(c.Id == "2"); break;
                case CmdKind.Audible: if (!Match.CanAudible) return false; Match.Audible(c.Id); break;
                case CmdKind.Timeout: if (!Match.Timeout(c.Side)) return false; break;   // too late (the ball was snapped first): not spent
                case CmdKind.OffAudible: if (!Match.CanOffAudible) return false; Match.OffAudible(c.Id); break;
            }
            Log.Commands.Add(c);
            return true;
        }

        /// <summary>One simulation tick with each side's held input (a CPU side's is ignored by the match).</summary>
        public void Step()
        {
            Match.Tick(_held[0], _held[1], Dt);
            // one-shot buttons count for one tick only; the stick, turbo and kick meter hold
            for (int side = 0; side < 2; side++)
            {
                var h = _held[side];
                h.PassX = h.PassZ = h.PassRB = h.Action = h.Spin = h.Switch = h.Snap = h.ThrowAway = h.StiffArm = h.KickGo = false;
                _held[side] = h;
                _logged[side] = InputCodec.Quantize(h);
            }
            if (Match.TickNo % MatchLog.CheckEvery == 0) Log.Checks.Add((Match.TickNo, Match.StateHash()));
        }

        public void Finish() { Log.EndTick = Match.TickNo; Log.EndHash = Match.StateHash(); }

        /// <summary>
        /// Plays a log back from its setup. Returns the rebuilt match and the first tick whose fingerprint didn't
        /// match the log (-1 when every check and the end state agree). A log from other rules can't be judged: it throws.
        /// </summary>
        public static (Match match, int firstBadTick) Replay(MatchLog log)
        {
            if (log.Rules != Match.RulesVersion) throw new InvalidOperationException($"log from rules {log.Rules}, this is {Match.RulesVersion}");
            var s = new MatchSession(log.Setup);
            int ci = 0, ki = 0;
            while (s.Match.TickNo < log.EndTick)
            {
                int next = s.Match.TickNo + 1;
                while (ci < log.Commands.Count && log.Commands[ci].Tick == next) s.Apply(log.Commands[ci++]);
                s.Step();
                while (ki < log.Checks.Count && log.Checks[ki].Tick < s.Match.TickNo) ki++;
                if (ki < log.Checks.Count && log.Checks[ki].Tick == s.Match.TickNo && log.Checks[ki].Hash != s.Match.StateHash())
                    return (s.Match, s.Match.TickNo);
            }
            return (s.Match, s.Match.StateHash() == log.EndHash ? -1 : s.Match.TickNo);
        }
    }
}
