using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;

namespace FootballGame.Sim.Teams
{
    /// <summary>What the play caller looks at: down, distance, field position, the clock and the score.</summary>
    public struct CallSituation
    {
        public int Down;
        public double Los, ToGo;
        public bool Try, TwoPoint;     // a conversion try (and whether it is the 2-point one, from the 10)
        public bool Late;              // the last minute of a half
        public int Margin;             // the offense's score minus the defense's
        public int Seed;               // varies the picks play to play (never the match's own random numbers)
        public bool HasTe;             // the team has a tight end to send in
        public bool MobileQb;          // the passer can run (QB DRAW is in his coach's plans)
        // Dec 20 special teams: on 4th down, whether the offense may punt / kick a field goal, and what the CPU
        // offense's book says it would do here (None = go for it)
        public bool CanPunt, CanFg;
        public FakeKind FourthKick;
        public bool Fourth => Down == 4 && !Try;

        public bool RedZone => Try || Los >= 80;
        public bool GoalLine => Los >= 95 || (Try && !TwoPoint);
        public bool Long => ToGo >= 9 && !Try;
        public bool Short => ToGo <= 3 && !Try;
    }

    /// <summary>
    /// The coach's picks (P2) and the CPU's play calling, both from the same situational weights, shaded by the
    /// team's scheme (P5). Coach's picks never touch the match's random numbers, so showing them can't change a game.
    /// </summary>
    public static class PlayCaller
    {
        public static double CatWeight(PlayCat c, CallSituation s)
        {
            if (c == PlayCat.Trick) return TrickWeight * (s.Down == 1 || s.Down == 2 && !s.Long ? 1.5 : 1);
            double w = 1;
            if (s.GoalLine) w = c == PlayCat.Quick ? 1.4 : c == PlayCat.Run ? 1.5 : c == PlayCat.Special ? 1.3 : c == PlayCat.Deep ? 0.15 : 0.8;
            else if (s.RedZone) w = c == PlayCat.Quick ? 1.4 : c == PlayCat.Short ? 1.2 : c == PlayCat.Run ? 1.1 : c == PlayCat.Deep ? 0.35 : 1.0;
            else if (s.Long) w = c == PlayCat.Deep ? 1.5 : c == PlayCat.Short ? 1.4 : c == PlayCat.Run ? LongRunWeight(s) : c == PlayCat.Quick ? 0.6 : 0.9;
            else if (s.Short) w = c == PlayCat.Run ? 1.6 : c == PlayCat.Quick ? 1.5 : c == PlayCat.Deep ? 0.5 : 0.9;
            else if (s.Down == 1) w = c == PlayCat.Run ? 1.2 : c == PlayCat.Special ? 1.2 : 1.0;
            if (s.Late && s.Margin < 0) w *= c == PlayCat.Run ? 0.3 : c == PlayCat.Deep ? 1.4 : c == PlayCat.Short ? 1.2 : 1.0;
            if (s.Late && s.Margin > 0 && !s.Try) w *= c == PlayCat.Run ? 1.8 : 0.8;
            return w;
        }

        /// <summary>How often a trick play is called next to a normal one (1 = as often). They only work as a surprise.</summary>
        public const double TrickWeight = 0.13;

        /// <summary>
        /// Dec 27 (Chris: "the cpu rarely runs the ball"): the first down line is midfield, then the goal, so nearly every
        /// 1st down has 9 or more yards to go and used to be called as a passing down (10% runs). 1st down is a running
        /// down at any distance, 2nd down while the offense is still on schedule; after that it is time to throw.
        /// The passes keep their long-yardage weights, so the shots downfield stay.
        /// </summary>
        static double LongRunWeight(CallSituation s) =>
            s.Down == 1 ? 2.0 : s.Down == 2 ? (s.ToGo <= OnSchedule ? 1.6 : 0.8) : 0.35;

        /// <summary>Yards to go on 2nd down up to which a run still leaves a makeable 3rd and 4th.</summary>
        public const double OnSchedule = 20;

        public static double SchemeWeight(PlayCat c, OffScheme k)
        {
            switch (k)
            {
                case OffScheme.AirRaid: return c == PlayCat.Deep ? 1.4 : c == PlayCat.Short ? 1.2 : c == PlayCat.Run ? 0.55 : 1.0;
                case OffScheme.Ground: return c == PlayCat.Run ? 2.0 : c == PlayCat.Special ? 1.2 : c == PlayCat.Deep ? 0.7 : 0.8;
                case OffScheme.Spread: return c == PlayCat.Deep ? 1.5 : c == PlayCat.Quick ? 1.1 : c == PlayCat.Run ? 0.9 : 0.9;
                case OffScheme.Control: return c == PlayCat.Quick ? 1.4 : c == PlayCat.Short ? 1.3 : c == PlayCat.Deep ? 0.6 : 1.1;
                default: return 1;
            }
        }

