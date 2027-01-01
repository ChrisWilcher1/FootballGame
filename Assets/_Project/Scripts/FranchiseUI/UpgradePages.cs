using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.Game.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.FranchiseUI
{
    /// <summary>Raising one player: his ratings with their ceilings, and what the chosen upgrade would do and cost.</summary>
    sealed class UpgradePage : TeamPage
    {
        public override string Name => "Upgrade";
        public override int Depth => 3;
        public UpgradePage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            var p = Screen.Chosen; var t = p.Template;
            var want = Screen.Wanted; var see = Team.Preview(want); var then = Team.After(see, p.Id);
            Head("Upgrade " + t.Last, Screen.FreeOne ? "Your first upgrade is free. Pick the rating you want to raise." : $"{Count(p.Points, "Skill Point")} on {t.Last}, and your team has {Team.Coins:n0} Coins");
            var up = Screen.Raised;
            var burst = up != null ? Style.Burst(Stage, 150, 342, 900, MetalOf(p)) : null;
            var card = Card(p, 0, 124, 300, 437, true);
            if (up != null)
            {
                Rise = new MenuRise(); Rise.Card(card, burst);
                if (p.Overall != up.OverallWas) Rise.Count(Array.Find(card.GetComponentsInChildren<Text>(), w => w.name == "Overall"), up.OverallWas, p.Overall);
            }
            Level(p);

            // every rating that can go up, with how far
            var list = Team.Raisable(p);
            var box = Piece(Style.Panel(Stage, 320, 124, 500, 548));
            float step = Mathf.Min(60f, 524f / list.Count); Text plus = null;
            for (int i = 0; i < list.Count; i++)
            {
                string r = list[i]; int v = p.Ratings[r], top = UpgradeRules.Ceiling(t, r); bool on = r == want.Rating;
                var b = Style.Button(box, 12, 12 + i * step, 476, step - 5, "", on ? MenuTone.Chosen : MenuTone.Plain, () => Screen.PickRating(r)); b.name = "Btn " + RatingName(r).ToUpperInvariant();
                var row = (RectTransform)b.transform;
                var ink = b.GetComponentInChildren<Text>().color;   // the chosen one is a light button with dark words
                var name = Style.Words(row, 18, 0, 240, step - 5, RatingName(r), 25, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                var upTo = Style.Words(row, 262, 0, 120, step - 5, v >= top ? "Full" : "up to " + top, 21, UpgradeRules.IsSpecialty(t, r) ? MenuTone.Star : MenuTone.Soft, TextAnchor.MiddleRight);
                var value = Style.Name(row, 392, (step - 5 - 30) * 0.5f - 2, 66, v.ToString(), 32, TextAnchor.MiddleRight);
                if (on) name.color = upTo.color = value.color = ink;
                if (up == null || r != up.Rating) continue;
                Rise.Flash(Style.Glow(row, 476, step - 5)); Rise.Count(value, up.From, v);
                plus = Style.Name(box, 392, 12 + i * step - 4, 92, "+" + (v - up.From), 52, TextAnchor.MiddleRight, MenuTone.Good);
            }

            if (plus != null) { plus.transform.SetAsLastSibling(); Rise.Float(plus); }

            var side = Piece(Style.Panel(Stage, 840, 124, 500, 548));
            int from = p.Ratings[want.Rating], ceiling = UpgradeRules.Ceiling(t, want.Rating), to = from;
            for (int i = 0; i < want.Times; i++) to = Mathf.Min(ceiling, to + UpgradeRules.Step);
            Style.Name(side, 30, 18, 440, RatingName(want.Rating), 44);
            Style.Words(side, 31, 62, 440, 30, UpgradeRules.IsSpecialty(t, want.Rating) ? $"His specialty. It can reach {ceiling}." : $"It can reach {ceiling}.", 24, UpgradeRules.IsSpecialty(t, want.Rating) ? MenuTone.Star : MenuTone.Soft);
            bool full = from >= ceiling;
            if (!full)
            {
                Change(side, 104, RatingName(want.Rating), from.ToString(), to.ToString(), to > from);
                Change(side, 158, "Overall", p.Overall.ToString(), (see.Allowed ? then.Overall : p.Overall).ToString(), see.Allowed && then.Overall > p.Overall);
                // one upgrade can be worth less than a tenth: then two decimals show that it does something
                string f = see.PowerAfter > see.PowerBefore && see.PowerAfter.ToString("0.0") == see.PowerBefore.ToString("0.0") ? "0.00" : "0.0";
                Change(side, 212, "Team OVR", see.PowerBefore.ToString(f), see.PowerAfter.ToString(f), see.PowerAfter.ToString(f) != see.PowerBefore.ToString(f));
            }
            if (!Screen.FreeOne && see.Allowed && !Screen.Buying)
            {
                Style.Words(side, 30, 270, 220, 60, want.Times == 1 ? "One upgrade" : want.Times + " upgrades", 27, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                if (want.Times > 1) Style.Button(side, 300, 270, 80, 60, "-", MenuTone.Plain, () => Screen.ChangeTimes(-1)).name = "Btn FEWER";
                if (Team.Preview(More(want)).Allowed) Style.Button(side, 390, 270, 80, 60, "+", MenuTone.Plain, () => Screen.ChangeTimes(1)).name = "Btn MORE";
            }
            // while UPGRADE can be tapped its price is always there; what just happened goes under it
            if (see.Allowed) Style.Words(side, 30, 336, 440, 36, Screen.FreeOne ? "Free" : $"{see.Coins:n0} Coins and {Count(see.Points, "Skill Point")}", 27, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            string said = Screen.Note ?? (see.Allowed ? "Upgrades are permanent." : p.Points == 0 && !Screen.FreeOne ? Screen.PointForFragments(p) ? $"{p.Template.Last} needs a Skill Point. {PackRules.PointFragments} Fragments buy one, at most {PackRules.MostBoughtPoints} times. You have {Team.Fragments:n0}." : NoPoints(p) : see.Problem);
            Style.Words(side, 30, see.Allowed ? 372 : 350, 440, see.Allowed ? 62 : 84, said, 24, Screen.Note != null ? Screen.NoteTone : MenuTone.Soft);
            if (Screen.Buying) Style.Words(side, 30, 446, 440, 84, "Upgrading", 34, MenuTone.Soft, TextAnchor.MiddleCenter, true);
            else if (see.Allowed) Style.Button(side, 30, 446, 440, 84, "UPGRADE", MenuTone.Main, Screen.BuyUpgrade, 44);
            else if (Screen.PointForFragments(p)) Style.Button(side, 30, 446, 440, 84, "BUY A SKILL POINT", MenuTone.Plain, Screen.BuyPoint, 36);
            else Style.Button(side, 30, 446, 440, 84, p.Points == 0 ? "PLAY ONLINE" : "SUGGESTED UPGRADES", MenuTone.Plain, p.Points == 0 ? Screen.ShowPlay : (Action)Screen.ShowSuggested, 34);
        }

        static Purchase More(Purchase p) => new Purchase { OwnedId = p.OwnedId, Rating = p.Rating, From = p.From, Times = p.Times + 1 };
        static string NoPoints(PlayerInfo p) => $"{p.Template.Last} needs a Skill Point. Each new level brings one, and online matches bring the XP.";

        /// <summary>His level and the way to the next one, under his card.</summary>
        void Level(PlayerInfo p)
        {
            int next = UpgradeRules.XpForNext(p.Owned.Level);
            var box = Piece(Style.Panel(Stage, 0, 577, 300, 95));
            Style.Words(box, 20, 10, 260, 34, $"Level {p.Owned.Level}", 27, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Words(box, 20, 10, 260, 34, $"{p.Owned.Xp:n0} of {next:n0} XP", 22, MenuTone.Soft, TextAnchor.MiddleRight);
            Style.Bar(box, 20, 58, 260, 12, p.Owned.Xp / (float)next);
        }

        void Change(RectTransform box, float y, string what, string from, string to, bool up)
        {
            Style.Line(box, 30, y - 4, 440);
            Style.Words(box, 30, y, 220, 52, what, 26, MenuTone.Soft);
            Style.Name(box, 236, y + 8, 84, from, 36, TextAnchor.MiddleRight);
            Style.Words(box, 322, y, 50, 52, "to", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
            Style.Name(box, 374, y + 8, 96, to, 40, TextAnchor.MiddleRight, up ? MenuTone.Good : MenuTone.Plain);
        }
    }

    /// <summary>The best way to spend the Coins and Skill Points there are. One tap does them all, after this page shows them.</summary>
    sealed class SuggestedPage : TeamPage
    {
        const int Rows = 12;
        public override string Name => "Suggested";
        public override int Depth => 4;
        public SuggestedPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowPlay();

        protected override void Build()
        {
            Behind();
            bool done = Screen.Bought != null;   // after UPGRADE ALL the list stays, as what was done
            var list = done ? Screen.Bought : Screen.Suggested;
            string left = $"{Count(Screen.Points, "Skill Point")} and {Team.Coins:n0} Coins";
            Head(done ? "Upgrades done" : "Suggested upgrades", done ? left + " left" : left + " to spend. What helps the team most for its Coins comes first.");
            var box = Piece(Style.Panel(Stage, 0, 124, 860, 548));
            if (list.Count == 0)
                Style.Words(box, 40, 170, 780, 130, Screen.Points == 0 ? "Nobody has a Skill Point left. Players earn one with every level, and online matches bring the XP." : "There's nothing to buy with the Coins you have.\nEvery online win brings 100 Coins.", 30, MenuTone.Soft, TextAnchor.MiddleCenter);
            int shown = Mathf.Min(list.Count, list.Count > Rows ? Rows - 1 : Rows);
            for (int i = 0; i < shown; i++)
            {
                var s = list[i];
                var row = Style.Band(box, 14, 12 + i * 44, 832, 41, i % 2 == 0 ? 0.055f : 0f);
                Style.Words(row, 16, 0, 64, 41, s.Player.Job.ToString(), 23, MenuTone.Soft);
                Style.Words(row, 84, 0, 276, 41, s.Player.Template.Name, 26, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(row, 364, 0, 214, 41, RatingName(s.Buy.Rating), 24, MenuTone.Plain);
                Style.Words(row, 578, 0, 120, 41, $"{s.Buy.From} to {s.To}", 24, MenuTone.Good, TextAnchor.MiddleRight, true);
                Style.Words(row, 704, 0, 116, 41, $"{s.Coins:n0} Coins", 22, MenuTone.Soft, TextAnchor.MiddleRight);
            }
            if (shown < list.Count) Style.Words(box, 30, 12 + shown * 44, 800, 41, $"and {list.Count - shown} more", 24, MenuTone.Soft);

            var side = Piece(Style.Panel(Stage, 880, 124, 460, 548));
            if (done)
            {
                Style.Words(side, 30, 20, 400, 34, "Team OVR", 26, MenuTone.Soft);
                var power = Style.Name(side, 30, 54, 400, $"{Screen.PowerWas:0.0} to {Team.Power:0.0}", 60, TextAnchor.MiddleLeft, MenuTone.Good);
                Rise = new MenuRise(); Rise.Count(power, Screen.PowerWas, Team.Power, Screen.PowerWas.ToString("0.0") + " TO {0:0.0}");
                int n = 0; foreach (var s in list) n += s.Buy.Times;
                Style.Words(side, 30, 140, 400, 90, Count(n, "upgrade") + (n == 1 ? " is" : " are") + " on your players now.", 28);
                if (Screen.Suggested.Count > 0) Style.Button(side, 30, 332, 400, 92, "MORE UPGRADES", MenuTone.Plain, Screen.ShowSuggested, 36);
                Style.Button(side, 30, 436, 400, 92, "PLAY ONLINE", MenuTone.Main, Screen.ShowPlay, 44);
            }
            else if (list.Count > 0)
            {
                var see = Team.Preview(list.ConvertAll(s => s.Buy).ToArray());
                Style.Words(side, 30, 20, 400, 34, "Team OVR", 26, MenuTone.Soft);
                Style.Name(side, 30, 54, 400, $"{see.PowerBefore:0.0} to {see.PowerAfter:0.0}", 60);
                Style.Words(side, 30, 140, 400, 34, "Together", 26, MenuTone.Soft);
                Style.Name(side, 30, 174, 400, $"{see.Coins:n0} Coins", 50);
                Style.Words(side, 31, 226, 400, 36, Count(see.Points, "Skill Point"), 28);
                Style.Words(side, 30, 280, 400, 110, "Upgrades are permanent. To choose for yourself, pick a player and tap UPGRADE.", 24, MenuTone.Soft);
                if (Screen.Buying) Style.Words(side, 30, 436, 400, 92, "Upgrading", 34, MenuTone.Soft, TextAnchor.MiddleCenter, true);
                else Style.Button(side, 30, 436, 400, 92, "UPGRADE ALL", MenuTone.Main, Screen.BuySuggested, 44);
            }
            else Style.Button(side, 30, 436, 400, 92, "PLAY ONLINE", MenuTone.Main, Screen.ShowPlay, 44);
            if (Screen.Note != null) Style.Words(side, 30, list.Count > 0 ? 376 : 180, 400, list.Count > 0 ? 58 : 120, Screen.Note, 24, Screen.NoteTone);
        }
    }
}
