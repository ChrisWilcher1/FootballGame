using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The season's home page and what a player does between games. Home shows you, the next game and the last one; every
    /// other page is one tap away and comes back here: MY PLAYER (ratings and skill points, coach trust and fans, delete),
    /// PRACTICE, and the schedule, stats, standings and people (CareerScreen.Season.cs, CareerScreen.Story.cs). The coach's
    /// ask and the difficulty are on the game-week page before kickoff.
    /// </summary>
    public sealed partial class CareerScreen
    {
        /// <summary>Open a page by number (0 home, 1 my player, 2 schedule, 3 stats, 4 standings, 5 people); tests and captures.</summary>
        public void ShowTab(int i)
        {
            switch (i)
            {
                case 0: ShowHub(); break;
                case 1: _pending.Clear(); ShowPlayer(); break;
                case 2: ShowSchedule(); break;
                case 3: ShowStats(); break;
                case 4: ShowStandings(); break;
                case 5: ShowPeople(); break;
            }
        }
        public void ShowPracticePage() => ShowPractice();

        /// <summary>Redraw the home page (after the save changed underneath it).</summary>
        public void Refresh() => ShowHub();

        // ------------------------------------------------------------------ home

        void ShowHub() => ShowHub(0);

        /// <summary>Home, after anything that has to be seen first: how the game went, then what somebody wants to say about it.</summary>
        void ShowHub(int dir)
        {
            var save = CareerSession.Save;
            _pending.Clear();   // planned skill points are only kept while you stay on MY PLAYER
            _confirmDelete = false;
            if (CareerSession.LastOutcome != null && _revealed != CareerSession.LastOutcome) { _revealed = CareerSession.LastOutcome; ShowResult(save, _revealed); return; }
            if (save.HasStory) { ShowStory(save); return; }
            Go("Home", 1, p => Home(p, save), Close, dir);
        }

        void Home(MenuSheet p, CareerSave save)
        {
            var L = save.League;
            var club = CareerTeams.StyleFor(L, 0);
            p.Head(FullName(club), $"{CareerRules.Tiers[save.TierNo].Name}, season {save.Season}. {StatusLine(save)}");
            You(p, save, club);
            if (CareerRules.Next(save) != null) { NextGame(p, save); LastGame(p, save); }
            else SeasonOver(p, save);
            string[] names = { "SCHEDULE", "STATS", "STANDINGS", "PEOPLE" };
            Action[] go = { ShowSchedule, ShowStats, ShowStandings, ShowPeople };
            for (int i = 0; i < 4; i++) p.Press(524 + i * 207, 588, 195, 84, names[i], MenuTone.Plain, go[i]);
        }

        static string StatusLine(CareerSave save)
        {
            var L = save.League;
            string when = L.Over ? "Season over" : L.HasPlayoff ? L.Playoff.Round == 1 ? "Playoff semifinal" : "Championship game" : $"Week {L.WeekNo + 1} of {L.Weeks.Count}";
            return when + ", " + Record(L, 0);
        }

        static string Record(LeagueSeason L, int club)
        {
            foreach (var s in CareerRules.Standings(L)) if (s.Id == club) return $"{s.W}-{s.L}";
            return "0-0";
        }

        static int PracticeLeft(CareerSave save)
        {
            int n = 0;
            if (CareerRules.CanTrain(save)) n++;
            if (!CareerRise.DailyDoneToday(save, CareerSession.Today)) n++;
            return n;
        }

        /// <summary>You, in your club's uniform, and what needs doing (points to spend).</summary>
        void You(MenuSheet p, CareerSave save, TeamStyle club)
        {
            var me = save.Player;
            var box = p.Box(0, 124, 500, 548);
            Style.Figure(box, 5, 5, 490, 470, Preview(club, me, true).Texture);
            Style.Name(box, 28, 22, 130, MyOvr(save).ToString(), 92);
            Style.Words(box, 29, 104, 130, 30, "Overall", 25);
            Style.Name(box, 28, 370, 444, me.First + " " + me.Last, 54);
            Style.Words(box, 29, 422, 444, 34, $"{JobName(me.Pos)}, {MenuWords.Inside(CareerRise.Role(save.Trust))}", 27, MenuTone.Soft);
            bool spend = save.Dev.Bank > 0 && CareerRules.CanSpendAny(save);
            Style.Button(box, 22, 462, 456, 68, spend ? $"SPEND {save.Dev.Bank} SKILL POINT{(save.Dev.Bank == 1 ? "" : "S")}" : "MY PLAYER", spend ? MenuTone.Chosen : MenuTone.Plain, ShowPlayer);
        }

        void NextGame(MenuSheet p, CareerSave save)
        {
            var L = save.League; var ng = CareerRules.Next(save);
            var opp = CareerTeams.StyleFor(L, ng.Opp);
            var box = p.Box(524, 124, 816, 284);
            Style.Words(box, 32, 18, 560, 32, "Next game, " + (ng.Kind == "semi" ? "playoff semifinal" : ng.Kind == "final" ? "championship" : "week " + ng.Week), 26, MenuTone.Soft);
            Style.Name(box, 31, 52, 590, FullName(opp), 58);
            Style.Words(box, 32, 108, 590, 32, (ng.Home ? "At home, " : "Away, ") + CareerTeams.VenueFor(L, ng.Home ? 0 : ng.Opp).Name, 26);
            Style.Words(box, 32, 140, 590, 32, $"Team overall {TeamOverall(save, ng.Opp)}, record {Record(L, ng.Opp)}", 26, MenuTone.Soft);
            Style.Image(box, 634, 16, 156, 156, LogoPainter.Sprite(opp, 256));
            int left = PracticeLeft(save);
            Style.Button(box, 28, 188, 340, 76, left > 0 ? $"PRACTICE, {left} TO DO" : "PRACTICE, ALL DONE", MenuTone.Plain, ShowPractice, 32);
            Style.Button(box, 388, 188, 400, 76, ResumeDue() ? "RESUME GAME" : "PLAY GAME", MenuTone.Main, () => { if (ResumeDue()) PlayGame(); else ShowWeek(); }, 46);
        }

        /// <summary>The last game you played; a tap opens its box score.</summary>
        void LastGame(MenuSheet p, CareerSave save)
        {
            int i = save.Log != null ? save.Log.Count - 1 : -1;
            if (i < 0)
            {
                var none = p.Box(524, 424, 816, 148);
                Style.Words(none, 32, 30, 750, 40, "No games yet", 30, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Words(none, 32, 72, 750, 40, "Your first kickoff is next.", 26, MenuTone.Soft);
                return;
            }
            var g = save.Log[i];
            var box = p.Piece(Style.Option(p.Stage, 524, 424, 816, 148, false, () => ShowBoxScore(i, ShowHub)));
            Style.Tag(box, 28, 34, 190, 80, Score(g), 46, g.Us > g.Them ? MenuTone.Good : MenuTone.Bad);
            Style.Words(box, 242, 16, 440, 36, "Last game: " + OppFull(g), 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Words(box, 242, 54, 440, 34, string.Join(", ", MyLine(save.Player.Pos, g.Mine).ConvertAll(MenuWords.Inside)), 25, MenuTone.Soft);
            var o = CareerSession.LastOutcome;
            Style.Words(box, 242, 92, 440, 32, o != null ? $"+{Many(o.DevPoints, "skill point", "skill points")}, coach trust {Signed(o.TrustDelta)}" : "Tap for the box score", 24, MenuTone.Soft);
            Style.Name(box, 690, 24, 100, CareerRules.Letter(g.Grade), 76, TextAnchor.MiddleCenter);
            Style.Words(box, 690, 96, 100, 30, "Grade", 24, MenuTone.Soft, TextAnchor.MiddleCenter);
        }

        /// <summary>A game recorded without a box score comes back from the save with an empty one.</summary>
        static bool HasBox(TeamBox b) => b != null && !string.IsNullOrEmpty(b.Name);

        /// <summary>"W 28-20".</summary>
        static string Score(GameLog g) => (g.Us > g.Them ? "W " : "L ") + g.Us + "-" + g.Them;

        string OppFull(GameLog g)
        {
            var save = CareerSession.Save;
            if (g.Season == save.Season && g.Opp >= 0 && g.Opp < save.League.Teams.Count && g.Tier == CareerRules.Tiers[save.TierNo].Id) return FullName(CareerTeams.StyleFor(save.League, g.Opp));
            return HasBox(g.ThemBox) ? g.ThemBox.Name : g.OppName;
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
                    if (s.Car > 0) l.Add($"{Many(s.Car, "RUN", "RUNS")} FOR {s.RushYd}" + (s.RushTd > 0 ? $", {s.RushTd} TD" : ""));
                    break;
                case CareerPos.RB:
                    l.Add($"{Many(s.Car, "CARRY", "CARRIES")} FOR {s.RushYd} YDS" + (s.RushTd > 0 ? $", {s.RushTd} TD" : ""));
                    if (s.Rec > 0) l.Add($"{Many(s.Rec, "CATCH", "CATCHES")} FOR {s.RecYd}" + (s.RecTd > 0 ? $", {s.RecTd} TD" : ""));
                    if (s.Fum > 0) l.Add($"{s.Fum} FUMBLE{(s.Fum > 1 ? "S" : "")}");
                    break;
                case CareerPos.WR: case CareerPos.TE:
                    l.Add($"{Many(s.Rec, "CATCH", "CATCHES")} ON {Many(s.Tgt, "TARGET", "TARGETS")}");
                    l.Add($"{s.RecYd} YDS" + (s.RecTd > 0 ? $", {s.RecTd} TD" : ""));
                    if (s.Drop > 0) l.Add($"{s.Drop} DROP{(s.Drop > 1 ? "S" : "")}");
                    break;
                default:
                    l.Add($"{Many(s.Tkl, "TACKLE", "TACKLES")}" + (s.Tfl > 0 ? $", {s.Tfl} FOR LOSS" : ""));
                    if (s.Sack > 0 || s.DefInt > 0) l.Add($"{s.Sack} SACK{(s.Sack == 1 ? "" : "S")}, {s.DefInt} INT");
                    if (s.Pbu > 0 || s.FF > 0) l.Add($"{s.Pbu} PASSES BROKEN UP, {s.FF} FORCED FUMBLE{(s.FF == 1 ? "" : "S")}");
                    break;
            }
            return l;
        }

        // ------------------------------------------------------------------ the end of a season

        void StartNextSeason()
        {
            CareerRules.NextSeason(CareerSession.Save); CareerSession.LastOutcome = null; CareerSession.LastDrill = null; CareerSession.Write(); ShowHub();
        }

        /// <summary>How the season ended, and what comes next: the combine and the draft, a club to sign for, or another season.</summary>
        void SeasonOver(MenuSheet p, CareerSave save)
        {
            var L = save.League;
            var box = p.Box(524, 124, 816, 448);
            Style.Words(box, 32, 18, 750, 32, $"Season {save.Season} is complete", 26, MenuTone.Soft);
            var last = save.History.Count > 0 ? save.History[save.History.Count - 1] : null;
            if (last == null) { Style.Button(box, 388, 352, 400, 76, "NEXT SEASON", MenuTone.Main, StartNextSeason, 46); return; }

            var up = CareerRules.Tiers[Mathf.Min(save.TierNo + 1, CareerRules.Tiers.Length - 1)];
            string how = $"{last.W}-{last.L}, season grade {CareerRules.Letter(last.Grade)}" + (last.Champion ? ", champions" : last.Playoffs ? ", made the playoffs" : ", missed the playoffs");
            if (last.Promoted && (save.CombineDue || save.Draft != null && save.Draft.Done && up.Clubs == null))
            {
                // the road to the pros: the combine, then draft night (C4)
                bool combined = save.Combine != null && save.Combine.Done, drafted = save.Draft != null && save.Draft.Done;
                Style.Name(box, 31, 54, 750, drafted ? "YOU'VE BEEN DRAFTED" : "INVITED TO THE PRO COMBINE", 56);
                Style.Words(box, 32, 112, 750, 36, how, 28);
                Style.Words(box, 32, 160, 750, 72, "Three events, then draft night. Your combine, your season and your fans set your pick.", 26, MenuTone.Soft);
                if (combined) Style.Words(box, 32, 244, 750, 36, $"40 yards in {save.Combine.Forty:0.00} seconds, combine grade {save.Combine.Grade}", 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                if (drafted) Style.Words(box, 32, 284, 750, 36, $"Round {save.Draft.Round}, pick {save.Draft.Pick}: the {FullName(League.Teams[save.Draft.Team])}", 28, MenuTone.Star, TextAnchor.MiddleLeft, true);
                Style.Button(box, 318, 344, 470, 84, drafted ? "START PRO CAREER" : combined ? "DRAFT NIGHT" : "GO TO THE COMBINE", MenuTone.Main, () => { if (drafted) StartNextSeason(); else if (combined) ShowDraft(); else ShowCombine(); }, 42);
                return;
            }
            if (last.Promoted && save.Offers.Count > 0)
            {
                // promotion: clubs a tier up saw you play; pick where you sign
                Style.Name(box, 31, 54, 750, "PROMOTED!", 56);
                Style.Words(box, 32, 112, 750, 36, how, 28);
                Style.Words(box, 32, 148, 750, 34, (save.Offers.Count == 1 ? "An offer" : save.Offers.Count + " offers") + $" from the {up.Name}. Pick where you sign.", 26, MenuTone.Soft);
                for (int i = 0; i < save.Offers.Count && i < 3; i++)
                {
                    int offer = save.Offers[i];
                    // the first one is where you sign; choosing another moves it to the front
                    Style.Button(box, 28 + i * 256, 200, 248, 116, CareerRise.OfferClub(save, offer).name.ToUpperInvariant(), i == 0 ? MenuTone.Chosen : MenuTone.Plain, () => { CareerRise.ChooseOffer(save, offer); CareerSession.Write(); ShowHub(); }, 30);
                }
                Style.Button(box, 388, 344, 400, 84, "SIGN AND START", MenuTone.Main, StartNextSeason, 46);
                return;
            }
            Style.Name(box, 31, 54, 750, last.Champion ? "CHAMPIONS!" : last.Promoted ? "PROMOTED!" : "THAT'S A SEASON", 56);
            Style.Words(box, 32, 112, 750, 36, how, 28);
            if (L.Playoff.Champion >= 0 && !last.Champion) Style.Words(box, 32, 158, 750, 36, "Champions: " + L.Teams[L.Playoff.Champion].Name, 27, MenuTone.Soft);
            int need = CareerRules.Tiers[save.TierNo].MinGrade;
            string next = last.Promoted ? $"You move up to the {up.Name}." : need >= 0 ? $"To move up, finish with a season grade of {need} or better and reach the playoffs." : null;
            if (next != null) Style.Words(box, 32, 204, 750, 72, next, 27, last.Promoted ? MenuTone.Star : MenuTone.Soft);
            Style.Button(box, 388, 344, 400, 84, "NEXT SEASON", MenuTone.Main, StartNextSeason, 46);
        }

        // ------------------------------------------------------------------ practice

        void ShowPractice()
        {
            var save = CareerSession.Save;
            Go("Practice", 2, p =>
            {
                p.Head("PRACTICE", "Extra skill points before the game");
                var a = p.Box(0, 124, 660, 420);
                Style.Words(a, 36, 28, 580, 32, "This week's drill", 26, MenuTone.Soft);
                Style.Name(a, 35, 64, 590, CareerRules.DrillName(CareerRules.DrillFor(save.Player.Pos)), 60);
                Style.Words(a, 36, 134, 590, 110, "Five reps on the field. Good reps earn up to 2 skill points. One drill a week.", 28);
                if (CareerRules.CanTrain(save)) Style.Button(a, 32, 296, 596, 96, "START DRILL", MenuTone.Main, PlayDrill, 54);
                else Done(a, "Done. A new drill comes after the game.");

                int today = CareerSession.Today;
                var b = p.Box(680, 124, 660, 420);
                Style.Words(b, 36, 28, 580, 32, "Today's rep", 26, MenuTone.Soft);
                Style.Name(b, 35, 64, 590, CareerRise.DailyFor(today, save.Player.Pos).Text, 60);
                Style.Words(b, 36, 134, 590, 110, "Do it in your next game for 1 skill point. There is a new one every day.", 28);
                if (CareerRise.DailyDoneToday(save, today)) Done(b, "Done today.");
                else Style.Words(b, 36, 320, 590, 48, "Counts in your next game", 30, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            }, ShowHub);
        }

        void Done(RectTransform box, string words)
        {
            Style.Tick(box, 36, 322, 44);
            Style.Words(box, 94, 320, 530, 48, words, 30, MenuTone.Good, TextAnchor.MiddleLeft, true);
        }

        // ------------------------------------------------------------------ my player

        // Dec 17 (Chris): spend skill points with + and -, see what it costs, then CONFIRM; nothing is spent until then
        readonly Dictionary<Rating, int> _pending = new Dictionary<Rating, int>();
        int PendingTotal() { int n = 0; foreach (var v in _pending.Values) n += v; return n; }
        int Pending(Rating k) => _pending.TryGetValue(k, out var v) ? v : 0;

        public void ShowPlayer()
        {
            var save = CareerSession.Save;
            var me = save.Player;
            Go("My player", 2, p =>
            {
                p.Head(me.First + " " + me.Last, $"{JobName(me.Pos)}, number {me.Number}" + (me.Height > 0 ? $", {CareerBody.HeightText(me.Height)}, {me.Weight} pounds" + (string.IsNullOrEmpty(me.Hometown) ? "" : ", from " + TownName(me.Hometown)) : ""));
                Ratings(p, save);
                var box = p.Box(824, 124, 516, 264);
                Standing(box, 18, "Coach trust", save.Trust, "How much the coach counts on you: your role, your snaps and your featured plays.");
                Standing(box, 140, "Fans", save.Fans, "Big plays and your answers after games move it. It helps on draft night.");

                var ability = p.Box(824, 404, 516, 180);
                var sig = CareerStory.Active(save); var nxt = CareerStory.NextUnlock(save);
                Style.Words(ability, 28, 12, 460, 32, sig != null ? "Your signature ability" : "Signature ability", 25, MenuTone.Soft);
                Style.Words(ability, 28, 44, 460, 60, sig != null ? $"{Plain(sig.Name)}: {MenuWords.Inside(Perk(sig))}" : nxt != null ? $"Reach {nxt.At} {MenuWords.Inside(RatingName(nxt.Needs))} to earn {Plain(nxt.Name)}: {Perk(nxt).ToLowerInvariant()}" : "All earned", 25);
                Style.Button(ability, 24, 110, 468, 56, "SEE ABILITIES", MenuTone.Plain, ShowAbilities, 28);
                p.Press(824, 600, 516, 72, _confirmDelete ? "TAP AGAIN TO DELETE" : "DELETE CAREER", _confirmDelete ? MenuTone.Main : MenuTone.Plain, () =>
                {
                    if (!_confirmDelete) { _confirmDelete = true; ShowPlayer(); return; }
                    _confirmDelete = false; CareerSession.Delete(); _draft = null; _posChosen = false; ShowCreate();
                }, 28);
            }, ShowHub);
        }

        void Standing(RectTransform box, float y, string name, int value, string what)
        {
            Style.Words(box, 28, y, 160, 36, name, 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            Style.Bar(box, 190, y + 13, 210, 12, value / 100f);
            Style.Name(box, 410, y + 1, 78, value.ToString(), 38, TextAnchor.MiddleRight);
            Style.Words(box, 28, y + 38, 460, 62, what, 23, MenuTone.Soft);
        }

        void Ratings(MenuSheet p, CareerSave save)
        {
            var box = p.Box(0, 124, 800, 548);
            int cap = CareerRules.Cap(save), planned = PendingTotal(), left = save.Dev.Bank - planned;
            bool full = save.Dev.Bank > 0 && !CareerRules.CanSpendAny(save);
            Style.Name(box, 30, 18, 480, full ? $"{Many(save.Dev.Bank, "point", "points")} saved" : Many(left, "skill point", "skill points"), 44, TextAnchor.MiddleLeft, left > 0 && !full ? MenuTone.Star : MenuTone.Plain);
            Style.Words(box, 500, 18, 270, 40, $"Ratings go up to {cap}", 25, MenuTone.Soft, TextAnchor.MiddleRight);
            var keys = CareerRules.KeyRatings(save.Player.Pos);
            float rowH = Mathf.Min(72, 390f / keys.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                var k = keys[i];
                int v = CareerRules.RatingOf(save, k) ?? 70, add = Pending(k);
                float y = 70 + i * rowH;
                if (i % 2 == 0) Style.Band(box, 14, y, 772, rowH - 2, 0.05f);
                RatingRow(box, y, rowH - 2, k, v, add, 60, 99, null, MenuTone.Plain, add > 0, left > 0 && v + add < cap,
                    () => { if (Pending(k) > 0) { _pending[k] = Pending(k) - 1; ShowPlayer(); } },
                    () => { if (save.Dev.Bank - PendingTotal() > 0 && v + Pending(k) < cap) { _pending[k] = Pending(k) + 1; ShowPlayer(); } });
            }
            if (planned > 0)
            {
                Style.Button(box, 24, 468, 240, 66, "RESET", MenuTone.Plain, () => { _pending.Clear(); ShowPlayer(); });
                Style.Button(box, 420, 468, 356, 66, "CONFIRM +" + planned, MenuTone.Main, () => ConfirmPending(save), 38);
                return;
            }
            int next = CareerRules.NextCap(save);
            string captain = CareerRise.RoleIndex(save.Trust) < 3 && save.TierNo < 3 ? $" As captain your ratings can go {CareerRules.CaptainBonus} higher." : "";
            Style.Words(box, 30, 464, 740, 72, full ? $"Every rating is as high as it can go for now." + (next > 0 ? $" Move up to the {CareerRules.Tiers[save.TierNo + 1].Name} and it rises to {next}." : "")
                : save.Dev.Bank > 0 ? "Tap + to plan where your points go, then confirm. One point is worth +1." + captain
                : "Win, play well and practice to earn skill points." + captain, 25, MenuTone.Soft);
        }

        /// <summary>Spends the planned points, stays on MY PLAYER, and shows any ability it unlocked.</summary>
        void ConfirmPending(CareerSave save)
        {
            foreach (var kv in _pending) for (int i = 0; i < kv.Value; i++) CareerRules.Raise(save, kv.Key);
            _pending.Clear();
            var unlocks = CareerStory.NewUnlocks(save);
            CareerSession.Write();
            if (unlocks.Count > 0) ShowUnlock(save, unlocks[0]); else ShowPlayer();
        }
    }
}
