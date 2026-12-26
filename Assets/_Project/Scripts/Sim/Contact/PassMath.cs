using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Contact
{
    /// <summary>
    /// What a rusher near the passer does to his throw, and what a poor throw does to the catch. Pure math like
    /// <see cref="BlockMath"/>: no dice, and only plain arithmetic, so every device works out exactly the same number.
    /// </summary>
    public static class PassMath
    {
        /// <summary>Yards from the passer at which a rusher starts to bother his throw, and at which he does so fully.</summary>
        public static double PressWide = 4, PressClose = 2.3;
        /// <summary>Yards of miss (from where the ball was meant to go) that cost nothing, and catch chance lost for each yard past that.</summary>
        public static double MissFree = 0.6, MissCost = 0.3;
        /// <summary>The same for how far the ball comes down from the receiver himself.</summary>
        public static double ReachFree = 1, ReachCost = 0.2;
        /// <summary>The most a bad ball costs, before hands and traffic.</summary>
        public static double MaxCost = 0.5;
        /// <summary>Times the cost for a receiver with 60 and with 95 Catching, and with a defender on him.</summary>
        public static double PoorHands = 1.3, GoodHands = 0.6, InTraffic = 1.25;

        /// <summary>
        /// How much one rusher bothers the throw, 0..1. free: nobody is blocking him; otherwise win is how far he has beaten
        /// his block (0 stopped, 1 loose), so a man who is held doesn't count.
        /// </summary>
        public static double Pressure(double dist, bool free, double win) =>
            SimMath.Clamp((PressWide - dist) / (PressWide - PressClose), 0, 1) * (free ? 1 : SimMath.Clamp(win, 0, 1));

        /// <summary>Times what throwing on the move costs a passer with 60 and with 95 Agility.</summary>
        public static double StiffMove = 1.2, NimbleMove = 0.4;
        public static double OnTheMove(double agi) => SimMath.Lerp(StiffMove, NimbleMove, SimMath.Clamp((agi - 60) / 35, 0, 1));

        /// <summary>The most a ball put right on its spot takes off a defender's chance to break it up. An open man gains nothing.</summary>
        public static double Placement = 0.12;

        /// <summary>
        /// Catch chance lost to a poor ball (below 0: a well placed one, only with a defender on him). miss: yards between where it was meant to go and where it came down (the
        /// passer's doing). reach: yards from the receiver to the ball (how far he stretches). Good hands save much of it.
        /// </summary>
        public static double CatchCost(double miss, double reach, double cth, bool contested)
        {
            if (contested && miss < MissFree && reach < ReachFree) return -Placement * (1 - miss / MissFree);
            double hard = Math.Max(0, miss - MissFree) * MissCost + Math.Max(0, reach - ReachFree) * ReachCost;
            return Math.Min(hard, MaxCost) * SimMath.Lerp(PoorHands, GoodHands, SimMath.Clamp((cth - 60) / 35, 0, 1)) * (contested ? InTraffic : 1);
        }
    }
}
