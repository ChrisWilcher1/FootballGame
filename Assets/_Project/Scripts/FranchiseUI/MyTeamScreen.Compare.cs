using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.Game;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.FranchiseUI
{
    /// <summary>The two pages behind a card: one player's details, and two players side by side before a swap.</summary>
    public sealed partial class MyTeamScreen
    {
        // ------------------------------------------------------------------ details

        void DrawDetails()
        {
            var p = Team.Find(_chosen); var t = p.Template;
            PageHead(t.Name, $"{t.Rarity} {t.Archetype.ToLowerInvariant()}, number {t.Number}");

            const float left = 440, top = 130, h = 730;
            var card = At(Img(_page, "Card", _round, Card), 0, top, left, h);
            DrawPhoto(card, p, left, 330);
            Fact(card, 0, "Plays", p.Spot >= 0 ? "Starting " + Lineup.NameOf(p.Spot) : "Reserve " + t.Position);
            Fact(card, 1, "Also trained at", t.Also.Length == 0 ? "None" : string.Join(", ", t.Also));
            Fact(card, 2, "Height", $"{t.HeightIn / 12} ft {t.HeightIn % 12} in");
            Fact(card, 3, "Weight", t.WeightLb + " lb");
            Fact(card, 4, "Level", p.Owned.Level.ToString());

            var box = At(Img(_page, "Ratings", _round, Card), left + 24, top, W - left - 24, h);
            float bw = W - left - 24, col = (bw - 96) / 2;
            var keys = Team.KeyRatings(p.Job);
            Text(box, 32, 18, bw - 64, 44, 28, "All ratings", Color.white);
            Text(box, 32, 18, bw - 64, 44, 24, $"Yellow names make up his overall at {JobName(p)}", Soft, TextAnchor.MiddleRight, FontStyle.Normal);
            var all = Order(p.Ratings.Keys, keys);
            int rows = (all.Count + 1) / 2;
            for (int i = 0; i < all.Count; i++)
            {
                float x = 32 + (i / rows) * (col + 32), y = 88 + (i % rows) * 100;
                int v = p.Ratings[all[i]];
                Text(box, x, y, col - 80, 40, 28, RatingName(all[i]), Array.IndexOf(keys, all[i]) >= 0 ? Gold : Color.white);
                Text(box, x + col - 80, y, 80, 40, 32, v.ToString(), v >= Top ? Gold : Color.white, TextAnchor.MiddleRight);
                Bar(box, x, y + 46, col, 12, v);
            }
            MainButtons(p);
        }

        void Fact(RectTransform card, int row, string name, string value)
        {
            float y = 352 + row * 72;
            Text(card, 24, y, 200, 56, 26, name, Soft, style: FontStyle.Normal);
            Text(card, 196, y, 220, 56, 28, value, Color.white, TextAnchor.MiddleRight);
            if (row > 0) At(Img(card, "Rule", null, Line), 24, y - 8, 392, 2);
        }

        /// <summary>The ratings behind the overall first, then the rest as the catalog lists them.</summary>
        static List<string> Order(IEnumerable<string> ratings, string[] keys)
        {
            var list = new List<string>(keys);
            foreach (var r in ratings) if (!list.Contains(r)) list.Add(r);
            return list;
        }

        void PageHead(string title, string sub)
        {
            Text(_page, 0, 0, W - 260, 58, 48, title, Color.white);
            Text(_page, 0, 60, W - 260, 36, 27, sub, Soft, style: FontStyle.Normal);
            Button(_page, W - 220, 0, 220, 84, "BACK", Btn, () => ShowCards(_defense, _bench));
        }

        // ------------------------------------------------------------------ compare and swap

        /// <summary>The job two players are compared at: the starting spot in question, or else the chosen player's own.</summary>
        static Position JobFor(PlayerInfo a, PlayerInfo b) => a.Spot >= 0 || b.Spot < 0 ? a.Job : b.Job;

        /// <summary>Everybody who can be compared with him, the swaps that help the team most first.</summary>
        List<PlayerInfo> Rivals(PlayerInfo me)
        {
            var list = Team.Players().FindAll(p =>
            {
                if (p.Id == me.Id) return false;
                var job = JobFor(me, p);
                return Team.OverallAt(p, job) != null && Team.OverallAt(me, job) != null;
            });
            var worth = new Dictionary<string, double>();
            foreach (var p in list)
            {
                var s = Team.PreviewSwap(me.Id, p.Id);
                // a reserve for a starter comes before two starters trading places, and a swap that isn't allowed comes last
                worth[p.Id] = !s.Allowed ? -1000 : (p.Spot >= 0 && me.Spot >= 0 ? -100 : 0) + s.PowerAfter - s.PowerBefore;
            }
            list.Sort((x, y) => worth[x.Id] != worth[y.Id] ? worth[y.Id].CompareTo(worth[x.Id]) : string.CompareOrdinal(x.Id, y.Id));
            return list;
        }

        void DrawCompare()
        {
            var me = Team.Find(_chosen);
            var with = Rivals(me);
            PageHead("Compare and swap", "Choose who to compare with " + me.Template.Name);
            var other = Team.Find(_other);

            const float left = 440, top = 130, h = 730;
            float rowH = Mathf.Min(112, (h + 12) / with.Count);
            for (int i = 0; i < with.Count; i++)
            {
                var p = with[i];
                bool on = p.Id == _other;
                float rh = rowH - 12;
                var row = At(Img(_page, "Pick " + p.Template.Name, _round, on ? Color.white : Btn), 0, top + i * rowH, left, rh);
                string id = p.Id;
                Clickable(row, () => ShowCompare(id));
                Text(row, 20, 0, 72, rh, 44, Team.OverallAt(p, JobFor(me, p)).ToString(), on ? Back : Color.white);
                Text(row, 100, rh / 2 - 38, left - 116, 40, 28, p.Template.Name, on ? Back : Color.white);
                Text(row, 100, rh / 2 + 2, left - 116, 32, 23, p.Spot >= 0 ? "Starting " + Lineup.NameOf(p.Spot) : "Reserve " + p.Template.Position, on ? new Color(0.25f, 0.31f, 0.42f) : Soft, style: FontStyle.Normal);
            }

            var job = JobFor(me, other);
            var keys = Team.KeyRatings(job);
            float bx = left + 24, bw = W - bx, mid = bw / 2;
            var box = At(Img(_page, "Versus", _round, Card), bx, top, bw, h);
            Side(box, me, job, 0, false);
            Side(box, other, job, bw - 480, true);
            Text(box, mid - 200, 40, 400, 40, 28, "At " + job, Soft, TextAnchor.MiddleCenter);
            At(Img(box, "Rule", null, Line), 32, 218, bw - 64, 2);

            var all = Order(me.Ratings.Keys, keys);
            all.RemoveAll(k => !other.Ratings.ContainsKey(k));
            float step = Mathf.Min(62, (h - 236) / all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                float y = 228 + i * step;
                int a = me.Ratings[all[i]], b = other.Ratings[all[i]];
                Text(box, mid - 150, y, 300, step, 27, RatingName(all[i]), Array.IndexOf(keys, all[i]) >= 0 ? Gold : Soft, TextAnchor.MiddleCenter);
                Value(box, mid - 250, y, step, a, a > b); Value(box, mid + 150, y, step, b, b > a);
                // bars grow outward from the middle
                float room = mid - 250 - 32;
                Half(box, mid - 250 - room, y + step / 2 - 6, room, a, true, a > b);
                Half(box, mid + 250, y + step / 2 - 6, room, b, false, b > a);
            }

            var swap = Team.PreviewSwap(_chosen, _other);
            double d = Math.Round(swap.PowerAfter, 1) - Math.Round(swap.PowerBefore, 1);
            if (swap.Allowed && _note == null)
            {
                string change = Math.Abs(d) < 0.05 ? "no change" : (d > 0 ? "up " : "down ") + Math.Abs(d).ToString("0.0");
                Text(_page, 0, 884, 820, 104, 30, $"Team Power after the swap: {swap.PowerAfter:0.0} ({change})", Math.Abs(d) < 0.05 ? Soft : d > 0 ? Good : Bad);
            }
            else Text(_page, 0, 884, 1000, 104, 30, _note ?? swap.Problem, Bad);
            if (swap.Allowed) Button(_page, W - 500, 884, 500, 104, "SWAP THESE TWO", Gold, ConfirmSwap, Back);
        }

        /// <summary>One player at the top of the comparison: portrait, name and his overall at the job.</summary>
        void Side(RectTransform box, PlayerInfo p, Position job, float x, bool right)
        {
            var side = At(Box(box, "Side"), x, 0, 480, 210);
            At(UiKit.Raw(side, "Portrait", _studio != null ? _studio.Of(p.Id) : null).rectTransform, right ? 480 - 236 : 6, 16, 202 * PortraitStudio.Aspect, 202);
            var align = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            float tx = right ? -36 : 256;
            Text(side, tx, 34, 260, 78, 72, Team.OverallAt(p, job).ToString(), Color.white, align);
            Text(side, tx, 112, 260, 40, 29, p.Template.Name, Color.white, align);
            Text(side, tx, 152, 260, 34, 24, p.Spot >= 0 ? "Starting " + Lineup.NameOf(p.Spot) : "Reserve " + p.Template.Position, Soft, align, FontStyle.Normal);
        }

        static void Value(RectTransform box, float x, float y, float h, int v, bool better) =>
            Text(box, x, y, 100, h, better ? 32 : 28, v.ToString(), better ? Color.white : Off, TextAnchor.MiddleCenter);

        void Half(RectTransform box, float x, float y, float w, int v, bool fromRight, bool better)
        {
            At(Img(box, "Track", null, new Color(0.16f, 0.22f, 0.33f)), x, y, w, 12);
            float f = w * Mathf.Clamp01((v - 35) / 64f);
            At(Img(box, "Fill", null, better ? Good : new Color(0.5f, 0.57f, 0.68f)), fromRight ? x + w - f : x, y, f, 12);
        }
    }
}
