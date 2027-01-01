using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    // Dec 17 (Chris: he wants results he can tap for the score and stats, and his stats game by game): the pages that look
    // back over a season: every week and its box score, your totals or game by game, and the table.
    public sealed partial class CareerScreen
    {
        // ------------------------------------------------------------------ the schedule and the box score

        void ShowSchedule()
        {
            var save = CareerSession.Save;
            var L = save.League;
            var log = CareerRules.SeasonLog(save);
            var ng = CareerRules.Next(save);
            var rows = new List<(string when, string opp, string res, string grade, int log, bool next)>();
            for (int w = 0; w < L.Weeks.Count; w++)
            {
                int opp = -1;
                foreach (var pr in L.Weeks[w].Games) if (pr.A == 0 || pr.B == 0) opp = pr.A == 0 ? pr.B : pr.A;
                if (opp < 0) continue;
                int li = FindLog(save, log, "regular", w + 1);
                string res = "", grade = "";
                if (li >= 0) { res = Score(save.Log[li]); grade = CareerRules.Letter(save.Log[li].Grade); }
                else
                {
                    // a game played before the log existed: the result from the standings feed
                    foreach (var r in L.Results) if (r.Kind == "regular" && r.A == 0 && r.B == opp) res = (r.Sa > r.Sb ? "W " : "L ") + r.Sa + "-" + r.Sb;
                }
                rows.Add(("Week " + (w + 1), (w % 2 == 0 ? "" : "at ") + FullName(CareerTeams.StyleFor(L, opp)), res, grade, li, ng != null && ng.Kind == "regular" && ng.Week == w + 1));
            }
            if (L.HasPlayoff)
                foreach (var pg in L.Playoff.Games)
                {
                    if (pg.A != 0 && pg.B != 0) continue;
                    int li = FindLog(save, log, pg.Round == 1 ? "semi" : "final", -1), us = pg.A == 0 ? pg.Sa : pg.Sb, them = pg.A == 0 ? pg.Sb : pg.Sa;
                    rows.Add((pg.Round == 1 ? "Semifinal" : "Final", FullName(CareerTeams.StyleFor(L, pg.A == 0 ? pg.B : pg.A)), pg.Played ? (us > them ? "W " : "L ") + us + "-" + them : "",
                        li >= 0 ? CareerRules.Letter(save.Log[li].Grade) : "", li, !pg.Played && ng != null && ng.Kind != "regular"));
                }

            Go("Schedule", 2, p =>
            {
                p.Head("SCHEDULE", "Tap a result for its box score");
                var box = p.Box(0, 124, 1340, 548);
                Style.Words(box, 850, 12, 180, 34, "Result", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
                Style.Words(box, 1060, 12, 140, 34, "Your grade", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
                float rowH = Mathf.Min(66, 484f / Mathf.Max(1, rows.Count));
                for (int i = 0; i < rows.Count; i++)
                {
                    var r = rows[i]; float h = rowH - 4;
                    var band = Style.Band(box, 20, 50 + i * rowH, 1300, h, r.next ? 0.2f : i % 2 == 0 ? 0.055f : 0f, r.log >= 0 ? () => ShowBoxScore(r.log, ShowSchedule) : (Action)null);
                    Style.Words(band, 24, 0, 150, h, r.when, 27, MenuTone.Soft);
                    Style.Words(band, 190, 0, 620, h, r.opp, 31, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                    if (r.next) Style.Words(band, 830, 0, 180, h, "Next", 30, MenuTone.Star, TextAnchor.MiddleCenter, true);
                    else Style.Words(band, 830, 0, 180, h, r.res == "" ? "–" : r.res, 32, r.res == "" ? MenuTone.Dim : r.res[0] == 'W' ? MenuTone.Good : MenuTone.Bad, TextAnchor.MiddleCenter, true);
                    Style.Name(band, 1040, (h - 32) * 0.5f, 140, r.grade, 36, TextAnchor.MiddleCenter);
                }
            }, ShowHub);
        }

        static int FindLog(CareerSave save, List<GameLog> season, string kind, int week)
        {
            if (save.Log == null) return -1;
            for (int i = save.Log.Count - 1; i >= 0; i--)
            {
                var g = save.Log[i];
                if (!season.Contains(g) || g.Kind != kind) continue;
                if (week < 0 || g.Week == week) return i;
            }
            return -1;
        }

        /// <summary>"Week 3, at Harbor Hawks".</summary>
        string GameName(GameLog g) => (g.Kind == "semi" ? "Semifinal" : g.Kind == "final" ? "Championship" : "Week " + g.Week) + (g.Home ? ", against the " : ", at the ") + OppFull(g);

        public void ShowBoxScore(int index, Action back)
        {
            var save = CareerSession.Save;
            if (save.Log == null || index < 0 || index >= save.Log.Count) { back(); return; }
            var g = save.Log[index];
            Go("Box score", 3, p =>
            {
                p.Head($"{(g.Us > g.Them ? "WIN" : "LOSS")}, {g.Us}-{g.Them}", $"{GameName(g)}, season {g.Season}");
                if (HasBox(g.UsBox) && HasBox(g.ThemBox)) { TeamSide(p, g.UsBox, g.Us, 0); TeamSide(p, g.ThemBox, g.Them, 680); }
                else p.Say(0, 300, 1340, 60, "The team numbers for this game were not kept", 30, MenuTone.Soft, TextAnchor.MiddleCenter);
                var you = p.Box(0, 576, 1340, 96);
                Style.Words(you, 32, 0, 80, 96, "You", 30, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(you, 120, 0, 960, 96, string.Join(", ", MyLine(save.Player.Pos, g.Mine).ConvertAll(MenuWords.Inside)), 29);
                Style.Words(you, 1080, 0, 120, 96, "Grade", 26, MenuTone.Soft, TextAnchor.MiddleRight);
                Style.Name(you, 1200, 22, 112, CareerRules.Letter(g.Grade), 60, TextAnchor.MiddleRight);
            }, back);
        }

        void TeamSide(MenuSheet p, TeamBox b, int points, float x)
        {
            var box = p.Box(x, 124, 660, 436);
            Style.Name(box, 30, 24, 500, b.Name, 42);
            Style.Name(box, 530, 14, 100, points.ToString(), 62, TextAnchor.MiddleRight);
            var rows = new[]
            {
                ("Passing", $"{b.Comp} of {b.Att}, {b.PassYd} yards, {b.PassTd} TD"),
                ("Rushing", $"{b.Car} for {b.RushYd} yards, {b.RushTd} TD"),
                ("Total yards", (b.PassYd + b.RushYd).ToString()),
                ("Turnovers", b.Turnovers.ToString()),
                ("Sacks", b.Sacks.ToString()),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                Style.Words(box, 30, 82 + i * 36, 190, 34, rows[i].Item1, 25, MenuTone.Soft);
                Style.Words(box, 220, 82 + i * 36, 410, 34, rows[i].Item2, 26, MenuTone.Plain, TextAnchor.MiddleRight);
            }
            Style.Line(box, 30, 270, 600);
            for (int i = 0; i < b.Leaders.Count && i < 4; i++)
            {
                // "PASSING  J. Carter  12/20, 180 YDS": the job, the man, his numbers
                var part = b.Leaders[i].Split(new[] { "  " }, StringSplitOptions.RemoveEmptyEntries);
                float y = 278 + i * 36;
                if (part.Length < 3) { Style.Words(box, 30, y, 600, 34, b.Leaders[i], 24); continue; }
                Style.Words(box, 30, y, 130, 34, Plain(part[0]), 25, MenuTone.Soft);
                Style.Words(box, 160, y, 220, 34, part[1], 25, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(box, 380, y, 250, 34, MenuWords.Numbers(part[2]), 24, MenuTone.Plain, TextAnchor.MiddleRight);
            }
        }

        // ------------------------------------------------------------------ stats and records

        bool _gameLog;
        public void ShowGameLog() { _gameLog = true; Stats(); }
        public void ShowStats() { _gameLog = false; Stats(); }

        void Stats()
        {
            var save = CareerSession.Save;
            Go("Stats", 2, p =>
            {
                p.Head("STATS", Many(save.Games, "career game", "career games"));
                p.Press(700, 24, 220, 84, "TOTALS", _gameLog ? MenuTone.Plain : MenuTone.Chosen, ShowStats);
                p.Press(932, 24, 236, 84, "GAME BY GAME", _gameLog ? MenuTone.Chosen : MenuTone.Plain, ShowGameLog, 30);
                if (_gameLog) GameByGame(p, save); else Totals(p, save);
            }, ShowHub);
        }

        void Totals(MenuSheet p, CareerSave save)
        {
            // season and career totals for your position
            var box = p.Box(0, 124, 580, 548);
            Style.Words(box, 300, 12, 124, 34, "Season " + save.Season, 24, MenuTone.Soft, TextAnchor.MiddleCenter);
            Style.Words(box, 430, 12, 124, 34, "Career", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
            var keys = KeysFor(save.Player.Pos);
            float rowH = Mathf.Min(56, 436f / keys.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                float h = rowH - 4;
                var row = Style.Band(box, 16, 48 + i * rowH, 548, h, i % 2 == 0 ? 0.055f : 0f);
                Style.Words(row, 16, 0, 280, h, Plain(StatName(keys[i])), 27);
                Style.Name(row, 284, (h - 32) * 0.5f, 124, save.SeasonStats.Get(keys[i]).ToString(), 35, TextAnchor.MiddleCenter);
                Style.Name(row, 414, (h - 32) * 0.5f, 124, save.CareerStats.Get(keys[i]).ToString(), 35, TextAnchor.MiddleCenter, MenuTone.Soft);
            }
            int sum = 0; foreach (var g in save.Grades) sum += g;
            if (save.Grades.Count > 0) Style.Words(box, 32, 496, 520, 38, $"Season grade so far: {CareerRules.Letter(Mathf.RoundToInt(sum / (float)save.Grades.Count))}, {Many(save.Grades.Count, "game", "games")}", 27, MenuTone.Plain, TextAnchor.MiddleLeft, true);

            var best = new List<string>();
            foreach (var r in save.Records) best.Add(Plain(StatName(r.Key)) + ": " + r.Value);
            var side = p.Box(600, 124, 740, 270);
            Lines(side, 28, 14, 330, "Best games", best, 6, "Play a game to set your first marks");
            Lines(side, 384, 14, 330, "Trophy room", Trophies(save), 6, "None yet");

            var past = p.Box(600, 410, 740, 262);
            int legacy = CareerRise.Legacy(save);
            Style.Words(past, 28, 14, 180, 34, "Hall of Fame", 25, MenuTone.Soft);
            Style.Bar(past, 200, 25, 390, 12, legacy / (float)CareerRise.HallOfFame);
            Style.Words(past, 600, 14, 112, 34, legacy + " of " + CareerRise.HallOfFame, 25, MenuTone.Plain, TextAnchor.MiddleRight);
            var seasons = new List<string>();
            for (int i = save.History.Count - 1; i >= 0; i--)
            {
                var h = save.History[i];
                string tier = h.Tier; foreach (var t in CareerRules.Tiers) if (t.Id == h.Tier) tier = t.Name;
                seasons.Add($"Season {h.Season}, {tier}: {h.W}-{h.L}, grade {CareerRules.Letter(h.Grade)}" + (h.Champion ? ", champions" : h.Promoted ? ", promoted" : h.Playoffs ? ", playoffs" : ""));
            }
            Lines(past, 28, 54, 684, "Seasons", seasons, 4, "Your first season is under way", 40);
        }

        /// <summary>Awards (C5) first in the trophy room, newest first.</summary>
        static List<string> Trophies(CareerSave save)
        {
            var list = new List<string>();
            if (save.Awards != null)
                for (int i = save.Awards.Count - 1; i >= 0; i--) list.Add($"{Plain(save.Awards[i].Name)}, season {save.Awards[i].Season}");
            for (int i = save.Achievements.Count - 1; i >= 0; i--) list.Add($"{Plain(save.Achievements[i].Text)}, season {save.Achievements[i].Season}");
            return list;
        }

        /// <summary>Dec 17: this season game by game, your position's numbers and grade; tap a row for its box score.</summary>
        void GameByGame(MenuSheet p, CareerSave save)
        {
            var log = CareerRules.SeasonLog(save);
            var keys = KeysFor(save.Player.Pos);
            int nk = Mathf.Min(6, keys.Length);
            var box = p.Box(0, 124, 1340, 548);
            if (log.Count == 0) { Style.Words(box, 40, 230, 1260, 60, "No games this season yet", 32, MenuTone.Soft, TextAnchor.MiddleCenter); return; }
            const float from = 600, each = 104;
            Style.Words(box, 44, 12, 130, 34, "Game", 24, MenuTone.Soft);
            Style.Words(box, 176, 12, 280, 34, "Opponent", 24, MenuTone.Soft);
            Style.Words(box, 476, 12, 120, 34, "Result", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
            for (int k = 0; k < nk; k++) Style.Words(box, from + k * each, 12, each, 34, Plain(Short(keys[k])), 22, MenuTone.Soft, TextAnchor.MiddleCenter);
            Style.Words(box, 1220, 12, 90, 34, "Grade", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
            float rowH = Mathf.Min(62, 484f / (log.Count + 1)), h = rowH - 4;
            var total = new StatLine();
            for (int i = 0; i <= log.Count; i++)
            {
                bool sum = i == log.Count;
                var g = sum ? null : log[i];
                if (!sum) total.Add(g.Mine);
                int li = sum ? -1 : save.Log.IndexOf(g);
                var row = Style.Band(box, 20, 50 + i * rowH, 1300, h, sum ? 0.16f : i % 2 == 0 ? 0.055f : 0f, sum ? (Action)null : () => ShowBoxScore(li, Stats));
                Style.Words(row, 24, 0, 130, h, sum ? "Season" : g.Kind == "semi" ? "Semifinal" : g.Kind == "final" ? "Final" : "Week " + g.Week, 26, sum ? MenuTone.Plain : MenuTone.Soft, TextAnchor.MiddleLeft, sum);
                if (!sum)
                {
                    Style.Words(row, 156, 0, 296, h, (g.Home ? "" : "at ") + OppFull(g), 26);
                    Style.Words(row, 456, 0, 120, h, Score(g), 28, g.Us > g.Them ? MenuTone.Good : MenuTone.Bad, TextAnchor.MiddleCenter, true);
                    Style.Name(row, 1200, (h - 29) * 0.5f, 90, CareerRules.Letter(g.Grade), 32, TextAnchor.MiddleCenter);
                }
                for (int k = 0; k < nk; k++) Style.Words(row, from - 20 + k * each, 0, each, h, (sum ? total : g.Mine).Get(keys[k]).ToString(), 28, MenuTone.Plain, TextAnchor.MiddleCenter, sum);
            }
        }

        // ------------------------------------------------------------------ the table

        void ShowRosters()
        {
            var save = CareerSession.Save;
            var spot = CareerTeams.MySpot(save, CareerTeams.Build(save, 0, 0));
            if (_preview != null) _preview.Rest();
            _pages.Go(new RosterPage(new RosterBook
            {
                Build = i => WithYou(save, CareerTeams.Build(save, i, 0), i), Count = save.League.Teams.Count, Defense = CareerRules.IsDefense(save.Player.Pos),
                Highlight = sp => sp.Name == spot.Name && sp.Number == spot.Number
            }, _pages, ShowStandings, 3));
        }

        /// <summary>Your spot shows the overall every other career page gives you; the one it comes with was set before your ratings went in.</summary>
        static TeamInfo WithYou(CareerSave save, TeamInfo team, int club)
        {
            if (club == 0) CareerTeams.MySpot(save, team).Overall = MyOvr(save);
            return team;
        }

        /// <summary>A club's overall as its roster page shows it.</summary>
        static int TeamOverall(CareerSave save, int club) => new RosterBook { Build = i => WithYou(save, CareerTeams.Build(save, i, 0), i), Count = save.League.Teams.Count, Index = club }.Overall;

        void ShowStandings()
        {
            var save = CareerSession.Save;
            var L = save.League;
            Go("Standings", 2, p =>
            {
                p.Head("STANDINGS", "The top four make the playoffs");
                var box = p.Box(0, 124, 760, 548);
                Style.Words(box, 520, 12, 90, 34, "Record", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
                Style.Words(box, 620, 12, 120, 34, "Points", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
                var table = CareerRules.Standings(L);
                float rowH = Mathf.Min(61, 484f / table.Count), h = rowH - 4;
                for (int i = 0; i < table.Count; i++)
                {
                    var s = table[i]; bool me = L.Teams[s.Id].Me;
                    var row = Style.Band(box, 20, 50 + i * rowH, 720, h, me ? 0.2f : i % 2 == 0 ? 0.055f : 0f);
                    if (i == 3) Style.Line(box, 20, 48 + 4 * rowH, 720);
                    Style.Words(row, 8, 0, 40, h, (i + 1).ToString(), 26, MenuTone.Soft, TextAnchor.MiddleCenter);
                    Style.Image(row, 58, (h - 46) * 0.5f, 46, 46, LogoPainter.Sprite(CareerTeams.StyleFor(L, s.Id), 64));
                    Style.Words(row, 120, 0, 370, h, L.Teams[s.Id].Name, 29, me ? MenuTone.Star : MenuTone.Plain, TextAnchor.MiddleLeft, true);
                    Style.Words(row, 500, 0, 90, h, $"{s.W}-{s.L}", 30, MenuTone.Plain, TextAnchor.MiddleCenter, true);
                    Style.Words(row, 600, 0, 120, h, $"{s.Pf}-{s.Pa}", 25, MenuTone.Soft, TextAnchor.MiddleCenter);
                }

                // the last week played around the league (four games), under the playoffs when they are on
                var lines = new List<(string a, string score, string b, bool mine)>();
                if (L.HasPlayoff) foreach (var g in L.Playoff.Games) lines.Add((L.Teams[g.A].Name, g.Played ? $"{g.Sa}-{g.Sb}" : "vs", L.Teams[g.B].Name, g.A == 0 || g.B == 0));
                for (int i = L.Results.Count - 1; i >= Mathf.Max(0, L.Results.Count - 4); i--)
                {
                    var r = L.Results[i];
                    if (r.Kind == "regular") lines.Add((L.Teams[r.A].Name, $"{r.Sa}-{r.Sb}", L.Teams[r.B].Name, r.A == 0 || r.B == 0));
                }
                var scores = p.Box(780, 124, 560, 432);
                Style.Words(scores, 28, 12, 500, 34, L.HasPlayoff ? "Playoffs and latest scores" : "Latest scores", 25, MenuTone.Soft);
                if (lines.Count == 0) Style.Words(scores, 28, 56, 500, 40, "No games played yet", 27);
                for (int i = 0; i < lines.Count && i < 7; i++)
                {
                    float y = 54 + i * 52;
                    var tone = lines[i].mine ? MenuTone.Star : MenuTone.Plain;
                    Style.Words(scores, 20, y, 205, 48, lines[i].a, 25, tone, TextAnchor.MiddleRight);
                    Style.Words(scores, 230, y, 100, 48, lines[i].score, 29, tone, TextAnchor.MiddleCenter, true);
                    Style.Words(scores, 335, y, 205, 48, lines[i].b, 25, tone);
                }
                p.Press(780, 572, 560, 100, "TEAM ROSTERS", MenuTone.Plain, ShowRosters, 40);
            }, ShowHub);
        }
    }
}
