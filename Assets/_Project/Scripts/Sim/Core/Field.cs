namespace FootballGame.Sim.Core
{
    /// <summary>
    /// Field geometry in yards. z = 0 is the offense's own goal line and z = 100 the goal line it attacks;
    /// end zones run 10 yards past each. x = 0 is the middle of the field.
    /// </summary>
    public static class Field
    {
        public const double HalfWidth = 26.665;     // 53 1/3 yards wide
        public const double HashHalf = 3.08;        // hash marks either side of the middle
        public const double GoalPostHalf = 3.08;
        public const double CrossbarHeight = 3.33;
        public const double Length = 100;
        public const double EndZoneDepth = 10;

        /// <summary>Bodies may run this far past the sideline (benches, momentum) before being held.</summary>
        public const double SidelineRunoff = 6;
        public const double MinZ = -54, MaxZ = 114;
    }
}
