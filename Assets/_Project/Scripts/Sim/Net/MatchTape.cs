using System;
using System.Collections.Generic;
using System.IO;
using FootballGame.Sim.Matches;

namespace FootballGame.Sim.Net
{
    /// <summary>Something the human (or the game around the match) did between ticks.</summary>
    public enum TapeKind : byte { Offense = 1, Defense = 2, Conv = 3, HurryUp = 4, Unit = 5, TakeOver = 6, Assist = 7, Audible = 8, Pick = 9, OffAudible = 10, Timeout = 11 }

    public struct TapeCmd
    {
        public int Tick;      // applied when the match has run this many ticks (before the next one)
        public TapeKind Kind;
        public string Id;     // play / call id, "1"/"2" for a try
        public int N;         // HurryUp 0/1, Unit = HumanUnit, Assist: level, Timeout: the side
        public double A, B, C; // Assist: AssistStrength, HumanWrapReach, InputBuffer (N bit 1 = AutoSwitchOnThrow)
    }

    /// <summary>
    /// An offline game on tape: the input of every tick and every call between ticks. A fresh match built the same
    /// way and fed the tape is the same game, tick for tick (the sim is deterministic). That is what drives replays
    /// (a second match runs a play again for the cameras), the broadcast cut-away (the other unit's plays run off
    /// screen, then the big ones are shown again), and resuming a game after the app closes.
    /// </summary>
    public sealed class MatchTape
    {
        public const int Version = 2;   // 2: the rules version
        /// <summary>The simulation rules it was recorded under. Other rules would play it out as a different game.</summary>
        public int Rules { get; private set; } = Match.RulesVersion;
        public bool Playable => Rules == Match.RulesVersion;
        public readonly List<MatchInput> Inputs = new List<MatchInput>();   // Inputs[t] feeds tick t+1
        public readonly List<TapeCmd> Cmds = new List<TapeCmd>();

        public int Ticks => Inputs.Count;

        // ---------------------------------------------------------------- recording (the live match)

        /// <summary>Do a call on the live match and put it on the tape.</summary>
        public void Do(Match m, TapeCmd c)
        {
            c.Tick = m.TickNo;
            Apply(m, c);
            Cmds.Add(c);
        }

        public void Offense(Match m, string id) => Do(m, new TapeCmd { Kind = TapeKind.Offense, Id = id });
        public void Defense(Match m, string id) => Do(m, new TapeCmd { Kind = TapeKind.Defense, Id = id });
        public void Conv(Match m, bool two) => Do(m, new TapeCmd { Kind = TapeKind.Conv, Id = two ? "2" : "1" });
        public void Audible(Match m, string id) => Do(m, new TapeCmd { Kind = TapeKind.Audible, Id = id });
        public void OffAudible(Match m, string id) => Do(m, new TapeCmd { Kind = TapeKind.OffAudible, Id = id });
        /// <summary>Dec 18: a defender taken while the coach cam holds the game (N = role index, -1 = SWITCH).</summary>
        public void Pick(Match m, int role) => Do(m, new TapeCmd { Kind = TapeKind.Pick, N = role });
        public void HurryUp(Match m, bool on) => Do(m, new TapeCmd { Kind = TapeKind.HurryUp, N = on ? 1 : 0 });
        /// <summary>A timeout; nothing goes on the tape when that side can't have one now.</summary>
        public bool Timeout(Match m, int side)
        {
            if (!m.CanTimeout(side)) return false;
            Do(m, new TapeCmd { Kind = TapeKind.Timeout, N = side });
            return true;
        }
        public void Unit(Match m, int unit) => Do(m, new TapeCmd { Kind = TapeKind.Unit, N = unit });
        public void TakeOver(Match m) => Do(m, new TapeCmd { Kind = TapeKind.TakeOver });
        public void Assist(Match m, double strength, double reach, double buffer, bool autoSwitch) =>
            Do(m, new TapeCmd { Kind = TapeKind.Assist, A = strength, B = reach, C = buffer, N = autoSwitch ? 1 : 0 });

        /// <summary>One tick of the live match with this input, recorded.</summary>
        public void Tick(Match m, MatchInput input, double dt)
        {
            if (Inputs.Count != m.TickNo) throw new InvalidOperationException("tape and match out of step");
            Inputs.Add(input);
            m.Tick(input, dt);
        }

