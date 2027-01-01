using System.Collections.Generic;
using FootballGame.Sim.Career;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using FootballGame.Sim.Net;

namespace FootballGame.Game
{
    // The playbook (Dec 15): tabs (P1), coach's picks for the situation (P2), the new plays (P3), FLIP (P4), the
    // team's scheme shading the picks (P5), and REPEAT / NO HUDDLE (P6).
    public sealed partial class MatchRunner
    {
        bool _flip;

        /// <summary>Your career player's featured plays (the coach draws up one to three, by role).</summary>
        List<FeaturedPlay> Featured(bool offense)
        {
            var list = new List<FeaturedPlay>();
            if (_career == null || _drill != null || CareerRules.IsDefense(_career.Player.Pos) == offense) return list;
            var all = CareerStar.For(_career.Player.Pos);
            int n = System.Math.Min(all.Length, CareerRise.FeaturedCount(_career));
            for (int i = 0; i < n; i++) list.Add(all[i]);
            return list;
        }

        CardItem PlayCard(OffPlay p, string sub = null, string tag = null, string id = null)
        {
            string form = Playbook.Form(p.Form).Name;
            return new CardItem(p.Name, sub ?? p.Desc, id ?? p.Id, Art.PlayArt.Offense(p, _flip), tag ?? (p.Type == PlayType.Run ? "RUN" : form));
        }

        void ShowOffenseBook(int tab)
        {
            var tabs = new List<MatchHud.Tab>();
            var picks = new MatchHud.Tab { Name = "COACH'S PICKS" };
            // 4th down: the kicks come first
            bool kickDrill = _drill != null && _drill.Kind == DrillKind.Kick;   // the tutorial's kicking lesson: the field goal is the only card
            if (_m.CanFieldGoal && (_drill == null || kickDrill))
            {
                double d = ArcadeRules.FieldGoalDistance(_m.Los);
                picks.Items.Add(new CardItem("FIELD GOAL", $"{System.Math.Round(d)} yards · {System.Math.Round(ArcadeRules.FieldGoalOdds(d) * 100)}% from here", "fg", null, "KICK"));
            }
            if (_m.CanPunt && _drill == null) picks.Items.Add(new CardItem("PUNT", "Flip the field and make them go the long way", "punt", null, "KICK"));
            bool late = !_m.Ot.Active && _m.Clock < 60 && _m.Conv == ConvType.None && !_m.ConvPending;
            if (_m.CanRepeat && _drill == null)
            {
                var last = Playbook.ById(_m.LastOffCall);
                if (late && _peer == null) picks.Items.Add(new CardItem("NO HUDDLE", last.Name + " again, hurry to the line", "nohuddle", Art.PlayArt.Offense(last, Playbook.IsFlipped(_m.LastOffCall)), "NO HUDDLE"));
                else picks.Items.Add(new CardItem("REPEAT", last.Name + (Playbook.IsFlipped(_m.LastOffCall) ? " (flipped)" : ""), "repeat", Art.PlayArt.Offense(last, Playbook.IsFlipped(_m.LastOffCall)), "REPEAT"));
            }
            var feat = Featured(true);
            var featIds = new List<string>(); var why = new Dictionary<string, string>();
            foreach (var f in feat) { featIds.Add(f.Id); why[f.Id] = f.Why; }
            var st = _m.OffTeam.Style;
            int slots = System.Math.Max(2, 6 - picks.Items.Count);
            if (_drill == null)
                foreach (var id in PlayCaller.CoachPicks(_m.CallSit(), st != null ? st.OffScheme : OffScheme.Balanced, featIds, System.Math.Min(3, slots)))
                {
                    var p = Playbook.ById(id);
                    picks.Items.Add(why.TryGetValue(id, out var w) ? PlayCard(p, w, "FEATURED") : PlayCard(p));
                }
            if (picks.Items.Count > 0) tabs.Add(picks);
            foreach (PlayCat c in System.Enum.GetValues(typeof(PlayCat)))
            {
                var t = new MatchHud.Tab { Name = Playbook.CatName(c) };
                foreach (var p in Playbook.Plays)
                {
                    if (p.Cat != c) continue;
                    if (kickDrill) continue;
                    if (Playbook.NeedsTe(p)) continue;   // they have a tab of their own
                    if (_drill != null && (p.Type == PlayType.Run) != (_drill.Kind == DrillKind.Run)) continue;   // a drill only offers its kind of play
                    t.Items.Add(why.TryGetValue(p.Id, out var w) ? PlayCard(p, w, "FEATURED") : PlayCard(p));
                }
                if (t.Items.Count > 0) tabs.Add(t);
            }
            // Jan 2027: everything with the tight end in one place, when the team has one
            if (_m.OffTeam.TightEnd != null && !kickDrill)
            {
                var te = new MatchHud.Tab { Name = "TIGHT END" };
                foreach (var p in Playbook.Plays)
                    if (Playbook.NeedsTe(p) && (_drill == null || (p.Type == PlayType.Run) == (_drill.Kind == DrillKind.Run))) te.Items.Add(PlayCard(p, null, Playbook.CatName(p.Cat)));
                if (te.Items.Count > 0) tabs.Add(te);
            }
            // Dec 20 (Chris): SPECIAL TEAMS on 4th down: the kicks and their fakes, run and pass
            if (_drill == null && (_m.CanPunt || _m.CanFieldGoal))
            {
                var stTab = new MatchHud.Tab { Name = "SPECIAL TEAMS" };
                if (_m.CanPunt) stTab.Items.Add(new CardItem("PUNT", "Flip the field and make them go the long way", "punt", null, "KICK"));
                if (_m.CanFieldGoal)
                {
                    double d = ArcadeRules.FieldGoalDistance(_m.Los);
                    stTab.Items.Add(new CardItem("FIELD GOAL", $"{System.Math.Round(d)} yards · {System.Math.Round(ArcadeRules.FieldGoalOdds(d) * 100)}% from here", "fg", null, "KICK"));
                }
                foreach (var p in Playbook.Fakes)
                    if (p.Fake == FakeKind.Punt ? _m.CanPunt : _m.CanFieldGoal) stTab.Items.Add(PlayCard(p, null, "FAKE"));
                tabs.Add(stTab);
            }
            _hud.ShowPlaybook("OFFENSE  ·  " + (_tutorial != null ? _tutorial.Lesson.Pick : _m.DownText() + "  ·  " + _m.SpotText()), _tutorial != null ? _tutorial.NextUp : Situation(), tabs, tab, OnOffensePick, "FLIP", _flip, on => { _flip = on; ShowOffenseBook(_hud.CurrentTab); });
            Tips.Show(_hud, "playcall", "COACH'S PICKS fit the down and distance. The tabs hold the whole playbook; FLIP runs a play to the other side.");
        }

