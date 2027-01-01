using System;

namespace FootballGame.Franchise
{
    /// <summary>One thing to do in online matches.</summary>
    public sealed class Goal
    {
        public readonly string Text;
        public readonly int Need;
        readonly Func<int[][], int, int, int> _count;
        /// <param name="count">What one match adds: from the team's sheet, its points and the result.</param>
        internal Goal(string text, int need, Func<int[][], int, int, int> count) { Text = text; Need = need; _count = count; }
        internal int Of(int[][] sheet, int points, int result) => Math.Max(0, _count(sheet, points, result));
    }

    /// <summary>How far the owner is with today's goals and this week's. The server keeps it.</summary>
    [Serializable]
    public sealed class GoalState
    {
        /// <summary>The day and the week the counts are for (<see cref="GoalRules"/>); counts of an older one are over.</summary>
        public int Day, Week;
        public int[] Today = new int[GoalRules.Daily], ThisWeek = new int[GoalRules.Weekly];
        /// <summary>Days and weeks with every goal reached. Packs will be given for them.</summary>
        public int Days, Weeks;

        public GoalState Copy() { var c = (GoalState)MemberwiseClone(); c.Today = (int[])Today.Clone(); c.ThisWeek = (int[])ThisWeek.Clone(); return c; }
        public bool Same(GoalState o) => Day == o.Day && Week == o.Week && Days == o.Days && Weeks == o.Weeks && Equal(Today, o.Today) && Equal(ThisWeek, o.ThisWeek);
        static bool Equal(int[] a, int[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        public bool Whole => Today != null && ThisWeek != null && Today.Length == GoalRules.Daily && ThisWeek.Length == GoalRules.Weekly && Day >= 0 && Week >= 0 && Days >= 0 && Weeks >= 0
            && Array.TrueForAll(Today, n => n >= 0) && Array.TrueForAll(ThisWeek, n => n >= 0);
    }

    /// <summary>
    /// Three goals a day and four a week, the same for everybody: one about playing, one for the offense, one for the
    /// defense, so no style of team is left out. They count finished online matches only, and change at midnight UTC,
    /// the weekly ones on Monday. By the averages of 210 computer games a day's goals take two or three matches, a week's
    /// about 12.
    /// </summary>
    public static class GoalRules
    {
        public const int Daily = 3, Weekly = 4, DayCoins = 40, WeekCoins = 125, WeekFragments = 20, WeeklyAtLevel = 3;

        static Goal Sum(string text, int need, params Stat[] stats) => new Goal(text, need, (s, p, r) => { int n = 0; foreach (var k in stats) n += StatSheet.Total(s, k); return n; });
        static Goal Won(string text, int need) => new Goal(text, need, (s, p, r) => r > 0 ? 1 : 0);
        static Goal Play(int need) => new Goal($"Finish {need} matches", need, (s, p, r) => 1);
        static Goal Score(int need) => new Goal($"Score {need} points", need, (s, p, r) => p);

        static readonly Goal[] DayPlay = { Won("Win a match", 1), Play(3), Score(20) };
        static readonly Goal[] DayOffense =
        {
            Sum("Complete 15 passes", 15, Stat.Completions), Sum("Gain 30 yards running", 30, Stat.RushYards), Sum("Hold 100 blocks", 100, Stat.PassHeld, Stat.RunHeld),
            Sum("Gain 150 yards passing", 150, Stat.PassYards), Sum("Beat 5 tackles", 5, Stat.Broken, Stat.Moves)
        };
        static readonly Goal[] DayDefense =
        {
            Sum("Make 30 tackles", 30, Stat.Tackles), Sum("Pressure the passer 12 times", 12, Stat.Pressures), Sum("Break up 6 passes", 6, Stat.Breakups),
            Sum("Intercept a pass", 1, Stat.Picks), Sum("Stop 4 runs for a yard or less", 4, Stat.Stuffs)
        };
        static readonly Goal[] WeekOffense = { Sum("Gain 800 yards", 800, Stat.PassYards, Stat.RushYards), Sum("Score 6 touchdowns", 6, Stat.PassTds, Stat.RushTds), Sum("Hold 500 blocks", 500, Stat.PassHeld, Stat.RunHeld) };
        static readonly Goal[] WeekDefense = { Sum("Make 8 sacks", 8, Stat.Sacks), Sum("Make 150 tackles", 150, Stat.Tackles), Sum("Intercept 8 passes", 8, Stat.Picks) };
        static readonly Goal WeekPlay = Play(12), WeekWin = Won("Win 5 matches", 5);

        public static int DayOf(long utc) => (int)(utc / 86400);
        /// <summary>January 1, 1970 was a Thursday.</summary>
        public static int WeekOf(int day) => (day + 3) / 7;
        /// <summary>Seconds until new daily goals, and days until new weekly ones (today counts).</summary>
        public static int SecondsLeft(long utc) => (int)(86400 - utc % 86400);
        public static int DaysLeft(int day) => 7 - (day + 3) % 7;

        public static Goal[] ForDay(int day) => new[] { DayPlay[day % DayPlay.Length], DayOffense[day % DayOffense.Length], DayDefense[(day + 2) % DayDefense.Length] };
        public static Goal[] ForWeek(int week) => new[] { WeekPlay, WeekWin, WeekOffense[week % WeekOffense.Length], WeekDefense[week % WeekDefense.Length] };

        /// <summary>The counts as they are at this moment: a new day or week starts from nothing.</summary>
        public static GoalState At(GoalState g, int day)
        {
            g = g.Copy(); int week = WeekOf(day);
            if (g.Day != day) { g.Day = day; g.Today = new int[Daily]; }
            if (g.Week != week) { g.Week = week; g.ThisWeek = new int[Weekly]; }
            return g;
        }
    }

    /// <summary>XP for all starters after so many online matches.</summary>
    public static class Milestones
    {
        static readonly (int Matches, int Xp)[] All = { (10, 200), (25, 300), (50, 500), (100, 750), (250, 1500), (500, 2500), (1000, 5000) };
        public static int Count => All.Length;
        /// <summary>The next one for somebody who has had this many; null after the last.</summary>
        public static (int Matches, int Xp)? Next(int had) => had < All.Length ? All[had] : ((int, int)?)null;
    }
}
