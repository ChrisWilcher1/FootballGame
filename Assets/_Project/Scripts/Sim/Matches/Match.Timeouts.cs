using System;
using FootballGame.Sim.Rules;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// Dec 28 (Chris: "Should we do one timeout per half for each team?"): one each per half, nothing carried over. A
    /// timeout stops a running clock between plays until the next snap; it changes nothing else (calls, formation, down).
    /// </summary>
    public sealed partial class Match
    {
        readonly int[] _timeouts = { ArcadeRules.TimeoutsPerHalf, ArcadeRules.TimeoutsPerHalf };

        /// <summary>Timeouts this side has left in the half.</summary>
        public int TimeoutsLeft(int side) => _timeouts[side & 1];

        /// <summary>
        /// This side can stop the clock now: between plays, with the clock running. With the clock already stopped (an
        /// incomplete pass, a new possession, overtime) there is nothing to stop, so it can't be wasted.
        /// </summary>
        public bool CanTimeout(int side) =>
            Drill == null && _timeouts[side & 1] > 0 && ClockRunning && Clock > 0 && !Ot.Active && !_halfOver &&
            (Phase == Phase.Dead || Phase == Phase.PlayCall || Phase == Phase.PreSnap);

        /// <summary>Calls a timeout for this side. False (and nothing spent) when it can't have one now.</summary>
        public bool Timeout(int side)
        {
            side &= 1;
            if (!CanTimeout(side)) return false;
            _timeouts[side]--;
            ClockRunning = false;   // the snap starts it again
            Called(side);
            Emit(EvKind.Toast, TimeoutText + Teams[side].Abbr);
            return true;
        }

        /// <summary>How the timeout's toast starts; the team's initials follow.</summary>
        public const string TimeoutText = "TIMEOUT  ·  ";

        void ResetTimeouts() { _timeouts[0] = _timeouts[1] = ArcadeRules.TimeoutsPerHalf; }

        // ---------------------------------------------------------------- the coach's timeout

        /// <summary>
        /// Clock at which a coach spends it (seconds): with the ball, trying to score before the half or the game ends;
        /// without it and behind, sooner, so there is time left once he gets the ball back. And how long after the
        /// whistle he calls it.
        /// </summary>
        public const double CoachOffenseClock = 25, CoachDefenseClock = 45, CoachDelay = 0.4;
        /// <summary>Before halftime he only tries to score from at least here, and behind by more than this it's over.</summary>
        public const double CoachHalfLos = 35;
        public const int CoachMaxDeficit = 16;

        /// <summary>The CPU's side, or the unit of a person's team that the CPU plays (career).</summary>
        void CoachTimeouts()
        {
            if (!ClockRunning || PhaseT < CoachDelay) return;
            if (!OffHuman && WantsTimeout(Poss)) Timeout(Poss);
            else if (!DefHuman && WantsTimeout(1 - Poss)) Timeout(1 - Poss);
        }

        bool WantsTimeout(int side)
        {
            if (!CanTimeout(side)) return false;
            int margin = Score[side] - Score[1 - side];
            if (side == Poss)
                return Clock <= CoachOffenseClock && (Half == 1 ? Los >= CoachHalfLos : margin <= 0 && margin >= -CoachMaxDeficit);
            return Half == 2 && Clock <= CoachDefenseClock && margin < 0 && margin >= -CoachMaxDeficit;
        }
    }
}