        void OnOffensePick(string id)
        {
            bool hurry = false;
            if (id == "repeat" || id == "nohuddle") { hurry = id == "nohuddle"; id = _m.LastOffCall; }
            else if (id != "fg" && id != "punt") id = Playbook.Flipped(id, _flip);
            CallOffense(id);
            if (hurry) { SetHurryUp(true); _hud.Toast("NO HUDDLE", 1.2f); }
            _menuShown = false; _hud.HideMenu();
        }

        void ShowDefenseBook(int tab)
        {
            var tabs = new List<MatchHud.Tab>();
            var picks = new MatchHud.Tab { Name = "COACH'S PICKS" };
            var feat = Featured(false);
            var featIds = new List<string>(); var why = new Dictionary<string, string>();
            foreach (var f in feat) { featIds.Add(f.Id); why[f.Id] = f.Why; }
            var st = _m.DefTeam.Style;
            foreach (var id in PlayCaller.CoachDefPicks(_m.CallSit(), st != null ? st.DefScheme : DefScheme.Balanced, featIds))
            {
                var c = DefenseCalls.ById(id);
                picks.Items.Add(new CardItem(c.Name, why.TryGetValue(id, out var w) ? w : c.Desc, c.Id, Art.PlayArt.Defense(c), why.ContainsKey(id) ? "FEATURED" : c.Cat));
            }
            tabs.Add(picks);
            foreach (var cat in new[] { "ZONE", "MAN", "BLITZ", "SPECIAL" })
            {
                var t = new MatchHud.Tab { Name = cat };
                foreach (var c in DefenseCalls.Calls)
                    if (c.Cat == cat) t.Items.Add(new CardItem(c.Name, why.TryGetValue(c.Id, out var w) ? w : c.Desc, c.Id, Art.PlayArt.Defense(c), why.ContainsKey(c.Id) ? "FEATURED" : c.Cat));
                if (t.Items.Count > 0) tabs.Add(t);
            }
            // Dec 20 (Chris): SPECIAL TEAMS on 4th down: return, block or safe against the punt; block or safe against the field goal
            if (_drill == null && (_m.CanPunt || _m.CanFieldGoal))
            {
                var t = new MatchHud.Tab { Name = "SPECIAL TEAMS" };
                foreach (var c in StCalls()) t.Items.Add(StCard(c));
                if (t.Items.Count > 0) tabs.Add(t);
            }
            _hud.ShowPlaybook("DEFENSE  ·  " + (_tutorial != null ? _tutorial.Lesson.Pick : _m.DownText() + "  ·  " + _m.SpotText()), _tutorial != null ? _tutorial.NextUp : Situation(), tabs, tab, id => { CallDefense(id); _menuShown = false; _hud.HideMenu(); });
            Tips.Show(_hud, "defcall", "COACH'S PICKS read the situation. ZONE drops into areas, MAN follows a receiver, BLITZ sends extra rushers.");
        }
    
