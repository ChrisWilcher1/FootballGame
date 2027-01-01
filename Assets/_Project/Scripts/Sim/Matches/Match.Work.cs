using System;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// The work the box score leaves out, for one player in one game: blocks, pressures, stuffed runs, tackles beaten,
    /// contested catches and scrambles. My Team's mastery reads it. It isn't part of <see cref="StatLine"/>, which career
    /// saves store.
    /// </summary>
    public sealed class WorkLine
    {
        /// <summary>Plays on which he blocked somebody, and those on which his man didn't beat him while it mattered: until the
        /// pass was away, or until the runner was three yards past the line.</summary>
        public int PassBlocks, PassHeld, RunBlocks, RunHeld;
        /// <summary>Runs of four yards or more behind a block he held.</summary>
        public int Opened;
        /// <summary>Throws he hurried: he was loose, or nearly, and close to the passer. Sacks are in the box score.</summary>
        public int Pressures;
        /// <summary>Runs he stopped for a yard or less.</summary>
        public int Stuffs;
        /// <summary>Tackles he ran through, and tackles he beat with a move.</summary>
        public int Broken, Moves;
        /// <summary>Catches with a defender on him.</summary>
        public int Contested;
        /// <summary>Runs by the passer on a pass play that gained a yard or more.</summary>
        public int Scrambles;

        public void Add(WorkLine w)
        {
            if (w == null) return;
            PassBlocks += w.PassBlocks; PassHeld += w.PassHeld; RunBlocks += w.RunBlocks; RunHeld += w.RunHeld; Opened += w.Opened;
            Pressures += w.Pressures; Stuffs += w.Stuffs; Broken += w.Broken; Moves += w.Moves; Contested += w.Contested; Scrambles += w.Scrambles;
        }
    }

    /// <summary>
    /// Counts that work. It only watches: nothing here is read by the play, no dice are rolled, and it stays out of the state
    /// hash, so a game comes out the same with or without it. Kick plays and tries are not counted, as in the box score.
    /// </summary>
    public sealed partial class Match
    {
        /// <summary>How much a rusher has to bother the throw (<see cref="PassMath.Pressure"/>, 0..1) to be credited with it.</summary>
        public const double PressureCounts = 0.5;
        const double OpenedYards = 4, StuffedYards = 1, PastTheLine = 3;

        /// <summary>This play, by offensive slot: he has blocked somebody / his man beat him.</summary>
        readonly bool[] _wkBlocked = new bool[Roles.Count], _wkBeaten = new bool[Roles.Count];
        bool _wkThrown, _wkSack;
        Player _wkTackler;

        WorkLine W(Player p) => Stats.WorkOf(p?.Spot);

        void WorkReset()
        {
            Array.Clear(_wkBlocked, 0, _wkBlocked.Length); Array.Clear(_wkBeaten, 0, _wkBeaten.Length);
            _wkThrown = _wkSack = false; _wkTackler = null;
        }

        /// <summary>The block still matters: the passer has the ball, or the runner isn't past the line yet.</summary>
        bool BlockCounts => StatsOn && !Thrown && !Ball.Loose && !Returning && (Ball.Holder == null || Ball.Holder.B.Z < Los + PastTheLine);

        void WorkBlock(Player blocker) { if (blocker.Offense && BlockCounts) _wkBlocked[blocker.Slot] = true; }

        /// <summary>His man got off the block. A rusher who lets go to chase a passer on the run didn't beat anybody.</summary>
        void WorkBeaten(Player blocker)
        {
            if (blocker == null || !blocker.Offense || !BlockCounts) return;
            if (Ball.Holder == Passer && !Handed && _qbRunT > 0.3) return;
            _wkBeaten[blocker.Slot] = true;
        }

        /// <summary>The pass is leaving: who made it a hard one.</summary>
        void WorkThrow()
        {
            if (!StatsOn) return;
            _wkThrown = true;
            foreach (var q in Def)
                if (q.Job.Type == JobType.Rush && !q.B.Down && PassMath.Pressure(Dist(q, Passer), q.Eng == null, q.BlkWin) >= PressureCounts) W(q).Pressures++;
        }

        void WorkEscape(Player car, bool byMove)
        {
            if (!StatsOn || !car.Offense) return;
            if (byMove) W(car).Moves++; else W(car).Broken++;
        }

        void WorkContested(Player rec) { if (StatsOn) W(rec).Contested++; }

        void WorkTackle(Player d, Player car, bool sack) { if (car.Offense) { _wkTackler = d; _wkSack = sack; } }

        /// <summary>At the whistle, with what the play gained. kept: the offense still has the ball.</summary>
        void WorkEnd(bool kept, double yards)
        {
            bool pass = _wkThrown || _wkSack, run = !pass && _stRusher != null, scramble = run && _stRusher == Passer && Scramble;
            if (run && kept && !_stFumbled)
            {
                if (scramble && yards >= 1) W(_stRusher).Scrambles++;
                if (!scramble && _wkTackler != null && yards <= StuffedYards) W(_wkTackler).Stuffs++;
            }
            if (!pass && (!run || scramble)) return;   // a broken play says nothing about the blocks
            for (int i = 0; i < _wkBlocked.Length; i++)
            {
                if (!_wkBlocked[i]) continue;
                var w = W(Off[i]); bool held = !_wkBeaten[i];
                if (pass) { w.PassBlocks++; if (held) w.PassHeld++; continue; }
                w.RunBlocks++;
                if (!held) continue;
                w.RunHeld++;
                if (kept && !_stFumbled && yards >= OpenedYards) w.Opened++;
            }
        }
    }
}
