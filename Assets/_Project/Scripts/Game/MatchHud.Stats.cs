using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 18 (Chris: "at the end of the game there should be a game stats button, or the game stats should show
    /// up, with the final score and everything"): a broadcast-style box score. Both teams' logos and scores across
    /// the top, team stats side by side with a bar in each team's colors, scoring by half, and each team's leaders.
    /// Shown by itself after the final whistle (with REMATCH / MAIN MENU under it), from the career grade cards
    /// (GAME STATS) and from the pause menu mid-game.
    /// </summary>
    public sealed partial class MatchHud
    {
        static readonly Color StatRow = new Color(0.1f, 0.13f, 0.2f, 0.98f);
        static readonly Color StatDim = new Color(0.66f, 0.73f, 0.86f);
        static readonly Color MercyRed = new Color(1f, 0.42f, 0.32f);

        /// <summary>The line under the final score when the mercy rule ended the game (null otherwise).</summary>
        public static string MercyLine(Match m) =>
            m.Phase == Phase.Final && m.WhyFinal == "mercy" ? $"MERCY RULE  ·  {FootballGame.Sim.Rules.ArcadeRules.Mercy}-POINT LEAD ENDS THE GAME" : null;

        public void ShowGameStats(string header, string sub, Match m, IList<CardItem> buttons, Action<string> pick)
        {
            OpenMenu(header, sub, false);
            foreach (var c in _cards) Destroy(c);
            _cards.Clear();

            var hs = m.Teams[0].Style; var aws = m.Teams[1].Style;
            var hb = CareerRules.BoxFor(m.Teams[0], m.Stats, ""); var ab = CareerRules.BoxFor(m.Teams[1], m.Stats, "");
            var ht = m.Totals[0]; var at = m.Totals[1];
            Color hc = Shade(LogoPainter.C(hs.Primary)), ac = Shade(LogoPainter.C(aws.Primary));
            bool final = m.Phase == Phase.Final;

            // ---- score band: logo, name and score for each side, the state of the game in the middle
            const float bandY = 345, bandH = 150;
            TeamPlate(hs, m.Score.H, hc, new Vector2(-470, bandY), bandH, true, !final || m.Score.H >= m.Score.A);
            TeamPlate(aws, m.Score.A, ac, new Vector2(470, bandY), bandH, false, !final || m.Score.A >= m.Score.H);
            var mid = Card(new Vector2(0, bandY), new Vector2(240, bandH), new Color(0.05f, 0.06f, 0.1f, 0.98f));
            var state = TextAt(mid, new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(230, 56), 44, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            state.text = final ? (m.Ot.Active || at.Pts[2] + ht.Pts[2] > 0 ? "FINAL/OT" : "FINAL") : (m.Half >= 2 ? "2ND HALF" : "1ST HALF");
            state.color = Gold; state.resizeTextForBestFit = true; state.resizeTextMinSize = 24; state.resizeTextMaxSize = 44;
            var under = TextAt(mid, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(230, 40), 26, TextAnchor.MiddleCenter);
            under.text = final ? "GAME STATS" : ClockText(m.Clock); under.color = StatDim;
            // Dec 21 (Chris): a game the mercy rule ended says so right between the two scores
            if (final && m.WhyFinal == "mercy")
            {
                under.text = "MERCY RULE"; under.color = MercyRed; under.fontStyle = FontStyle.BoldAndItalic;
                under.resizeTextForBestFit = true; under.resizeTextMinSize = 18; under.resizeTextMaxSize = 30;
            }

            // ---- team stats, home on the left, away on the right
            int hy = hb.PassYd + hb.RushYd, ay = ab.PassYd + ab.RushYd;
            var rows = new List<(string label, string h, string a, float hv, float av, bool lowWins)>
            {
                ("TOTAL YARDS", hy.ToString(), ay.ToString(), hy, ay, false),
                ("PASSING", hb.PassYd.ToString(), ab.PassYd.ToString(), hb.PassYd, ab.PassYd, false),
                ("RUSHING", hb.RushYd.ToString(), ab.RushYd.ToString(), hb.RushYd, ab.RushYd, false),
                ("FIRST DOWNS", ht.FirstDowns.ToString(), at.FirstDowns.ToString(), ht.FirstDowns, at.FirstDowns, false),
                ("3RD DOWN", $"{ht.ThirdConv}-{ht.ThirdAtt}", $"{at.ThirdConv}-{at.ThirdAtt}", Rate(ht.ThirdConv, ht.ThirdAtt), Rate(at.ThirdConv, at.ThirdAtt), false),
                ("COMP-ATT", $"{hb.Comp}-{hb.Att}", $"{ab.Comp}-{ab.Att}", Rate(hb.Comp, hb.Att), Rate(ab.Comp, ab.Att), false),
                ("SACKS", hb.Sacks.ToString(), ab.Sacks.ToString(), hb.Sacks, ab.Sacks, false),
                ("TURNOVERS", hb.Turnovers.ToString(), ab.Turnovers.ToString(), hb.Turnovers, ab.Turnovers, true),
                ("POSSESSION", ClockText(ht.Top), ClockText(at.Top), (float)ht.Top, (float)at.Top, false),
            };
            const float tableX = -440, tableW = 900, top = 250, rowH = 54, gap = 6;
            var head = TextAt(_menuGrid, new Vector2(0.5f, 0.5f), new Vector2(tableX, top - 18), new Vector2(tableW, 36), 24, TextAnchor.MiddleCenter);
            head.text = "TEAM STATS"; head.color = StatDim; _cards.Add(head.gameObject);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                float y = top - 40 - i * (rowH + gap) - rowH * 0.5f;
                var row = Card(new Vector2(tableX, y), new Vector2(tableW, rowH), StatRow);
                // the bar: each side's share, in its own color; the better side's number in white, the other dimmed
                float sum = r.hv + r.av, share = sum > 0 ? r.hv / sum : 0.5f;
                var barL = Img(row, "BarH", _round, new Color(hc.r, hc.g, hc.b, 0.9f));
                UiKit.Place(barL, new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(300 * share, 6), new Vector2(1f, 0f));
                var barR = Img(row, "BarA", _round, new Color(ac.r, ac.g, ac.b, 0.9f));
                UiKit.Place(barR, new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(300 * (1 - share), 6), new Vector2(0f, 0f));
                bool hBetter = r.lowWins ? r.hv < r.av : r.hv > r.av, aBetter = r.lowWins ? r.av < r.hv : r.av > r.hv;
                var lt = TextAt(row, new Vector2(0.5f, 0.5f), new Vector2(0, 3), new Vector2(360, rowH - 10), 26, TextAnchor.MiddleCenter);
                lt.text = r.label; lt.color = StatDim;
                var hv = TextAt(row, new Vector2(0f, 0.5f), new Vector2(28, 3), new Vector2(240, rowH - 8), 34, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), FontStyle.BoldAndItalic);
                hv.text = r.h; hv.color = hBetter || !aBetter ? Color.white : new Color(0.72f, 0.76f, 0.84f);
                var av = TextAt(row, new Vector2(1f, 0.5f), new Vector2(-28, 3), new Vector2(240, rowH - 8), 34, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), FontStyle.BoldAndItalic);
                av.text = r.a; av.color = aBetter || !hBetter ? Color.white : new Color(0.72f, 0.76f, 0.84f);
            }

            // ---- scoring by half
            const float sideX = 470, sideW = 840;
            bool ot = ht.Pts[2] + at.Pts[2] > 0 || m.Ot.Active;
            var sh = TextAt(_menuGrid, new Vector2(0.5f, 0.5f), new Vector2(sideX, top - 18), new Vector2(sideW, 36), 24, TextAnchor.MiddleCenter);
            sh.text = "SCORING"; sh.color = StatDim; _cards.Add(sh.gameObject);
            var cols = ot ? new[] { "1ST", "2ND", "OT", "T" } : new[] { "1ST", "2ND", "T" };
            var score = Card(new Vector2(sideX, top - 40 - 85), new Vector2(sideW, 170), StatRow);
            float colW = 104, x0 = sideW - 30 - colW * (cols.Length - 0.5f);   // columns right-aligned, clear of the names
            for (int c = 0; c < cols.Length; c++)
            {
                var ch = TextAt(score, new Vector2(0f, 1f), new Vector2(x0 + c * colW, -24), new Vector2(colW, 34), 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
                ch.text = cols[c]; ch.color = StatDim;
            }
            for (int s = 0; s < 2; s++)
            {
                var st = s == 0 ? hs : aws; var tt = s == 0 ? ht : at;
                float y = -78 - s * 58;
                var logo = Img(score, "Logo", LogoPainter.Sprite(st, 128), Color.white);
                UiKit.Place(logo, new Vector2(0f, 1f), new Vector2(50, y), new Vector2(54, 54));
                logo.GetComponent<Image>().preserveAspect = true;
                var nm = TextAt(score, new Vector2(0f, 1f), new Vector2(90, y), new Vector2(x0 - colW * 0.5f - 100, 44), 30, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), FontStyle.BoldAndItalic);
                nm.text = (st.City + " " + st.Name).ToUpperInvariant(); nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 18; nm.resizeTextMaxSize = 30;
                var vals = new List<int> { tt.Pts[0], tt.Pts[1] };
                if (ot) vals.Add(tt.Pts[2]);
                vals.Add(m.Score[s]);
                for (int c = 0; c < vals.Count; c++)
                {
                    var v = TextAt(score, new Vector2(0f, 1f), new Vector2(x0 + c * colW, y), new Vector2(colW, 44), c == vals.Count - 1 ? 38 : 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), c == vals.Count - 1 ? FontStyle.BoldAndItalic : FontStyle.Bold);
                    v.text = vals[c].ToString();
                    if (c == vals.Count - 1) v.color = Gold;
                }
            }

            // ---- leaders: each team's top passer, rusher, receiver and tackler
            var lh = TextAt(_menuGrid, new Vector2(0.5f, 0.5f), new Vector2(sideX, top - 238), new Vector2(sideW, 36), 24, TextAnchor.MiddleCenter);
            lh.text = "LEADERS"; lh.color = StatDim; _cards.Add(lh.gameObject);
            for (int s = 0; s < 2; s++)
            {
                var st = s == 0 ? hs : aws; var box = s == 0 ? hb : ab;
                float h = 156, y = top - 262 - h * 0.5f - s * (h + 8);
                var panel = Card(new Vector2(sideX, y), new Vector2(sideW, h), StatRow);
                var stripe = Img(panel, "Stripe", _round, s == 0 ? hc : ac); UiKit.Place(stripe, new Vector2(0f, 0.5f), new Vector2(0, 0), new Vector2(8, h), new Vector2(0f, 0.5f));
                var logo = Img(panel, "Logo", LogoPainter.Sprite(st, 128), Color.white);
                UiKit.Place(logo, new Vector2(0f, 0.5f), new Vector2(66, 0), new Vector2(92, 92));
                logo.GetComponent<Image>().preserveAspect = true;
                int n = Math.Max(1, box.Leaders.Count);
                for (int i = 0; i < box.Leaders.Count; i++)
                {
                    var t = TextAt(panel, new Vector2(0f, 1f), new Vector2(128, -12 - i * ((h - 20) / n) - (h - 20) / n * 0.5f), new Vector2(sideW - 150, (h - 20) / n), 23, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f));
                    t.text = Leader(box.Leaders[i]); t.supportRichText = true;
                    t.resizeTextForBestFit = true; t.resizeTextMinSize = 15; t.resizeTextMaxSize = 23;
                }
                if (box.Leaders.Count == 0)
                {
                    var t = TextAt(panel, new Vector2(0f, 0.5f), new Vector2(128, 0), new Vector2(sideW - 150, 40), 23, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f));
                    t.text = "NO STATS YET"; t.color = StatDim;
                }
            }

            // ---- the way out
            int nb = buttons.Count;
            float bw = Mathf.Min(420, (1700f - (nb - 1) * 20) / Mathf.Max(1, nb)), by = -392;
            for (int i = 0; i < nb; i++)
            {
                var it = buttons[i];
                bool prime = i == 0;
                var b = Card(new Vector2((i - (nb - 1) * 0.5f) * (bw + 20), by), new Vector2(bw, 84), prime ? Gold : StatRow);
                b.GetComponent<Image>().raycastTarget = true;
                var btn = b.gameObject.AddComponent<Button>();
                var colors = btn.colors; colors.highlightedColor = new Color(1.2f, 1.2f, 1.3f); colors.pressedColor = new Color(0.7f, 0.85f, 1.2f); btn.colors = colors;
                string id = it.Id;
                btn.onClick.AddListener(() => pick(id));
                var t = TextAt(b, new Vector2(0.5f, 0.5f), new Vector2(0, string.IsNullOrEmpty(it.Tag) ? 0 : 0), new Vector2(bw - 24, 70), 36, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
                t.text = it.Title; t.color = prime ? Ink : Color.white;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = 36;
                if (!string.IsNullOrEmpty(it.Tag))
                {
                    var tag = Img(b, "Tag", _round, prime ? Ink : Gold); UiKit.Place(tag, new Vector2(0.5f, 1f), new Vector2(0, 16), new Vector2(200, 34), new Vector2(0.5f, 1f));
                    var tt = TextAt(tag, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190, 30), 22, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic); tt.text = it.Tag; tt.color = prime ? Gold : Ink;
                }
            }
        }

        /// <summary>One side of the score band: team color plate, big logo, city over name, score.</summary>
        void TeamPlate(TeamStyle st, int pts, Color c, Vector2 pos, float h, bool home, bool lit)
        {
            var plate = Card(pos, new Vector2(700, h), c);
            var sheen = Img(plate, "Sheen", _fadeUp, new Color(1, 1, 1, 0.14f)); UiKit.Fill(sheen, 0, h * 0.5f, 0, 0);
            var shade = Img(plate, "Shade", _round, new Color(0, 0, 0, 0.28f)); UiKit.Fill(shade);
            float dir = home ? 1 : -1;
            var logo = Img(plate, "Logo", LogoPainter.Sprite(st, 256), Color.white);
            UiKit.Place(logo, new Vector2(home ? 0f : 1f, 0.5f), new Vector2(dir * 90, 0), new Vector2(150, 150));
            logo.GetComponent<Image>().preserveAspect = true;
            var city = TextAt(plate, new Vector2(home ? 0f : 1f, 0.5f), new Vector2(dir * 180, 26), new Vector2(330, 36), 26, home ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, new Vector2(home ? 0f : 1f, 0.5f));
            city.text = st.City.ToUpperInvariant(); city.color = new Color(1, 1, 1, 0.8f);
            var name = TextAt(plate, new Vector2(home ? 0f : 1f, 0.5f), new Vector2(dir * 180, -16), new Vector2(330, 56), 46, home ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, new Vector2(home ? 0f : 1f, 0.5f), FontStyle.BoldAndItalic);
            name.text = st.Name.ToUpperInvariant(); name.resizeTextForBestFit = true; name.resizeTextMinSize = 24; name.resizeTextMaxSize = 46;
            var sbg = Img(plate, "ScoreBg", _round, new Color(0, 0, 0, 0.42f));
            UiKit.Place(sbg, new Vector2(home ? 1f : 0f, 0.5f), new Vector2(-dir * 14, 0), new Vector2(160, h - 28), new Vector2(home ? 1f : 0f, 0.5f));
            var s = TextAt(sbg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160, h - 28), 84, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            s.text = pts.ToString(); s.color = lit ? Color.white : new Color(1, 1, 1, 0.55f);
        }

        RectTransform Card(Vector2 pos, Vector2 size, Color c)
        {
            var rt = Img(_menuGrid, "Stat", _round, c);
            UiKit.Place(rt, new Vector2(0.5f, 0.5f), pos, size);
            _cards.Add(rt.gameObject);
            return rt;
        }

        static float Rate(int made, int tries) => tries > 0 ? (float)made / tries : 0f;

        static string ClockText(double sec)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt((float)sec));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>"PASSING  J. Smith  12/18, 140 YDS" with the category in gold.</summary>
        static string Leader(string line)
        {
            int k = line.IndexOf("  ", StringComparison.Ordinal);
            if (k <= 0) return line;
            return "<color=#FFCC2E>" + line.Substring(0, k) + "</color>" + line.Substring(k);
        }
    }
}