        /// <summary>Plays that make no sense here are left out: no deep shots into a short field, no long-shot runs on 3rd and 15.</summary>
        public static bool Fits(OffPlay p, CallSituation s)
        {
            if ((s.GoalLine || s.Los >= 88) && (p.Id == "verts" || p.Id == "post" || p.Id == "papost" || p.Id == "dagger" || p.Id == "wheel")) return false;
            if (s.Try && p.Id == "screen") return false;
            // a trick play takes time and room behind the line: not backed up, not at the goal, not with a yard to go
            if (p.Cat == PlayCat.Trick && (s.GoalLine || s.Try || s.Los < 15 || s.Los >= 88 || (s.Short && s.Down >= 3))) return false;
            if (p.TrickPass && s.Los > 75) return false;
            if (!s.HasTe && Playbook.NeedsTe(p)) return false;
            if (p.Id == "teseam" && (s.GoalLine || s.Los >= 88)) return false;
            if (p.Id == "fades" && !s.RedZone && !s.Try) return false;   // jump balls are a red zone call
            if (p.Id == "qbdraw" && !s.MobileQb) return false;           // only a quarterback with legs is called on to run
            return true;
        }

        /// <summary>How often QB DRAW is called, next to other trick plays: a change-up, not a staple.</summary>
        public static double DrawOften = 0.5;

        static double Often(OffPlay p) => p.Id == "qbdraw" ? DrawOften : 1;

        /// <summary>
        /// With a tight end there are more plays to pick from in a tab. They share what the tab had before, so a team with
        /// one runs and throws as often as a team without.
        /// </summary>
        static double TeShare(PlayCat c, CallSituation s)
        {
            if (!s.HasTe) return 1;
            double without = 0, all = 0;
            foreach (var p in Playbook.Plays)
            {
                if (p.Cat != c || !Fits(p, s)) continue;
                all += Often(p); if (!Playbook.NeedsTe(p)) without += Often(p);
            }
            return all > 0 && without > 0 ? without / all : 1;
        }

        public static double Weight(OffPlay p, CallSituation s, OffScheme k) =>
            Fits(p, s) ? CatWeight(p.Cat, s) * SchemeWeight(p.Cat, k) * Often(p) * TeShare(p.Cat, s) : 0;

        /// <summary>
        /// The coach's picks: the career's featured plays that fit (up to 3), then the best-weighted plays from
        /// different tabs, so the row shows a choice (a run, a short throw, a shot) rather than three of a kind.
        /// </summary>
        public static List<string> CoachPicks(CallSituation s, OffScheme k, IList<string> featured, int count = 3)
        {
            var picks = new List<string>();
            var cats = new HashSet<PlayCat>();
            if (featured != null)
                foreach (var id in featured)
                {
                    if (picks.Count >= count) break;
                    var p = Playbook.ById(id);
                    if (p.Id != Playbook.BaseId(id) || !Fits(p, s)) continue;
                    picks.Add(p.Id); cats.Add(p.Cat);
                }
            var r = new SimRandom((uint)(s.Seed * 2654435761u + 977u));
            var scored = new List<(double sc, OffPlay p)>();
            foreach (var p in Playbook.Plays)
            {
                double w = Weight(p, s, k);
                if (w <= 0 || picks.Contains(p.Id)) continue;
                scored.Add((w * (0.75 + 0.5 * r.Next()), p));
            }
            scored.Sort((a, b) => b.sc.CompareTo(a.sc));
            foreach (var (sc, p) in scored)
            {
                if (picks.Count >= count) break;
                if (cats.Contains(p.Cat)) continue;
                picks.Add(p.Id); cats.Add(p.Cat);
            }
            foreach (var (sc, p) in scored) { if (picks.Count >= count) break; if (!picks.Contains(p.Id)) picks.Add(p.Id); }
            return picks;
        }

        /// <summary>The CPU's call: a weighted draw over the playbook with the match's random number.</summary>
        public static string CpuCall(CallSituation s, OffScheme k, double roll, Func<PlayCat, double> lean = null)
        {
            double W(OffPlay p) => Weight(p, s, k) * (lean != null ? lean(p.Cat) : 1);
            double total = 0;
            foreach (var p in Playbook.Plays) total += W(p);
            double x = roll * total;
            foreach (var p in Playbook.Plays)
            {
                x -= W(p);
                if (x < 0) return p.Id;
            }
            return "slant";
        }

