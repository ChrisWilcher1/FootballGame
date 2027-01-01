using System;
using FootballGame.Sim.Matches;

namespace FootballGame.Sim.Net
{
    /// <summary>
    /// The wire form of one tick's touch input: 18 bytes (sticks and aims as fixed-point shorts, buttons as bits).
    /// Online play sends this; every machine applies the decoded value, never the raw doubles, so the server, the
    /// phones and a replay all feed the simulation exactly the same numbers. <see cref="Quantize"/> gives the value
    /// a decoded packet would have, for local recordings.
    /// </summary>
    public static class InputCodec
    {
        public const int Size = 18;
        /// <summary>Size before the catch / pick / select word (match logs up to version 2).</summary>
        public const int SizeV2 = 16;
        const double StickScale = 10000, AimScale = 100, PowerScale = 10000;

        [Flags]
        enum Bits : ushort
        {
            Turbo = 1, PassX = 2, PassZ = 4, PassRB = 8, Action = 16, Spin = 32, Switch = 64, Snap = 128,
            PassBullet = 256, ThrowAway = 512, StiffArm = 1024, HitStick = 2048, KickGo = 4096, Auto = 8192, Slide = 16384, Dive = 32768,
        }

        static short Q(double v, double scale) => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(v * scale)));

        public static void Write(in MatchInput i, byte[] buf, int at)
        {
            Bits b = 0;
            if (i.Turbo) b |= Bits.Turbo; if (i.PassX) b |= Bits.PassX; if (i.PassZ) b |= Bits.PassZ; if (i.PassRB) b |= Bits.PassRB;
            if (i.Action) b |= Bits.Action; if (i.Spin) b |= Bits.Spin; if (i.Switch) b |= Bits.Switch; if (i.Snap) b |= Bits.Snap;
            if (i.PassBullet) b |= Bits.PassBullet; if (i.ThrowAway) b |= Bits.ThrowAway; if (i.StiffArm) b |= Bits.StiffArm;
            if (i.HitStick) b |= Bits.HitStick; if (i.KickGo) b |= Bits.KickGo; if (i.Auto) b |= Bits.Auto; if (i.Slide) b |= Bits.Slide; if (i.Dive) b |= Bits.Dive;
            Put(buf, at, (short)b);
            Put(buf, at + 2, Q(i.MoveX, StickScale)); Put(buf, at + 4, Q(i.MoveZ, StickScale));
            Put(buf, at + 6, Q(i.AimX, AimScale)); Put(buf, at + 8, Q(i.AimZ, AimScale));
            Put(buf, at + 10, Q(i.JukeDir, StickScale));
            Put(buf, at + 12, Q(i.KickPower, PowerScale)); Put(buf, at + 14, Q(i.KickAim, AimScale));
            int x = (i.Catch & 3) | (i.Pick ? 4 : 0) | ((i.Select & 7) << 3) | (Math.Max(0, Math.Min(100, i.BulletPower)) << 6) | (i.Flick ? 8192 : 0);
            Put(buf, at + 16, (short)x);
        }

        public static MatchInput Read(byte[] buf, int at)
        {
            var b = (Bits)(ushort)Get(buf, at);
            int x = buf.Length - at >= Size ? (ushort)Get(buf, at + 16) : 0;
            return new MatchInput
            {
                Catch = x & 3, Pick = (x & 4) != 0, Select = (x >> 3) & 7, BulletPower = (x >> 6) & 127, Flick = (x & 8192) != 0,
                Turbo = (b & Bits.Turbo) != 0, PassX = (b & Bits.PassX) != 0, PassZ = (b & Bits.PassZ) != 0, PassRB = (b & Bits.PassRB) != 0,
                Action = (b & Bits.Action) != 0, Spin = (b & Bits.Spin) != 0, Switch = (b & Bits.Switch) != 0, Snap = (b & Bits.Snap) != 0,
                PassBullet = (b & Bits.PassBullet) != 0, ThrowAway = (b & Bits.ThrowAway) != 0, StiffArm = (b & Bits.StiffArm) != 0,
                HitStick = (b & Bits.HitStick) != 0, KickGo = (b & Bits.KickGo) != 0, Auto = (b & Bits.Auto) != 0, Slide = (b & Bits.Slide) != 0, Dive = (b & Bits.Dive) != 0,
                MoveX = Get(buf, at + 2) / StickScale, MoveZ = Get(buf, at + 4) / StickScale,
                AimX = Get(buf, at + 6) / AimScale, AimZ = Get(buf, at + 8) / AimScale,
                JukeDir = Get(buf, at + 10) / StickScale,
                KickPower = Get(buf, at + 12) / PowerScale, KickAim = Get(buf, at + 14) / AimScale,
            };
        }

        /// <summary>The input exactly as it arrives after a trip over the wire.</summary>
        public static MatchInput Quantize(in MatchInput i)
        {
            var buf = new byte[Size];
            Write(i, buf, 0);
            return Read(buf, 0);
        }

        public static bool Same(in MatchInput a, in MatchInput b)
        {
            var x = new byte[Size]; var y = new byte[Size];
            Write(a, x, 0); Write(b, y, 0);
            for (int k = 0; k < Size; k++) if (x[k] != y[k]) return false;
            return true;
        }

        static void Put(byte[] b, int at, short v) { b[at] = (byte)(v & 0xFF); b[at + 1] = (byte)((v >> 8) & 0xFF); }
        static short Get(byte[] b, int at) => (short)(b[at] | (b[at + 1] << 8));
    }
}