        public static void Apply(Match m, TapeCmd c)
        {
            switch (c.Kind)
            {
                case TapeKind.Offense: m.ChooseOffense(c.Id); break;
                case TapeKind.Defense: m.ChooseDefense(c.Id); break;
                case TapeKind.Conv: m.ChooseConversion(c.Id == "2"); break;
                case TapeKind.Audible: m.Audible(c.Id); break;
                case TapeKind.OffAudible: m.OffAudible(c.Id); break;
                case TapeKind.Pick: m.HumanPick(c.N); break;
                case TapeKind.HurryUp: m.HurryUp = c.N != 0; break;
                case TapeKind.Timeout: m.Timeout(c.N); break;
                case TapeKind.Unit: m.HumanUnit = c.N; break;
                case TapeKind.TakeOver: m.HumanUnit = -1; m.TakeOverUnits(); break;
                case TapeKind.Assist: m.AssistStrength = c.A; m.HumanWrapReach = c.B; m.InputBuffer = c.C; m.AutoSwitchOnThrow = c.N != 0; break;
            }
        }

        // ---------------------------------------------------------------- playing back (a second match)

        /// <summary>Plays a match built the same way forward on the tape until it has run <paramref name="toTick"/> ticks (or the tape runs out).</summary>
        public sealed class Player
        {
            public readonly Match Match;
            readonly MatchTape _tape;
            int _ci;
            public Player(Match fresh, MatchTape tape)
            {
                if (!tape.Playable) throw new InvalidOperationException($"tape from rules {tape.Rules}, this is {Match.RulesVersion}");
                Match = fresh; _tape = tape;
            }
            public int Tick => Match.TickNo;
            public bool AtEnd => Match.TickNo >= _tape.Inputs.Count;

            /// <summary>One tick. False at the end of the tape.</summary>
            public bool Step(double dt)
            {
                int t = Match.TickNo;
                while (_ci < _tape.Cmds.Count && _tape.Cmds[_ci].Tick <= t) Apply(Match, _tape.Cmds[_ci++]);
                if (t >= _tape.Inputs.Count) return false;
                Match.Tick(_tape.Inputs[t], dt);
                return true;
            }

            /// <summary>Runs up to a tick, then applies the calls made at that tick.</summary>
            public void RunTo(int tick, double dt, bool applyCallsAtEnd = true)
            {
                while (Match.TickNo < tick && Step(dt)) { }
                if (applyCallsAtEnd)
                    while (_ci < _tape.Cmds.Count && _tape.Cmds[_ci].Tick <= Match.TickNo) Apply(Match, _tape.Cmds[_ci++]);
            }
        }

        // ---------------------------------------------------------------- saving (resume after the app closes)