        /// <summary>The special teams calls that fit this 4th down (punt calls when they can punt, field goal calls in range).</summary>
        List<DefCall> StCalls()
        {
            var list = new List<DefCall>();
            bool punt = _m.CanPunt || _m.Kick == KickKind.Punt || _m.LooksLike == KickKind.Punt;
            bool fg = _m.CanFieldGoal || _m.Kick == KickKind.FieldGoal || _m.LooksLike == KickKind.FieldGoal;
            foreach (var c in DefenseCalls.SpecialTeams)
                if (!c.Hidden && (c.Kick == FakeKind.Punt ? punt : fg)) list.Add(c);
            return list;
        }

        CardItem StCard(DefCall c) => new CardItem(c.Name, c.Desc, c.Id, Art.PlayArt.Defense(c), c.St == StMode.Block ? "BLOCK" : c.St == StMode.Safe ? "SAFE" : "RETURN");

        // ---------------------------------------------------------------- Dec 17: defensive audibles (Dec 20: offense too)

        bool _audibleOpen;

        /// <summary>The human's side can check out of its call now (offense: a normal play; defense: any snap but a kickoff).</summary>
        bool AudibleAllowed => _drill == null && (_m.HumanOnOffense ? _m.CanOffAudible : _m.HumanOnDefense && _m.CanAudible);

        /// <summary>Three checks out of the current call: the best ZONE, MAN and BLITZ for the situation that aren't the
        /// call already on (the coach's picks first, then the book), plus the current call to keep it.</summary>
        List<DefCall> AudibleChoices()
        {
            var cur = _m.Call;
            var st = _m.DefTeam.Style;
            var order = new List<string>(PlayCaller.CoachDefPicks(_m.CallSit(), st != null ? st.DefScheme : DefScheme.Balanced, new List<string>(), 8));
            foreach (var c in DefenseCalls.Calls) if (!order.Contains(c.Id)) order.Add(c.Id);
            var list = new List<DefCall>();
            foreach (var cat in new[] { "ZONE", "MAN", "BLITZ" })
                foreach (var id in order)
                {
                    var c = DefenseCalls.ById(id);
                    if (c == null || c == cur || c.Cat != cat) continue;
                    list.Add(c); break;
                }
            foreach (var id in order)
            {
                if (list.Count >= 3) break;
                var c = DefenseCalls.ById(id);
                if (c != null && c != cur && !list.Contains(c)) list.Add(c);
            }
            return list;
        }

