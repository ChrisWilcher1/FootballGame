using System;

namespace FootballGame.Sim.Matches
{
    public sealed partial class Match
    {
        /// <summary>Ticks simulated so far: the clock online commands and replays are stamped with.</summary>
        public int TickNo { get; private set; }

        /// <summary>
        /// The version of the simulation's rules. The same inputs only play out as the same game under the same rules, so
        /// tapes and match logs carry it. Raise it with every change to what the simulation does.
        /// 1: up to Dec 22. 2: tackle timing (Dec 23). 3: a soft cap on a human's tackle odds (Dec 23). 4: that cap starts lower and levels off at the old ceiling.
        /// 5: an early press gains nothing from its lunge (Dec 24). 6: nor does one timed just short of no press.
        /// 7: blocking (Phase 2, Dec 24). 8: tackle geometry (Phase 2, Dec 24).
        /// 9: pursuit, pass rush, scrambles. 10: coverage and passes (Phase 2, Dec 25). 11, 12: other branches.
        /// 20: a lunge keeps its press when the human switches away (Dec 25). 21: that and Phase 2 together, balance (Dec 25).
        /// 22: Rookie and All-Pro opponents think slower and faster (Dec 26); Pro plays as in 21. 23, 24: the ratings, now in 32. 25: another branch.
        /// 26: a badly timed press gains nothing from a lunge that straightens a bad line (Dec 27).
        /// 27: the CPU runs on 1st down and on schedule, not only in short yardage (Dec 27).
        /// 28: blockers follow the design of the play and read blitzes; trick plays (Dec 27).
        /// 29: broken tackles, chasing from behind (Dec 28).
        /// 30: a placed pass stays within the receiver's reach, and he runs to the ball himself (Dec 28).
        /// 31: holding a bullet longer throws it harder (Dec 28).
        /// 32: quarterback and line ratings count: throw pressure, poor balls, scrambles, quicker throws to an open man (approved Dec 28).
        /// 33: one timeout per half for each team (Dec 28).
        /// 34: every player has a Stamina rating, and turbo lasts as long as it says (Dec 28).
        /// 35: the simulation's own sine, exponential and the like (DetMath), the same on every device (Dec 28).
        /// 36: flicks on defense: SHED, and STRIP is a gamble (Dec 28).
        /// 37: a formation with a tight end (Jan 2027).
        /// 38: a strip from behind misses the tackle more often, as it does from the front (Jan 1).
        /// 39: 37 and 38 together.
        /// </summary>
        public const int RulesVersion = 39;

        /// <summary>
        /// A fingerprint of the whole game state (phase, score, clock, downs, every player's position, velocity, turbo, block,
        /// tackle and timers, the ball, the random stream). Two machines running the same seed and the same inputs must give the same
        /// value every tick; online play compares it to catch a desync, and replays check it to prove a result.
        /// </summary>
        public ulong StateHash()
        {
            ulong h = 14695981039346656037UL;
            void Mix(long v) { unchecked { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (i * 8)); h *= 1099511628211UL; } } }
            void D(double v) => Mix(BitConverter.DoubleToInt64Bits(v));
            Mix(TickNo); Mix((int)Phase); D(PhaseT); Mix(Poss); D(Los); D(FirstDown); Mix(Down);
            Mix(Score.H); Mix(Score.A); D(Clock); Mix(Half); Mix((int)Kick); Mix((int)Conv);
            Mix(_timeouts[0]); Mix(_timeouts[1]); Mix(ClockRunning ? 1 : 0);
            void P(Player p) => Mix(p != null ? p.B.Id : -1);
            foreach (var p in All)
            {
                D(p.B.X); D(p.B.Z); D(p.B.Vx); D(p.B.Vz); D(p.B.Face); D(p.B.TurboEnergy); Mix((p.B.Down ? 1 : 0) | (p.B.TurboGassed ? 2 : 0) | (p.Lunge ? 4 : 0) | (p.Diving ? 8 : 0));
                P(p.Eng); D(p.BlkWin); D(p.Shed); P(p.WrapBy); D(p.WrapT); Mix(p.Ri); D(p.SeenVx); D(p.SeenVz);
                Mix((int)p.Act); D(p.ActT); D(p.Stun); D(p.TackleCd); D(p.Imm); D(p.MoveCd); D(p.BlkAt); D(p.ShedNext); Mix(p.ShedTries); D(p.StripT);
            }
            D(Ball.X); D(Ball.Y); D(Ball.Z); D(Ball.Vx); D(Ball.Vy); D(Ball.Vz);
            Mix(Ball.Holder != null ? Ball.Holder.B.Id : -1);
            Mix(_ctrl[0] != null ? _ctrl[0].B.Id : -1); Mix(_ctrl[1] != null ? _ctrl[1].B.Id : -1);
            Mix(Rng.State);
            return h;
        }
    }
}
