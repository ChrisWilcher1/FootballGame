using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 18 (Chris: "at the end of the game there should be a game stats button, or the game stats should show
    /// up, with the final score and everything"): both teams and the score across the top, their numbers side by side,
    /// points by half and each team's leaders. Comes up by itself after the final whistle, from the career's report
    /// after a game and from the pause menu.
    /// </summary>
    public sealed partial class MatchHud
    {
        /// <summary>The teams and the score of a game that is running or over; <paramref name="chip"/> goes under FINAL.</summary>
        static RectTransform ScoreStrip(MenuSheet s, float x, float y, float h, Match m, string chip)
        {
            bool final = m.Phase == Phase.Final, ot = m.Ot.Active || m.Totals[0].Pts[2] + m.Totals[1].Pts[2] > 0;
            // Dec 21 (Chris): a game the mercy rule ended says so right between the two scores
            bool mercy = final && m.WhyFinal == "mercy";
            string state = final ? (ot ? "FINAL/OT" : "FINAL") : ot ? "OVERTIME" : m.Half >= 2 ? "2ND HALF" : "1ST HALF";
            string under = mercy ? "MERCY RULE" : final ? chip : ot ? null : ClockText(m.Clock);
            return s.Style.Score(s.Stage, x, y, W, h, m.Teams[0].Style, m.Teams[1].Style, m.Score.H, m.Score.A, final, state, under, mercy ? MenuTone.Bad : MenuTone.Plain);
        }

        /// <summary>The first button is the main one.</summary>
        public void ShowGameStats(string header, string sub, Match m, IList<CardItem> buttons, Action<string> pick, string chip = null)
        {
            var (title, rest) = Split(header);
            var home = CareerRules.BoxFor(m.Teams[0], m.Stats, ""); var away = CareerRules.BoxFor(m.Teams[1], m.Stats, "");
            var ht = m.Totals[0]; var at = m.Totals[1];
            Color hc = Shade(LogoPainter.C(m.Teams[0].Style.Primary)), ac = Shade(LogoPainter.C(m.Teams[1].Style.Primary));
            Open("Stats", 2, s =>
            {
                s.Piece(s.Style.Title(s.Stage, 0, 4, 800, title, 54));
                string line = Lines(rest, sub);
                if (line != "") s.Say(620, 12, W - 620, 34, line, 26, MenuTone.Soft, TextAnchor.MiddleRight);
                s.Piece(ScoreStrip(s, 0, 64, 122, m, chip), PieceKind.Card);

                var table = s.Box(0, 200, 800, 386);
                var rows = new (string label, string h, string a, float hv, float av, bool lowWins)[]
                {
                    Row("Total yards", home.PassYd + home.RushYd, away.PassYd + away.RushYd),
                    Row("Passing yards", home.PassYd, away.PassYd),
                    Row("Rushing yards", home.RushYd, away.RushYd),
                    Row("First downs", ht.FirstDowns, at.FirstDowns),
                    ("Third downs", $"{ht.ThirdConv} of {ht.ThirdAtt}", $"{at.ThirdConv} of {at.ThirdAtt}", Rate(ht.ThirdConv, ht.ThirdAtt), Rate(at.ThirdConv, at.ThirdAtt), false),
                    ("Passes caught", $"{home.Comp} of {home.Att}", $"{away.Comp} of {away.Att}", Rate(home.Comp, home.Att), Rate(away.Comp, away.Att), false),
                    Row("Sacks", home.Sacks, away.Sacks),
                    Row("Turnovers", home.Turnovers, away.Turnovers, true),
                    ("Time with the ball", ClockText(ht.Top), ClockText(at.Top), (float)ht.Top, (float)at.Top, false),
                };
                const float rowH = 41f;
                for (int i = 0; i < rows.Length; i++)
                {
                    var r = rows[i];
                    var row = s.Style.Band(table, 14, 8 + i * rowH, 772, rowH, i % 2 == 0 ? 0.05f : 0f);
                    bool hBetter = r.lowWins ? r.hv < r.av : r.hv > r.av, aBetter = r.lowWins ? r.av < r.hv : r.av > r.hv;
                    s.Style.Name(row, 20, 7, 160, r.h, 32, TextAnchor.MiddleLeft, aBetter ? MenuTone.Dim : MenuTone.Plain).supportRichText = false;
                    s.Style.Name(row, 592, 7, 160, r.a, 32, TextAnchor.MiddleRight, hBetter ? MenuTone.Dim : MenuTone.Plain).supportRichText = false;
                    s.Style.Words(row, 236, 0, 300, rowH - 6, r.label, 25, MenuTone.Soft, TextAnchor.MiddleCenter);
                    // each side's share, in its own color
                    float sum = r.hv + r.av, share = sum > 0 ? r.hv / sum : 0.5f;
                    s.Style.Strip(row, 236, rowH - 8, 300 * share - 1, 4, hc);
                    s.Style.Strip(row, 237 + 300 * share, rowH - 8, 300 * (1 - share) - 1, 4, ac);
                }

                Points(s, m);
                for (int i = 0; i < 2; i++) Leaders(s, 816, 344 + i * 124, 524, 118, m.Teams[i], (i == 0 ? home : away).Leaders);
                Ways(s, buttons, pick, 602, 78);
            });
        }

        static (string, string, string, float, float, bool) Row(string label, int h, int a, bool lowWins = false) => (label, h.ToString(), a.ToString(), h, a, lowWins);

        /// <summary>Points by half.</summary>
        static void Points(MenuSheet s, Match m)
        {
            bool ot = m.Totals[0].Pts[2] + m.Totals[1].Pts[2] > 0 || m.Ot.Active;
            var cols = ot ? new[] { "1st", "2nd", "OT", "Total" } : new[] { "1st", "2nd", "Total" };
            var p = s.Box(816, 200, 524, 136);
            const float each = 74; float from = 510 - cols.Length * each;
            for (int c = 0; c < cols.Length; c++) s.Style.Words(p, from + c * each, 8, each, 28, cols[c], 23, MenuTone.Soft, TextAnchor.MiddleCenter);
            for (int t = 0; t < 2; t++)
            {
                float y = 38 + t * 45; var pts = m.Totals[t].Pts;
                s.Style.Image(p, 20, y, 42, 42, LogoPainter.Sprite(m.Teams[t].Style, 128));
                s.Style.Words(p, 74, y, from - 80, 42, m.Teams[t].Style.Name, 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                for (int c = 0; c < cols.Length; c++)
                {
                    bool total = c == cols.Length - 1;
                    s.Style.Name(p, from + c * each, y + 6, each, (total ? m.Score[t] : pts[c]).ToString(), total ? 36 : 30, TextAnchor.MiddleCenter, total ? MenuTone.Star : MenuTone.Plain);
                }
            }
        }

        /// <summary>A team's top passer, rusher, receiver and tackler. The box score writes them "PASSING  J. Smith  12/18, 140 YDS".</summary>
        static void Leaders(MenuSheet s, float x, float y, float w, float h, Sim.Teams.TeamInfo team, List<string> leaders)
        {
            var p = s.Box(x, y, w, h);
            s.Style.Image(p, 16, (h - 76) * 0.5f, 76, 76, LogoPainter.Sprite(team.Style, 128));
            if (leaders.Count == 0) { s.Style.Words(p, 110, 0, w - 130, h, "No stats yet", 25, MenuTone.Soft); return; }
            float row = (h - 10) / Mathf.Max(3, leaders.Count);
            for (int i = 0; i < leaders.Count; i++)
            {
                var part = leaders[i].Split(new[] { "  " }, 3, StringSplitOptions.RemoveEmptyEntries);
                float top = (h - leaders.Count * row) * 0.5f + i * row;
                if (part.Length < 3) { s.Style.Words(p, 110, top, w - 126, row, leaders[i], 23); continue; }
                s.Style.Words(p, 110, top, 92, row, MenuWords.Plain(part[0]), 23, MenuTone.Soft);
                s.Style.Words(p, 206, top, 150, row, part[1], 24, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                s.Style.Words(p, 360, top, w - 376, row, MenuWords.Plain(part[2]).Replace(" yds", " yards"), 23, MenuTone.Plain, TextAnchor.MiddleRight);
            }
        }

        static float Rate(int made, int tries) => tries > 0 ? (float)made / tries : 0f;

        static string ClockText(double sec)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt((float)sec));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
