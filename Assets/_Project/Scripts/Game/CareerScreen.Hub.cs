using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    // Dec 17 career hub redesign (Chris: "too much on one screen", "what is PEOPLE?", wants results he can tap for the
    // score and stats, and his stats game by game). Built the way the big sports games do it: a slim header, tabs, and
    // one job per page.
    //   HOME        next game (PLAY GAME), last game (tap for the box score), a short player card, PRACTICE
    //   MY PLAYER   ratings and development points, signature ability, coach trust and fans explained, delete career
    //   SCHEDULE    every week: result and grade, or who's next; tap a result for its box score
    //   STATS       season and career totals, or game by game; best games, trophies, seasons
    //   STANDINGS   the table and the latest scores around the league
    //   RELATIONSHIPS  the people in your story (was PEOPLE)
    // The coach's ask and difficulty moved to the game-week card before kickoff; the drill and daily rep to PRACTICE.
    public sealed partial class CareerScreen
    {
        static readonly string[] TabNames = { "HOME", "MY PLAYER", "SCHEDULE", "STATS", "STANDINGS", "RELATIONSHIPS" };

        /// <summary>Open a hub tab (0 HOME .. 5 RELATIONSHIPS); tests and captures.</summary>
        public void ShowTab(int i) => GoTab(i);
        public void ShowPracticePage() => ShowPractice();
        public void ShowGameLog() { _gameLog = true; ShowStats(); }

        void GoTab(int i)
        {
            _pending.Clear();   // planned skill points are only kept while you stay on MY PLAYER
            switch (i)
            {
                case 0: ShowHub(); break;
                case 1: ShowPlayer(); break;
                case 2: ShowSchedule(); break;
                case 3: ShowStats(); break;
                case 4: ShowStandings(); break;
                case 5: ShowPeople(); break;
            }
        }

        /// <summary>The slim header (club, you, tier and week) and the tab row; MAIN MENU bottom left.</summary>
        void PageHead(RectTransform p, int tab, string sub = null)
        {
            var save = CareerSession.Save;
            var L = save.League;
            var T = CareerRules.Tiers[save.TierNo];
            var me = CareerTeams.StyleFor(L, 0);
            var head = Img(p, "Header", _slant, new Color(0.08f, 0.1f, 0.16f, 0.97f));
            UiKit.Place(head, new Vector2(0.5f, 1f), new Vector2(0, -62), new Vector2(1700, 88));
            var edge = Img(head, "Edge", _slant, Gold); UiKit.Place(edge, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1620, 5), new Vector2(0.5f, 0f));
            var logo = Img(head, "Logo", LogoPainter.Sprite(me, 128), Color.white); UiKit.Place(logo, new Vector2(0f, 0.5f), new Vector2(120, 2), new Vector2(76, 76));
            logo.GetComponent<Image>().preserveAspect = true;
            Label(head, new Vector2(0f, 0.5f), new Vector2(520, 14), new Vector2(700, 46), 38, (me.City + " " + me.Name).ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(head, new Vector2(0f, 0.5f), new Vector2(565, -20), new Vector2(760, 26), 21, CareerTeams.Tag(save.Player) + "  ·  " + save.Player.Pos + "  ·  " + CareerRise.Role(save.Trust), Soft, TextAnchor.MiddleLeft);
            Label(head, new Vector2(1f, 0.5f), new Vector2(-330, 12), new Vector2(560, 40), 32, T.Name.ToUpperInvariant() + "  ·  SEASON " + save.Season, Gold, TextAnchor.MiddleRight, FontStyle.BoldAndItalic);
            Label(head, new Vector2(1f, 0.5f), new Vector2(-330, -20), new Vector2(560, 26), 22, StatusLine(save), Soft, TextAnchor.MiddleRight);

            for (int i = 0; i < TabNames.Length; i++)
            {
                int k = i;
                bool on = i == tab;
                var b = Button(p, new Vector2(0.5f, 1f), new Vector2(-705 + i * 282, -146), new Vector2(272, 58), TabNames[i], 24, on ? Gold : Btn, () => GoTab(k), on ? Ink : (Color?)null);
                // a badge on MY PLAYER while development points wait to be spent
                int unplanned = save.Dev.Bank - PendingTotal();
                if (i == 1 && unplanned > 0 && CareerRules.CanSpendAny(save))   // no nag when every rating is at the max
                {
                    var dot = Img(b, "Badge", _circle, new Color(0.95f, 0.3f, 0.3f)); UiKit.Place(dot, new Vector2(1f, 1f), new Vector2(-22, -6), new Vector2(34, 34));
                    Label(dot, new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(34, 30), 20, unplanned.ToString(), Color.white);
                }
            }
            if (!string.IsNullOrEmpty(sub))
            {
                // a dark plate so the line reads over the stadium backdrop
                var plate = Img(p, "SubPlate", _round, new Color(0.03f, 0.04f, 0.08f, 0.82f));
                var st = Label(p, new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(1600, 32), 24, sub, Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                UiKit.Place(plate, new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(Mathf.Min(1640, st.preferredWidth + 60), 42));
            }
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "MAIN MENU", 38, Btn, Close);
        }

        // ------------------------------------------------------------------ HOME

        void ShowHub()
        {
            var save = CareerSession.Save;
            var p = NewPage();
            PageHead(p, 0);
            PlayerCard(p, save, -600);
            NextPanel(p, save, 0);
            LastGameCard(p, save, 600);
            if (CareerRules.Next(save) != null)
            {
                int left = PracticeLeft(save);
                Button(p, new Vector2(0.5f, 0f), new Vector2(0, 56), new Vector2(560, 66), left > 0 ? $"PRACTICE  ·  {left} TO DO" : "PRACTICE  ·  ALL DONE", 28, left > 0 ? Sel : Btn, ShowPractice);
            }
            if (save.HasStory) StoryMoment(p, save);
            PostGameReveal(save);
        }

        static int PracticeLeft(CareerSave save)
        {
            int n = 0;
            if (CareerRules.CanTrain(save)) n++;
            if (!CareerRise.DailyDoneToday(save, CareerSession.Today)) n++;
            return n;
        }

        /// <summary>Home: who you are in three lines and what needs doing (points to spend).</summary>
        void PlayerCard(RectTransform p, CareerSave save, float x)
        {
            var box = Img(p, "PlayerCard", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(x, -60), new Vector2(560, 600));
            Clickable(box, ShowPlayer);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(520, 40), 30, "MY PLAYER", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -84), new Vector2(520, 36), 30, (save.Player.First + " " + save.Player.Last).ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -118), new Vector2(520, 28), 22, "#" + save.Player.Number + "  ·  " + PosNames[(int)save.Player.Pos] + "  ·  " + CareerRise.Role(save.Trust), Soft);
            var pl = save.Player;
            if (pl.Height > 0)   // Dec 21: the body you built and where you're from
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -148), new Vector2(520, 26), 19,
                    CareerBody.HeightText(pl.Height) + "  ·  " + pl.Weight + " LB  ·  " + CareerBody.TypeOf(pl).Name + (string.IsNullOrEmpty(pl.Hometown) ? "" : "  ·  " + pl.Hometown.ToUpperInvariant()), Soft);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -215), new Vector2(300, 110), 110, MyOvr(save).ToString(), Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -283), new Vector2(300, 28), 22, "OVERALL", Soft);
            var keys = CareerRules.KeyRatings(save.Player.Pos);
            for (int i = 0; i < 3 && i < keys.Length; i++)
            {
                int v = CareerRules.RatingOf(save, keys[i]) ?? 70;
                Label(box, new Vector2(0.5f, 1f), new Vector2(-40, -322 - i * 38), new Vector2(330, 34), 24, RatingName(keys[i]), Color.white, TextAnchor.MiddleLeft);
                Label(box, new Vector2(0.5f, 1f), new Vector2(170, -322 - i * 38), new Vector2(80, 34), 26, v.ToString(), Color.white);
            }
            if (save.Dev.Bank > 0 && !CareerRules.CanSpendAny(save))
                Label(box, new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(500, 50), 20, MaxedLine(save), Soft);
            else if (save.Dev.Bank > 0)
                Button(box, new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(500, 62), $"SPEND {save.Dev.Bank} SKILL POINT{(save.Dev.Bank == 1 ? "" : "S")}", 24, Sel, ShowPlayer);
            else
                Label(box, new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(500, 50), 20, "WIN, PLAY WELL AND PRACTICE TO EARN\nPOINTS THAT RAISE YOUR RATINGS", Soft);
        }

        /// <summary>Home: the last game you played, tap for its box score.</summary>
        void LastGameCard(RectTransform p, CareerSave save, float x)
        {
            var box = Img(p, "LastGame", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(x, -60), new Vector2(520, 600));
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(480, 40), 30, "LAST GAME", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var g = save.Log != null && save.Log.Count > 0 ? save.Log[save.Log.Count - 1] : null;
            if (g == null)
            {
                Label(box, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(460, 120), 26, "NO GAMES YET.\nYOUR FIRST KICKOFF IS NEXT.", Soft);
                return;
            }
            bool win = g.Us > g.Them;
            var band = Img(box, "Result", _round, win ? new Color(0.1f, 0.4f, 0.22f, 0.95f) : new Color(0.45f, 0.12f, 0.14f, 0.95f));
            UiKit.Place(band, new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(470, 84));
            Label(band, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(450, 76), 52, (win ? "W " : "L ") + g.Us + "-" + g.Them, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -178), new Vector2(480, 30), 24, GameName(g), Color.white);
            var o = CareerSession.LastOutcome;
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -224), new Vector2(480, 44), 34, "GRADE " + CareerRules.Letter(g.Grade), Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var lines = MyLine(save.Player.Pos, g.Mine);
            for (int i = 0; i < lines.Count && i < 3; i++)
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -276 - i * 36), new Vector2(480, 32), 24, lines[i], Color.white);
            if (o != null)
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -400), new Vector2(480, 30), 20,
                    $"+{o.DevPoints} SKILL POINTS  ·  COACH TRUST {(o.TrustDelta >= 0 ? "+" : "")}{o.TrustDelta}" + (o.RoleUp ? "  ·  NOW " + o.Role + "!" : ""), Soft);
            var gi = save.Log.Count - 1;
            Button(box, new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(360, 62), "BOX SCORE", 30, Btn, () => ShowBoxScore(gi, ShowHub));
        }

        string GameName(GameLog g)
        {
            string when = g.Kind == "semi" ? "SEMIFINAL" : g.Kind == "final" ? "CHAMPIONSHIP" : "WEEK " + g.Week;
            return when + "  ·  " + (g.Home ? "VS " : "AT ") + OppFull(g).ToUpperInvariant();
        }

        string OppFull(GameLog g)
        {
            var save = CareerSession.Save;
            if (g.Season == save.Season && g.Opp >= 0 && g.Opp < save.League.Teams.Count && g.Tier == CareerRules.Tiers[save.TierNo].Id)
            {
                var st = CareerTeams.StyleFor(save.League, g.Opp);
                return st.City + " " + st.Name;
            }
            return g.ThemBox != null ? g.ThemBox.Name : g.OppName;
        }

        /// <summary>Your stat line in words, the numbers that matter for your position first.</summary>
        static List<string> MyLine(CareerPos pos, StatLine s)
        {
            var l = new List<string>();
            if (s == null) return l;
            switch (pos)
            {
                case CareerPos.QB:
                    l.Add($"{s.Comp}/{s.Att} PASSING, {s.PassYd} YDS");
                    l.Add($"{s.PassTd} TD, {s.Int} INT");
                    if (s.Car > 0) l.Add($"{s.Car} RUNS FOR {s.RushYd}" + (s.RushTd > 0 ? $", {s.RushTd} TD" : ""));
                    break;
                case CareerPos.RB:
                    l.Add($"{s.Car} CARRIES FOR {s.RushYd} YDS" + (s.RushTd > 0 ? $", {s.RushTd} TD" : ""));
                    if (s.Rec > 0) l.Add($"{s.Rec} CATCHES FOR {s.RecYd}" + (s.RecTd > 0 ? $", {s.RecTd} TD" : ""));
                    if (s.Fum > 0) l.Add($"{s.Fum} FUMBLE{(s.Fum > 1 ? "S" : "")}");
                    break;
                case CareerPos.WR: case CareerPos.TE:
                    l.Add($"{s.Rec} CATCHES ON {s.Tgt} TARGETS");
                    l.Add($"{s.RecYd} YDS" + (s.RecTd > 0 ? $", {s.RecTd} TD" : ""));
                    if (s.Drop > 0) l.Add($"{s.Drop} DROP{(s.Drop > 1 ? "S" : "")}");
                    break;
                default:
                    l.Add($"{s.Tkl} TACKLES" + (s.Tfl > 0 ? $", {s.Tfl} FOR LOSS" : ""));
                    if (s.Sack > 0 || s.DefInt > 0) l.Add($"{s.Sack} SACK{(s.Sack == 1 ? "" : "S")}, {s.DefInt} INT");
                    if (s.Pbu > 0 || s.FF > 0) l.Add($"{s.Pbu} PASSES BROKEN UP, {s.FF} FORCED FUMBLE{(s.FF == 1 ? "" : "S")}");
                    break;
            }
            return l;
        }

        static string MyRecordLine(LeagueSeason L, int club)
        {
            foreach (var st in CareerRules.Standings(L)) if (st.Id == club) return $"THEIR RECORD {st.W}-{st.L}";
            return null;
        }

        // ------------------------------------------------------------------ PRACTICE

        void ShowPractice()
        {
            var save = CareerSession.Save;
            var p = NewPage();
            PageHead(p, -1, "PRACTICE THIS WEEK  ·  EXTRA SKILL POINTS BEFORE THE GAME");
            var drill = CareerRules.DrillFor(save.Player.Pos);
            var a = Img(p, "Drill", _round, Panel); UiKit.Place(a, new Vector2(0.5f, 0.5f), new Vector2(-400, -60), new Vector2(720, 460));
            Label(a, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(680, 40), 32, "BONUS DRILL", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(a, new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(680, 50), 42, CareerRules.DrillName(drill).ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(a, new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(640, 80), 24, "FIVE REPS ON THE FIELD. EACH GOOD REP COUNTS:\nUP TO +2 SKILL POINTS. ONE DRILL A WEEK.", Soft);
            if (CareerRules.CanTrain(save)) Button(a, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(420, 90), "START DRILL", 40, Gold, PlayDrill, Ink);
            else Label(a, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(600, 40), 28, "DONE  ·  A NEW DRILL AFTER THE GAME", new Color(0.4f, 0.9f, 0.5f));

            int today = CareerSession.Today;
            var daily = CareerRise.DailyFor(today, save.Player.Pos);
            var b = Img(p, "Daily", _round, Panel); UiKit.Place(b, new Vector2(0.5f, 0.5f), new Vector2(400, -60), new Vector2(720, 460));
            Label(b, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(680, 40), 32, "DAILY REP", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(b, new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(680, 50), 40, daily.Text.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(b, new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(640, 80), 24, "DO IT IN YOUR NEXT GAME: +1 SKILL POINT.\nA NEW ONE EVERY DAY.", Soft);
            Label(b, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(600, 40), 28, CareerRise.DailyDoneToday(save, today) ? "DONE TODAY" : "IN YOUR NEXT GAME", CareerRise.DailyDoneToday(save, today) ? new Color(0.4f, 0.9f, 0.5f) : Color.white);
        }

        // ------------------------------------------------------------------ MY PLAYER

        public void ShowPlayer()
        {
            var save = CareerSession.Save;
            var p = NewPage();
            PageHead(p, 1);
            _noAbilityStrip = true; PlayerPanel(p, save, -420); _noAbilityStrip = false;
            var box = Img(p, "Profile", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(380, -60), new Vector2(940, 600));
            Meter(box, -60, "COACH TRUST", save.Trust, "HOW MUCH THE COACH COUNTS ON YOU: YOUR ROLE (" + CareerRise.Role(save.Trust) + "), YOUR SNAPS AND FEATURED PLAYS");
            Meter(box, -190, "FANS", save.Fans, "YOUR FOLLOWING: BIG PLAYS AND YOUR STORY ANSWERS MOVE IT. IT HELPS ON DRAFT NIGHT");
            var sig = CareerStory.Active(save); var nxt = CareerStory.NextUnlock(save);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -320), new Vector2(880, 34), 26, "SIGNATURE ABILITY", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -362), new Vector2(880, 34), 26,
                sig != null ? sig.Name + ": " + Perk(sig) : nxt != null ? "NONE YET  ·  REACH " + nxt.At + " " + RatingName(nxt.Needs) + " FOR " + nxt.Name + " (" + Perk(nxt) + ")" : "ALL EARNED", Color.white);
            Button(box, new Vector2(0.5f, 1f), new Vector2(0, -420), new Vector2(380, 56), "SEE ABILITIES", 26, Btn, ShowAbilities);
            Button(box, new Vector2(1f, 0f), new Vector2(-200, 46), new Vector2(340, 58), _confirmDelete ? "TAP AGAIN TO DELETE" : "DELETE CAREER", 24,
                _confirmDelete ? new Color(0.6f, 0.12f, 0.12f, 0.95f) : Btn, () =>
                {
                    if (!_confirmDelete) { _confirmDelete = true; ShowPlayer(); return; }
                    _confirmDelete = false; CareerSession.Delete(); _draft = null; _posChosen = false; ShowCreate();
                });
        }

        void Meter(RectTransform box, float y, string name, int v, string what)
        {
            Label(box, new Vector2(0f, 1f), new Vector2(200, y), new Vector2(320, 36), 28, name, Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var track = Img(box, "Track", _round, new Color(1, 1, 1, 0.08f)); UiKit.Place(track, new Vector2(0f, 1f), new Vector2(590, y), new Vector2(440, 16));
            float f = Mathf.Clamp01(v / 100f);
            var fill = Img(track, "Fill", _round, Gold);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(Mathf.Max(0.04f, f), 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            Label(box, new Vector2(1f, 1f), new Vector2(-70, y), new Vector2(100, 40), 32, v.ToString(), Color.white);
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, y - 46), new Vector2(880, 50), 20, what, Soft);
        }

        // ------------------------------------------------------------------ SCHEDULE and the box score

        void ShowSchedule()
        {
            var save = CareerSession.Save;
            var L = save.League;
            var p = NewPage();
            PageHead(p, 2, "TAP A RESULT FOR THE BOX SCORE");
            var log = CareerRules.SeasonLog(save);
            var rows = new List<(string when, string opp, string res, string grade, int logI, bool next)>();
            var ng = CareerRules.Next(save);
            for (int w = 0; w < L.Weeks.Count; w++)
            {
                int opp = -1;
                foreach (var pr in L.Weeks[w].Games) if (pr.A == 0 || pr.B == 0) opp = pr.A == 0 ? pr.B : pr.A;
                if (opp < 0) continue;
                var st = CareerTeams.StyleFor(L, opp);
                bool home = w % 2 == 0;
                int li = FindLog(save, log, "regular", w + 1);
                string res = "", grade = "";
                if (li >= 0) { var g = save.Log[li]; res = (g.Us > g.Them ? "W " : "L ") + g.Us + "-" + g.Them; grade = CareerRules.Letter(g.Grade); }
                else
                {
                    // a game played before the log existed: the result from the standings feed
                    foreach (var r in L.Results) if (r.Kind == "regular" && r.A == 0 && r.B == opp) res = (r.Sa > r.Sb ? "W " : "L ") + r.Sa + "-" + r.Sb;
                }
                rows.Add(("WEEK " + (w + 1), (home ? "VS " : "AT ") + (st.City + " " + st.Name).ToUpperInvariant(), res, grade, li, ng != null && ng.Kind == "regular" && ng.Week == w + 1));
            }
            if (L.HasPlayoff)
                foreach (var pg in L.Playoff.Games)
                {
                    if (pg.A != 0 && pg.B != 0) continue;
                    int opp = pg.A == 0 ? pg.B : pg.A;
                    var st = CareerTeams.StyleFor(L, opp);
                    string kind = pg.Round == 1 ? "semi" : "final";
                    int li = FindLog(save, log, kind, -1);
                    string res = pg.Played ? ((pg.A == 0 ? pg.Sa : pg.Sb) > (pg.A == 0 ? pg.Sb : pg.Sa) ? "W " : "L ") + (pg.A == 0 ? pg.Sa : pg.Sb) + "-" + (pg.A == 0 ? pg.Sb : pg.Sa) : "";
                    rows.Add((pg.Round == 1 ? "SEMIFINAL" : "FINAL", "VS " + (st.City + " " + st.Name).ToUpperInvariant(), res, li >= 0 ? CareerRules.Letter(save.Log[li].Grade) : "", li, !pg.Played && ng != null && ng.Kind != "regular"));
                }

            var box = Img(p, "Schedule", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(1400, 640));
            Label(box, new Vector2(1f, 1f), new Vector2(-420, -30), new Vector2(200, 30), 22, "RESULT", Gold);
            Label(box, new Vector2(1f, 1f), new Vector2(-230, -30), new Vector2(160, 30), 22, "YOUR GRADE", Gold);
            float rowH = Mathf.Min(64, 570f / Mathf.Max(1, rows.Count));
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                float y = -78 - i * rowH;
                var band = Img(box, "Row", _round, r.next ? new Color(0.25f, 0.5f, 1f, 0.3f) : i % 2 == 0 ? new Color(1, 1, 1, 0.04f) : new Color(1, 1, 1, 0.0f));
                UiKit.Place(band, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(1370, rowH - 6));
                Label(box, new Vector2(0f, 1f), new Vector2(150, y), new Vector2(220, rowH - 8), 24, r.when, Soft, TextAnchor.MiddleLeft);
                Label(box, new Vector2(0f, 1f), new Vector2(560, y), new Vector2(560, rowH - 8), 26, r.opp, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
                Color rc = r.res.StartsWith("W") ? new Color(0.45f, 0.95f, 0.55f) : new Color(1f, 0.5f, 0.5f);
                Label(box, new Vector2(1f, 1f), new Vector2(-420, y), new Vector2(200, rowH - 8), 28, r.next ? "NEXT" : r.res == "" ? "-" : r.res, r.next ? Gold : r.res == "" ? Soft : rc, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                Label(box, new Vector2(1f, 1f), new Vector2(-230, y), new Vector2(160, rowH - 8), 28, r.grade, Color.white);
                if (r.logI >= 0)
                {
                    int li = r.logI;
                    Button(box, new Vector2(1f, 1f), new Vector2(-80, y), new Vector2(120, rowH - 14), "BOX", 22, Btn, () => ShowBoxScore(li, ShowSchedule));
                    Clickable(band, () => ShowBoxScore(li, ShowSchedule));
                }
            }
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

        public void ShowBoxScore(int logIndex, System.Action back)
        {
            var save = CareerSession.Save;
            if (save.Log == null || logIndex < 0 || logIndex >= save.Log.Count) { back(); return; }
            var g = save.Log[logIndex];
            var p = NewPage();
            bool win = g.Us > g.Them;
            Title(p, (win ? "W " : "L ") + g.Us + "-" + g.Them, GameName(g) + "  ·  SEASON " + g.Season);
            if (g.UsBox != null && g.ThemBox != null)
            {
                BoxSide(p, g.UsBox, g.Us, -460, true);
                BoxSide(p, g.ThemBox, g.Them, 460, false);
            }
            var you = Img(p, "You", _round, new Color(0.16f, 0.3f, 0.6f, 0.9f));
            UiKit.Place(you, new Vector2(0.5f, 0f), new Vector2(0, 200), new Vector2(1740, 90));
            Label(you, new Vector2(0f, 0.5f), new Vector2(240, 0), new Vector2(420, 60), 30, "YOU  ·  GRADE " + CareerRules.Letter(g.Grade), Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(you, new Vector2(0f, 0.5f), new Vector2(1070, 0), new Vector2(1100, 60), 26, string.Join("   ·   ", MyLine(save.Player.Pos, g.Mine)), Color.white, TextAnchor.MiddleLeft);
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, () => back());
        }

        void BoxSide(RectTransform p, TeamBox b, int pts, float x, bool mine)
        {
            var box = Img(p, "Box", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(x, 10), new Vector2(860, 500));
            if (mine) { var e = Img(box, "Edge", _round, Gold); UiKit.Place(e, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(860, 6)); }
            Label(box, new Vector2(0f, 1f), new Vector2(330, -42), new Vector2(600, 44), 34, b.Name.ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(box, new Vector2(1f, 1f), new Vector2(-70, -42), new Vector2(110, 50), 46, pts.ToString(), mine ? Gold : Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var rows = new[]
            {
                ("PASSING", $"{b.Comp}/{b.Att}, {b.PassYd} YDS, {b.PassTd} TD"),
                ("RUSHING", $"{b.Car} FOR {b.RushYd} YDS, {b.RushTd} TD"),
                ("TOTAL YARDS", (b.PassYd + b.RushYd).ToString()),
                ("TURNOVERS", b.Turnovers.ToString()),
                ("SACKS", b.Sacks.ToString()),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -100 - i * 42;
                Label(box, new Vector2(0f, 1f), new Vector2(150, y), new Vector2(240, 38), 22, rows[i].Item1, Soft, TextAnchor.MiddleLeft);
                Label(box, new Vector2(0f, 1f), new Vector2(560, y), new Vector2(560, 38), 24, rows[i].Item2, Color.white, TextAnchor.MiddleLeft);
            }
            Label(box, new Vector2(0f, 1f), new Vector2(150, -330), new Vector2(240, 30), 22, "LEADERS", Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            for (int i = 0; i < b.Leaders.Count && i < 4; i++)
                Label(box, new Vector2(0f, 1f), new Vector2(430, -368 - i * 32), new Vector2(800, 30), 20, b.Leaders[i].ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft);
        }

        // ------------------------------------------------------------------ STANDINGS

        void ShowRosters()
        {
            var save = CareerSession.Save;
            _canvas.gameObject.SetActive(false);
            var rs = gameObject.AddComponent<RosterScreen>();
            rs.Build = i => CareerTeams.Build(save, i, 0); rs.Count = save.League.Teams.Count; rs.Index = 0;
            rs.Defense = CareerRules.IsDefense(save.Player.Pos);
            var mine = CareerTeams.Build(save, 0, 0); var spot = CareerTeams.MySpot(save, mine);
            rs.Highlight = sp => sp.Name == spot.Name && sp.Number == spot.Number;
            rs.OnClose = () => { if (_canvas != null) _canvas.gameObject.SetActive(true); };
        }

        void ShowStandings()
        {
            var save = CareerSession.Save;
            var L = save.League;
            var p = NewPage();
            PageHead(p, 4);
            StandingsPanel(p, save, -330);
            // every club's roster and ratings, yours included (Dec 18)
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 56), new Vector2(560, 66), "TEAM ROSTERS & RATINGS", 28, Btn, ShowRosters);
            var box = Img(p, "Scores", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(470, -60), new Vector2(760, 600));
            Label(box, new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(720, 40), 30, "LATEST SCORES", Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            // the last week played around the league (four games), then the playoffs when they are on
            var lines = new List<string>();
            if (L.HasPlayoff)
                foreach (var pg in L.Playoff.Games)
                    lines.Add((pg.Round == 1 ? "SEMIFINAL: " : "FINAL: ") + L.Teams[pg.A].Name.ToUpperInvariant() + (pg.Played ? $" {pg.Sa}  -  {pg.Sb} " : "  VS  ") + L.Teams[pg.B].Name.ToUpperInvariant());
            int start = Mathf.Max(0, L.Results.Count - 4);
            for (int i = L.Results.Count - 1; i >= start; i--)
            {
                var r = L.Results[i];
                if (r.Kind != "regular") continue;
                lines.Add(L.Teams[r.A].Name.ToUpperInvariant() + $" {r.Sa}  -  {r.Sb} " + L.Teams[r.B].Name.ToUpperInvariant());
            }
            if (lines.Count == 0) lines.Add("NO GAMES PLAYED YET");
            for (int i = 0; i < lines.Count && i < 8; i++)
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -100 - i * 58), new Vector2(720, 50), 24, lines[i], lines[i].Contains(L.Teams[0].Name.ToUpperInvariant()) ? Gold : Color.white);
        }
    }
}
