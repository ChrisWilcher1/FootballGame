using System.Collections;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Sim.Career;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// The career's story screens (Dec 15 final touches): the people around you with their faces and moods (C1),
    /// the game week card before kickoff (C3), the pro combine and draft night (C4), awards in the trophy room (C5),
    /// signature abilities (C6) and the level-up reveal after a game or a development point (C8).
    /// </summary>
    public sealed partial class CareerScreen
    {
        static GameOutcome _revealed;   // the last game whose post-game reveal was shown

        // ------------------------------------------------------------------ C1 cast

        /// <summary>The speaker's face, name and role at the top-left of a story moment.</summary>
        void Speaker(RectTransform box, CareerSave save, string who)
        {
            var m = CareerStory.Get(save, who);
            if (m == null) return;
            var face = Img(box, "Face", PortraitPainter.Sprite(m, 128), Color.white);
            UiKit.Place(face, new Vector2(0f, 1f), new Vector2(100, -90), new Vector2(120, 120));
            Label(box, new Vector2(0f, 1f), new Vector2(330, -72), new Vector2(360, 34), 28, m.Name.ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0f, 1f), new Vector2(330, -104), new Vector2(360, 26), 20, CareerStory.RoleTitle(m.Role, save) + "  ·  " + CareerStory.Mood(m), Soft, TextAnchor.MiddleLeft);
        }

        /// <summary>Everyone in your story right now, with how they feel about you.</summary>
        public void ShowPeople()
        {
            var save = CareerSession.Save;
            var p = NewPage();
            PageHead(p, 5, "THE PEOPLE IN YOUR STORY AND HOW THEY FEEL ABOUT YOU  ·  YOUR ANSWERS AFTER GAMES MOVE THEM");
            var cast = CareerStory.Cast(save);
            int n = cast.Count;
            for (int i = 0; i < n; i++)
            {
                var m = cast[i];
                float x = (i - (n - 1) / 2f) * 340;
                var card = Img(p, "Person", _round, Panel);
                UiKit.Place(card, new Vector2(0.5f, 0.5f), new Vector2(x, -80), new Vector2(320, 520));
                var band = Img(card, "Role", _slant, Gold); UiKit.Place(band, new Vector2(0.5f, 1f), new Vector2(0, -26), new Vector2(300, 46));
                var bandT = Label(band, new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(280, 40), 20, CareerStory.RoleTitle(m.Role, save), Ink, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                bandT.GetComponent<Shadow>().enabled = false;
                var ring = Img(card, "Ring", _circle, MoodColor(m.Mood)); UiKit.Place(ring, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(206, 206));
                var face = Img(ring, "Face", PortraitPainter.Sprite(m, 192), Color.white);
                UiKit.Place(face, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190, 190));
                Label(card, new Vector2(0.5f, 1f), new Vector2(0, -292), new Vector2(300, 30), 24, m.First.ToUpperInvariant(), Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                Label(card, new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(300, 40), 36, m.Last.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                // mood meter, -10..10
                var track = Img(card, "Mood", _round, new Color(1, 1, 1, 0.1f)); UiKit.Place(track, new Vector2(0.5f, 1f), new Vector2(0, -400), new Vector2(240, 12));
                float f = Mathf.InverseLerp(-10, 10, m.Mood);
                var fill = Img(track, "Fill", _round, Color.Lerp(new Color(0.85f, 0.3f, 0.25f), new Color(0.3f, 0.85f, 0.45f), f));
                fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(Mathf.Max(0.05f, f), 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
                Label(card, new Vector2(0.5f, 1f), new Vector2(0, -445), new Vector2(300, 34), 28, CareerStory.Mood(m), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            }
        }

        // ------------------------------------------------------------------ C3 game week card

        /// <summary>The card before kickoff: the opponent, their best player at your matchup and this week's story goal.</summary>
        public void ShowWeek()
        {
            var save = CareerSession.Save;
            var card = CareerStory.Week(save);
            if (card == null) { ShowHub(); return; }
            var ng = CareerRules.Next(save);
            var L = save.League;
            var p = NewPage();
            Title(p, card.Headline, (ng.Home ? "VS  " : "AT  ") + card.Opp.ToUpperInvariant() + "  ·  " + CareerTeams.VenueFor(L, ng.Home ? 0 : ng.Opp).Name.ToUpperInvariant());

            // tale of the tape: your club, VS, theirs
            var st = CareerRules.Standings(L);
            var tape = Img(p, "Tape", _round, Panel);
            UiKit.Place(tape, new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(1740, 170));
            TapeSide(tape, L, st, 0, -1);
            TapeSide(tape, L, st, ng.Opp, 1);
            var vs = Img(tape, "VS", _circle, Gold); UiKit.Place(vs, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 110));
            var vsT = Label(vs, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(110, 80), 46, "VS", Ink, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            vsT.GetComponent<Shadow>().enabled = false;

            // the matchup: you against their best at your spot
            var mu = Img(p, "Matchup", _round, Panel);
            UiKit.Place(mu, new Vector2(0.5f, 1f), new Vector2(-590, -640), new Vector2(560, 400));
            Label(mu, new Vector2(0.5f, 1f), new Vector2(0, -36), new Vector2(520, 30), 24, "THE MATCHUP", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            int myOvr = MyOvr(save);
            var me = new CastMember { Role = "you", Skin = Mathf.Clamp(save.Player.Skin * 4 / Mathf.Max(1, Uniform.ToneCount), 0, 3), Hair = (int)(Hash(save.Player.Last) % 5u), Shirt = 0 };
            // the rival star is one of YOUR PEOPLE: same face here as on that page
            CastMember known = null;
            if (save.Cast != null) foreach (var c in save.Cast) if (c.Name == card.StarName) known = c;
            var star = known ?? new CastMember { Role = "star", Skin = (int)(Hash(card.StarName) % 4u), Hair = (int)(Hash(card.StarName) >> 4) % 5, Shirt = (int)(Hash(card.StarName) >> 8) % 6 };
            MatchupSide(mu, me, (save.Player.First.Substring(0, 1) + ". " + save.Player.Last).ToUpperInvariant(), save.Player.Pos.ToString(), myOvr, myOvr >= card.StarOvr, -130);
            MatchupSide(mu, star, card.StarName.ToUpperInvariant(), card.StarPos, card.StarOvr, card.StarOvr > myOvr, 130);
            var div = Img(mu, "Div", _slant, Gold); UiKit.Place(div, new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(6, 220));

            // the story: who's talking, what they said, and the two things to do this week
            var sp = Img(p, "Story", _round, Panel);
            UiKit.Place(sp, new Vector2(0.5f, 1f), new Vector2(290, -640), new Vector2(1160, 400));
            var who = CareerStory.Get(save, card.Who) ?? CareerStory.Get(save, "poscoach");
            if (who != null)
            {
                var ring = Img(sp, "Ring", _circle, MoodColor(who.Mood)); UiKit.Place(ring, new Vector2(0f, 1f), new Vector2(110, -110), new Vector2(150, 150));
                var face = Img(ring, "Face", PortraitPainter.Sprite(who, 128), Color.white); UiKit.Place(face, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(132, 132));
                Label(sp, new Vector2(0f, 1f), new Vector2(110, -208), new Vector2(200, 26), 20, who.Last.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            }
            Label(sp, new Vector2(0f, 1f), new Vector2(230 + 430, -54), new Vector2(860, 26), 20,
                (who != null ? CareerStory.RoleTitle(who.Role, save) + "  ·  " : "") + "CHAPTER " + (save.TierNo + 1) + "  ·  " + CareerStory.ArcName(save.TierNo), Gold, TextAnchor.MiddleLeft);
            var bub = Img(sp, "Quote", _round, new Color(1, 1, 1, 0.07f)); UiKit.Place(bub, new Vector2(0f, 1f), new Vector2(230 + 430, -128), new Vector2(860, 104));
            Label(bub, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 96), 30, "“" + card.Story + "”", Color.white, TextAnchor.MiddleLeft, FontStyle.Italic);
            var ch = CareerRules.ChallengeFor(save.Player.Pos, save.Games);
            Objective(sp, -285, "MAKE A STATEMENT", card.Goal.Text, card.Reward, Gold, new Color(1, 0.8f, 0.18f, 0.14f), Gold);
            Objective(sp, 285, "COACH'S ASK", ch.Text, "DO IT: +2 SKILL POINTS", Sel, new Color(0.25f, 0.5f, 1f, 0.18f), new Color(0.55f, 0.75f, 1f));

            var ab = CareerStory.Active(save);
            Label(p, new Vector2(0.5f, 0f), new Vector2(0, 175), new Vector2(1600, 30), 22,
                (ab != null ? "SIGNATURE: " + ab.Name + "  ·  " : "") + CareerRise.Role(save.Trust) + "  ·  " + CareerRise.FeaturedCount(save) + " FEATURED PLAYS", Soft);
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, ShowHub);
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(520, 110), "KICK OFF", 56, Gold, PlayGame, Ink);
            string[] diffs = { "ROOKIE", "PRO", "ALL-PRO" };
            Button(p, new Vector2(1f, 0f), new Vector2(-240, 80), new Vector2(340, 70), "DIFFICULTY: " + diffs[(int)GameSetup.Difficulty], 26, Btn,
                () => { GameSetup.Difficulty = (Difficulty)(((int)GameSetup.Difficulty + 1) % 3); ShowWeek(); });
        }

        void TapeSide(RectTransform tape, LeagueSeason L, List<Standing> st, int club, int side)
        {
            var style = CareerTeams.StyleFor(L, club);
            var lg = Img(tape, "Logo", LogoPainter.Sprite(style, 256), Color.white);
            UiKit.Place(lg, new Vector2(0.5f, 0.5f), new Vector2(side * 785, 0), new Vector2(130, 130)); lg.GetComponent<Image>().preserveAspect = true;
            var align = side < 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            float x = side * 400;   // the name's inner edge clears the logo
            Label(tape, new Vector2(0.5f, 0.5f), new Vector2(x, 34), new Vector2(560, 50), 40, (style.City + " " + style.Name).ToUpperInvariant(), Color.white, align, FontStyle.BoldAndItalic);
            int rank = 0; Standing rec = null;
            for (int i = 0; i < st.Count; i++) if (st[i].Id == club) { rank = i + 1; rec = st[i]; }
            Label(tape, new Vector2(0.5f, 0.5f), new Vector2(x, -6), new Vector2(560, 30), 22, rec != null ? $"{rec.W}-{rec.L}  ·  #{rank} IN THE STANDINGS" : "", Soft, align);
            int ovr = L.Teams[club].Str;
            var track = Img(tape, "Ovr", _round, new Color(1, 1, 1, 0.1f));
            UiKit.Place(track, new Vector2(0.5f, 0.5f), new Vector2(x + side * -140, -46), new Vector2(280, 10));
            float f = Mathf.InverseLerp(40, 99, ovr);
            var fill = Img(track, "Fill", _round, side < 0 ? Gold : Soft);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(Mathf.Max(0.05f, f), 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            Label(tape, new Vector2(0.5f, 0.5f), new Vector2(x + side * 80, -46), new Vector2(150, 26), 20, "TEAM OVR " + ovr, Soft, align);
        }

        void MatchupSide(RectTransform mu, CastMember face, string name, string pos, int ovr, bool better, float x)
        {
            var f = Img(mu, "Face", PortraitPainter.Sprite(face, 128), Color.white);
            UiKit.Place(f, new Vector2(0.5f, 1f), new Vector2(x, -150), new Vector2(150, 150));
            Label(mu, new Vector2(0.5f, 1f), new Vector2(x, -248), new Vector2(250, 32), 24, name, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(mu, new Vector2(0.5f, 1f), new Vector2(x, -278), new Vector2(250, 26), 20, pos, Soft);
            Label(mu, new Vector2(0.5f, 1f), new Vector2(x, -330), new Vector2(250, 70), 64, ovr.ToString(), better ? Gold : Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        }

        void Objective(RectTransform parent, float x, string head, string text, string reward, Color edge, Color bg, Color headColor)
        {
            var t = Img(parent, head, _round, bg);
            UiKit.Place(t, new Vector2(0.5f, 1f), new Vector2(x, -300), new Vector2(540, 150));
            var e = Img(t, "Edge", null, edge); e.anchorMin = new Vector2(0, 0.08f); e.anchorMax = new Vector2(0, 0.92f); e.sizeDelta = new Vector2(8, 0); e.anchoredPosition = new Vector2(10, 0);
            Label(t, new Vector2(0.5f, 1f), new Vector2(10, -28), new Vector2(500, 28), 22, head, headColor, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(t, new Vector2(0.5f, 0.5f), new Vector2(10, 2), new Vector2(500, 70), 32, text.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(t, new Vector2(0.5f, 0f), new Vector2(10, 24), new Vector2(500, 28), 22, reward, Soft);
        }

        static Color MoodColor(int mood) => Color.Lerp(new Color(0.85f, 0.3f, 0.25f), new Color(0.3f, 0.85f, 0.45f), Mathf.InverseLerp(-10, 10, mood));

        static int MyOvr(CareerSave save)
        {
            var keys = CareerRules.KeyRatings(save.Player.Pos);
            int sum = 0, n = 0;
            foreach (var k in keys) { var v = CareerRules.RatingOf(save, k); if (v.HasValue) { sum += v.Value; n++; } }
            return n > 0 ? Mathf.RoundToInt(sum / (float)n) : 60;
        }

        static uint Hash(string s) { uint h = 2166136261u; foreach (char c in s ?? "") { h ^= c; h *= 16777619u; } return h; }

        // ------------------------------------------------------------------ C4 combine and draft night

        int _combineEvent;
        readonly double[] _combineTaps = new double[3];
        RectTransform _needle, _zone;
        Text _combineMsg;
        float _needleT;
        bool _needleRun;

        /// <summary>The pro combine: three events, each one timing tap (stop the needle in the gold).</summary>
        public void ShowCombine()
        {
            var save = CareerSession.Save;
            _combineEvent = 0;
            CombineEvent(save);
        }

        string EventName(CareerSave save, int i) => i == 0 ? "40-YARD DASH" : i == 1 ? CareerStory.DrillName(save.Player.Pos) : CareerStory.PosDrillName(save.Player.Pos);

        void CombineEvent(CareerSave save)
        {
            var p = NewPage();
            Title(p, "PRO COMBINE", "EVENT " + (_combineEvent + 1) + " OF 3  ·  " + EventName(save, _combineEvent));
            var box = Img(p, "Event", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1300, 460));
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(1200, 50), 44, EventName(save, _combineEvent), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -115), new Vector2(1200, 32), 24,
                _combineEvent == 0 ? "TAP WHEN THE NEEDLE HITS THE GOLD FOR A CLEAN START" : "TAP IN THE GOLD: YOUR RATINGS DO THE REST", Soft);
            var track = Img(box, "Track", _round, new Color(1, 1, 1, 0.1f)); UiKit.Place(track, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1000, 46));
            _zone = Img(track, "Zone", _round, new Color(1, 0.8f, 0.18f, 0.85f)); UiKit.Place(_zone, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 46));
            _needle = Img(track, "Needle", null, Color.white); UiKit.Place(_needle, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10, 74));
            _combineMsg = Label(box, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(1200, 40), 32, "", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            _needleT = 0; _needleRun = true;
            var tap = Button(p, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(460, 110), "TAP", 60, Gold, () => CombineTap(save), Ink);
        }

        float NeedleX => Mathf.PingPong(_needleT * (1.1f + 0.35f * _combineEvent), 1f);

        void Update()
        {
            if (_needleRun && _needle != null)
            {
                _needleT += Time.unscaledDeltaTime;
                _needle.anchoredPosition = new Vector2(NeedleX * 1000f, 0);
            }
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
            _combineMsg.text = tap > 0.85 ? "PERFECT!" : tap > 0.6 ? "GOOD" : tap > 0.3 ? "OKAY" : "SLOW START";
            if (_combineEvent == 0) _combineMsg.text += "   ·   " + CareerStory.FortyTime(save, tap).ToString("0.00") + " SECONDS";
            StartCoroutine(NextEventSoon(save));
        }

        IEnumerator NextEventSoon(CareerSave save)
        {
            yield return new WaitForSecondsRealtime(1.3f);
            _combineEvent++;
            if (_combineEvent < 3) { CombineEvent(save); yield break; }
            CareerStory.RunCombine(save, _combineTaps[0], _combineTaps[1], _combineTaps[2]);
            CareerSession.Write();
            ShowCombineResults();
        }

        void ShowCombineResults()
        {
            var save = CareerSession.Save; var c = save.Combine;
            var p = NewPage();
            Title(p, "COMBINE RESULTS", "COMBINE GRADE " + c.Grade + "  ·  " + CareerRules.Letter(c.Grade));
            string[] names = { "40-YARD DASH", CareerStory.DrillName(save.Player.Pos), CareerStory.PosDrillName(save.Player.Pos) };
            string[] vals = { c.Forty.ToString("0.00") + " s", c.Drill.ToString(), c.PosDrill.ToString() };
            for (int i = 0; i < 3; i++)
            {
                var b = Img(p, "Res", _round, Panel); UiKit.Place(b, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 470, 0), new Vector2(440, 300));
                Label(b, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(420, 34), 26, names[i], Gold);
                var v = Label(b, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(420, 110), 96, vals[i], Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                StartCoroutine(Pop(v.rectTransform, 0.25f * i));
            }
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(520, 110), "DRAFT NIGHT", 54, Gold, ShowDraft, Ink);
        }

        /// <summary>Draft night: the teams on the clock before you, then your name.</summary>
        public void ShowDraft()
        {
            var save = CareerSession.Save;
            var d = save.Draft != null && save.Draft.Done ? save.Draft : CareerStory.RunDraft(save);
            CareerSession.Write();
            var p = NewPage();
            Title(p, "DRAFT NIGHT", "ROUND " + d.Round);
            StartCoroutine(DraftRoll(p, save, d));
        }

        static readonly string[] DraftPos = { "WR", "CB", "QB", "DL", "RB", "S", "LB", "TE" };

        IEnumerator DraftRoll(RectTransform p, CareerSave save, DraftResult d)
        {
            var list = Img(p, "Board", _round, Panel); UiKit.Place(list, new Vector2(0.5f, 0.5f), new Vector2(-430, -60), new Vector2(760, 600));
            Label(list, new Vector2(0.5f, 1f), new Vector2(0, -36), new Vector2(720, 34), 26, "THE BOARD", Gold);
            int shown = Mathf.Min(d.Before.Count, 9), start = d.Before.Count - shown;
            for (int i = 0; i < shown; i++)
            {
                int overall = start + i + 1, nt = League.Teams.Length;
                var t = League.Teams[d.Before[start + i]];
                // numbered like your pick ("pick 3 of round 2"): R2 P3, not the overall number
                var row = Label(list, new Vector2(0.5f, 1f), new Vector2(0, -90 - i * 54), new Vector2(720, 46), 26,
                    $"R{(overall - 1) / nt + 1} P{(overall - 1) % nt + 1}  ·  {t.City.ToUpperInvariant()} {t.Name.ToUpperInvariant()}  ·  {DraftPos[overall % DraftPos.Length]}", Color.white);
                StartCoroutine(Pop(row.rectTransform, 0));
                yield return new WaitForSecondsRealtime(0.45f);
            }
            yield return new WaitForSecondsRealtime(0.6f);
            var team = League.Teams[d.Team];
            var card = Img(p, "Pick", _round, new Color(0.05f, 0.065f, 0.105f, 1f));
            UiKit.Place(card, new Vector2(0.5f, 0.5f), new Vector2(420, -60), new Vector2(820, 600));
            var edge = Img(card, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(820, 6));
            if (d.TradeUp) Label(card, new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(780, 34), 26, "TRADE! THEY MOVED UP TO GET YOU", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(card, new Vector2(0.5f, 1f), new Vector2(0, -96), new Vector2(780, 34), 26, $"WITH PICK {d.Pick} OF ROUND {d.Round}, THE", Soft);
            var lg = Img(card, "Logo", LogoPainter.Sprite(team, 256), Color.white); UiKit.Place(lg, new Vector2(0.5f, 1f), new Vector2(0, -210), new Vector2(170, 170));
            lg.GetComponent<Image>().preserveAspect = true;
            Label(card, new Vector2(0.5f, 1f), new Vector2(0, -318), new Vector2(780, 50), 44, (team.City + " " + team.Name).ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(card, new Vector2(0.5f, 1f), new Vector2(0, -366), new Vector2(780, 30), 26, "SELECT", Soft);
            var me = Label(card, new Vector2(0.5f, 1f), new Vector2(0, -430), new Vector2(780, 70), 60,
                (save.Player.First + " " + save.Player.Last).ToUpperInvariant(), Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            StartCoroutine(Pop(me.rectTransform, 0));
            Label(card, new Vector2(0.5f, 1f), new Vector2(0, -486), new Vector2(780, 30), 24, save.Player.Pos + "  ·  " + (save.League.Teams.Count > 0 ? save.League.Teams[0].Name.ToUpperInvariant() : ""), Soft);
            yield return new WaitForSecondsRealtime(0.5f);
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(520, 100), "START PRO CAREER", 42, Gold, () =>
            {
                CareerRules.NextSeason(save); CareerSession.LastOutcome = null; CareerSession.LastDrill = null; CareerSession.Write(); ShowHub();
            }, Ink);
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

        // ------------------------------------------------------------------ C6 abilities, C8 reveals

        public void ShowAbilities()
        {
            var save = CareerSession.Save;
            var p = NewPage();
            Title(p, "SIGNATURE ABILITIES", "RAISE A RATING TO THE MARK TO EARN ONE  ·  THE ONE YOU PICK BOOSTS YOU IN GAMES");
            var all = CareerStory.Abilities(save.Player.Pos);
            var act = CareerStory.Active(save);
            for (int i = 0; i < all.Length; i++)
            {
                var a = all[i];
                bool open = CareerStory.Unlocked(save, a), on = act != null && act.Id == a.Id;
                var b = Img(p, "Ability", _round, on ? new Color(0.16f, 0.3f, 0.6f, 0.96f) : Panel);
                UiKit.Place(b, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 520, -20), new Vector2(490, 470));
                Label(b, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(460, 50), 40, a.Name, open ? Color.white : Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                Label(b, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(440, 80), 28, a.Text, open ? Color.white : Soft);
                string boosts = ""; foreach (var k in a.Boosts) boosts += (boosts == "" ? "" : ", ") + RatingName(k);
                Label(b, new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(440, 30), 22, "+" + a.By + " " + boosts + " IN GAMES", Gold);
                int have = CareerRules.RatingOf(save, a.Needs) ?? 70;
                Label(b, new Vector2(0.5f, 1f), new Vector2(0, -280), new Vector2(440, 30), 22, open ? "UNLOCKED" : $"NEEDS {RatingName(a.Needs)} {a.At}  (NOW {have})", open ? new Color(0.4f, 0.9f, 0.5f) : Soft);
                if (open)
                    Button(b, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(320, 80), on ? "ACTIVE" : "USE THIS", 34, on ? Gold : Sel, () =>
                    {
                        CareerStory.SetActive(save, a.Id); CareerSession.Write(); ShowAbilities();
                    }, on ? Ink : (Color?)null);
            }
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, ShowHub);
        }

        /// <summary>Raise a rating from the hub; if it unlocks an ability, show the reveal.</summary>
        void RaiseAndReveal(CareerSave save, Rating k)
        {
            int before = CareerRules.RatingOf(save, k) ?? 70;
            if (!CareerRules.Raise(save, k)) return;
            var unlocks = CareerStory.NewUnlocks(save);
            CareerSession.Write();
            ShowHub();
            if (unlocks.Count > 0) Reveal("ABILITY UNLOCKED", unlocks[0].Name, unlocks[0].Text + "  ·  " + Perk(unlocks[0]),
                CareerStory.Active(save)?.Id == unlocks[0].Id ? "EQUIPPED FOR GAME DAY" : "EQUIP IT IN SIGNATURE ABILITIES", null);
        }

        /// <summary>A full-screen reveal card with a pop: title, the big line, a detail line and a note.</summary>
        void Reveal(string head, string big, string detail, string note, System.Action done, List<string> extra = null, int devCount = -1)
        {
            var shade = Img(_page, "RevealShade", null, new Color(0, 0, 0, 0.8f)); UiKit.Fill(shade);
            shade.GetComponent<Image>().raycastTarget = true;
            var box = Img(shade, "Reveal", _round, new Color(0.05f, 0.065f, 0.105f, 1f));
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1100, 600));
            var edge = Img(box, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(1100, 6));
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(1000, 40), 30, head, Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var bigT = Label(box, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(1040, 120), 92, big, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            StartCoroutine(Pop(bigT.rectTransform, 0.1f));
            if (devCount >= 0) StartCoroutine(CountUp(bigT, "+", devCount, " SKILL POINTS", 0.15f));
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -255), new Vector2(1000, 40), 28, detail, Soft);
            int i = 0;
            if (extra != null)
                foreach (var line in extra)
                {
                    var l = Label(box, new Vector2(0.5f, 1f), new Vector2(0, -315 - i * 50), new Vector2(1000, 44), 32, line, Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                    StartCoroutine(Pop(l.rectTransform, 0.5f + 0.3f * i)); i++;
                    if (i >= 3) break;
                }
            if (!string.IsNullOrEmpty(note)) Label(box, new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(1000, 32), 24, note, Soft);
            Button(box, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(360, 86), "CONTINUE", 40, Gold, () =>
            {
                if (shade != null) Destroy(shade.gameObject);
                done?.Invoke();
            }, Ink);
        }

        /// <summary>After a game, once: the result, the grade, where the development came from, coach trust and fans, and the statement stamp.</summary>
        bool PostGameReveal(CareerSave save)
        {
            var o = CareerSession.LastOutcome;
            if (o == null || _revealed == o) return false;
            _revealed = o;
            var shade = Img(_page, "RevealShade", null, new Color(0, 0, 0, 0.85f)); UiKit.Fill(shade);
            shade.GetComponent<Image>().raycastTarget = true;
            var box = Img(shade, "Result", _round, new Color(0.05f, 0.065f, 0.105f, 1f));
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1740, 900));   // tall enough to hide the hub lines behind it
            var edge = Img(box, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(1740, 6));

            // result ribbon and score
            var rib = Img(box, "Ribbon", _slant, o.Win ? new Color(0.1f, 0.45f, 0.25f) : new Color(0.5f, 0.12f, 0.14f));
            UiKit.Place(rib, new Vector2(0f, 1f), new Vector2(250, -70), new Vector2(360, 76));
            Label(rib, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(320, 64), 44, o.Win ? "WIN" : "LOSS", Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0f, 1f), new Vector2(460 + 400, -70), new Vector2(800, 60), 36, (CareerSession.LastScore ?? "").ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);

            // column 1: the grade
            Label(box, new Vector2(0.5f, 1f), new Vector2(-580, -160), new Vector2(400, 30), 22, "GAME GRADE", Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var gc = Img(box, "Grade", _circle, GradeColor(o.Grade)); UiKit.Place(gc, new Vector2(0.5f, 1f), new Vector2(-580, -300), new Vector2(230, 230));
            var gl = Label(gc, new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(230, 160), 110, o.Letter, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            StartCoroutine(Pop(gc, 0.1f));

            // column 2: development, counting up, with where it came from
            var dev = Label(box, new Vector2(0.5f, 1f), new Vector2(0, -175), new Vector2(560, 100), 80, "+" + o.DevPoints, Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            StartCoroutine(CountUp(dev, "+", o.DevPoints, "", 0.2f));
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -240), new Vector2(560, 30), 24, "SKILL POINTS", Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            int gradePts = o.Grade >= 90 ? 4 : o.Grade >= 80 ? 3 : o.Grade >= 70 ? 2 : o.Grade >= 60 ? 1 : 0;
            var rows = new List<(string, int)> { ("GAME GRADE", gradePts) };
            if (o.BigPlays > 0) rows.Add(("BIG PLAYS", o.BigPlays));
            rows.Add(("COACH'S ASK", o.Met ? 2 : 0));
            if (o.Win) rows.Add(("WIN", 1));
            if (o.DailyMet) rows.Add(("DAILY REP", 1));
            for (int i = 0; i < rows.Count && i < 5; i++)
            {
                var r = Img(box, "Row", _round, new Color(1, 1, 1, i % 2 == 0 ? 0.05f : 0.02f));
                UiKit.Place(r, new Vector2(0.5f, 1f), new Vector2(0, -290 - i * 48), new Vector2(520, 44));
                Label(r, new Vector2(0f, 0.5f), new Vector2(170, 0), new Vector2(300, 40), 26, rows[i].Item1, Color.white, TextAnchor.MiddleLeft);
                Label(r, new Vector2(1f, 0.5f), new Vector2(-80, 0), new Vector2(120, 40), 26, rows[i].Item2 > 0 ? "+" + rows[i].Item2 : "—", rows[i].Item2 > 0 ? Gold : Soft, TextAnchor.MiddleRight, FontStyle.BoldAndItalic);
                StartCoroutine(Pop(r, 0.4f + 0.15f * i));
            }

            // column 3: coach trust and fans
            Meter(box, -200, "COACH TRUST", o.Trust, o.TrustDelta, 0, 100, o.Role);
            Meter(box, -360, "FANS", save.Fans, o.FansDelta, 0, Mathf.Max(100, save.Fans), null);

            // the statement stamp, and awards or a promotion
            if (o.GoalMet && o.Goal != null)
            {
                var stamp = Img(box, "Stamp", _round, Gold); UiKit.Place(stamp, new Vector2(0.5f, 1f), new Vector2(-600, -620), new Vector2(440, 100));
                stamp.localRotation = Quaternion.Euler(0, 0, 6);
                var stT = Label(stamp, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(420, 80), 42, "STATEMENT MADE", Ink, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                stT.GetComponent<Shadow>().enabled = false;
                StartCoroutine(Slam(stamp, 0.9f));
                Label(box, new Vector2(0.5f, 1f), new Vector2(-50, -620), new Vector2(500, 70), 22, o.Goal.Text.ToUpperInvariant() + "\n" + o.GoalReward, Soft, TextAnchor.MiddleLeft);
            }
            else
            {
                var miss = Img(box, "NoStamp", _round, new Color(1, 1, 1, 0.06f)); UiKit.Place(miss, new Vector2(0.5f, 1f), new Vector2(-420, -620), new Vector2(700, 80));
                Label(miss, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 60), 26, "STATEMENT  ·  NOT THIS WEEK", Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            }
            var banners = new List<(string, Color, Color)>();
            if (o.Awards != null) foreach (var a in o.Awards) banners.Add((a.ToUpperInvariant(), Gold, Ink));
            if (o.RoleUp) banners.Add(("PROMOTED  ·  " + o.Role, Sel, Color.white));
            for (int i = 0; i < banners.Count && i < 2; i++)
            {
                var bn = Img(box, "Banner", _slant, banners[i].Item2); UiKit.Place(bn, new Vector2(0.5f, 1f), new Vector2(560, -590 - i * 80), new Vector2(520, 70));
                var bt = Label(bn, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(480, 60), 28, banners[i].Item1, banners[i].Item3, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                if (banners[i].Item3 == Ink) bt.GetComponent<Shadow>().enabled = false;
                StartCoroutine(Pop(bn, 1.2f + 0.3f * i));
            }

            var next = CareerStory.NextUnlock(save);
            if (save.Dev.Bank > 0 && CareerRules.CanSpendAny(save))
                Label(box, new Vector2(0.5f, 0f), new Vector2(0, 160), new Vector2(1600, 30), 22,
                    save.Dev.Bank + " READY TO SPEND  ·  TAP + ON A RATING TO SPEND THEM" + (next != null ? "  ·  NEXT UP: " + next.Name + " AT " + RatingName(next.Needs) + " " + next.At : ""), Soft);
            Button(box, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(460, 100), "CONTINUE", 44, Gold, () => { if (shade != null) Destroy(shade.gameObject); }, Ink);
            return true;
        }

        void Meter(RectTransform box, float y, string label, int value, int delta, int lo, int hi, string role)
        {
            Label(box, new Vector2(0.5f, 1f), new Vector2(580, y), new Vector2(480, 28), 22, label, Soft, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 1f), new Vector2(580, y - 44), new Vector2(480, 50), 40, value + "  " + (delta >= 0 ? "<color=#5CE07A>+" : "<color=#E86A5A>") + delta + "</color>", Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var track = Img(box, label + "Track", _round, new Color(1, 1, 1, 0.1f));
            UiKit.Place(track, new Vector2(0.5f, 1f), new Vector2(580, y - 90), new Vector2(460, 16));
            float from = Mathf.InverseLerp(lo, hi, value - delta), to = Mathf.InverseLerp(lo, hi, value);
            var fill = Img(track, "Fill", _round, label == "FANS" ? Soft : Gold);
            fill.anchorMin = Vector2.zero; fill.offsetMin = fill.offsetMax = Vector2.zero;
            StartCoroutine(Grow(fill, from, to, 0.6f));
            if (role != null) Label(box, new Vector2(0.5f, 1f), new Vector2(580, y - 120), new Vector2(480, 26), 20, role, Gold, TextAnchor.MiddleLeft);
        }

        IEnumerator Grow(RectTransform fill, float from, float to, float delay)
        {
            fill.anchorMax = new Vector2(Mathf.Max(0.03f, from), 1);
            yield return new WaitForSecondsRealtime(delay);
            for (float t = 0; t < 0.6f && fill != null; t += Time.unscaledDeltaTime)
            {
                fill.anchorMax = new Vector2(Mathf.Max(0.03f, Mathf.Lerp(from, to, t / 0.6f)), 1);
                yield return null;
            }
            if (fill != null) fill.anchorMax = new Vector2(Mathf.Max(0.03f, to), 1);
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

        static Color GradeColor(int g) => g >= 90 ? new Color(0.15f, 0.6f, 0.35f) : g >= 80 ? new Color(0.2f, 0.45f, 0.85f) : g >= 70 ? new Color(0.75f, 0.55f, 0.1f) : new Color(0.6f, 0.2f, 0.2f);

        /// <summary>Awards (C5) first in the trophy room, newest first.</summary>
        static List<string> TrophyLines(CareerSave save)
        {
            var list = new List<string>();
            if (save.Awards != null)
                for (int i = save.Awards.Count - 1; i >= 0; i--) list.Add(save.Awards[i].Name.ToUpperInvariant() + "  ·  S" + save.Awards[i].Season);
            for (int i = save.Achievements.Count - 1; i >= 0; i--) list.Add(save.Achievements[i].Text.ToUpperInvariant() + "  ·  S" + save.Achievements[i].Season);
            return list;
        }
    }
}
