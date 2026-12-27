using System;
using System.Collections;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Career;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// The career's story pages (Dec 15 final touches): how a game went, what somebody says about it and your answer, the
    /// people around you and their moods (C1), the game week before kickoff (C3), the pro combine and draft night (C4), and
    /// signature abilities (C6).
    /// </summary>
    public sealed partial class CareerScreen
    {
        static GameOutcome _revealed;   // the last game whose result page was shown

        // ------------------------------------------------------------------ after a game

        /// <summary>After a game, once: the grade, where the skill points came from, coach trust and fans, and the statement stamp.</summary>
        void ShowResult(CareerSave save, GameOutcome o) => Go("Result", 2, p =>
        {
            p.Piece(Style.Title(p.Stage, 0, 20, 700, o.Win ? "YOU WON" : "YOU LOST", 58));
            if (CareerSession.LastScore != null) p.Say(2, 74, 900, 32, CareerSession.LastScore.Substring(2).Replace(" vs ", " against the "), 26);

            var grade = p.Piece(Style.Panel(p.Stage, 0, 124, 300, 340), PieceKind.Card);
            Style.Words(grade, 20, 20, 260, 34, "Game grade", 26, MenuTone.Soft, TextAnchor.MiddleCenter);
            var letter = Style.Name(grade, 10, 86, 280, o.Letter, 190, TextAnchor.MiddleCenter, o.Grade >= 90 ? MenuTone.Star : o.Grade >= 80 ? MenuTone.Good : o.Grade >= 60 ? MenuTone.Plain : MenuTone.Bad);
            StartCoroutine(Pop(letter.rectTransform, 0.35f));

            var points = p.Box(320, 124, 510, 340);
            var n = Style.Name(points, 28, 20, 200, "+" + o.DevPoints, 90);
            StartCoroutine(CountUp(n, "+", o.DevPoints, "", 0.4f));
            Style.Words(points, 200, 38, 280, 44, "skill points", 32);
            int gradePts = o.Grade >= 90 ? 4 : o.Grade >= 80 ? 3 : o.Grade >= 70 ? 2 : o.Grade >= 60 ? 1 : 0;
            var rows = new List<(string, int)> { ("Game grade", gradePts) };
            if (o.BigPlays > 0) rows.Add(("Big plays", o.BigPlays));
            rows.Add(("Coach's ask", o.Met ? 2 : 0));
            if (o.Win) rows.Add(("Win", 1));
            if (o.DailyMet) rows.Add(("Today's rep", 1));
            for (int i = 0; i < rows.Count && i < 5; i++)
            {
                var r = Style.Band(points, 18, 112 + i * 43, 474, 40, i % 2 == 0 ? 0.055f : 0f);
                Style.Words(r, 14, 0, 300, 40, rows[i].Item1, 27);
                var add = Style.Words(r, 330, 0, 126, 40, rows[i].Item2 > 0 ? "+" + rows[i].Item2 : "–", 28, rows[i].Item2 > 0 ? MenuTone.Star : MenuTone.Dim, TextAnchor.MiddleRight, true);
                StartCoroutine(Pop(add.rectTransform, 0.6f + 0.15f * i));
            }

            var how = p.Box(850, 124, 490, 340);
            Moved(how, 26, "Coach trust", o.Trust, o.TrustDelta, 100, Plain(o.Role));
            Moved(how, 186, "Fans", save.Fans, o.FansDelta, Mathf.Max(100, save.Fans), null);

            // the statement stamp, and awards or a promotion
            var goal = p.Box(0, 480, 830, 92);
            if (o.GoalMet && o.Goal != null)
            {
                var stamp = Style.Tag(goal, 22, 14, 320, 64, "STATEMENT MADE", 38, MenuTone.Star);
                stamp.localRotation = Quaternion.Euler(0, 0, 2);
                StartCoroutine(Slam(stamp, 1.1f));
                Style.Words(goal, 366, 10, 440, 36, Plain(o.Goal.Text), 26, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(goal, 366, 46, 440, 32, Listed(o.GoalReward), 24, MenuTone.Soft);
            }
            else Style.Words(goal, 30, 0, 770, 92, "No statement this week", 28, MenuTone.Soft);
            var news = new List<string>();
            if (o.Awards != null) foreach (var a in o.Awards) news.Add(a);
            if (o.RoleUp) news.Add("Now " + o.Role);
            for (int i = 0; i < news.Count && i < 2; i++)
            {
                float h = news.Count > 1 ? 43 : 92;
                var tag = p.Piece(Style.Tag(p.Stage, 850, 480 + i * 49, 490, h, news[i].ToUpperInvariant(), news.Count > 1 ? 30 : 38, MenuTone.Star));
                StartCoroutine(Pop(tag, 1.3f + 0.3f * i));
            }

            var next = CareerStory.NextUnlock(save);
            if (save.Dev.Bank > 0 && CareerRules.CanSpendAny(save))
                p.Say(2, 588, 860, 84, Many(save.Dev.Bank, "point", "points") + " ready to spend on MY PLAYER." + (next != null ? $" Next ability: {Plain(next.Name)}, at {next.At} {MenuWords.Inside(RatingName(next.Needs))}." : ""), 26);
            p.Press(900, 588, 440, 84, "CONTINUE", MenuTone.Main, ShowHub, 46);
        }, ShowHub, 1);

        /// <summary>A number that a game changed: what it is now, by how much, and a bar that grows from what it was.</summary>
        void Moved(RectTransform box, float y, string name, int value, int delta, int most, string under)
        {
            Style.Words(box, 28, y, 250, 36, name, 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Words(box, 270, y, 90, 36, Signed(delta), 30, delta > 0 ? MenuTone.Good : delta < 0 ? MenuTone.Bad : MenuTone.Dim, TextAnchor.MiddleRight, true);
            Style.Name(box, 370, y - 1, 92, value.ToString(), 44, TextAnchor.MiddleRight);
            var fill = Style.Meter(box, 28, y + 52, 434, 14, MenuTone.Plain);
            StartCoroutine(Grow(fill, 28, y + 52, 434, 14, Mathf.Clamp01((value - delta) / (float)most), Mathf.Clamp01(value / (float)most), 0.8f));
            if (under != null) Style.Words(box, 28, y + 76, 434, 34, "Your role: " + MenuWords.Inside(under), 25, MenuTone.Soft);
        }

        static IEnumerator Grow(RectTransform fill, float x, float y, float w, float h, float from, float to, float delay)
        {
            MenuPage.At(fill, x, y, Mathf.Max(2f, w * from), h);
            for (float t = -delay; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                if (fill == null) yield break;
                if (t > 0f) MenuPage.At(fill, x, y, Mathf.Max(2f, w * Mathf.Lerp(from, to, MenuMotion.EaseOut(t / 0.6f))), h);
                yield return null;
            }
            if (fill != null) MenuPage.At(fill, x, y, Mathf.Max(2f, w * to), h);
        }

        /// <summary>Answer the waiting story moment (0 or 1, -1 skips) and go home; the buttons call this too.</summary>
        public void AnswerStory(int choice)
        {
            CareerRise.ApplyStory(CareerSession.Save, choice); CareerSession.Write(); ShowHub();
        }

        /// <summary>The story moment after a game: one line, two answers with their effect shown, or skip.</summary>
        void ShowStory(CareerSave save) => Go("Story", 3, p =>
        {
            var b = save.Story;
            bool arc = b.Id != null && b.Id.StartsWith("arc_");
            p.Piece(Style.Title(p.Stage, 0, 20, 1100, arc ? CareerStory.ArcName(save.TierNo) : "AFTER THE GAME", 58));
            p.Say(2, 74, 1000, 32, arc ? "Chapter " + (save.TierNo + 1) : "Your answer changes how people see you", 25);
            p.Press(1190, 24, 150, 84, "SKIP", MenuTone.Plain, () => AnswerStory(-1));
            var who = string.IsNullOrEmpty(b.Who) ? null : CareerStory.Get(save, b.Who);
            var box = p.Box(0, 140, 1340, 290);
            if (who != null)
            {
                Style.Image(box, 50, 30, 170, 170, PortraitPainter.Sprite(who, 192));
                Style.Words(box, 16, 204, 238, 34, who.Name, 27, MenuTone.Plain, TextAnchor.MiddleCenter, true);
                Style.Words(box, 16, 236, 238, 30, $"{Plain(CareerStory.RoleTitle(who.Role, save))}, {MenuWords.Inside(CareerStory.Mood(who))}", 22, MenuTone.Soft, TextAnchor.MiddleCenter);
            }
            float x = who != null ? 280 : 50;
            Style.Words(box, x, 30, 1290 - x, 230, b.Text, 40);
            Answer(p, 0, b.ALabel, b.AEffect); Answer(p, 1, b.BLabel, b.BEffect);
        }, () => AnswerStory(-1), 1);

        void Answer(MenuSheet p, int i, string label, string effect)
        {
            var o = p.Piece(Style.Option(p.Stage, i * 680, 454, 660, 170, false, () => AnswerStory(i)), PieceKind.Card);
            Style.Words(o, 30, 20, 600, 84, label, 34, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Words(o, 30, 108, 600, 40, Listed(effect), 26, MenuTone.Star, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ the people (C1)

        /// <summary>Everyone in your story right now, with how they feel about you.</summary>
        public void ShowPeople()
        {
            var save = CareerSession.Save;
            Go("People", 2, p =>
            {
                p.Head("PEOPLE", "How the people in your story feel about you. Your answers after games change it.");
                var cast = CareerStory.Cast(save);
                const float gap = 16;
                float w = Mathf.Min(300, (1340 - (cast.Count - 1) * gap) / cast.Count), from = (1340 - cast.Count * w - (cast.Count - 1) * gap) * 0.5f, face = Mathf.Min(190, w - 50);
                for (int i = 0; i < cast.Count; i++)
                {
                    var m = cast[i];
                    var card = p.Piece(Style.Panel(p.Stage, from + i * (w + gap), 140, w, 480), PieceKind.Card);
                    Style.Words(card, 10, 18, w - 20, 34, Plain(CareerStory.RoleTitle(m.Role, save)), 25, MenuTone.Soft, TextAnchor.MiddleCenter);
                    Style.Image(card, (w - face) * 0.5f, 64, face, face, PortraitPainter.Sprite(m, 192));
                    Style.Words(card, 10, 274, w - 20, 32, m.First, 26, MenuTone.Soft, TextAnchor.MiddleCenter);
                    Style.Name(card, 10, 306, w - 20, m.Last, 42, TextAnchor.MiddleCenter);
                    Style.Bar(card, 34, 378, w - 68, 12, Mathf.InverseLerp(-10, 10, m.Mood));
                    Style.Words(card, 10, 408, w - 20, 40, Plain(CareerStory.Mood(m)), 29, m.Mood >= 2 ? MenuTone.Good : m.Mood <= -2 ? MenuTone.Bad : MenuTone.Plain, TextAnchor.MiddleCenter, true);
                }
            }, ShowHub);
        }

        // ------------------------------------------------------------------ the week (C3)

        /// <summary>Before kickoff: the opponent, their best player at your matchup, this week's two goals, and the level.</summary>
        public void ShowWeek()
        {
            var save = CareerSession.Save;
            var card = CareerStory.Week(save);
            if (card == null) { ShowHub(); return; }
            var ng = CareerRules.Next(save);
            var L = save.League;
            Go("Week", 2, p =>
            {
                p.Head(card.Headline, $"{(ng.Home ? "Against the" : "At the")} {card.Opp}, {CareerTeams.VenueFor(L, ng.Home ? 0 : ng.Opp).Name}");
                var table = CareerRules.Standings(L);
                Side(p, L, table, 0, 0); Side(p, L, table, ng.Opp, 1);
                p.Piece(Style.Title(p.Stage, 620, 158, 100, "VS", 60, TextAnchor.MiddleCenter));

                // you against their best at your spot
                var mu = p.Box(0, 268, 420, 292);
                Style.Words(mu, 20, 10, 380, 34, "Your matchup", 25, MenuTone.Soft, TextAnchor.MiddleCenter);
                int mine = MyOvr(save);
                var me = new CastMember { Role = "you", Skin = FaceFor[Mathf.Abs(save.Player.Skin) % FaceFor.Length], Hair = (int)(Hash(save.Player.Last) % 5u), Shirt = 0 };
                // the rival star is one of YOUR PEOPLE: same face here as on that page
                CastMember known = null;
                if (save.Cast != null) foreach (var c in save.Cast) if (c.Name == card.StarName) known = c;
                var star = known ?? new CastMember { Role = "star", Skin = (int)(Hash(card.StarName) % 4u), Hair = (int)(Hash(card.StarName) >> 4) % 5, Shirt = (int)(Hash(card.StarName) >> 8) % 6 };
                Man(mu, 0, me, save.Player.First.Substring(0, 1) + ". " + save.Player.Last, save.Player.Pos.ToString(), mine, mine >= card.StarOvr);
                Man(mu, 1, star, card.StarName, card.StarPos, card.StarOvr, card.StarOvr > mine);

                // who's talking, what they said, and the two things to do this week
                var sp = p.Box(440, 268, 900, 292);
                var who = CareerStory.Get(save, card.Who) ?? CareerStory.Get(save, "poscoach");
                if (who != null)
                {
                    Style.Image(sp, 26, 18, 108, 108, PortraitPainter.Sprite(who, 128));
                    Style.Words(sp, 152, 14, 720, 32, $"{who.Name}, {MenuWords.Inside(CareerStory.RoleTitle(who.Role, save))}", 25, MenuTone.Soft);
                }
                Style.Words(sp, 152, 46, 720, 80, "“" + card.Story + "”", 30);
                var ask = CareerRules.ChallengeFor(save.Player.Pos, save.Games);
                Goal(sp, 20, "Make a statement", card.Goal.Text, Listed(card.Reward));
                Goal(sp, 458, "Coach's ask", ask.Text, "+2 skill points");

                string[] levels = { "ROOKIE", "PRO", "ALL-PRO" };
                p.Press(0, 580, 250, 92, levels[(int)GameSetup.Difficulty], MenuTone.Plain, () => { GameSetup.Difficulty = (Difficulty)(((int)GameSetup.Difficulty + 1) % 3); ShowWeek(); });
                var ab = CareerStory.Active(save);
                p.Say(270, 580, 580, 46, "Opponent level. Tap to change it.", 24);
                p.Say(270, 622, 580, 46, Many(CareerRise.FeaturedCount(save), "featured play", "featured plays") + (ab != null ? ", ability: " + Plain(ab.Name) : ""), 24);
                p.Press(860, 580, 480, 92, "KICK OFF", MenuTone.Main, KickOff, 62);
            }, ShowHub);
        }

        /// <summary>The portrait whose skin is nearest to each of the tones you can pick: the tones run dark to light with the darkest one last, the portraits light to dark.</summary>
        static readonly int[] FaceFor = { 3, 3, 2, 2, 1, 0, 3 };

        void Side(MenuSheet p, LeagueSeason L, List<Standing> table, int club, int side)
        {
            var style = CareerTeams.StyleFor(L, club);
            var box = p.Piece(Style.Panel(p.Stage, side * 730, 124, 610, 128), PieceKind.Card);
            Style.Paint(box, LogoPainter.C(style.Primary), LogoPainter.C(style.Secondary));
            Style.Image(box, side == 0 ? 22 : 480, 10, 108, 108, LogoPainter.Sprite(style, 256));
            int rank = 0; Standing rec = null;
            for (int i = 0; i < table.Count; i++) if (table[i].Id == club) { rank = i + 1; rec = table[i]; }
            var align = side == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            float x = side == 0 ? 150 : 28;
            Style.Name(box, x, 26, 432, FullName(style), 42, align);
            Style.Words(box, x, 70, 432, 34, $"Overall {TeamOverall(CareerSession.Save, club)}" + (rec == null ? "" : $", {rec.W}-{rec.L}" + (rec.W + rec.L > 0 ? $", number {rank} in the table" : "")), 25, MenuTone.Plain, align);
        }

        void Man(RectTransform box, int side, CastMember face, string name, string job, int overall, bool better)
        {
            float x = 10 + side * 200;
            Style.Image(box, x + 45, 48, 110, 110, PortraitPainter.Sprite(face, 128));
            Style.Words(box, x, 164, 200, 32, name, 25, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Name(box, x, 200, 200, overall.ToString(), 58, TextAnchor.MiddleCenter, better ? MenuTone.Star : MenuTone.Plain);
            Style.Words(box, x, 252, 200, 28, job, 23, MenuTone.Soft, TextAnchor.MiddleCenter);
        }

        void Goal(RectTransform box, float x, string head, string text, string reward)
        {
            var t = Style.Band(box, x, 138, 422, 138, 0.07f);
            Style.Words(t, 20, 8, 382, 30, head, 24, MenuTone.Soft);
            Style.Words(t, 20, 38, 382, 58, Plain(text), 30, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Words(t, 20, 100, 382, 30, reward, 24, MenuTone.Star);
        }

        /// <summary>Your overall: the ratings your position is judged on.</summary>
        static int MyOvr(CareerSave save)
        {
            var keys = CareerRules.KeyRatings(save.Player.Pos);
            int sum = 0, n = 0;
            foreach (var k in keys) { var v = CareerRules.RatingOf(save, k); if (v.HasValue) { sum += v.Value; n++; } }
            return n > 0 ? Mathf.RoundToInt(sum / (float)n) : 60;
        }

        static uint Hash(string s) { uint h = 2166136261u; foreach (char c in s ?? "") { h ^= c; h *= 16777619u; } return h; }

        // ------------------------------------------------------------------ the combine and draft night (C4)

        int _combineEvent;
        readonly double[] _combineTaps = new double[3];
        const float Track = 1000;
        RectTransform _needle;
        Text _combineMsg;
        float _needleT;
        bool _needleRun;

        /// <summary>The pro combine: three events, each one timing tap (stop the needle in the bright part).</summary>
        public void ShowCombine() { _combineEvent = 0; CombineEvent(CareerSession.Save); }

        static string EventName(CareerSave save, int i) => i == 0 ? "40-YARD DASH" : i == 1 ? CareerStory.DrillName(save.Player.Pos) : CareerStory.PosDrillName(save.Player.Pos);

        void CombineEvent(CareerSave save)
        {
            Go("Combine " + _combineEvent, 2 + _combineEvent, p =>
            {
                p.Piece(Style.Title(p.Stage, 0, 20, 900, "PRO COMBINE", 58));
                p.Say(2, 74, 900, 32, $"Event {_combineEvent + 1} of 3", 25);
                var box = p.Box(0, 136, 1340, 330);
                Style.Name(box, 40, 36, 1260, EventName(save, _combineEvent), 72, TextAnchor.MiddleCenter);
                Style.Words(box, 40, 112, 1260, 40, _combineEvent == 0 ? "Tap when the needle is on the gold for a clean start" : "Tap on the gold. Your ratings do the rest.", 28, MenuTone.Soft, TextAnchor.MiddleCenter);
                Style.Band(box, 170, 176, Track, 50, 0.13f);
                Style.Tag(box, 170 + Track * 0.5f - 55, 176, 110, 50, "", 20, MenuTone.Star);
                _needle = Style.Tag(box, 165, 164, 10, 74, "", 20, MenuTone.Chosen);
                _combineMsg = Style.Words(box, 40, 256, 1260, 50, "", 38, MenuTone.Plain, TextAnchor.MiddleCenter, true);
                p.Press(370, 500, 600, 150, "TAP", MenuTone.Main, () => CombineTap(save), 100);
            }, () => { }, 1);
            _needleT = 0; _needleRun = true;
        }

        float NeedleX => Mathf.PingPong(_needleT * (1.1f + 0.35f * _combineEvent), 1f);

        void Update()
        {
            if (!_needleRun || _needle == null) return;
            _needleT += Time.unscaledDeltaTime;
            MenuPage.At(_needle, 165 + NeedleX * Track, 164, 10, 74);
        }

        /// <summary>Tap the combine button now (tests and captures).</summary>
        public void CombineTapNow() => CombineTap(CareerSession.Save);

        void CombineTap(CareerSave save)
        {
            if (!_needleRun) return;
            _needleRun = false;
            double off = Mathf.Abs(NeedleX - 0.5f) * 2;           // 0 dead center, 1 at the ends
            double tap = 1 - Mathf.Clamp01((float)off * 1.6f);
            _combineTaps[_combineEvent] = tap;
            string how = tap > 0.85 ? "Perfect!" : tap > 0.6 ? "Good" : tap > 0.3 ? "Okay" : "Slow start";
            _combineMsg.text = _combineEvent == 0 ? $"{how.TrimEnd('!')}: {CareerStory.FortyTime(save, tap):0.00} seconds" : how;
            StartCoroutine(NextEventSoon(save));
        }

        IEnumerator NextEventSoon(CareerSave save)
        {
            yield return new WaitForSecondsRealtime(1.3f);
            _combineEvent++;
            if (_combineEvent < 3) { CombineEvent(save); yield break; }
            CareerStory.RunCombine(save, _combineTaps[0], _combineTaps[1], _combineTaps[2]);
            CareerSession.Write();
            ShowCombineResults(save);
        }

        void ShowCombineResults(CareerSave save) => Go("Combine results", 5, p =>
        {
            var c = save.Combine;
            p.Piece(Style.Title(p.Stage, 0, 20, 900, "COMBINE RESULTS", 58));
            p.Say(2, 74, 900, 32, $"Combine grade {CareerRules.Letter(c.Grade)}, {c.Grade} out of 100", 26);
            string[] vals = { c.Forty.ToString("0.00"), c.Drill.ToString(), c.PosDrill.ToString() };
            for (int i = 0; i < 3; i++)
            {
                var b = p.Piece(Style.Panel(p.Stage, i * 452, 150, 436, 330), PieceKind.Card);
                Style.Words(b, 20, 30, 396, 40, Plain(EventName(save, i)), 30, MenuTone.Soft, TextAnchor.MiddleCenter);
                var v = Style.Name(b, 20, 110, 396, vals[i], 130, TextAnchor.MiddleCenter);
                Style.Words(b, 20, 254, 396, 36, i == 0 ? "seconds" : "out of 100", 26, MenuTone.Soft, TextAnchor.MiddleCenter);
                StartCoroutine(Pop(v.rectTransform, 0.4f + 0.25f * i));
            }
            p.Press(800, 540, 540, 120, "DRAFT NIGHT", MenuTone.Main, ShowDraft, 68);
        }, ShowHub);

        /// <summary>Draft night: the teams on the clock before you, then your name.</summary>
        public void ShowDraft()
        {
            var save = CareerSession.Save;
            var d = save.Draft != null && save.Draft.Done ? save.Draft : CareerStory.RunDraft(save);
            CareerSession.Write();
            Go("Draft", 6, p =>
            {
                p.Piece(Style.Title(p.Stage, 0, 20, 900, "DRAFT NIGHT", 58));
                p.Say(2, 74, 900, 32, "Round " + d.Round, 26);
                StartCoroutine(DraftRoll(p, p.Box(0, 124, 560, 548), save, d));
            }, () => { });
        }

        static readonly string[] DraftPos = { "WR", "CB", "QB", "DL", "RB", "S", "LB", "TE" };

        IEnumerator DraftRoll(MenuSheet p, RectTransform list, CareerSave save, DraftResult d)
        {
            Style.Words(list, 28, 12, 500, 34, "The board", 25, MenuTone.Soft);
            yield return new WaitForSecondsRealtime(0.7f);   // the page comes in first
            int shown = Mathf.Min(d.Before.Count, 9), start = d.Before.Count - shown, teams = League.Teams.Length;
            for (int i = 0; i < shown; i++)
            {
                if (list == null) yield break;
                int overall = start + i + 1;
                var t = League.Teams[d.Before[start + i]];
                // numbered like your pick ("pick 3 of round 2"), not the overall number
                var row = Style.Band(list, 16, 50 + i * 54, 528, 50, i % 2 == 0 ? 0.055f : 0f);
                Style.Words(row, 14, 0, 90, 50, $"{(overall - 1) / teams + 1}-{(overall - 1) % teams + 1}", 25, MenuTone.Soft);
                Style.Words(row, 100, 0, 350, 50, FullName(t), 27);
                Style.Words(row, 450, 0, 60, 50, DraftPos[overall % DraftPos.Length], 25, MenuTone.Soft, TextAnchor.MiddleRight);
                StartCoroutine(Pop(row, 0));
                yield return new WaitForSecondsRealtime(0.45f);
            }
            yield return new WaitForSecondsRealtime(0.6f);
            if (list == null) yield break;
            var team = League.Teams[d.Team];
            var card = Style.Panel(p.Stage, 584, 124, 756, 440);
            Style.Paint(card, LogoPainter.C(team.Primary), LogoPainter.C(team.Secondary));
            if (d.TradeUp) Style.Words(card, 20, 14, 716, 34, "A trade! They moved up to get you.", 27, MenuTone.Star, TextAnchor.MiddleCenter, true);
            Style.Words(card, 20, 48, 716, 34, $"With pick {d.Pick} of round {d.Round}, the", 27, MenuTone.Plain, TextAnchor.MiddleCenter);
            Style.Image(card, 293, 86, 170, 170, LogoPainter.Sprite(team, 256));
            Style.Name(card, 20, 266, 716, FullName(team), 46, TextAnchor.MiddleCenter);
            Style.Words(card, 20, 310, 716, 34, "select", 27, MenuTone.Plain, TextAnchor.MiddleCenter);
            Style.Name(card, 20, 348, 716, save.Player.First + " " + save.Player.Last, 76, TextAnchor.MiddleCenter);
            StartCoroutine(Pop(card, 0));
            yield return new WaitForSecondsRealtime(0.8f);
            if (list != null) StartCoroutine(Pop((RectTransform)Style.Button(p.Stage, 584, 580, 756, 92, "START PRO CAREER", MenuTone.Main, StartNextSeason, 60).transform, 0));
        }

        IEnumerator Pop(RectTransform rt, float delay)
        {
            if (rt == null) yield break;
            rt.localScale = Vector3.zero;
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            for (float t = 0; t < 0.35f && rt != null; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.35f;
                rt.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(k * Mathf.PI)) * Mathf.Min(1f, k * 2.2f);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        IEnumerator CountUp(Text t, string prefix, int to, string suffix, float delay)
        {
            if (t == null) yield break;
            t.text = prefix + "0" + suffix;
            yield return new WaitForSecondsRealtime(delay);
            for (float x = 0; x < 0.8f && t != null; x += Time.unscaledDeltaTime)
            {
                t.text = prefix + Mathf.RoundToInt(to * x / 0.8f) + suffix;
                yield return null;
            }
            if (t != null) t.text = prefix + to + suffix;
        }

        IEnumerator Slam(RectTransform rt, float delay)
        {
            rt.localScale = Vector3.zero;
            yield return new WaitForSecondsRealtime(delay);
            for (float t = 0; t < 0.2f && rt != null; t += Time.unscaledDeltaTime)
            {
                rt.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, t / 0.2f);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
            Haptics.Selection();
        }

        // ------------------------------------------------------------------ abilities (C6)

        public void ShowAbilities()
        {
            var save = CareerSession.Save;
            Go("Abilities", 3, p =>
            {
                p.Head("SIGNATURE ABILITIES", "Raise a rating to the mark to earn one. The one you use boosts you in games.");
                var all = CareerStory.Abilities(save.Player.Pos);
                var act = CareerStory.Active(save);
                for (int i = 0; i < all.Length; i++)
                {
                    var a = all[i];
                    bool open = CareerStory.Unlocked(save, a), on = act != null && act.Id == a.Id;
                    var b = p.Piece(Style.Panel(p.Stage, i * 452, 136, 436, 470), PieceKind.Card);
                    Style.Name(b, 24, 34, 388, a.Name, 54, TextAnchor.MiddleCenter, open ? MenuTone.Plain : MenuTone.Soft);
                    Style.Words(b, 28, 100, 380, 110, a.Text, 28, open ? MenuTone.Plain : MenuTone.Soft, TextAnchor.MiddleCenter);
                    Style.Words(b, 28, 218, 380, 66, Plain(Perk(a)), 27, MenuTone.Star, TextAnchor.MiddleCenter, true);
                    int have = CareerRules.RatingOf(save, a.Needs) ?? 70;
                    if (!open)
                    {
                        Style.Bar(b, 48, 320, 340, 12, Mathf.InverseLerp(60, a.At, have));
                        Style.Words(b, 28, 344, 380, 70, $"Needs {a.At} {MenuWords.Inside(RatingName(a.Needs))}, now {have}", 26, MenuTone.Soft, TextAnchor.MiddleCenter);
                    }
                    else Style.Button(b, 48, 356, 340, 84, on ? "IN USE" : "USE THIS", on ? MenuTone.Chosen : MenuTone.Plain, () => { CareerStory.SetActive(save, a.Id); CareerSession.Write(); ShowAbilities(); }, 40);
                }
            }, ShowPlayer);
        }

        /// <summary>A rating you raised earned you an ability.</summary>
        void ShowUnlock(CareerSave save, Ability a) => Go("Unlocked", 3, p =>
        {
            p.Piece(Style.Title(p.Stage, 0, 40, 1340, "ABILITY UNLOCKED", 58, TextAnchor.MiddleCenter));
            var box = p.Piece(Style.Panel(p.Stage, 170, 136, 1000, 360), PieceKind.Card);
            var big = Style.Name(box, 30, 50, 940, a.Name, 120, TextAnchor.MiddleCenter, MenuTone.Star);
            StartCoroutine(Pop(big.rectTransform, 0.4f));
            Style.Words(box, 60, 180, 880, 44, a.Text, 32, MenuTone.Plain, TextAnchor.MiddleCenter);
            Style.Words(box, 60, 228, 880, 40, Plain(Perk(a)), 30, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Words(box, 60, 290, 880, 40, CareerStory.Active(save)?.Id == a.Id ? "It's on for your next game." : "Turn it on under SEE ABILITIES.", 27, MenuTone.Soft, TextAnchor.MiddleCenter);
            p.Press(450, 540, 440, 110, "CONTINUE", MenuTone.Main, ShowPlayer, 60);
        }, ShowPlayer);
    }
}
