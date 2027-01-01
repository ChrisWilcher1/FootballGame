using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>The words the season's pages share.</summary>
    abstract class SeasonPages : TeamPage
    {
        protected SeasonState Season => Team.Season;
        protected SeasonPages(MyTeamScreen screen) : base(screen) { }

        protected string FullName(int team) { var s = Screen.StyleOf(team); return (s.City + " " + s.Name).Trim(); }
        protected static string Record(Standing s) => s.Tied > 0 ? $"{s.Won}-{s.Lost}-{s.Tied}" : $"{s.Won}-{s.Lost}";
        protected static string Nth(int n) => n == 1 ? "1st" : n == 2 ? "2nd" : n == 3 ? "3rd" : n + "th";
        /// <summary>The owner's score first.</summary>
        protected static string Score(SeasonGame g) => g.Home == 0 ? $"{g.HomeScore}-{g.AwayScore}" : $"{g.AwayScore}-{g.HomeScore}";

        /// <summary>1 the owner won or went on, -1 lost, 0 tied.</summary>
        protected static int Outcome(SeasonGame g)
        {
            int d = g.Home == 0 ? g.HomeScore - g.AwayScore : g.AwayScore - g.HomeScore;
            return d == 0 && g.Round > SeasonRules.Rounds ? SeasonRules.Through(g) == 0 ? 1 : -1 : Math.Sign(d);
        }
    }

    /// <summary>The season: the next game, the table, and the ways to get ready.</summary>
    sealed class SeasonPage : SeasonPages
    {
        public override string Name => "Season";
        public override int Depth => 3;
        public SeasonPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowPlay();

        protected override void Build()
        {
            Behind();
            var table = SeasonRules.Table(Season);
            int place = table.FindIndex(s => s.Team == 0);
            Head(Season.Number == 1 ? "First season" : "Season " + Season.Number, Screen.Note ?? Line(table[place], place));

            var next = SeasonRules.Next(Season);
            if (next != null) NextGame(next, table); else Over(place);
            Table(table);

            Piece(Style.Button(Stage, 0, 588, 192, 84, "SCHEDULE", MenuTone.Plain, Screen.ShowSchedule, 30));
            Piece(Style.Button(Stage, 204, 588, 192, 84, "FRIENDLY", MenuTone.Plain, Screen.ShowOpponents, 30));
            Piece(Style.Button(Stage, 408, 588, 126, 84, "STYLES", MenuTone.Plain, () => Screen.ShowStyles(false), 30));
            Piece(Style.Button(Stage, 546, 588, 214, 84, "NAME AND COLORS", MenuTone.Plain, Screen.ShowIdentity, 28));
        }

        string Line(Standing me, int place) => me.Played == 0 ? "Seven games, then the best four play for the title"
            : me.Played < SeasonRules.Rounds ? $"{Record(me)}, {Nth(place + 1)} of {SeasonRules.Teams}. The top four make the playoffs." : $"{Record(me)}, {Nth(place + 1)} of {SeasonRules.Teams} after seven games";

        void NextGame(SeasonGame g, List<Standing> table)
        {
            bool home = g.Home == 0; int them = home ? g.Away : g.Home;
            var club = Screen.ClubOf(them); var s = club.Style;
            var p = Piece(Style.Panel(Stage, 0, 124, 760, 448), PieceKind.Card); p.name = "Next " + s.Name;
            Style.Paint(p, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
            Style.Words(p, 34, 24, 420, 36, $"{SeasonRules.RoundName(g.Round)}, {(home ? "at home" : "away")}", 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Words(p, 34, 78, 420, 36, s.City, 30, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Name(p, 34, 116, 440, s.Name, 84);
            Style.Words(p, 34, 196, 460, 34, club.About, 26);
            Style.Words(p, 34, 230, 460, 34, $"Team OVR {club.Power:0.0}, yours {Team.Power:0.0}. Record {Record(table.Find(x => x.Team == them))}.", 26);
            Style.Words(p, 34, 264, 460, 34, (home ? TeamGames.Ground(Team.Identity) : club.Ground).Name, 26);
            Style.Image(p, 500, 44, 230, 230, LogoPainter.Sprite(s, 256));
            string level = GameSetup.Difficulty == Difficulty.AllPro ? "All-Pro" : GameSetup.Difficulty.ToString();
            bool resume = TeamGames.CanResume(Team);
            Style.Button(p, 30, 318, 400, 102, resume ? "RESUME GAME" : "PLAY GAME", MenuTone.Main, Screen.PlaySeasonGame, 52);
            Style.Words(p, 450, 318, 284, 102, resume ? "Picks up where you left it" : $"{level} level, {GameSetup.HalfSec / 60} minute halves. Change both under PLAY on the main menu.", 23);
        }

        void Over(int place)
        {
            int champion = SeasonRules.Champion(Season);
            var s = Screen.StyleOf(champion);
            var p = Piece(Style.Panel(Stage, 0, 124, 760, 448), PieceKind.Card);
            Style.Paint(p, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
            Style.Words(p, 34, 24, 440, 36, "Season over", 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Name(p, 34, 84, 450, "Champions", 80);
            Style.Words(p, 34, 172, 450, 44, FullName(champion), 36, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Words(p, 34, 224, 450, 70, champion == 0 ? "You won it all." : place < SeasonRules.PlayoffTeams ? $"You finished {Nth(place + 1)} and made the playoffs." : $"You finished {Nth(place + 1)}. The top four made the playoffs.", 27);
            Style.Image(p, 500, 44, 230, 230, LogoPainter.Sprite(s, 256));
            Style.Button(p, 30, 318, 400, 102, "PLAY ANOTHER SEASON", MenuTone.Main, Screen.NextSeason, 40);
            Style.Words(p, 450, 318, 284, 102, "The same seven clubs, with a clean table. Higher leagues come later.", 23);
        }

        void Table(List<Standing> table)
        {
            const float w = 560, rowH = 60, h = 56;
            var box = Piece(Style.Panel(Stage, 780, 124, w, 548));
            Style.Words(box, 24, 12, 300, 34, "Standings", 25, MenuTone.Soft);
            Style.Words(box, 336, 12, 90, 34, "Record", 23, MenuTone.Soft, TextAnchor.MiddleCenter);
            Style.Words(box, 430, 12, 106, 34, "Points", 23, MenuTone.Soft, TextAnchor.MiddleCenter);
            for (int i = 0; i < table.Count; i++)
            {
                var s = table[i]; bool me = s.Team == 0;
                var row = Style.Band(box, 14, 50 + i * rowH, w - 28, h, me ? 0.2f : i % 2 == 0 ? 0.055f : 0f);
                if (i == SeasonRules.PlayoffTeams - 1) Style.Line(box, 14, 48 + SeasonRules.PlayoffTeams * rowH, w - 28);
                Style.Words(row, 4, 0, 34, h, (i + 1).ToString(), 25, MenuTone.Soft, TextAnchor.MiddleCenter);
                Style.Image(row, 44, 6, 44, 44, LogoPainter.Sprite(Screen.StyleOf(s.Team), 64));
                Style.Words(row, 100, 0, 222, h, FullName(s.Team), 27, me ? MenuTone.Star : MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(row, 322, 0, 90, h, Record(s), 28, MenuTone.Plain, TextAnchor.MiddleCenter, true);
                Style.Words(row, 416, 0, 106, h, $"{s.For}-{s.Against}", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
            }
        }
    }

    /// <summary>Your games, and the latest scores around the league with the playoffs.</summary>
    sealed class SchedulePage : SeasonPages
    {
        public override string Name => "Schedule";
        public override int Depth => 4;
        public SchedulePage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowSeason();

        protected override void Build()
        {
            Behind();
            Head("Schedule", "If a playoff game ends in a tie, the home team goes on");
            var next = SeasonRules.Next(Season);
            var mine = new List<SeasonGame>(Array.FindAll(Season.Games, g => g.Has(0)));
            var box = Piece(Style.Panel(Stage, 0, 124, 740, 548));
            float rowH = Mathf.Min(66, 520f / mine.Count), h = rowH - 5;
            for (int i = 0; i < mine.Count; i++)
            {
                var g = mine[i]; bool home = g.Home == 0; int them = home ? g.Away : g.Home;
                var row = Style.Band(box, 14, 16 + i * rowH, 712, h, g == next ? 0.2f : i % 2 == 0 ? 0.055f : 0f);
                Style.Words(row, 16, 0, 130, h, SeasonRules.RoundName(g.Round), 25, MenuTone.Soft);
                Style.Image(row, 150, (h - 46) * 0.5f, 46, 46, LogoPainter.Sprite(Screen.StyleOf(them), 64));
                Style.Words(row, 210, 0, 330, h, (home ? "" : "at ") + FullName(them), 28, g == next ? MenuTone.Star : MenuTone.Plain, TextAnchor.MiddleLeft, true);
                if (!g.Played) { Style.Words(row, 540, 0, 156, h, g == next ? "Next" : $"Team OVR {Screen.ClubOf(them).Power:0}", 25, g == next ? MenuTone.Star : MenuTone.Soft, TextAnchor.MiddleRight); continue; }
                int how = Outcome(g);
                Style.Tag(row, 552, (h - 44) * 0.5f, 144, 44, (how > 0 ? "W " : how < 0 ? "L " : "T ") + Score(g), 27, how > 0 ? MenuTone.Good : how < 0 ? MenuTone.Bad : MenuTone.Plain);
            }

            var side = Piece(Style.Panel(Stage, 760, 124, 580, 548));
            float y = 12;
            var playoffs = Array.FindAll(Season.Games, g => g.Round > SeasonRules.Rounds);
            if (playoffs.Length > 0) y = Scores(side, y, "Playoffs", playoffs) + 14;
            int last = 0;
            foreach (var g in Season.Games) if (g.Played && g.Round <= SeasonRules.Rounds) last = Math.Max(last, g.Round);
            if (last > 0) Scores(side, y, "Week " + last, Array.FindAll(Season.Games, g => g.Round == last));
            else Scores(side, y, "Week 1", Array.FindAll(Season.Games, g => g.Round == 1));
        }

        float Scores(RectTransform box, float y, string title, SeasonGame[] games)
        {
            Style.Words(box, 26, y, 400, 34, title, 25, MenuTone.Soft);
            y += 40;
            foreach (var g in games)
            {
                var tone = g.Has(0) ? MenuTone.Star : MenuTone.Plain;
                if (g.Round > SeasonRules.Rounds) { Style.Words(box, 26, y, 528, 24, SeasonRules.RoundName(g.Round), 20, MenuTone.Soft, TextAnchor.MiddleCenter); y += 20; }
                Style.Words(box, 16, y, 215, 46, Screen.StyleOf(g.Home).Name, 27, tone, TextAnchor.MiddleRight);
                Style.Words(box, 236, y, 108, 46, g.Played ? $"{g.HomeScore}-{g.AwayScore}" : "vs", 29, tone, TextAnchor.MiddleCenter, true);
                Style.Words(box, 349, y, 215, 46, Screen.StyleOf(g.Away).Name, 27, tone);
                y += 50;
            }
            return y;
        }
    }

    /// <summary>A friendly: any of the clubs, at home, with nothing written down.</summary>
    sealed class OpponentsPage : TeamPage
    {
        public override string Name => "Opponents";
        public override int Depth => 4;
        public OpponentsPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowPlay();

        protected override void Build()
        {
            Behind();
            Head("Play a friendly", $"At home against any club. It doesn't count in the season. Your Team OVR is {Team.Power:0.0}.");
            var all = Opponents.All;
            const float gap = 10, y = 124, h = 548;
            float w = (Width - (all.Length - 1) * gap) / all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                var club = all[i]; var s = club.Style;
                var card = Piece(Style.Panel(Stage, i * (w + gap), y, w, h), PieceKind.Card); card.name = "Club " + s.Name;
                Style.Paint(card, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
                Style.Image(card, (w - 140) / 2, 26, 140, 140, LogoPainter.Sprite(s, 256));
                Style.Words(card, 10, 182, w - 20, 30, s.City, 25, MenuTone.Plain, TextAnchor.MiddleCenter);
                Style.Name(card, 10, 212, w - 20, s.Name, 42, TextAnchor.MiddleCenter);
                Style.Words(card, 14, 262, w - 28, 104, club.About, 23, MenuTone.Plain, TextAnchor.MiddleCenter);
                Style.Words(card, 10, 376, w - 20, 28, "Team OVR", 22, MenuTone.Plain, TextAnchor.MiddleCenter);
                Style.Name(card, 10, 402, w - 20, $"{club.Power:0.0}", 40, TextAnchor.MiddleCenter);
                Style.Button(card, 16, h - 98, w - 32, 78, "PLAY", MenuTone.Chosen, () => Screen.Play(club)).name = "Btn PLAY THE " + s.Name.ToUpperInvariant();
            }
        }
    }
}