        public byte[] ToBytes()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)'F'); w.Write((byte)'G'); w.Write((byte)'T'); w.Write((byte)Version);
                w.Write(Rules);
                w.Write(Inputs.Count);
                var last = default(MatchInput);
                for (int i = 0; i < Inputs.Count; i++)
                {
                    var x = Inputs[i];
                    // inputs repeat for long stretches: a run of the same input is one entry
                    int run = 1;
                    while (i + run < Inputs.Count && Same(Inputs[i + run], x)) run++;
                    w.Write(run);
                    Write(w, x);
                    i += run - 1;
                    last = x;
                }
                w.Write(Cmds.Count);
                foreach (var c in Cmds)
                {
                    w.Write(c.Tick); w.Write((byte)c.Kind); w.Write(c.Id ?? ""); w.Write(c.N); w.Write(c.A); w.Write(c.B); w.Write(c.C);
                }
                return ms.ToArray();
            }
        }

        public static MatchTape FromBytes(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (r.ReadByte() != 'F' || r.ReadByte() != 'G' || r.ReadByte() != 'T') throw new InvalidDataException("not a match tape");
                int v = r.ReadByte();
                if (v > Version) throw new InvalidDataException("tape from a newer version");
                var t = new MatchTape { Rules = v >= 2 ? r.ReadInt32() : 1 };
                int n = r.ReadInt32();
                while (t.Inputs.Count < n)
                {
                    int run = r.ReadInt32();
                    var x = Read(r);
                    for (int k = 0; k < run; k++) t.Inputs.Add(x);
                }
                int m = r.ReadInt32();
                for (int i = 0; i < m; i++)
                    t.Cmds.Add(new TapeCmd { Tick = r.ReadInt32(), Kind = (TapeKind)r.ReadByte(), Id = r.ReadString(), N = r.ReadInt32(), A = r.ReadDouble(), B = r.ReadDouble(), C = r.ReadDouble() });
                return t;
            }
        }

        static bool Same(in MatchInput a, in MatchInput b) =>
            a.MoveX == b.MoveX && a.MoveZ == b.MoveZ && a.Turbo == b.Turbo && a.PassX == b.PassX && a.PassZ == b.PassZ && a.PassRB == b.PassRB &&
            a.Action == b.Action && a.Spin == b.Spin && a.Switch == b.Switch && a.Snap == b.Snap && a.PassBullet == b.PassBullet && a.BulletPower == b.BulletPower &&
            a.AimX == b.AimX && a.AimZ == b.AimZ && a.ThrowAway == b.ThrowAway && a.JukeDir == b.JukeDir && a.StiffArm == b.StiffArm &&
            a.HitStick == b.HitStick && a.KickGo == b.KickGo && a.KickPower == b.KickPower && a.KickAim == b.KickAim && a.Auto == b.Auto &&
            a.Catch == b.Catch && a.Pick == b.Pick && a.Select == b.Select && a.Slide == b.Slide && a.Dive == b.Dive && a.Flick == b.Flick;

        static void Write(BinaryWriter w, in MatchInput x)
        {
            w.Write(x.MoveX); w.Write(x.MoveZ); w.Write(x.AimX); w.Write(x.AimZ); w.Write(x.JukeDir); w.Write(x.KickPower); w.Write(x.KickAim);
            int f = (x.Turbo ? 1 : 0) | (x.PassX ? 2 : 0) | (x.PassZ ? 4 : 0) | (x.PassRB ? 8 : 0) | (x.Action ? 16 : 0) | (x.Spin ? 32 : 0) |
                    (x.Switch ? 64 : 0) | (x.Snap ? 128 : 0) | (x.PassBullet ? 256 : 0) | (x.ThrowAway ? 512 : 0) | (x.StiffArm ? 1024 : 0) |
                    (x.HitStick ? 2048 : 0) | (x.KickGo ? 4096 : 0) | (x.Auto ? 8192 : 0) | (x.Pick ? 16384 : 0) | (x.Slide ? 32768 : 0) | (x.Dive ? 65536 : 0) | ((x.BulletPower & 127) << 17) | (x.Flick ? 1 << 24 : 0);
            w.Write(f); w.Write(x.Catch); w.Write(x.Select);
        }

        static MatchInput Read(BinaryReader r)
        {
            var x = new MatchInput { MoveX = r.ReadDouble(), MoveZ = r.ReadDouble(), AimX = r.ReadDouble(), AimZ = r.ReadDouble(), JukeDir = r.ReadDouble(), KickPower = r.ReadDouble(), KickAim = r.ReadDouble() };
            int f = r.ReadInt32();
            x.Turbo = (f & 1) != 0; x.PassX = (f & 2) != 0; x.PassZ = (f & 4) != 0; x.PassRB = (f & 8) != 0; x.Action = (f & 16) != 0; x.Spin = (f & 32) != 0;
            x.Switch = (f & 64) != 0; x.Snap = (f & 128) != 0; x.PassBullet = (f & 256) != 0; x.ThrowAway = (f & 512) != 0; x.StiffArm = (f & 1024) != 0;
            x.HitStick = (f & 2048) != 0; x.KickGo = (f & 4096) != 0; x.Auto = (f & 8192) != 0; x.Pick = (f & 16384) != 0; x.Slide = (f & 32768) != 0; x.Dive = (f & 65536) != 0; x.BulletPower = (f >> 17) & 127; x.Flick = (f & (1 << 24)) != 0;
            x.Catch = r.ReadInt32(); x.Select = r.ReadInt32();
            return x;
        }
    }
}
