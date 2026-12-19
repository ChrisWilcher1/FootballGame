using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Contact
{
    public enum TackleType { Wrap, Hit, Dive }
    public enum CarrierMove { None, Juke, Spin, Stiff, Truck }
    public enum TackleKind { Wrap, Arm, Hit, Dive, Ankle, Gang }
    public enum TackleWhy { Move, NoPress, Early, Angle, Ratings }

    /// <summary>Everything a tackle contest is decided from. Ratings are already effective (fatigue applied).</summary>
    public struct TackleInput
    {
        public double Qt;          // timing quality 0..1
        public bool Passive;       // a human tackler who never pressed
        public double Approach;    // cos of the angle: 1 head-on, -1 from behind
        public bool Squared;       // tackler squared up
        public TackleType Type;
        public double Tak, Btk;    // Tackling, Break Tackle
        public double TWt, CWt;    // weights (1 = average)
        public double TSpd, CSpd;  // speeds, yards/sec
        public int Helpers;
        public CarrierMove Move;
        public bool MoveTired;
        public double CAgi, CStr, TStr;
        public bool TSmall;        // a corner or safety
    }

    public struct TackleOutcome
    {
        public double P;           // chance the tackle is made
        public TackleKind Kind;
        public TackleWhy Why;
        public double MoveE;       // how well the move fits this tackle, 0..1
        public bool WrongMove;
        public double Skill;
    }

    public struct BigHitInput
    {
        public double TSpd, TWt, Approach, Tak, Btk;
        public int Helpers;
        public CarrierMove Move;
    }

    /// <summary>
    /// Contact odds, ported from the reference engine (Phase 11 "skill first" tackling). Pure math: the
    /// simulation rolls the dice with <see cref="SimRandom"/>; this decides the odds.
    /// </summary>
    public static class ContactMath
    {
        /// <summary>Seconds of timing slack: 0.18 for a poor tackler, 0.32 for an elite one; a strong runner shrinks it.</summary>
        public static double TackleWindow(double tak, double btk) =>
            SimMath.Clamp(0.18 + 0.14 * SimMath.Clamp((tak - 55) / 40, 0, 1), 0.18, 0.32) * SimMath.Clamp(1 - (btk - 75) / 250, 0.85, 1.1);

        /// <summary>Tackle contest: skill first (timing and angle, about 70%), ratings second (about 25%), luck last.</summary>
        /// <summary>
        /// Dec 19 (Chris): a dive must not always bring him down, and a high break-tackle rating must show. However good
        /// the tackle, a strong runner keeps a real chance to break it: the ceiling drops with his BTK over 60 (0.97 at 60, 0.82 at 90 for a wrap), and a
        /// dive (all reach, no wrap) has a lower ceiling than a wrap.
        /// </summary>
        public static double TackleCeiling(double btk, bool diving) =>
            (diving ? 0.87 : 0.97) - Math.Max(0, btk - 60) * CeilingSlope;

        public static double CeilingSlope = 0.005;

        public static TackleOutcome TackleContest(in TackleInput o)
        {
            double a = o.Approach;
            bool head = a > 0.4, behind = a < -0.3;
            double qa = o.Squared ? 1 : head ? 0.85 : behind ? 0.45 : 0.65;
            double qt = SimMath.Clamp(o.Qt, 0, 1);
            double S = 0.55 * qt + 0.45 * qa;
            double p = -0.05 + 1.0 * S;
            p += (o.Tak - o.Btk + 4) / 180;
            double mt = o.TWt * Math.Max(0.5, o.TSpd), mc = o.CWt * Math.Max(0.5, o.CSpd);
            p += 0.08 * SimMath.Clamp(Math.Log(mt / mc, 2), -0.5, 1);
            var kind = behind ? TackleKind.Arm : TackleKind.Wrap;
            if (o.Type == TackleType.Dive) { p += behind ? 0.04 : -0.08; kind = behind ? TackleKind.Ankle : TackleKind.Dive; }
            if (o.Type == TackleType.Hit) { p -= 0.1; kind = TackleKind.Hit; }
            int help = Math.Min(3, o.Helpers);
            p += 0.12 * help;
            if (help > 0) kind = TackleKind.Gang;

            double E = 0;
            bool wrong = false;
            if (o.Move != CarrierMove.None)
            {
                bool sm = o.TStr >= o.CStr + 4, light = o.TSmall || o.TStr < o.CStr;
                switch (o.Move)
                {
                    case CarrierMove.Juke: E = behind ? 0.1 : head ? (o.Squared ? 0.3 : 1) : 0.6; break;
                    case CarrierMove.Spin: E = head ? 0.3 : 1; break;
                    case CarrierMove.Stiff: E = o.Type == TackleType.Dive ? 0.2 : (!head || light) ? 0.9 : 0.4; break;
                    case CarrierMove.Truck: E = head ? (light && !o.Squared ? 1 : o.Squared && sm ? 0.15 : 0.5) : 0.4; break;
                }
                bool agile = o.Move == CarrierMove.Juke || o.Move == CarrierMove.Spin;
                double rv = agile ? (o.CAgi + o.Btk) / 2 : (o.CStr + o.Btk) / 2;
                double tv = agile ? o.Tak : (o.Tak + o.TStr) / 2;
                double rb = SimMath.Clamp(0.5 + (rv - tv) / 60, 0, 1);
                wrong = E < 0.35;
                if (wrong) p = p * 1.12 + 0.04;
                else p *= 1 - E * (0.2 + 0.36 * rb) * (o.MoveTired ? 0.6 : 1);
            }
            p = SimMath.Clamp(0.5 + (p - 0.5) * 1.4, 0.03, 0.97);
            var why = o.Move != CarrierMove.None && !wrong ? TackleWhy.Move
                : qt < 0.6 ? (o.Passive ? TackleWhy.NoPress : TackleWhy.Early)
                : qa < 0.6 ? TackleWhy.Angle : TackleWhy.Ratings;
            return new TackleOutcome { P = p, Kind = kind, Why = why, MoveE = E, WrongMove = wrong, Skill = S };
        }

        /// <summary>Big-hit power: about 1.0 for a full-speed (7 yd/s), average-weight, head-on, 80-rated hitter.</summary>
        public static double HitPower(double tSpd, double tWt, double approach, double tak) =>
            SimMath.Clamp(tSpd / 7, 0, 1.3) * tWt * SimMath.Clamp(approach, 0, 1) * (tak / 80);

        /// <summary>Big-hit success: lower than a wrap, better with power and tackling, worse against a strong runner or from behind.</summary>
        public static (double P, double Power) BigHitOdds(in BigHitInput o)
        {
            double pw = HitPower(o.TSpd, o.TWt, o.Approach, o.Tak);
            double p = 0.58 + 0.30 * SimMath.Clamp(pw, 0, 1.3) + (o.Tak - o.Btk + 4) / 130;
            if (o.Approach < 0) p -= 0.25;
            p += 0.08 * Math.Min(2, o.Helpers);
            if (o.Move == CarrierMove.Juke && o.Approach > 0.4) p *= 0.5;
            else if (o.Move == CarrierMove.Spin) p *= 0.55;
            else if (o.Move == CarrierMove.Stiff || o.Move == CarrierMove.Truck) p *= 0.6;
            return (SimMath.Clamp(p, 0.05, 0.9), pw);
        }

        /// <summary>Fumble chance on a successful big hit; ball security halves it.</summary>
        public static double BigHitFumble(double power, bool secure) =>
            SimMath.Clamp(0.20 + 0.25 * SimMath.Clamp(power, 0, 1.5), 0, 0.5) * (secure ? 0.5 : 1);

        /// <summary>Seconds a carrier stumbles after breaking a tackle; better balance recovers faster.</summary>
        public static double StumbleTime(double agi, double str) => SimMath.Clamp(0.55 - (agi - 60) / 250 - (str - 60) / 400, 0.2, 0.7);

        /// <summary>Extra yards the pile moves after contact. Positive = the carrier falls forward.</summary>
        public static double FallForward(double cWt, double cSpd, double tWt, double tSpd, double approach) =>
            SimMath.Clamp((cWt * cSpd - tWt * tSpd * Math.Max(0, approach)) / 12, -1.5, 2);

        /// <summary>Where a pursuer at speed sp meets a carrier at (px,pz) moving (vx,vz). maxT caps how far ahead he aims.</summary>
        public static (double X, double Z, double T) InterceptPoint(double px, double pz, double vx, double vz, double dx, double dz, double sp, double maxT = 2)
        {
            double rx = px - dx, rz = pz - dz, a = vx * vx + vz * vz - sp * sp, b = 2 * (rx * vx + rz * vz), c = rx * rx + rz * rz;
            double t;
            if (Math.Abs(a) < 1e-6) t = b < 0 ? -c / b : maxT;
            else
            {
                double disc = b * b - 4 * a * c;
                if (disc < 0) t = maxT;
                else
                {
                    double s = Math.Sqrt(disc), t1 = (-b - s) / (2 * a), t2 = (-b + s) / (2 * a);
                    t = maxT;
                    if (t1 > 0 && t1 < t) t = t1;
                    if (t2 > 0 && t2 < t) t = t2;
                }
            }
            t = SimMath.Clamp(double.IsFinite(t) ? t : maxT, 0, maxT);
            return (px + vx * t, pz + vz * t, t);
        }

        /// <summary>Gravity in yards/sec^2, and the height of a thrown ball's arc above the straight line for hang time T.</summary>
        public const double GravityYd = 10.73;
        public static double ArcHeight(double T) => GravityYd * T * T / 8;
    }
}
