using System;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    public enum DrillKind { Pass, Run, Tackle }

    /// <summary>
    /// A practice drill played on the real field with the real engine (career mode's weekly drill): a set number
    /// of reps, each a single snap from the same spot. Passing and running drills put you on offense with only
    /// that kind of play; the tackling drill puts you on defense against an offense that only runs. Each rep is
    /// judged good or not; nothing else carries over between reps (no downs, no score, no clock).
    /// </summary>
    public sealed class DrillMode
    {
        public DrillKind Kind;
        public int Reps = 5;
        public double Los = 35;
        public int Rep, Good;
        public bool LastGood;
        public double LastGain;

        public string Name => Kind == DrillKind.Pass ? "PASSING" : Kind == DrillKind.Run ? "RUNNING" : "TACKLING";
        public string Goal => Kind == DrillKind.Pass ? "Complete it for 5+ yards" : Kind == DrillKind.Run ? "Gain 3+ yards" : "Hold them to 3 yards or less";
        public bool Done => Rep >= Reps;

        /// <summary>Was this snap a good rep? Gains are from the line of scrimmage, in the offense's frame.</summary>
        public static bool Judge(DrillKind k, bool incomplete, bool td, bool turnover, double gain)
        {
            switch (k)
            {
                case DrillKind.Pass: return !turnover && !incomplete && (td || gain >= 5);
                case DrillKind.Run: return !turnover && (td || gain >= 3);
                default: return turnover || (!td && !incomplete && gain <= 3);
            }
        }
    }

    public sealed partial class Match
    {
        /// <summary>Set when this match is a practice drill instead of a game.</summary>
        public DrillMode Drill { get; private set; }

        /// <summary>A practice drill: the human (or team 0 when CPU-only) runs the reps.</summary>
        public Match(TeamInfo home, TeamInfo away, uint seed, DrillMode drill, Difficulty difficulty = Difficulty.Pro, int human = 0)
            : this(home, away, seed, difficulty, human)
        {
            Drill = drill;
            Score = default;
            StartDrillRep();
        }

        int DrillOffense => Drill.Kind == DrillKind.Tackle ? 1 - Math.Max(0, Human) : Math.Max(0, Human);

        void StartDrillRep()
        {
            Clock = ArcadeRules.PeriodSec; ClockRunning = false; _halfOver = false; _after = null;
            Half = 1; Ot = default;
            StartDrive(DrillOffense, Drill.Los);
        }

        /// <summary>The CPU's call in a drill: only the drill's kind of play.</summary>
        string DrillCpuCall()
        {
            var want = Drill.Kind == DrillKind.Pass ? PlayType.Pass : PlayType.Run;
            var opts = Playbook.Plays;
            for (int tries = 0; tries < 40; tries++)
            {
                var p = opts[(int)(Rng.Next() * opts.Length)];
                if (p.Type == want) return p.Id;
            }
            foreach (var p in opts) if (p.Type == want) return p.Id;
            return opts[0].Id;
        }

        /// <summary>A drill snap is over: judge the rep and set up the next one (or end the drill).</summary>
        void EndDrillPlay(End kind, double z)
        {
            bool td = kind == End.Touchdown, turnover = kind == End.DefTouchdown || kind == End.DefDowned;
            bool inc = kind == End.Incomplete;
            double gain = inc || turnover ? 0 : (td ? 100 - Los : z - Los);
            bool good = DrillMode.Judge(Drill.Kind, inc, td, turnover, gain);
            Drill.Rep++; if (good) Drill.Good++;
            Drill.LastGood = good; Drill.LastGain = gain;
            string what = turnover ? "TURNOVER" : td ? "TOUCHDOWN" : inc ? "INCOMPLETE" : (gain >= 0 ? "GAIN OF " : "LOSS OF ") + Math.Abs(Math.Round(gain));
            ResultText = $"REP {Drill.Rep} OF {Drill.Reps}  ·  {what}  ·  {(good ? "GOOD REP" : "MISSED")}";
            Emit(EvKind.Info, good ? "GOOD REP" : "MISSED REP");
            _turnover = PossEnd.None; _after = null; ClockRunning = false;
        }

        void NextDrillRep()
        {
            if (Drill.Done) { Final("drill"); return; }
            StartDrillRep();
        }
    }
}
