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
        public const int Rules = 36;
        static readonly ulong[] Expected =
        {
            0x71b1ecab7c0ad08e, 0x8f053f9c7b042792, 0xc161dd888593ebed, 0x902353c2628c7104,
            0xb3547b62339c55ee, 0x4ccfaab4d9ce29ef, 0x35bde7efb6842cef, 0xd7a66acfe6196fc5,
            0x2e7b0fdf3cf45ad0, 0xba34528945cd9e8f, 0x22e8703b632feabd, 0xb1de5e24b9adf253,
            0xe7332dea9d73cf5a, 0x9ec6273ba2314738, 0x27af75ab4d48b937, 0xddccc06418708141,
            0xcd0708f15a17e5ef, 0xf0f1112bdb9a9665, 0x61f39325db9a204c, 0x8f319bf7bf5ce2f0,
            0x5fd2bde4a7b07fed, 0xc48ae6f2b8d1a7b6, 0x22d5665700f258aa, 0x75523dd7e1095ce6,
            0x670b43bc3b997c96, 0xa49ad4343d82acec, 0xabfcdc00aac0fbd9, 0xd334d4f2db269a78,
            0xa626b35cb22f87aa, 0x0ab362ae784ae40a, 0x5cd498ba9904f08b, 0x6db48ef5768a864b,
            0x4a75b1511c9c4292, 0xe90c8d1da8580c9d, 0x9211db1386dc6c6f, 0x97f180318d39e33d,
            0x8fba4fc060f40a89, 0xac782bc1bd394a40, 0x5ce74938c1eea64f, 0x7e3eddfb64b3e99a,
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
