using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// Dec 26: what the CPU opponent's level (Rookie, Pro, All-Pro) does beyond reaction times: how a passer judges his
    /// receivers and what the play caller remembers. Pro changes nothing. Ratings, speed and odds are the same at every
    /// level, and the CPU never sees the play that has just been called.
    /// </summary>
    public sealed partial class Match
    {
        /// <summary>How this man thinks: the CPU opponent's level, or no change for everybody else.</summary>
        DifficultyTuning Level(Player p) => Ctx(p).Cpu ? Attr.D : DifficultyTuning.Even;
        DifficultyTuning LevelOf(int team) => Human >= 0 && team != Human && !Versus ? Attr.D : DifficultyTuning.Even;

        // ---- the passer's eye: how wrong he is about each receiver, this play

        readonly double[] _misjudge = new double[Roles.Count];

        /// <summary>Its own dice, so the level doesn't change the rest of the game's.</summary>
        void ResetMisjudge()
        {
            double y = LevelOf(Poss).Misjudge;
            var r = new SimRandom(Rng.State ^ 0x2545F491u);
            for (int i = 0; i < _misjudge.Length; i++) _misjudge[i] = y * (r.Next() * 2 - 1);
        }

        // ---- the play caller's memory: what the person has called this game

        readonly int[] _ranCat = new int[Enum.GetValues(typeof(PlayCat)).Length];
        int _ran, _blitzed, _manned, _zoned;

        /// <summary>Remembers the person's call once the teams line up, for the calls after it.</summary>
        void RememberCall()
        {
            if (Human < 0 || Versus || Drill != null || Play == null || Call == null || Play.Fake != FakeKind.None || Conv != Rules.ConvType.None) return;
            if (Poss == Human) { _ranCat[(int)Play.Cat]++; _ran++; }
            else if (Call.Cat == "BLITZ") _blitzed++;
            else if (Call.Cat == "MAN") _manned++;
            else if (Call.Cat == "ZONE") _zoned++;
        }

        /// <summary>Calls before he trusts what he has seen, the share that counts as a habit, and the most he leans.</summary>
        public double HabitCalls = 6, HabitFrom = 0.3, HabitFull = 0.6, HabitLean = 2;

        /// <summary>1 without a habit, up to 1 + HabitLean when nearly everything has been this.</summary>
        double Lean(int seen, int total, double adapt) =>
            total < HabitCalls ? 1 : 1 + adapt * HabitLean * SimMath.Clamp(((double)seen / total - HabitFrom) / (HabitFull - HabitFrom), 0, 1);

        /// <summary>The call that has done best against each kind of play (400 CPU games, Dec 26): man against deep shots and
        /// trick plays, zone against short throws, a blitz against runs.</summary>
        double DefLean(DefCall c, DifficultyTuning lv)
        {
            double w = c.Cat == "BLITZ" ? lv.Blitz : 1;
            if (lv.Adapt <= 0) return w;
            if (c.Cat == "BLITZ") return w * Lean(_ranCat[(int)PlayCat.Run], _ran, lv.Adapt);
            if (c.Cat == "MAN") return w * Lean(_ranCat[(int)PlayCat.Deep] + _ranCat[(int)PlayCat.Special] + _ranCat[(int)PlayCat.Trick], _ran, lv.Adapt);
            if (c.Cat == "ZONE") return w * Lean(_ranCat[(int)PlayCat.Quick] + _ranCat[(int)PlayCat.Short], _ran, lv.Adapt);
            return w;
        }

        /// <summary>And the play that has done best against each kind of defense.</summary>
        double OffLean(PlayCat c, double adapt)
        {
            if (adapt <= 0) return 1;
            int n = _blitzed + _manned + _zoned;
            switch (c)
            {
                case PlayCat.Deep: return Lean(_blitzed, n, adapt);
                case PlayCat.Short: return Math.Max(Lean(_blitzed, n, adapt), Lean(_manned, n, adapt));
                case PlayCat.Quick: return Lean(_manned, n, adapt);
                case PlayCat.Special: case PlayCat.Run: return Lean(_zoned, n, adapt);
                default: return 1;
            }
        }
    }
}
