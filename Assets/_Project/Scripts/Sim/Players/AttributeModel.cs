using System;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Players
{
    /// <summary>Who is asking and in what situation. Mirrors the reference engine's ctx object.</summary>
    public struct AttrContext
    {
        public bool Cpu;        // a CPU-controlled player (difficulty applies to his reads)
        public bool Carrying;   // he has the ball
        public bool Clutch;     // clutch moment (throwing)
        public bool Fire;       // "on fire" streak (throwing)
        public double Bonus;    // awareness points added by the situation
    }

    /// <summary>
    /// The player attribute impact system: the one place where a rating becomes a gameplay number.
    /// Gameplay code asks "how fast", "how long to read", "how likely" and never does rating math itself.
    /// Pure: no dice. Callers roll with <see cref="SimRandom"/>.
    /// Effective rating = rating - fatigue drop - injury drop, clamped to 20..99.
    /// </summary>
    public sealed class AttributeModel
    {
        public AttributeConfig Config { get; }
        public Difficulty Difficulty { get; set; } = Difficulty.Pro;

        public AttributeModel(AttributeConfig config = null) { Config = config ?? new AttributeConfig(); }

        /// <summary>The level the CPU opponent plays at.</summary>
        public DifficultyTuning D => Config.For(Difficulty);

        private static double Round(double v) => Math.Floor(v + 0.5); // JavaScript Math.round

        // ======================== core ========================

        /// <summary>Raw rating, with a stand-in when the player doesn't carry it.</summary>
        public double Raw(Athlete p, Rating k)
        {
            var R = p.Ratings;
            var v = R.Get(k);
            if (v.HasValue) return v.Value;
            double? spd = R.Get(Rating.SPD), agi = R.Get(Rating.AGI), str = R.Get(Rating.STR), tak = R.Get(Rating.TAK);
            double? awr = R.Get(Rating.AWR), pbk = R.Get(Rating.PBK), car = R.Get(Rating.CAR), mcv = R.Get(Rating.MCV), zcv = R.Get(Rating.ZCV);
            switch (k)
            {
                case Rating.ACL: return spd ?? (pbk.HasValue ? 54 : 58);
                case Rating.JMP: return agi.HasValue ? Round((agi.Value + Or(spd, 70)) / 2) - 6 : 66;
                case Rating.STR: return tak.HasValue ? Round((tak.Value + 60) / 2) : 60;
                case Rating.AGI: return 60;
                case Rating.SPD: return pbk.HasValue ? 54 : 58;
                case Rating.AWR: return 65;
                case Rating.RCT: return awr.HasValue ? Round(awr.Value * 0.6 + Or(agi, 65) * 0.4) : 65;
                case Rating.CMP: return awr ?? 68;
                case Rating.CTH: return car ?? (mcv.HasValue ? Round((mcv.Value + (zcv ?? 0)) / 2) - 10 : 50);
                case Rating.BTK: return str.HasValue ? Round((str.Value + 60) / 2) : 62;
                case Rating.TAK: return 55;
                case Rating.CAR: return 65;
                case Rating.VIS: return Or(awr, 65);
                case Rating.RTE: return agi.HasValue ? agi.Value - 15 : 55;
                case Rating.REL: return str.HasValue ? Round((str.Value + Or(agi, 60)) / 2) - 10 : 55;
                case Rating.PBK: return 50;
                case Rating.RBK: return 50;
                case Rating.PRS: return 50;
                case Rating.BSH: return str.HasValue ? str.Value - 15 : 50;
                case Rating.MCV: return 40;
                case Rating.ZCV: return 40;
                case Rating.ACC: return 48;
                case Rating.SAC: case Rating.MAC: case Rating.DAC: return Raw(p, Rating.ACC);
                case Rating.TOR: return Raw(p, Rating.AGI);
                case Rating.CIT: return Raw(p, Rating.CTH);
                case Rating.PWR: return 62;
                case Rating.KPW: return 60;
                case Rating.KAC: return 60;
                case Rating.STA: return 72;
                default: return 60;
            }
        }

        // JavaScript "x || d": a missing or zero rating uses the default
        private static double Or(double? v, double d) => v.HasValue && v.Value != 0 ? v.Value : d;

        /// <summary>Effective rating after fatigue and injury.</summary>
        public double Eff(Athlete p, Rating k, in AttrContext ctx = default)
        {
            double r = Raw(p, k);
            double fk = k switch
            {
                Rating.SPD => Config.FatigueSpd,
                Rating.ACL => Config.FatigueAcl,
                Rating.AGI => Config.FatigueAgi,
                Rating.TOR => Config.FatigueAgi,
                Rating.STR => Config.FatigueStr,
                Rating.AWR => Config.FatigueAwr,
                Rating.RCT => Config.FatigueAwr,
                _ => 0
            };
            if (fk != 0) r -= (1 - p.Fatigue) * fk * r;
            if (p.Injured)
            {
                double ik = k switch
                {
                    Rating.SPD => Config.InjurySpd,
                    Rating.AGI => Config.InjuryAgi,
                    Rating.TOR => Config.InjuryAgi,
                    Rating.STR => Config.InjuryStr,
                    _ => 0
                };
                if (ik != 0) r -= ik * r;
            }
            return SimMath.Clamp(r, 20, 99);
        }

        private double Lin(double r, in LinRange k, bool clampEnds = true) => SimMath.Lin(r, k, clampEnds);

        // ======================== movement ========================

        public double TopSpeed(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.SPD, ctx), Config.TopSpeed) * (ctx.Carrying ? Config.CarryMult : 1);
        public double AccelMult(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.ACL, ctx), Config.AccelMult);
        public double Accel(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.ACL, ctx), Config.AccelYds);
        public double Decel(Athlete p, in AttrContext ctx = default) => Lin((Eff(p, Rating.ACL, ctx) + Eff(p, Rating.AGI, ctx)) / 2, Config.DecelYds);

        /// <summary>Radians per second he can turn at this speed: agile players turn sharper, everyone turns wider at full speed.</summary>
        public double TurnRate(Athlete p, double speed, in AttrContext ctx = default)
        {
            double top = TopSpeed(p, ctx);
            return Lin(Eff(p, Rating.AGI, ctx), Config.TurnLow) * (1 - Config.TurnTopLoss * SimMath.Clamp(speed / top, 0, 1));
        }

        /// <summary>Share of speed kept through a cut of the given angle (radians).</summary>
        public double CutKeep(Athlete p, double angle, in AttrContext ctx = default)
        {
            double k90 = Lin(Eff(p, Rating.AGI, ctx), Config.CutKeep);
            double a = SimMath.Clamp(Math.Abs(angle) / (Math.PI / 2), 0, 2);
            return SimMath.Clamp(1 - (1 - k90) * a, 0.1, 1);
        }

        public double LateralShare(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.AGI, ctx), Config.Lateral);
        public double BackpedalShare(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.AGI, ctx), Config.Backpedal);

        // ======================== mind ========================

        public double Recognize(Athlete p, in AttrContext ctx = default)
        {
            double r = Eff(p, Rating.AWR, ctx) + (ctx.Cpu ? D.Read : 0) + ctx.Bonus;
            return Lin(SimMath.Clamp(r, 35, 99), Config.Recognize) * (ctx.Cpu ? D.React : 1);
        }

        public double React(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.RCT, ctx), Config.React) * (ctx.Cpu ? D.React : 1);

        public double ZoneReact(Athlete p, in AttrContext ctx = default) =>
            Lin(SimMath.Clamp(Eff(p, Rating.ZCV, ctx) + (ctx.Cpu ? D.Read : 0) + ctx.Bonus, 25, 99), Config.ZoneReact) * (ctx.Cpu ? D.React : 1);

        public double ZoneRange(Athlete p, in AttrContext ctx = default) =>
            Lin(SimMath.Clamp(Eff(p, Rating.ZCV, ctx) + ctx.Bonus, 25, 99), Config.ZoneRange);

        /// <summary>Seconds a defender bites on play action (0 = doesn't bite). roll in [0,1) from the caller.</summary>
        public double BiteTime(Athlete p, double roll, in AttrContext ctx = default)
        {
            double a = Eff(p, Rating.AWR, ctx) + (ctx.Cpu ? D.Read : 0) + ctx.Bonus;
            if (a > Config.NoBiteMin && roll < Config.NoBiteChance) return 0;
            return Lin(SimMath.Clamp(a, 50, 99), Config.BiteDur);
        }

        public double Noise(Athlete p, in AttrContext ctx = default) =>
            Lin(SimMath.Clamp(Eff(p, Rating.AWR, ctx) + (ctx.Cpu ? D.Read : 0) + ctx.Bonus, 35, 99), Config.Noise);

        public double Misread(Athlete p, double disguise = 1, in AttrContext ctx = default) =>
            SimMath.Clamp(Lin(SimMath.Clamp(Eff(p, Rating.AWR, ctx) + (ctx.Cpu ? D.Read : 0) + ctx.Bonus, 35, 99), Config.Misread) * disguise, 0.01, 0.6);

        // ======================== passing ========================

        public enum ThrowType { Touch, Bullet, Lob }

        public double ThrowVelocity(Athlete p, ThrowType type = ThrowType.Touch, in AttrContext ctx = default)
        {
            double v = Lin(Eff(p, Rating.PWR, ctx), Config.ThrowVelocity, false);
            return v * (type == ThrowType.Bullet ? 1.22 : type == ThrowType.Lob ? 0.86 : 1);
        }

        public double MaxThrowDistance(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.PWR, ctx), Config.ThrowMaxDist);

        /// <summary>
        /// His accuracy at this length: short to 10 yards in the air, medium at 18, deep from 28, and a mix in between.
        /// </summary>
        public double Accuracy(Athlete p, double dist, in AttrContext ctx = default)
        {
            double m = Eff(p, Rating.MAC, ctx);
            if (dist <= 18) { double s = Eff(p, Rating.SAC, ctx); return m + (s - m) * SimMath.Clamp((18 - dist) / 8, 0, 1); }
            return m + (Eff(p, Rating.DAC, ctx) - m) * SimMath.Clamp((dist - 18) / 10, 0, 1);
        }

        /// <summary>Expected miss in yards. dist: throw length; pressure 0..1; moving: QB speed.</summary>
        public double ThrowError(Athlete p, double dist, ThrowType type, double pressure, double moving, in AttrContext ctx = default)
        {
            var C = Config;
            double acc = Accuracy(p, dist, ctx) + (ctx.Clutch ? C.ClutchBonus : 0);
            double comp = Lin(Eff(p, Rating.CMP, ctx), C.Composure);
            double d = dist > 0 ? dist : 10;
            double e = (C.ErrBase + (99 - acc) * C.ErrSlope) * (d / 20) * (type == ThrowType.Bullet ? C.BulletErr : 1);
            e += pressure * C.PressureErr * comp + (moving / 6) * C.MovingErr * Math.Sqrt(comp);
            double md = MaxThrowDistance(p, ctx);
            if (dist > md * 0.85) e *= 1 + ((dist - md * 0.85) / (md * 0.15)) * 0.6;
            return e * (ctx.Fire ? 0.5 : 1);
        }

        // ======================== receiving ========================

        public enum CatchMode { Normal, Possession, High }

        /// <summary>Catch chance. def is the defender within reach on a contested ball, or null.</summary>
        public double CatchChance(Athlete p, CatchMode mode, bool bulletClose, Athlete def, in AttrContext ctx = default)
        {
            var C = Config;
            double pc = SimMath.Clamp(C.CatchBase + (Eff(p, Rating.CTH, ctx) - C.CatchPivot) * C.CatchSlope + (p.HasTrait(Traits.StrongHands) ? C.StrongHands : 0), C.CatchMin, C.CatchMax);
            if (mode == CatchMode.Possession) pc += C.Possession;
            if (mode == CatchMode.High) pc += C.High + Lin(Eff(p, Rating.JMP, ctx), C.JumpHigh);
            if (bulletClose) pc += C.BulletClose;
            if (def != null)
            {
                pc += (Eff(p, Rating.STR, ctx) - Eff(def, Rating.STR)) * C.ContestStr;
                if (mode == CatchMode.High) pc += (Eff(p, Rating.JMP, ctx) - Eff(def, Rating.JMP)) / 300;
            }
            return SimMath.Clamp(pc, 0.05, 0.99);
        }

        public double InterceptionChance(Athlete d, CatchMode mode, double intMult = 1, in AttrContext ctx = default) =>
            Config.HitInt * intMult * (1 + ((Eff(d, Rating.MCV, ctx) + Eff(d, Rating.ZCV, ctx)) / 2 - 70) / 100)
            + (mode == CatchMode.High ? (Eff(d, Rating.JMP, ctx) - 70) / 900 : 0);

        /// <summary>Separation edge vs a man defender (positive = receiver wins). d may be null.</summary>
        public double Separation(Athlete w, Athlete d, in AttrContext ctx = default) =>
            ((Eff(w, Rating.RTE, ctx) * 0.6 + Eff(w, Rating.AGI, ctx) * 0.4) - (d != null ? Eff(d, Rating.MCV, ctx) : 60)) * Config.SepVsMan;

        public double BreakKeep(Athlete w, in AttrContext ctx = default) => Lin((Eff(w, Rating.RTE, ctx) + Eff(w, Rating.AGI, ctx)) / 2, Config.BreakKeep);
        public double RoutePrecision(Athlete w, in AttrContext ctx = default) => Lin(Eff(w, Rating.RTE, ctx), Config.Precision);

        public double PressDelay(Athlete w, Athlete d, in AttrContext ctx = default) =>
            Lin(Eff(w, Rating.REL, ctx) - (Eff(d, Rating.MCV, ctx) + Eff(d, Rating.STR, ctx)) / 2, Config.PressDelay);

        // ======================== contact ========================

        public double RushWin(Athlete rusher, Athlete blocker, bool run, in AttrContext ctx = default)
        {
            var C = Config;
            double skill = run ? Eff(rusher, Rating.BSH, ctx) - Eff(blocker, Rating.RBK, ctx) : Eff(rusher, Rating.PRS, ctx) - Eff(blocker, Rating.PBK, ctx);
            return SimMath.Clamp(C.RushWinBase + skill * C.RushWinSlope + (Eff(rusher, Rating.STR, ctx) - Eff(blocker, Rating.STR, ctx)) / 400, C.RushWinMin, C.RushWinMax);
        }

        public double ShedRate(Athlete d, Athlete blocker, in AttrContext ctx = default) =>
            SimMath.Clamp(1 + (Eff(d, Rating.BSH, ctx) - Eff(blocker, Rating.RBK, ctx)) * Config.ShedSlope, Config.ShedMin, Config.ShedMax);

        /// <summary>Seconds a pass block holds before the rusher can get free. roll in [0,1).</summary>
        public double PassHold(Athlete blocker, Athlete rusher, double roll, in AttrContext ctx = default)
        {
            var C = Config;
            return SimMath.Clamp(C.PassHoldBase + (Eff(blocker, Rating.PBK, ctx) - Eff(rusher, Rating.PRS, ctx)) * C.PassHoldSlope
                + (Eff(blocker, Rating.AWR, ctx) - Eff(rusher, Rating.AWR, ctx)) * C.PassHoldIq + roll * 1.1, C.PassHoldMin, C.PassHoldMax);
        }

        /// <summary>Yards per second a run block drives the defender (negative = defender wins).</summary>
        public double RunDrive(Athlete blocker, Athlete d, in AttrContext ctx = default)
        {
            var C = Config;
            return SimMath.Clamp((Eff(blocker, Rating.RBK, ctx) - Eff(d, Rating.BSH, ctx)) * C.RunDriveSkill
                + (Eff(blocker, Rating.STR, ctx) - Eff(d, Rating.STR, ctx)) * C.RunDriveStr + C.RunDriveBase, C.RunDriveMin, C.RunDriveMax);
        }

        public double FumbleMult(Athlete car, in AttrContext ctx = default)
        {
            var C = Config;
            return SimMath.Clamp(1 + (C.FumblePivot - Eff(car, Rating.CAR, ctx)) * C.FumbleSlope, C.FumbleMin, C.FumbleMax)
                * (car.HasTrait(Traits.FumbleProne) ? 1.5 : 1) * (car.HasTrait(Traits.ExcellentBallCarrier) ? 0.6 : 1);
        }

        // ======================== ball-carrier vision ========================

        public double ScanWeight(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.VIS, ctx), Config.VisionScan);
        public double CutbackSee(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.VIS, ctx), Config.VisionCutback);
        public double ReadTime(Athlete p, in AttrContext ctx = default) => Lin(Eff(p, Rating.VIS, ctx), Config.VisionReadT);
    }
}
