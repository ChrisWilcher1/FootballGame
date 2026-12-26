using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Players
{
    /// <summary>CPU difficulty. It never changes a player's ratings, speed or odds, only how well and how fast the CPU reads
    /// and decides (Chris, Dec 25: "smarter only").</summary>
    public enum Difficulty { Rookie, Pro, AllPro }

    [Serializable]
    public struct DifficultyTuning
    {
        /// <summary>Awareness points added to a defender's reads (when he sees a run, how long a new receiver in his zone costs him).</summary>
        public double Read;
        /// <summary>Times a defender's reaction time: to a cut, a throw, a run or a passer who takes off.</summary>
        public double React;
        /// <summary>Times how long the passer looks at each receiver before the next one.</summary>
        public double Pace;
        /// <summary>Times how long the passer takes to feel the rush.</summary>
        public double Feel;
        /// <summary>Yards, at most, the passer is wrong about how open a receiver is.</summary>
        public double Misjudge;
        /// <summary>How well the passer sees where the defenders will be when the ball gets there (0: he goes by where they are).</summary>
        public double Foresee;
        /// <summary>Times how often a ball carrier tries a move on the man in front of him.</summary>
        public double Moves;
        /// <summary>Times how often he calls a blitz.</summary>
        public double Blitz;
        /// <summary>How hard he leans against what the other side has called most this game (0: not at all).</summary>
        public double Adapt;

        /// <summary>Changes nothing: Pro, and everybody the CPU opponent isn't playing.</summary>
        public static DifficultyTuning Even => new DifficultyTuning { React = 1, Pace = 1, Feel = 1, Moves = 1, Blitz = 1 };
    }

    /// <summary>
    /// Every number that turns a rating into gameplay, in one place. Defaults are the values the reference
    /// engine was tuned to over Phases 1-11. A ScriptableObject in Data/Tuning will hold an editable copy;
    /// a match reads a frozen copy so replays stay exact.
    /// </summary>
    [Serializable]
    public sealed class AttributeConfig
    {
        // ---- difficulty ----
        // Pro is the game as it was tuned; the other two change only how the CPU opponent thinks
        public DifficultyTuning Rookie = new DifficultyTuning { Read = -12, React = 2, Pace = 1.5, Feel = 2, Misjudge = 6, Foresee = 0, Moves = 0.25, Blitz = 0.4, Adapt = 0 };
        public DifficultyTuning Pro = DifficultyTuning.Even;
        public DifficultyTuning AllPro = new DifficultyTuning { Read = 9, React = 0.45, Pace = 0.7, Feel = 0.6, Misjudge = 0, Foresee = 0.5, Moves = 2.4, Blitz = 1, Adapt = 1 };

        // ---- fatigue and injury: share of the rating lost when fully gassed / hurt ----
        public double FatigueSpd = 0.10, FatigueAcl = 0.12, FatigueAgi = 0.07, FatigueStr = 0.05, FatigueAwr = 0.06;
        public double InjurySpd = 0.18, InjuryAgi = 0.15, InjuryStr = 0.10;

        // ---- movement ----
        public LinRange TopSpeed = new LinRange(40, 4.6, 99, 7.255);     // SPD -> yards/sec
        public LinRange AccelMult = new LinRange(40, 0.75, 99, 1.281);   // ACL -> blend multiplier
        public LinRange AccelYds = new LinRange(40, 5.5, 99, 10.5);      // ACL -> yards/sec^2 from a standstill
        public LinRange DecelYds = new LinRange(40, 7, 99, 13);          // (ACL+AGI)/2 -> braking yards/sec^2
        public LinRange TurnLow = new LinRange(40, 7.5, 99, 13);         // AGI -> radians/sec at jog speed
        public double TurnTopLoss = 0.55;                                // share of turn rate lost at full sprint
        public LinRange CutKeep = new LinRange(40, 0.45, 99, 0.82);      // AGI -> speed kept through a 90 degree cut
        public LinRange Lateral = new LinRange(40, 0.55, 99, 0.85);      // AGI -> shuffle speed share
        public LinRange Backpedal = new LinRange(40, 0.58, 99, 0.78);    // AGI -> backpedal speed share
        public double CarryMult = 0.97;

        // ---- mind ----
        public LinRange Recognize = new LinRange(40, 0.62, 99, 0.22);
        public LinRange React = new LinRange(40, 0.36, 99, 0.12);
        public LinRange ZoneReact = new LinRange(40, 0.5, 99, 0.18);
        public LinRange ZoneRange = new LinRange(40, 8, 99, 16);
        public LinRange BiteDur = new LinRange(50, 1.05, 99, 0.4);
        public double NoBiteMin = 86, NoBiteChance = 0.45;
        public LinRange Misread = new LinRange(40, 0.32, 99, 0.03);
        public LinRange Noise = new LinRange(40, 1.25, 99, 0.18);

        // ---- throwing ----
        public LinRange ThrowVelocity = new LinRange(70, 16, 86, 18.56);
        public LinRange ThrowMaxDist = new LinRange(40, 42, 99, 68);
        public double ErrBase = 0.28, ErrSlope = 1.0 / 70, BulletErr = 1.15, PressureErr = 1.2, MovingErr = 0.6;
        public LinRange Composure = new LinRange(40, 1.6, 99, 0.75);
        public double ClutchBonus = 3;

        // ---- catching ----
        public double CatchBase = 0.95, CatchSlope = 1.0 / 260, CatchPivot = 72, StrongHands = 0.02, CatchMin = 0.5, CatchMax = 0.98;
        public double Possession = 0.02, High = -0.04, BulletClose = -0.02;
        public LinRange JumpHigh = new LinRange(50, -0.06, 99, 0.07);
        public double ContestStr = 1.0 / 400, HitInt = 0.08;

        // ---- routes ----
        public LinRange BreakKeep = new LinRange(40, 0.55, 99, 0.9);
        public LinRange Precision = new LinRange(40, 0.9, 99, 0.15);
        public double SepVsMan = 1.0 / 26;
        public LinRange PressDelay = new LinRange(-30, 0.7, 30, 0.05);

        // ---- contact ----
        public double RushWinBase = 0.29, RushWinSlope = 1.0 / 80, RushWinMin = 0.08, RushWinMax = 0.74;
        public double ShedSlope = 1.0 / 40, ShedMin = 0.4, ShedMax = 1.8;
        public double PassHoldBase = 3.2, PassHoldSlope = 1.0 / 50, PassHoldIq = 1.0 / 60, PassHoldMin = 1.2, PassHoldMax = 4.6;
        public double RunDriveBase = 0.27, RunDriveSkill = 1.0 / 50, RunDriveStr = 1.0 / 80, RunDriveMin = -0.4, RunDriveMax = 1.1;
        public double FumblePivot = 70, FumbleSlope = 1.0 / 40, FumbleMin = 0.4, FumbleMax = 1.8;

        // ---- ball-carrier vision ----
        public LinRange VisionScan = new LinRange(40, 0.35, 99, 1.0);
        public LinRange VisionCutback = new LinRange(40, 0.15, 99, 0.85);
        public LinRange VisionReadT = new LinRange(40, 0.45, 99, 0.12);

        public DifficultyTuning For(Difficulty d) => d == Difficulty.Rookie ? Rookie : d == Difficulty.AllPro ? AllPro : Pro;

        public AttributeConfig Clone() => (AttributeConfig)MemberwiseClone();
    }
}
