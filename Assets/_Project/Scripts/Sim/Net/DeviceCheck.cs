using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Net
{
    /// <summary>
    /// Does this device play the same game as every other one, to the last bit? Plays fixed games and compares their
    /// fingerprints with the ones written down here (worked out on Linux; the Mac and Unity give the same). A device
    /// that disagrees would fall out of step online. The title screen's HEAD-TO-HEAD page runs it, and so do the tests.
    /// </summary>
    public sealed class DeviceCheck
    {
        public const int Count = 40;

        // When the rules change, run DeterminismTests: it prints the new numbers to put here.
        public const int Rules = 37;
        static readonly ulong[] Expected =
        {
            0x1d84c87237ca4c0f, 0x2b2b924bdaf0b2d6, 0x5ac44225f0b73aa0, 0x71568972e7519e70,
            0x6a540ad34e2c0840, 0x7f1dd147935f6733, 0x50f7ea4044879b77, 0xb77253009d6471b3,
            0x1d36fc9f2877e9b2, 0x8c345212550a58de, 0xaa97af451a7c0bbe, 0xbca3089adfcfd1c0,
            0xc5e47f7e968c27f1, 0x0e40338b4421a05d, 0x94b4ca86af07e084, 0xd3ac28563ca83c32,
            0x8c23f3a61bfb21c6, 0x636e19089ef9291f, 0xcb9e5b4728fbc7b8, 0x52bcbf398e6ec299,
            0x7523c6e68812969c, 0x2be26ec440952bdb, 0xb25995f06e98cfd8, 0xc033ff1f92049f95,
            0xb436996c751e02b7, 0xeab1452b6f68e20e, 0xd477737a41ec13e9, 0x7184da7149746cb9,
            0x79990735a7777511, 0x366177345e5256f7, 0x76e4964586abcb32, 0xd9a5005e25a1e722,
            0x4a79a5f3e0b43543, 0x52c2d876898c392a, 0x4bd589960cc6c7b7, 0xcb855e6c3029e9ab,
            0x70bdd1ade01e9423, 0x0ada30fdc4ac6c81, 0xc84684df02dd2b43, 0x884523e19df697f3,
        };
        const ulong ExpectedMath = 0x07fdb02186634b22;

        /// <summary>Each game's fingerprint, as this device played it.</summary>
        public readonly ulong[] Games = new ulong[Count];
        /// <summary>The math functions' fingerprint, as this device works them out.</summary>
        public ulong MathBits { get; private set; }
        volatile int _done;
        volatile bool _stop;

        /// <summary>Games played so far.</summary>
        public int Done => _done;
        public bool MathSame => MathBits == ExpectedMath;
        /// <summary>What went wrong if the check itself broke, or null.</summary>
        public string Error { get; private set; }

        /// <summary>How many of the games played so far came out as they should.</summary>
        public int Same
        {
            get { int n = 0; for (int i = 0; i < _done; i++) if (i < Expected.Length && Games[i] == Expected[i]) n++; return n; }
        }

        /// <summary>Every game played, and every one the same as everywhere else.</summary>
        public bool Matches => Error == null && _done == Count && Same == Count && MathSame && Rules == Match.RulesVersion;

        /// <summary>A short code for everything this device worked out: two devices that agree show the same one.</summary>
        public string Code
        {
            get
            {
                ulong h = Mix(H0, MathBits);
                for (int i = 0; i < _done; i++) h = Mix(h, Games[i]);
                uint s = (uint)(h ^ (h >> 32));
                return $"{s >> 16:X4}-{s & 0xffff:X4}";
            }
        }

        public void Stop() => _stop = true;

        /// <summary>Plays the games; takes several seconds, so the screen runs it on a thread of its own.</summary>
        public void Run(int games = Count)
        {
            try
            {
                MathBits = MathPrint();
                for (int i = 0; i < games && !_stop; i++)
                {
                    ulong h = Play((uint)i + 1, i % 2 == 1);
                    if (_stop) return;
                    Games[i] = h;
                    _done = i + 1;
                }
            }
            catch (Exception e) { Error = e.GetType().Name + ": " + e.Message; }
        }

        const ulong H0 = 14695981039346656037UL;
        static ulong Mix(ulong h, ulong v) { unchecked { return (h ^ v) * 1099511628211UL; } }

        static ulong MathPrint()
        {
            var r = new SimRandom(77); ulong h = H0;
            void Add(double v) => h = Mix(h, (ulong)BitConverter.DoubleToInt64Bits(v));
            for (int i = 0; i < 20000; i++)
            {
                double x = r.Range(-7, 7), y = r.Range(-40, 40);
                Add(DetMath.Sin(x)); Add(DetMath.Cos(x)); Add(DetMath.Tan(x / 5)); Add(DetMath.Atan2(y, x)); Add(DetMath.Exp(x)); Add(DetMath.Exp2(x)); Add(DetMath.Log2(x + 8));
            }
            return h;
        }

        ulong Play(uint seed, bool twoPlayers)
        {
            var s = new MatchSession(new MatchSetup
            {
                Seed = seed * 977 + 5, Home = (int)(seed % 10), Away = (int)((seed + 4) % 10), HomeSeed = seed + 11, AwaySeed = seed + 500,
                Difficulty = (Difficulty)(seed % 3), Human = twoPlayers ? 0 : -1, Versus = twoPlayers,
            });
            var r = new[] { new SimRandom(seed * 3 + 1), new SimRandom(seed * 7 + 5) }; var stick = new MatchInput[2]; ulong h = H0;
            while (s.Match.Phase != Phase.Final && s.Match.TickNo < 60 * 60 * 40 && !_stop)
            {
                if (twoPlayers) for (int side = 0; side < 2; side++) Press(s, side, r[side], ref stick[side]);
                s.Step(); s.Match.Events.Clear();
                if (s.Match.TickNo % 10 == 0) h = Mix(h, s.Match.StateHash());
            }
            return Mix(h, s.Match.StateHash());
        }

        /// <summary>A scripted player who uses every call and button, so every part of the game gets played.</summary>
        static void Press(MatchSession s, int side, SimRandom r, ref MatchInput stick)
        {
            var m = s.Match; bool off = side == m.Poss;
            void Call(CmdKind k, string id) => s.Apply(new NetCommand { Side = (byte)side, Kind = k, Id = id });
            if (off && m.NeedConvChoice) Call(CmdKind.Conv, r.Next() < 0.6 ? "1" : "2");
            else if (off && m.NeedOffenseCall)
                Call(CmdKind.Offense, m.Down == 4 && m.CanFieldGoal && r.Next() < 0.7 ? "fg" : m.Down == 4 && m.CanPunt && r.Next() < 0.5 ? "punt" : Playbook.Plays[(int)(r.Next() * Playbook.Plays.Length)].Id);
            if (!off && m.NeedDefenseCall) Call(CmdKind.Defense, DefenseCalls.Calls[(int)(r.Next() * DefenseCalls.Calls.Length)].Id);
            if (m.CanTimeout(side) && r.Next() < 0.002) Call(CmdKind.Timeout, null);
            if (m.TickNo % 20 == 0) { stick.MoveX = r.Range(-1, 1); stick.MoveZ = r.Range(-0.3, 1); stick.Turbo = r.Next() < 0.4; }
            var i = stick;
            bool kicker = m.Kick == KickKind.Kickoff ? !off : off;   // a kickoff's kicking team is the defense in the match frame
            if (m.Phase == Phase.PreSnap && kicker && m.PhaseT > 1.0 && r.Next() < 0.04)
            {
                if (m.Kick != KickKind.None && r.Next() < 0.6) { i.KickGo = true; i.KickPower = r.Next(); i.KickAim = r.Range(-12, 12); }
                else i.Snap = true;
            }
            if (m.Phase == Phase.PreSnap && !off && r.Next() < 0.02) i.Select = 1 + (int)(r.Next() * 7);
            if (m.Phase == Phase.Live && off)
            {
                double x = r.Next();
                if (x < 0.02)
                {
                    if (x < 0.009) i.PassX = true; else if (x < 0.016) i.PassZ = true; else i.PassRB = true;
                    if (r.Next() < 0.5) { i.PassBullet = true; i.BulletPower = (int)(r.Next() * 101); }
                    if (r.Next() < 0.5) { i.AimX = r.Range(-4, 4); i.AimZ = r.Range(-4, 4); }
                }
                else if (x < 0.025) { i.Action = true; i.JukeDir = r.Next() < 0.5 ? -1 : 1; } else if (x < 0.03) i.Spin = true; else if (x < 0.035) i.StiffArm = true;
                else if (x < 0.036) i.Slide = true; else if (x < 0.038) i.Dive = true; else if (x < 0.0385) i.ThrowAway = true;
                i.Catch = m.TickNo / 60 % 4;
            }
            if (m.Phase == Phase.Live && !off)
            {
                double x = r.Next();
                if (x < 0.03) { i.Action = true; i.HitStick = r.Next() < 0.3; } else if (x < 0.035) i.Dive = true; else if (x < 0.045) i.Switch = true; else if (x < 0.055) i.Pick = true;
                else if (x < 0.075)   // a flick off TACKLE: a dive, or SHED while blocked and STRIP otherwise
                {
                    i.Flick = true;
                    if (x < 0.06) i.Dive = true; else { i.Pick = true; i.JukeDir = r.Next() < 0.5 ? -1 : 1; }
                }
            }
            s.Apply(new NetCommand { Kind = CmdKind.Input, Side = (byte)side, Input = i });
        }
    }
}
