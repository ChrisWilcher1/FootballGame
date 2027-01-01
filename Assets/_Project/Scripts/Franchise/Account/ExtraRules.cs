using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>
    /// What a finished match brings on top of its Coins and XP: milestones, goals and mastery. Goals and mastery need both
    /// phones to have sent the same two stat sheets.
    /// </summary>
    public sealed partial class AccountRules
    {
        /// <summary>This player's sheet when both phones agree on both sheets, or null.</summary>
        static int[][] AgreedSheet(MatchSide me, MatchSide them) =>
            them != null && me.Over && them.Over && !string.IsNullOrEmpty(me.Sheet) && me.Sheet == them.TheirSheet && me.TheirSheet == them.Sheet ? StatSheet.Read(me.Sheet) : null;

        /// <returns>XP for each starter.</returns>
        int PayExtras(FranchiseState t, MatchSide mine, int[][] sheet, MatchPay pay, long utc)
        {
            var said = new List<Extra>(); int xp = 0;
            void Say(string what, string brings) => said.Add(new Extra { What = what, Brings = brings });
            while (Milestones.Next(t.Milestones) is (int Matches, int Xp) m && t.Matches >= m.Matches) { t.Milestones++; xp += m.Xp; Say($"{m.Matches} online matches", $"{m.Xp} XP each"); }
            if (sheet != null)
            {
                int day = GoalRules.DayOf(utc);
                var g = t.Goals = GoalRules.At(t.Goals, day);
                if (Count(GoalRules.ForDay(day), g.Today, GoalRules.DayCoins)) { g.Days++; Say("Every goal today", g.Days % PackRules.DaysForAPack == 0 ? "A Recruit Pack" : "Half a pack"); }
                if (UpgradeRules.TeamLevel(t) >= GoalRules.WeeklyAtLevel && Count(GoalRules.ForWeek(g.Week), g.ThisWeek, GoalRules.WeekCoins))
                {
                    g.Weeks++; pay.Fragments += GoalRules.WeekFragments; Say("Every goal this week", $"Scout Pick, {GoalRules.WeekFragments} Fragments");
                }
                pay.Mastery = new int[Lineup.Starters];
                for (int i = 0; i < mine.Starters.Length && i < Lineup.Starters; i++)
                {
                    var p = Array.Find(t.Players, q => q.OwnedId == mine.Starters[i]);
                    if (p == null) continue;
                    int was = MasteryRules.TierOf(p.Mastery);
                    p.Mastery += pay.Mastery[i] = MasteryRules.PointsOf(Lineup.PositionAt(i), sheet[i]);
                    for (int tier = was + 1; tier <= MasteryRules.TierOf(p.Mastery); tier++)
                    {
                        var r = MasteryRules.Reward(tier);
                        pay.ExtraCoins += r.Coins; pay.Fragments += r.Fragments; p.Extra += r.SkillPoints;
                        Say($"{_catalog.Find(p.TemplateId)?.Name}, {MasteryRules.Names[tier - 1]} mastery", MasteryRules.RewardText(tier));
                    }
                }
            }
            t.Coins += pay.ExtraCoins; t.Fragments += pay.Fragments;
            pay.ExtraXp = xp;
            pay.Extras = said.ToArray();
            return xp;

            // true when this match reached the last of them
            bool Count(Goal[] goals, int[] have, int coins)
            {
                bool all = true, reached = false;
                for (int i = 0; i < goals.Length; i++)
                {
                    int was = have[i];
                    have[i] = Math.Min(goals[i].Need, was + goals[i].Of(sheet, mine.Us, pay.Result));
                    if (have[i] < goals[i].Need) all = false;
                    else if (was < goals[i].Need) { reached = true; pay.ExtraCoins += coins; Say(goals[i].Text, coins + " Coins"); }
                }
                return all && reached;
            }
        }
    }
}
