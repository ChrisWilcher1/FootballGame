using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Contact
{
    /// <summary>How a human tackler's press lined up with the contact.</summary>
    public enum TackleTimingKind { None, Good, Early, Late, Mashed }

    /// <summary>
    /// Timing quality of a human tackler's press (Dec 23, tackle timing). Pure math: the match keeps the
    /// <see cref="TacklePress"/> record and asks for its quality at contact. CPU tacklers don't use this.
    /// </summary>
    public static class TackleTiming
    {
        /// <summary>Added to <see cref="ContactMath.TackleWindow"/>: the lunge has to travel before contact (seconds).</summary>
        public const double WindowSlack = 0.12;
        /// <summary>
        /// The most added to the window in a stern chase (Dec 28; see Chase).
        /// </summary>
        public const double ChaseSlack = 0.3;
        /// <summary>Quality from here up is a well timed press.</summary>
        public const double WellTimed = 0.9;
        /// <summary>A press before the window falls to EarlyFloor over EarlyFall seconds.</summary>
        public const double EarlyFloor = 0.5, EarlyFall = 0.35;
        /// <summary>A press at the instant of contact is worth LateFloor, rising to 1 at LateTime seconds before it.</summary>
        public const double LateFloor = 0.65, LateTime = 0.08;
        /// <summary>He ran into the carrier without pressing.</summary>
        public const double NoPress = 0.62;
        /// <summary>Presses closer together than this are one attempt; each repeat costs MashCost, down to MashFloor.</summary>
        public const double AttemptGap = 0.6, MashCost = 0.2, MashFloor = 0.5;
        /// <summary>A press older than this has nothing to do with the contact.</summary>
        public const double PressLife = 1.4;
        /// <summary>What good timing earns: added to the odds, and to the ceiling of a wrap (see SoftCap; never above WrapCap).</summary>
        public const double Bonus = 0.10, CapBonus = 0.05, WrapCap = 0.97;
        /// <summary>The most a badly timed hit stick loses.</summary>
        public const double HitStickLoss = 0.22;
        /// <summary>Below this a human's plain wrap loses only half as much: a mismatch is hard, not hopeless.</summary>
        public const double SoftFloor = 0.55, SoftSlope = 0.5;

        /// <summary>Quality 0.5..1 of an attempt first pressed <paramref name="age"/> seconds before contact.</summary>
        public static double Quality(double age, int repeats, double window, out TackleTimingKind kind)
        {
            double q = 1;
            kind = TackleTimingKind.Good;
            if (age < LateTime) { q = LateFloor + (1 - LateFloor) * SimMath.Clamp(age / LateTime, 0, 1); kind = TackleTimingKind.Late; }
            else if (age > window) { q = SimMath.Clamp(1 - (age - window) / EarlyFall * (1 - EarlyFloor), EarlyFloor, 1); kind = TackleTimingKind.Early; }
            if (repeats > 0)
            {
                double m = Math.Max(MashFloor, 1 - MashCost * repeats);
                if (m < q) { q = m; kind = TackleTimingKind.Mashed; }
            }
            return q;
        }

        /// <summary>
        /// Seconds added to the window for a man running a runner down from behind (rear 0..1, closing in yards a second). He
        /// gains so slowly that his lunge takes far longer to land: two presses in three from behind were judged too early,
        /// however well he picked the moment. At 3 yards a second and up he is closing like anyone else, and gets nothing.
        /// </summary>
        public static double Chase(double rear, double closing) => ChaseSlack * SimMath.Clamp(rear, 0, 1) * SimMath.Clamp((3 - closing) / 1.5, 0, 1);

        /// <summary>The most time a lunge is counted to have saved (seconds): a stern chase would otherwise have no end.</summary>
        public const double MaxHeadStart = 0.2;

        /// <summary>
        /// How much sooner a lunge got him there than running would have (seconds). A press is timed against when contact
        /// would have come by itself: otherwise an early lunge shortens its own wait and is scored as better timed.
        /// </summary>
        public static double HeadStart(double lungeTime, double lungeSpeed, double runSpeed, double extraReach, double closing) =>
            SimMath.Clamp((Math.Max(0, lungeSpeed - runSpeed) * lungeTime + extraReach) / Math.Max(0.5, closing), 0, MaxHeadStart);

        /// <summary>Quality with the lunge's head start taken out. It can only make a press earlier, never a late one better.</summary>
        public static double Quality(double age, double headStart, int repeats, double window, out TackleTimingKind kind)
        {
            double q = Quality(age, repeats, window, out kind);
            if (headStart <= 0) return q;
            double e = Quality(age + headStart, repeats, window, out var k);
            if (e < q) { q = e; kind = k; }
            return q;
        }

        /// <summary>
        /// How much of its lunge an early or mashed press keeps, 0 to 1. It starts at NoPress, not where Earned does: a press
        /// worth no more than none must not come out ahead through the lunge.
        /// </summary>
        public static double LungeCredit(double q) => SimMath.Clamp((q - NoPress) / (1 - NoPress), 0, 1);

        /// <summary>How much of the timing bonus a quality earns, 0 (0.6 or worse) to 1 (perfect).</summary>
        public static double Earned(double quality) => SimMath.Clamp((quality - 0.6) / 0.4, 0, 1);

        /// <summary>Softens the low end of a human's plain wrap; the order of any two matchups stays the same.</summary>
        public static double Soften(double p) => p < SoftFloor ? SoftFloor - (SoftFloor - p) * SoftSlope : p;

        /// <summary>The least any tackle try can be.</summary>
        public const double MinOdds = 0.05;

        /// <summary>The squeeze starts this far below the ceiling.</summary>
        public const double SoftRange = 0.10;

        /// <summary>
        /// Final odds of a human's timed standing tackle. Up to SoftRange below the ceiling (the timing-adjusted one) they
        /// are what the contest says; from there they bend toward the ceiling and level off at it, so a better matchup,
        /// angle or press still counts. The slope is 1 where the bend starts.
        /// </summary>
        public static double SoftCap(double p, double ceiling)
        {
            double k = ceiling - SoftRange;
            if (p <= k) return SimMath.Clamp(p, MinOdds, WrapCap);
            return SimMath.Clamp(k + SoftRange * (1.0 - DetMath.Exp(-(p - k) / SoftRange)), MinOdds, ceiling);
        }

        /// <summary>At the absolute maximum, for all it matters (within a twentieth of a point).</summary>
        public static bool AtMaximum(double final) => final >= WrapCap - 0.0005;
    }

    /// <summary>
    /// One side's current tackle attempt. The first press sets the time; repeats within
    /// <see cref="TackleTiming.AttemptGap"/> of the last one belong to the same attempt and never refresh it.
    /// </summary>
    public struct TacklePress
    {
        public enum Button { Tackle = 1, HitStick = 2, Strip = 4 }

        const double Never = -99;
        /// <summary>A press on the very next tick is a button being held, not another tap (a tick is 1/60 s).</summary>
        const double HoldGap = 0.025;

        double _first, _last;
        int _seen;
        public int Repeats { get; private set; }

        public void Clear() { _first = _last = Never; _seen = 0; Repeats = 0; }

        public void Press(double t, Button b)
        {
            double gap = t - _last;
            if (_last < 0 || gap < 0 || gap > TackleTiming.AttemptGap) { _first = t; _seen = (int)b; Repeats = 0; }
            // held: still the same press. A different button is a change of mind (flicking TACKLE up into a hit stick, or
            // STRIP then TACKLE), not mashing, the first time in an attempt
            else if (gap > HoldGap && (_seen & (int)b) != 0) Repeats++;
            _seen |= (int)b;
            _last = t;
        }

        /// <summary>Pressed recently enough to count for a contact now. A held or mashed button counts by its last press.</summary>
        public bool Live(double now) => _last >= 0 && now - _last < TackleTiming.PressLife;
        public double Age(double now) => now - _first;
    }
}
