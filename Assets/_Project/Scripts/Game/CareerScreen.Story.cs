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
            Title(p, "YOUR PEOPLE", CareerStory.ArcName(save.TierNo) + "  ·  THEY REMEMBER WHAT YOU CHOOSE");
            var cast = CareerStory.Cast(save);
            int n = cast.Count;
            for (int i = 0; i < n; i++)
            {
                var m = cast[i];
                float x = (i - (n - 1) / 2f) * 340;
                var card = Img(p, "Person", _round, Panel);
                UiKit.Place(card, new Vector2(0.5f, 0.5f), new Vector2(x, -40), new Vector2(320, 470));
                var face = Img(card, "Face", PortraitPainter.Sprite(m, 192), Color.white);
                UiKit.Place(face, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(200, 200));
                Label(card, new Vector2(0.5f, 1f), new Vector2(0, -260), new Vector2(300, 36), 28, m.First.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                Label(card, new Vector2(0.5f, 1f), new Vector2(0, -296), new Vector2(300, 36), 30, m.Last.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                Label(card, new Vector2(0.5f, 1f), new Vector2(0, -340), new Vector2(300, 28), 20, CareerStory.RoleTitle(m.Role, save), Gold);
                // mood meter, -10..10
                var track = Img(card, "Mood", _round, new Color(1, 1, 1, 0.1f)); UiKit.Place(track, new Vector2(0.5f, 1f), new Vector2(0, -385), new Vector2(240, 12));
                float f = Mathf.InverseLerp(-10, 10, m.Mood);
                var fill = Img(track, "Fill", _round, Color.Lerp(new Color(0.85f, 0.3f, 0.25f), new Color(0.3f, 0.85f, 0.45f), f));
                fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(Mathf.Max(0.05f, f), 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
                Label(card, new Vector2(0.5f, 1f), new Vector2(0, -420), new Vector2(300, 28), 22, CareerStory.Mood(m), Color.white);
            }
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(380, 90), "BACK", 46, Gold, ShowHub, Ink);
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

            var left = Img(p, "Opp", _round, Panel);
            UiKit.Place(left, new Vector2(0.5f, 0.5f), new Vector2(-470, -60), new Vector2(640, 560));
            var lg = Img(left, "Logo", LogoPainter.Sprite(CareerTeams.StyleFor(L, ng.Opp), 256), Color.white);
            UiKit.Place(lg, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(200, 200)); lg.GetComponent<Image>().preserveAspect = true;
            Label(left, new Vector2(0.5f, 1f), new Vector2(0, -280), new Vector2(600, 50), 44, card.Opp.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(left, new Vector2(0.5f, 1f), new Vector2(0, -322), new Vector2(600, 30), 24, "TEAM STRENGTH " + L.Teams[ng.Opp].Str, Soft);
            var st = CareerRules.Standings(L); int rank = 0; Standing rec = null;
            for (int i = 0; i < st.Count; i++) if (st[i].Id == ng.Opp) { rank = i + 1; rec = st[i]; }
            if (rec != null) Label(left, new Vector2(0.5f, 1f), new Vector2(0, -356), new Vector2(600, 30), 24, $"{rec.W}-{rec.L}  ·  #{rank} IN THE TABLE", Soft);
            // their star at your matchup
            var star = new CastMember { Role = "star", Skin = (int)(Hash(card.StarName) % 4u), Hair = (int)(Hash(card.StarName) >> 4) % 5, Shirt = (int)(Hash(card.StarName) >> 8) % 6 };
            var face = Img(left, "Star", PortraitPainter.Sprite(star, 128), Color.white);
            UiKit.Place(face, new Vector2(0f, 0f), new Vector2(110, 100), new Vector2(120, 120));
            Label(left, new Vector2(0f, 0f), new Vector2(390, 130), new Vector2(420, 26), 20, "THEIR BEST AT YOUR MATCHUP", Gold, TextAnchor.MiddleLeft);
            Label(left, new Vector2(0f, 0f), new Vector2(390, 96), new Vector2(420, 40), 32, card.StarName.ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(left, new Vector2(0f, 0f), new Vector2(390, 62), new Vector2(420, 28), 22, card.StarPos + "  ·  " + card.StarOvr + " OVR", Soft, TextAnchor.MiddleLeft);

            var right = Img(p, "Story", _round, Panel);
            UiKit.Place(right, new Vector2(0.5f, 0.5f), new Vector2(370, -60), new Vector2(980, 560));
            Label(right, new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(920, 36), 28, CareerStory.ArcName(save.TierNo), Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(right, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(900, 100), 34, card.Story, Color.white);
            var gb = Img(right, "Goal", _round, new Color(1, 0.8f, 0.18f, 0.14f)); UiKit.Place(gb, new Vector2(0.5f, 1f), new Vector2(0, -255), new Vector2(880, 96));
            Label(gb, new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(860, 28), 22, "STORY GOAL  ·  " + card.Reward, Gold);
            Label(gb, new Vector2(0.5f, 0.5f), new Vector2(0, -16), new Vector2(860, 40), 32, card.Goal.Text.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var ch = CareerRules.ChallengeFor(save.Player.Pos, save.Games);
            var cb = Img(right, "Challenge", _round, new Color(1, 1, 1, 0.06f)); UiKit.Place(cb, new Vector2(0.5f, 1f), new Vector2(0, -365), new Vector2(880, 84));
            Label(cb, new Vector2(0.5f, 0.5f), new Vector2(0, 18), new Vector2(860, 26), 20, "GAME CHALLENGE  ·  +2 DEVELOPMENT", Soft);
            Label(cb, new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(860, 34), 28, ch.Text.ToUpperInvariant(), Color.white);
            var ab = CareerStory.Active(save);
            Label(right, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(900, 30), 22,
                (ab != null ? "SIGNATURE: " + ab.Name + "  ·  " : "") + CareerRise.Role(save.Trust) + "  ·  " + CareerRise.FeaturedCount(save) + " FEATURED PLAYS", Soft);

            Button(p, new Vector2(0f, 0f), new Vector2(190, 70), new Vector2(300, 80), "BACK", 36, Btn, ShowHub);
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(460, 100), "KICK OFF", 54, Gold, PlayGame, Ink);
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
                int overall = start + i + 1;
                var t = League.Teams[d.Before[start + i]];
                var row = Label(list, new Vector2(0.5f, 1f), new Vector2(0, -90 - i * 54), new Vector2(720, 46), 26,
                    $"PICK {overall}  ·  {t.City.ToUpperInvariant()} {t.Name.ToUpperInvariant()}  ·  {DraftPos[overall % DraftPos.Length]}", Color.white);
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
            Title(p, "SIGNATURE ABILITIES", "UNLOCK THEM BY RAISING RATINGS  ·  ONE IS ACTIVE IN GAMES");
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
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(380, 90), "BACK", 46, Gold, ShowHub, Ink);
        }

        /// <summary>Raise a rating from the hub; if it unlocks an ability, show the reveal.</summary>
        void RaiseAndReveal(CareerSave save, Rating k)
        {
            int before = CareerRules.RatingOf(save, k) ?? 70;
            if (!CareerRules.Raise(save, k)) return;
            var unlocks = CareerStory.NewUnlocks(save);
            CareerSession.Write();
            ShowHub();
            if (unlocks.Count > 0) Reveal("ABILITY UNLOCKED", unlocks[0].Name, unlocks[0].Text + "  ·  " + RatingName(k) + " " + (before + 1),
                CareerStory.Active(save)?.Id == unlocks[0].Id ? "IT'S YOUR ACTIVE SIGNATURE" : "SET IT ACTIVE UNDER SIGNATURE", null);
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
            if (devCount >= 0) StartCoroutine(CountUp(bigT, "+", devCount, " DEVELOPMENT", 0.15f));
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

        /// <summary>After a game, once: what it earned (development counting up), awards and the story goal.</summary>
        bool PostGameReveal(CareerSave save)
        {
            var o = CareerSession.LastOutcome;
            if (o == null || _revealed == o) return false;
            _revealed = o;
            var extra = new List<string>();
            if (o.Awards != null) foreach (var a in o.Awards) extra.Add("AWARD: " + a);
            if (o.GoalMet) extra.Add("STORY GOAL MET  ·  " + o.GoalReward);
            if (o.RoleUp) extra.Add("NOW " + o.Role + "!");
            string detail = "GRADE " + o.Letter + "  ·  TRUST " + (o.TrustDelta >= 0 ? "+" : "") + o.TrustDelta + "  ·  FANS +" + o.FansDelta;
            var next = CareerStory.NextUnlock(save);
            string note = save.Dev.Bank > 0 ? "SPEND THEM WITH + ON YOUR RATINGS" + (next != null ? "  ·  NEXT UNLOCK: " + next.Name + " AT " + RatingName(next.Needs) + " " + next.At : "") : null;
            Reveal("LEVEL UP", "+" + o.DevPoints + " DEVELOPMENT", detail, note, null, extra, o.DevPoints);
            return true;
        }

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
