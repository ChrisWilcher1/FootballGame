using System;
using FootballGame.Franchise;
using FootballGame.Game.Menu;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>Today's three goals, this week's four and the next milestone.</summary>
    sealed class GoalsPage : TeamPage
    {
        public override string Name => "Goals";
        public override int Depth => 3;
        public GoalsPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowPlay();

        protected override void Build()
        {
            Behind();
            long now = Screen.Now; int day = GoalRules.DayOf(now); var g = Team.GoalsOn(day);
            Head("Goals", $"{Team.Coins:n0} Coins, {Count(Team.Fragments, "Fragment")}. Finished online matches count.");

            var today = Piece(Style.Panel(Stage, 0, 124, 660, 420));
            int left = GoalRules.SecondsLeft(now), hours = left / 3600;
            Top(today, "Today", "New goals in " + (hours > 0 ? Count(hours, "hour") : Count(Math.Max(1, left / 60), "minute")));
            Rows(today, GoalRules.ForDay(day), g.Today, GoalRules.DayCoins, 98);
            Style.Words(today, 30, 374, 600, 34, $"Two finished days bring a Recruit Pack. {(Team.DaysToward == 1 ? "One is done." : "None yet.")}", 24, MenuTone.Soft);

            var week = Piece(Style.Panel(Stage, 680, 124, 660, 420)); int days = GoalRules.DaysLeft(day);
            bool open = Team.TeamLevel >= GoalRules.WeeklyAtLevel;
            Top(week, "This week", !open ? "" : days == 1 ? "Last day" : Count(days, "day") + " left");
            var goals = GoalRules.ForWeek(g.Week);
            if (open)
            {
                Rows(week, goals, g.ThisWeek, GoalRules.WeekCoins, 76);
                Style.Words(week, 30, 374, 600, 34, $"All four bring {GoalRules.WeekFragments} Fragments and a Scout Pick too.", 24, MenuTone.Soft);
            }
            else
            {
                Style.Name(week, 30, 150, 600, "Opens at Team Level " + GoalRules.WeeklyAtLevel, 48, TextAnchor.MiddleCenter);
                Style.Words(week, 60, 212, 540, 76, $"Four bigger goals a week, {GoalRules.WeekCoins} Coins each. You're at Team Level {Team.TeamLevel}; online matches raise it.", 25, MenuTone.Soft, TextAnchor.UpperCenter);
            }

            var box = Piece(Style.Panel(Stage, 0, 564, Width, 108)); var next = Milestones.Next(Team.MilestonesHad);
            if (next is (int Matches, int Xp) m)
            {
                Style.Words(box, 30, 14, 700, 40, $"Next milestone: {m.Matches:n0} online matches", 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(box, 760, 14, 550, 40, $"{m.Xp:n0} XP for each starter", 27, MenuTone.Star, TextAnchor.MiddleRight, true);
                Style.Bar(box, 30, 70, 1100, 12, Team.Matches / (float)m.Matches);
                Style.Words(box, 1140, 56, 170, 38, $"{Team.Matches:n0} of {m.Matches:n0}", 24, MenuTone.Soft, TextAnchor.MiddleRight);
            }
            else Style.Words(box, 30, 0, 1280, 108, $"{Team.Matches:n0} online matches. Every milestone reached.", 30, MenuTone.Star, TextAnchor.MiddleCenter, true);
        }

        void Top(RectTransform box, string name, string when)
        {
            Style.Name(box, 30, 18, 300, name, 42);
            Style.Words(box, 330, 20, 300, 40, when, 24, MenuTone.Soft, TextAnchor.MiddleRight);
        }

        void Rows(RectTransform box, Goal[] goals, int[] have, int coins, float step)
        {
            for (int i = 0; i < goals.Length; i++)
            {
                float y = 76 + i * step; bool done = have[i] >= goals[i].Need;
                Style.Words(box, 30, y, 440, 38, goals[i].Text, 27, done ? MenuTone.Soft : MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(box, 470, y, 160, 38, done ? "Done" : coins + " Coins", 26, done ? MenuTone.Good : MenuTone.Star, TextAnchor.MiddleRight, true);
                Style.Bar(box, 30, y + 48, 460, 10, have[i] / (float)goals[i].Need);
                Style.Words(box, 500, y + 36, 130, 34, $"{have[i]:n0} of {goals[i].Need:n0}", 22, MenuTone.Soft, TextAnchor.MiddleRight);
            }
        }
    }

    /// <summary>One player's mastery: the five tiers, what each brings and what earns points at his position.</summary>
    sealed class MasteryPage : TeamPage
    {
        public override string Name => "Mastery";
        public override int Depth => 3;
        public MasteryPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowDetails();

        protected override void Build()
        {
            Behind();
            var p = Screen.Chosen; int points = p.Owned.Mastery, tier = MasteryRules.TierOf(points); bool all = tier == MasteryRules.Names.Length;
            Head(p.Template.Last + "'s mastery", tier == 0 ? $"{points:n0} points" : $"{MasteryRules.Names[tier - 1]}, {points:n0} points");
            Card(p, 0, 124, 376, 548, true);

            var box = Piece(Style.Panel(Stage, 400, 124, 940, 400));
            for (int i = 1; i <= MasteryRules.Names.Length; i++)
            {
                float y = 14 + (i - 1) * 75; int need = MasteryRules.PointsFor(i), from = i == 1 ? 0 : MasteryRules.PointsFor(i - 1); bool got = i <= tier, now = i == tier + 1;
                if (i > 1) Style.Line(box, 30, y, 880);
                Style.Name(box, 32, y + 15, 210, MasteryRules.Names[i - 1], 42);
                Style.Words(box, 250, y + 8, 400, 34, $"{need:n0} points", 25, now ? MenuTone.Plain : MenuTone.Soft, TextAnchor.MiddleLeft, now);
                Style.Bar(box, 250, y + 50, 400, 8, (points - from) / (float)(need - from));
                Style.Words(box, 670, y, 240, 75, got ? "Had: " + MasteryRules.RewardText(i) : MasteryRules.RewardText(i), 27, got ? MenuTone.Good : MenuTone.Star, TextAnchor.MiddleRight, true);
            }
            Piece(Style.Words(Stage, 402, 540, 938, 36, all ? "He has mastered his position." : $"{MasteryRules.PointsFor(tier + 1) - points:n0} points to {MasteryRules.Names[tier]}. A good online match brings about 100.", 28, MenuTone.Plain, TextAnchor.MiddleLeft, true));
            Piece(Style.Words(Stage, 402, 580, 938, 84, $"{(p.Spot >= 0 ? "He earns points for what he does as a starter." : "Only starters earn points.")} {MasteryRules.Earns(p.Job)}", 26, MenuTone.Soft, TextAnchor.UpperLeft));
        }
    }
}