        void OpenAudible()
        {
            if (!AudibleAllowed || _hud.MenuOpen) return;
            if (_m.HumanOnOffense) { OpenOffAudible(); return; }
            var cur = _m.Call;
            var tab = new MatchHud.Tab { Name = "AUDIBLES" };
            tab.Items.Add(new CardItem("KEEP: " + cur.Name, cur.Desc, cur.Id, Art.PlayArt.Defense(cur), "CALLED"));
            // Dec 20: against a punt or field goal (or what looks like one) the checks are the other special teams units
            if (_m.LooksLike != KickKind.None)
            {
                foreach (var c in StCalls())
                    if (c != cur && c.Kick == (_m.LooksLike == KickKind.Punt ? FakeKind.Punt : FakeKind.FieldGoal)) tab.Items.Add(StCard(c));
            }
            else
            foreach (var c in AudibleChoices())
                tab.Items.Add(new CardItem(c.Name, c.Desc, c.Id, Art.PlayArt.Defense(c), c.Cat));
            _audibleOpen = true;
            _hud.ShowPlaybook("AUDIBLE  ·  " + _m.DownText() + "  ·  " + _m.SpotText(), "Your call is " + cur.Name + ". Pick a new one or keep it.",
                new List<MatchHud.Tab> { tab }, 0, id =>
                {
                    CloseAudible();
                    if (id != cur.Id && _m.CanAudible) { CallAudible(id); _hud.Toast("AUDIBLE: " + DefenseCalls.ById(id).Name, 1.2f); }
                });
            Tips.Show(_hud, "audible", "Check out of your call before the snap. The game waits while you pick (in head-to-head it doesn't).");
        }

        /// <summary>
        /// Dec 20 (Chris: "the ability to audible on offense"): KEEP, FLIP the same play to the other side, and the best
        /// run, short throw and shot for the situation (the coach's picks), at the line before the snap.
        /// </summary>
        void OpenOffAudible()
        {
            var cur = _m.Play;
            string curId = _m.LastOffCall ?? cur.Id;
            bool flipped = Playbook.IsFlipped(curId);
            var tab = new MatchHud.Tab { Name = "AUDIBLES" };
            tab.Items.Add(new CardItem("KEEP: " + cur.Name, cur.Desc, "keep", Art.PlayArt.Offense(cur, flipped), "CALLED"));
            tab.Items.Add(new CardItem("FLIP: " + cur.Name, "Same play, run to the other side", Playbook.Flipped(cur.Id, !flipped), Art.PlayArt.Offense(cur, !flipped), "FLIP"));
            var st = _m.OffTeam.Style;
            var seen = new HashSet<PlayCat>();
            foreach (var id in PlayCaller.CoachPicks(_m.CallSit(), st != null ? st.OffScheme : OffScheme.Balanced, null, 8))
            {
                var p = Playbook.ById(id);
                if (p.Id == cur.Id || seen.Contains(p.Cat)) continue;
                seen.Add(p.Cat);
                tab.Items.Add(PlayCard(p, null, null, Playbook.Flipped(p.Id, _flip)));
                if (tab.Items.Count >= 5) break;
            }
            _audibleOpen = true;
            _hud.ShowPlaybook("AUDIBLE  ·  " + _m.DownText() + "  ·  " + _m.SpotText(), "Your play is " + cur.Name + ". Pick another or keep it.",
                new List<MatchHud.Tab> { tab }, 0, id =>
                {
                    CloseAudible();
                    if (id != "keep" && _m.CanOffAudible) { CallOffAudible(id); _hud.Toast("AUDIBLE: " + Playbook.ById(id).Name, 1.2f); }
                });
            Tips.Show(_hud, "offaudible", "Check into another play at the line: FLIP runs it to the other side. The game waits while you pick (in head-to-head it doesn't).");
        }

        void CloseAudible() { if (!_audibleOpen) return; _audibleOpen = false; _hud.HideMenu(); }

        /// <summary>The audible goes through the same channels as a play call: the online log, the tape, or straight in.</summary>
        void CallOffAudible(string id)
        {
            if (_peer != null) _peer.Call(CmdKind.OffAudible, id);
            else if (_tape != null) _tape.OffAudible(_m, id);
            else _m.OffAudible(id);
        }

        void CallAudible(string id)
        {
            if (_peer != null) _peer.Call(CmdKind.Audible, id);
            else if (_tape != null) _tape.Audible(_m, id);
            else _m.Audible(id);
        }
}
}
