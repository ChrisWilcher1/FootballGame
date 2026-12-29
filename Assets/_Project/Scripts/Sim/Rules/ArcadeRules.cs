using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Rules
{
    public enum PossEnd { None, TD, Int, FumLost, Downs, Safety, IntTD, IntSafety, Punt, FG, FgMiss }
    public enum ConvType { None, One, Two }
    public enum NextKind { None, Drive, Conv }

    public struct Score { public int H, A; public int this[int side] { get => side == 0 ? H : A; set { if (side == 0) H = value; else A = value; } } }

    public struct OTState { public bool Active; public int Period, Poss, First, H0, A0; }

    public struct AfterInput
    {
        public int Off;            // 0 home, 1 away: the team that had the ball
        public PossEnd End;
        public ConvType Conv;      // this play was a conversion try
        public bool ConvGood;
        public double Start;       // where the other team takes over after a turnover (its own frame)
        public Score Score;
        public OTState Ot;
    }

    public struct AfterResult
    {
        public Score Score;
        public NextKind Next;
        public int NextSide;
        public double NextStart;
        public bool Final;
        public string Why;
        public OTState Ot;
        /// <summary>The next possession starts with a kickoff (receiving team = NextSide) instead of a snap at NextStart.</summary>
        public bool Kickoff;
        /// <summary>Kickoff spot in the receiving team's frame (65 = the kicking team's 35; 80 = a free kick from its 20).</summary>
        public double KickFrom;
    }

    /// <summary>
    /// The 7-on-7 arcade rules (A7 profile), ported from rules.js: two 2:00 halves, first down at midfield then goal,
    /// no penalties, kickoffs after scores and to start each half (drives started at the 20 before kicking existed:
    /// see <see cref="Kicking"/>), punts and field goals on 4th down, one play from the 3 for 1 point or from
    /// the 10 for 2 after a touchdown, mercy at 28, alternating overtime possessions from midfield.
    /// </summary>
    public static class ArcadeRules
    {
        public const int TD = 6, One = 1, Two = 2, SafetyPts = 2, FG = 3;
        /// <summary>Kickoffs, punts and field goals. Off = every possession starts at the 20, as in the first playable.</summary>
        public static bool Kicking = true;
        /// <summary>Kickoff from the kicking team's 35 and a free kick after a safety from its 20 (receiving frame);
        /// a kickoff touchback comes out to the 25, a punt touchback to the 20.</summary>
        public const double KickoffSpot = 65, SafetyKickSpot = 80, KickoffTouchback = 25;
        /// <summary>Field goal: the kick is from 7 yards behind the line, the posts 10 yards past the goal line.</summary>
        public static double FieldGoalDistance(double los) => 100 - los + 17;
        /// <summary>Chance a field goal is good from this distance (yards): automatic up close, about 85% from 38, 70% from 48, 60% from 55.</summary>
        public static double FieldGoalOdds(double dist) => Math.Max(0.25, Math.Min(0.985, 0.995 - Math.Max(0, dist - 28) * 0.015));
        /// <summary>Where the defense takes over after a miss: the spot of the kick, or its 20 if that is closer to its goal.</summary>
        public static double MissedFieldGoalStart(double los) => Math.Max(DriveStart, 100 - (los - 7));
        public const double DriveStart = 20, ConvOne = 97, ConvTwo = 90, OtStart = 50;
        /// <summary>How far past his body a carrier going forward can stretch the ball at the goal line (yards).</summary>
        public const double GoalReach = 0.7;
        public const int Mercy = 28, Periods = 2, TimeoutsPerHalf = 1;
        public const double PeriodSec = 120, OobStopLast = 30;
        // Dec 18 (Chris: "too many tackles are broken"): 0.87 -> 0.95. At 0.87 a 39-snap game had 11 missed tackles
        // (about 3x the pro rate per play) and runs averaged 7.1 yards.
        public const double TackleMult = 0.95;
        /// <summary>
        /// Real-world speed (Dec 14): the movement curve is sized so a sprinting (turbo) player's 40-yard dash matches
        /// his rating: SPD 99 about 4.27 s, 90 about 4.55, 80 about 4.9, a lineman about 6. The reference engine ran
        /// at about two-thirds of that (an elite receiver needed 5.9 s). Speeds the AI hard-codes are scaled by this.
        /// </summary>
        public const double SpeedScale = 1.32;
        public static readonly LinRange TopSpeed = new LinRange(40, 5.75, 99, 9.6);
        /// <summary>
        /// Build-up to top speed (Dec 18 realism pass, was 6.6..12.2): a player needs about a second and a half to
        /// reach full speed, so a faster man visibly pulls away over 20 yards instead of everyone hitting top speed
        /// in a stride or two.
        /// </summary>
        public static readonly LinRange AccelYds = new LinRange(40, 5.0, 99, 9.4);
        public static readonly LinRange DecelYds = new LinRange(40, 9, 99, 17);
        /// <summary>
        /// Ratings realism (Dec 18, Chris): catching and accuracy spread wide enough to feel. An open catch is about
        /// 99% for elite hands (CTH 99), 97% for a good receiver (88), 94% at 80 and 88% for a back or defender
        /// around 62. A 20-yard throw misses its spot by about 0.2 yd at ACC 99, 0.5 at 85, 0.75 at 75; short
        /// throws stay reliable for everyone, deep and pressured ones separate the passers.
        /// </summary>
        public static void ApplyRealism(Players.AttributeConfig c)
        {
            c.CatchBase = 0.97; c.CatchPivot = 88; c.CatchSlope = 1.0 / 300; c.CatchMax = 0.985;
            c.ErrBase = 0.22; c.ErrSlope = 1.0 / 45;
            c.PressureErr = 0.65;  // was 1.2 when only a free man within 2.3 yards counted; now it builds with every rusher (PassMath.Pressure)
        }

        /// <summary>Throws get faster with the players so a lead pass still beats the receiver to the spot.</summary>
        public const double ThrowScale = 1.12;

        public static double FirstDownLine(double los) => los < 50 ? 50 : 100;
        public static bool CatchInBounds(double x, double z, double halfWidth) => Math.Abs(x) <= halfWidth && z <= 110;

        /// <summary>Running clock: stops on incompletions, and out of bounds inside the half's last 30 seconds.</summary>
        public static bool ClockStops(bool incomplete, bool oob, double clockLeft) => incomplete || (oob && clockLeft <= OobStopLast);

        static int Other(int s) => 1 - s;

        public static AfterResult After(in AfterInput o)
        {
            var r = new AfterResult { Score = o.Score, Ot = o.Ot };
            int d = Other(o.Off);
            bool scored = false;
            bool kick = false; double from = KickoffSpot;
            if (o.Conv != ConvType.None)
            {
                if (o.ConvGood) { r.Score[o.Off] += o.Conv == ConvType.One ? One : Two; scored = true; }
                r.Why = o.ConvGood ? "conv_good" : "conv_fail";
                r.Next = NextKind.Drive; r.NextSide = d; r.NextStart = DriveStart;
                kick = true;
            }
            else switch (o.End)
            {
                case PossEnd.TD: r.Score[o.Off] += TD; scored = true; r.Next = NextKind.Conv; r.NextSide = o.Off; r.Why = "td"; break;
                case PossEnd.IntTD: r.Score[d] += TD; scored = true; r.Next = NextKind.Conv; r.NextSide = d; r.Why = "return_td"; break;
                case PossEnd.Safety: r.Score[d] += SafetyPts; scored = true; r.Next = NextKind.Drive; r.NextSide = d; r.NextStart = DriveStart; r.Why = "safety"; kick = true; from = SafetyKickSpot; break;
                case PossEnd.IntSafety: r.Score[o.Off] += SafetyPts; scored = true; r.Next = NextKind.Drive; r.NextSide = o.Off; r.NextStart = DriveStart; r.Why = "safety"; kick = true; from = SafetyKickSpot; break;
                case PossEnd.FG: r.Score[o.Off] += FG; scored = true; r.Next = NextKind.Drive; r.NextSide = d; r.NextStart = DriveStart; r.Why = "fg"; kick = true; break;
                case PossEnd.Punt: r.Next = NextKind.Drive; r.NextSide = d; r.NextStart = o.Start; r.Why = "punt"; break;
                case PossEnd.FgMiss: r.Next = NextKind.Drive; r.NextSide = d; r.NextStart = o.Start; r.Why = "fg_miss"; break;
                case PossEnd.Int: case PossEnd.FumLost: case PossEnd.Downs: r.Next = NextKind.Drive; r.NextSide = d; r.NextStart = o.Start; r.Why = "turnover"; break;
                default: r.Next = NextKind.None; return r;
            }
            if (Kicking && kick && !o.Ot.Active) { r.Kickoff = true; r.KickFrom = from; }
            if (!o.Ot.Active && scored && Math.Abs(r.Score.H - r.Score.A) >= Mercy) { r.Next = NextKind.None; r.Final = true; r.Why = "mercy"; return r; }
            if (o.Ot.Active && r.Next == NextKind.Drive)
            {
                var ot = o.Ot; ot.Poss++;
                if (ot.Poss < 2) { r.NextSide = Other(ot.First); r.NextStart = OtStart; }
                else if (r.Score.H != r.Score.A) { r.Next = NextKind.None; r.Final = true; r.Why = "ot_final"; }
                else { ot = new OTState { Active = true, Period = ot.Period + 1, Poss = 0, First = Other(ot.First), H0 = r.Score.H, A0 = r.Score.A }; r.NextSide = ot.First; r.NextStart = OtStart; }
                r.Ot = ot;
            }
            return r;
        }

        public static (OTState Ot, int Side, double Start) Overtime(int firstInRegulation, Score s)
        {
            int first = Other(firstInRegulation);
            return (new OTState { Active = true, Period = 1, Poss = 0, First = first, H0 = s.H, A0 = s.A }, first, OtStart);
        }

        /// <summary>From overtime round 2 on, every conversion is a 2-point try.</summary>
        public static bool ConvForcedTwo(in OTState ot) => ot.Active && ot.Period >= 2;
    }
}
