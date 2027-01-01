using System;
using System.Collections.Generic;
using System.Linq;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.FranchiseUI
{
    /// <summary>The ways to play with your team: online for Coins and XP, the season, or a friendly.</summary>
    sealed class PlayPage : TeamPage
    {
        public override string Name => "Play";
        public override int Depth => 2;
        public PlayPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            Head("Play a match", $"{Team.Coins:n0} Coins, Team Level {Team.TeamLevel}, {Count(Screen.Points, "Skill Point")} to spend");
            var me = Screen.MyStyle;
            var p = Piece(Style.Panel(Stage, 0, 124, 780, 548), PieceKind.Card); p.name = "Online";
            Style.Paint(p, LogoPainter.C(me.Primary), LogoPainter.C(me.Secondary));
            Style.Words(p, 36, 26, 460, 36, "Online", 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Name(p, 35, 66, 480, "Your team against", 54); Style.Name(p, 35, 120, 480, "another owner's", 54);
            Style.Image(p, 520, 30, 230, 230, LogoPainter.Sprite(me, 256));
            Pay(p, 206, "A win", $"{AccountRules.WinCoins} Coins and {AccountRules.WinXp} XP");
            Pay(p, 250, "A loss or a tie", $"{AccountRules.LossXp} XP");
            Style.Words(p, 36, 304, 700, 66, $"The XP goes to each of your 14 starters. The first {AccountRules.PaidWinsADay} wins a day pay Coins. Leaving early counts as a loss and brings nothing.", 24);
            if (Screen.OnlineOpen) Style.Button(p, 32, 404, 440, 108, "FIND A MATCH", MenuTone.Main, Screen.FindMatch, 50);
            string said = Screen.Note ?? (!Screen.OnlineOpen ? "Online matches aren't available in this version." : Team.Matches == 0 ? "Your first online match" : $"{Team.Wins} {(Team.Wins == 1 ? "win" : "wins")} in {Count(Team.Matches, "match", "matches")}");
            Style.Words(p, Screen.OnlineOpen ? 494 : 36, 404, Screen.OnlineOpen ? 256 : 700, 108, said, 25, MenuTone.Plain, TextAnchor.MiddleLeft, Screen.Note != null);

            Way(0, "Season", "Seven games, then playoffs", "NEXT GAME", () => Screen.ShowSeason());
            Way(1, "Friendly", "Any club, just for fun", "PICK A CLUB", Screen.ShowOpponents);
            Way(2, "Upgrades", Screen.FreeOne ? "Your first one is free" : Screen.Points > 0 ? $"{Count(Screen.Points, "Skill Point")} to spend" : "Levels bring Skill Points", "UPGRADE", Screen.FreeOne ? Screen.ShowFreeUpgrade : (Action)Screen.ShowSuggested);
            var g = Team.GoalsOn(GoalRules.DayOf(Screen.Now)); var today = GoalRules.ForDay(g.Day); int done = 0;
            for (int i = 0; i < today.Length; i++) if (g.Today[i] >= today[i].Need) done++;
            Way(3, "Goals", $"{done} of {today.Length} done today", "SEE GOALS", Screen.ShowGoals);
            Way(4, "New players", !Team.PacksOpen ? $"Open at Team Level {PackRules.OpensAtLevel}" : Screen.PacksWaiting > 0 ? Count(Screen.PacksWaiting, "pack") + " to open" : $"{Team.BookCount()} of {Team.Everybody.Count} found", "SEE PLAYERS", Screen.ShowRecruit);
        }

        void Pay(RectTransform p, float y, string what, string brings)
        {
            Style.Words(p, 36, y, 210, 40, what, 27);
            Style.Words(p, 250, y, 300, 40, brings, 29, MenuTone.Star, TextAnchor.MiddleLeft, true);
        }

        RectTransform Way(int i, string title, string line, string label, Action click)
        {
            var box = Piece(Style.Panel(Stage, 800, 124 + i * 111, 540, 104));
            Style.Name(box, 28, 16, 280, title, 38);
            Style.Words(box, 28, 56, 285, 34, line, 24, MenuTone.Soft);
            Style.Button(box, 318, 14, 198, 76, label, MenuTone.Chosen, click, 30);
            return box;
        }
    }

    /// <summary>Looking for another owner.</summary>
    sealed class LookingPage : TeamPage
    {
        public override string Name => "Looking";
        public override int Depth => 3;
        Text _said;
        public LookingPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowPlay();

        protected override void Build()
        {
            Behind();
            Head("Find a match", "Looking for another owner");
            var me = Screen.MyStyle;
            var box = Piece(Style.Panel(Stage, 170, 180, 1000, 260), PieceKind.Card);
            Style.Paint(box, LogoPainter.C(me.Primary), LogoPainter.C(me.Secondary));
            Style.Image(box, 40, 20, 220, 220, LogoPainter.Sprite(me, 256));
            Style.Name(box, 299, 74, 660, Team.Identity.FullName, 66);
            Style.Words(box, 300, 152, 660, 38, $"Team OVR {Team.Power:0.0}", 30, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            _said = Piece(Style.Words(Stage, 0, 470, Width, 50, Screen.LookingLine, 30, MenuTone.Plain, TextAnchor.MiddleCenter, true));
        }

        public void Say(string line) { if (_said != null && _said.text != line) _said.text = line; }
    }

    /// <summary>The moment before kickoff: the two teams.</summary>
    sealed class VersusPage : TeamPage
    {
        readonly RosterSnapshot[] _teams; readonly int _mine;
        public override string Name => "Versus";
        public override int Depth => 4;
        public VersusPage(MyTeamScreen screen, RosterSnapshot home, RosterSnapshot away, int mine) : base(screen) { _teams = new[] { home, away }; _mine = mine; }
        protected override void GoBack() { }

        public struct Star { public PlayerTemplate Template; public string Job; public int Overall; }
        /// <summary>A team's three best starters as they take the field. Somebody this version of the game doesn't know is left out.</summary>
        public static List<Star> Stars(TeamService known, RosterSnapshot team)
        {
            var built = SnapshotToTeam.Build(team); var all = new List<Star>();
            for (int i = 0; i < Lineup.Starters; i++)
            {
                var t = known.Everybody.FirstOrDefault(x => x.Name == team.Starters[i].Name);
                if (t != null) all.Add(new Star { Template = t, Job = Lineup.NameOf(i), Overall = (i < Lineup.PerSide ? built.Offense[i] : built.Defense[i - Lineup.PerSide]).Overall });
            }
            return all.OrderByDescending(x => x.Overall).ThenByDescending(x => x.Template.Tier).Take(3).ToList();
        }

        protected override void Build()
        {
            Behind();
            Piece(Style.Title(Stage, 0, 20, Width, "MATCH FOUND", 58, TextAnchor.MiddleCenter));
            Piece(Style.Words(Stage, 0, 76, Width, 32, _mine == 0 ? "At your ground" : "At their ground", 26, MenuTone.Soft, TextAnchor.MiddleCenter));
            for (int i = 0; i < 2; i++)
            {
                var t = _teams[i == 0 ? _mine : 1 - _mine]; var s = SnapshotToTeam.StyleOf(t.Identity);   // you on the left
                float left = i * 730;
                var box = Piece(Style.Panel(Stage, left, 124, 610, 476), PieceKind.Card);
                Style.Paint(box, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
                Style.Image(box, 24, 18, 124, 124, LogoPainter.Sprite(s, 256));
                Style.Name(box, 164, 32, 424, t.Identity.FullName, 48);
                Style.Words(box, 165, 88, 424, 40, $"{(i == 0 ? "You" : "Your opponent")}, Team OVR {t.Power:0.0}", 29, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                var stars = Stars(Team, t);
                for (int k = 0; k < stars.Count; k++)
                {
                    var p = stars[k].Template;
                    Piece(Style.Card(Stage, left + 20 + k * 195, 282, 180, 300, new CardFace { First = p.First, Last = p.Last, Position = stars[k].Job, Overall = stars[k].Overall, Metal = MetalOf(p.Tier), Portrait = Screen.PortraitOf(p, i == 1) }, false, null), PieceKind.Card);
                }
            }
            Piece(Style.Title(Stage, 570, 320, 200, "VS", 84, TextAnchor.MiddleCenter));
        }
    }

    /// <summary>After an online match: the result, and the Coins and XP once the server has both phones' reports.</summary>
    sealed class RewardsPage : TeamPage
    {
        public override string Name => "Rewards";
        public override int Depth => 2;
        public RewardsPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            var all = Screen.JustPlayed; var last = all[all.Count - 1];
            int coins = all.Sum(p => p.Pay == null ? 0 : p.Pay.Coins + p.Pay.ExtraCoins), xp = all.Sum(p => p.Pay == null ? 0 : p.Pay.Xp + p.Pay.ExtraXp);
            bool waiting = all.Exists(p => p.Pay == null);
            Head(last.Note.Result > 0 ? "You won" : last.Note.Result < 0 ? "You lost" : last.Note.How == MatchEnd.Played ? "It's a tie" : "The match didn't finish", "Against the " + last.Them.FullName);

            var left = Piece(Style.Panel(Stage, 0, 124, 660, 430), PieceKind.Card);
            var s = Screen.MyStyle; Style.Paint(left, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
            Style.Image(left, 40, 28, 170, 170, LogoPainter.Sprite(s, 256)); Style.Image(left, 450, 28, 170, 170, LogoPainter.Sprite(SnapshotToTeam.StyleOf(last.Them), 256));
            Style.Name(left, 210, 76, 240, $"{last.Note.Us}-{last.Note.Them}", 84, TextAnchor.MiddleCenter);
            Style.Words(left, 30, 222, 290, 34, all.Count > 1 ? $"Coins from {all.Count} matches" : "Coins", 25, MenuTone.Plain, TextAnchor.MiddleCenter);
            Style.Name(left, 30, 258, 290, waiting && coins == 0 ? "Soon" : "+" + coins, 66, TextAnchor.MiddleCenter);
            Style.Words(left, 340, 222, 290, 34, "XP for each starter", 25, MenuTone.Plain, TextAnchor.MiddleCenter);
            Style.Name(left, 340, 258, 290, waiting && xp == 0 ? "Soon" : "+" + xp, 66, TextAnchor.MiddleCenter);
            string why = waiting ? "Waiting for the other phone's report. Your Coins and XP come by themselves, also when you leave this page." : last.Pay.Why;
            Style.Words(left, 30, 340, 600, 74, string.IsNullOrEmpty(why) ? $"You have {Team.Coins:n0} Coins." : why, 25, MenuTone.Plain, TextAnchor.MiddleCenter);

            var right = Piece(Style.Panel(Stage, 680, 124, 660, 430));
            int before = all.Min(p => p.Pay?.TeamLevelBefore ?? int.MaxValue);
            Style.Words(right, 30, 18, 300, 40, $"Team Level {Team.TeamLevel}", 30, before < Team.TeamLevel ? MenuTone.Star : MenuTone.Plain, TextAnchor.MiddleLeft, true);
            if (before < Team.TeamLevel) Style.Words(right, 330, 18, 300, 40, "New level", 26, MenuTone.Star, TextAnchor.MiddleRight);
            Style.Bar(right, 30, 64, 600, 12, Team.TeamXp % UpgradeRules.XpPerTeamLevel / (float)UpgradeRules.XpPerTeamLevel);
            var ups = all.Where(p => p.Pay != null).SelectMany(p => p.Pay.LevelUps).Distinct().Select(Team.Find).Where(p => p != null).ToList();
            var extras = all.Where(p => p.Pay?.Extras != null).SelectMany(p => p.Pay.Extras).ToList();
            if (extras.Count > 0) { Reached(right, extras, ups.Count); Buttons(); return; }
            Style.Words(right, 30, 92, 600, 36, ups.Count == 0 ? waiting ? "" : "Nobody reached a new level this time. Your starters' progress:" : "New levels, and a Skill Point for each:", 25, MenuTone.Soft);
            var rows = ups.Count > 0 ? ups : Team.Players().Where(p => p.Spot >= 0).OrderByDescending(p => p.Owned.Xp / (float)UpgradeRules.XpForNext(p.Owned.Level)).Take(5).ToList();
            bool two = rows.Count > 7;   // all 14 can reach a level together
            for (int i = 0; i < rows.Count; i++)
            {
                var p = rows[i]; int next = UpgradeRules.XpForNext(p.Owned.Level);
                float x = two && i >= 7 ? 340 : 30, y = 134 + i % 7 * 41, w = two ? 290 : 600;
                Style.Words(right, x, y, w, 38, p.Template.Name, 25, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(right, x, y, w, 38, ups.Count > 0 ? "Level " + p.Owned.Level : $"Level {p.Owned.Level}, {p.Owned.Xp:n0} of {next:n0} XP", 23, ups.Count > 0 ? MenuTone.Star : MenuTone.Soft, TextAnchor.MiddleRight);
            }

            Buttons();
        }

        /// <summary>Goals, milestones and mastery, with the new levels in one line under them.</summary>
        void Reached(RectTransform box, System.Collections.Generic.List<Extra> extras, int ups)
        {
            Style.Words(box, 30, 92, 600, 36, "Reached in this match:", 25, MenuTone.Soft);
            int room = ups > 0 ? 6 : 7, show = extras.Count <= room ? extras.Count : room - 1;
            for (int i = 0; i < show; i++) Row(i, extras[i].What, extras[i].Brings);
            if (show < extras.Count) Row(show, $"And {extras.Count - show} more", "");
            if (ups > 0) Row(Math.Min(extras.Count, room), Count(ups, "player") + " reached a new level", "A Skill Point each");
            void Row(int i, string what, string brings)
            {
                Style.Words(box, 30, 134 + i * 41, 410, 38, what, 25, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(box, 440, 134 + i * 41, 190, 38, brings, 24, MenuTone.Star, TextAnchor.MiddleRight, true);
            }
        }

        void Buttons()
        {
            Piece(Style.Button(Stage, 0, 576, 420, 96, "PLAY AGAIN", MenuTone.Main, Screen.ShowPlay, 42));
            Piece(Style.Button(Stage, 440, 576, 440, 96, "UPGRADE PLAYERS", MenuTone.Plain, Screen.ShowSuggested, 38));
            Piece(Style.Button(Stage, 900, 576, 440, 96, "MY TEAM", MenuTone.Plain, () => Screen.ShowCards(false, false), 38));
        }
    }
}