        // ------------------------------------------------------------------ defense

        /// <summary>
        /// Dec 20: how often a special teams call is made on 4th down. Mostly the return when a punt is coming, a
        /// block try now and then, the safe unit when the offense might go for it (or fake it).
        /// </summary>
        public static double StWeight(DefCall c, CallSituation s)
        {
            if (c.Hidden || !s.Fourth) return 0;
            if (c.Kick == FakeKind.Punt && !s.CanPunt) return 0;
            if (c.Kick == FakeKind.FieldGoal && !s.CanFg) return 0;
            switch (s.FourthKick)
            {
                case FakeKind.Punt: return c.Kick == FakeKind.FieldGoal ? 0.2 : c.St == StMode.Return ? 3.0 : c.St == StMode.Block ? 1.0 : 0.7;
                case FakeKind.FieldGoal: return c.Kick == FakeKind.Punt ? 0.2 : c.St == StMode.Block ? 1.6 : 0.7;
                default: return c.St == StMode.Safe ? 0.5 : c.St == StMode.Return ? 0.25 : 0.2;
            }
        }

        public static double DefWeight(DefCall c, CallSituation s, DefScheme k)
        {
            if (c.Kick != FakeKind.None) return StWeight(c, s);
            double w = 1;
            bool goal = s.Los >= 96 || (s.Short && s.Down >= 3);
            if (c.Goal) w = goal ? 2.5 : 0;
            else if (c.Id == "prevent") w = s.Late && s.Margin < 0 && s.ToGo >= 8 ? 2.5 : s.Long && s.Down >= 3 ? 0.6 : 0;
            else if (goal) w = c.Cat == "MAN" || c.Cat == "BLITZ" ? 1.2 : 0.6;
            else if (s.Long && s.Down >= 3) w = c.Cat == "ZONE" ? 1.5 : c.Cat == "BLITZ" ? 0.8 : 0.8;
            else if (s.Short) w = c.Cat == "MAN" ? 1.4 : c.Cat == "BLITZ" ? 1.3 : 0.8;
            else if (s.RedZone) w = c.Cat == "MAN" ? 1.3 : 1.0;
            switch (k)
            {
                case DefScheme.Pressure: w *= c.Cat == "BLITZ" ? 1.8 : 0.9; break;
                case DefScheme.Zone: w *= c.Cat == "ZONE" ? 1.6 : 0.85; break;
                case DefScheme.Man: w *= c.Cat == "MAN" ? 1.7 : 0.85; break;
            }
            // Dec 18: the book went from three blitzes to six; each one is called half as often, so the CPU blitzes
            // as much as it did (just from more places)
            if (c.Cat == "BLITZ") w *= 0.5;
            // a kick is coming: most of the time the special teams unit goes out instead
            if (s.Fourth && s.FourthKick != FakeKind.None) w *= 0.35;
            return w;
        }

        /// <summary>Every defensive call the play callers pick from: the book, then the special teams calls.</summary>
        public static IEnumerable<DefCall> AllDef()
        {
            foreach (var c in DefenseCalls.Calls) yield return c;
            foreach (var c in DefenseCalls.SpecialTeams) yield return c;
        }

        public static List<string> CoachDefPicks(CallSituation s, DefScheme k, IList<string> featured, int count = 3)
        {
            var picks = new List<string>();
            var cats = new HashSet<string>();
            if (featured != null)
                foreach (var id in featured)
                {
                    if (picks.Count >= count) break;
                    var c = DefenseCalls.ById(id);
                    if (c.Id != id || DefWeight(c, s, k) <= 0) continue;
                    picks.Add(c.Id); cats.Add(c.Cat);
                }
            var r = new SimRandom((uint)(s.Seed * 2246822519u + 131u));
            var scored = new List<(double sc, DefCall c)>();
            foreach (var c in AllDef())
            {
                double w = DefWeight(c, s, k);
                if (w <= 0 || picks.Contains(c.Id)) continue;
                scored.Add((w * (0.75 + 0.5 * r.Next()), c));
            }
            scored.Sort((a, b) => b.sc.CompareTo(a.sc));
            foreach (var (sc, c) in scored) { if (picks.Count >= count) break; if (cats.Contains(c.Cat)) continue; picks.Add(c.Id); cats.Add(c.Cat); }
            foreach (var (sc, c) in scored) { if (picks.Count >= count) break; if (!picks.Contains(c.Id)) picks.Add(c.Id); }
            return picks;
        }
    }
}
