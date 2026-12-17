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
            string form = Playbook.Formations.TryGetValue(p.Form, out var fm) ? fm.Name : "SHOTGUN";
            return new CardItem(p.Name, sub ?? p.Desc, id ?? p.Id, Art.PlayArt.Offense(p, _flip), tag ?? (p.Type == PlayType.Run ? "RUN" : form));
        }

        void ShowOffenseBook(int tab)
        {
            var tabs = new List<MatchHud.Tab>();
            var picks = new MatchHud.Tab { Name = "COACH'S PICKS" };
            // 4th down: the kicks come first
            if (_m.CanFieldGoal && _drill == null)
            {
                double d = ArcadeRules.FieldGoalDistance(_m.Los);
                picks.Items.Add(new CardItem("FIELD GOAL", $"{System.Math.Round(d)} yards · {System.Math.Round(ArcadeRules.FieldGoalOdds(d) * 100)}% from here", "fg", null, "KICK"));
            }
            if (_m.CanPunt && _drill == null) picks.Items.Add(new CardItem("PUNT", "Flip the field and make them go the long way", "punt", null, "KICK"));
            bool late = !_m.Ot.Active && _m.Clock < 60 && _m.Conv == ConvType.None && !_m.ConvPending;
            if (_m.CanRepeat && _drill == null && _peer == null)
            {
                var last = Playbook.ById(_m.LastOffCall);
                if (late) picks.Items.Add(new CardItem("NO HUDDLE", last.Name + " again, hurry to the line", "nohuddle", Art.PlayArt.Offense(last, Playbook.IsFlipped(_m.LastOffCall)), "NO HUDDLE"));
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
                    if (_drill != null && (p.Type == PlayType.Run) != (_drill.Kind == DrillKind.Run)) continue;   // a drill only offers its kind of play
                    t.Items.Add(why.TryGetValue(p.Id, out var w) ? PlayCard(p, w, "FEATURED") : PlayCard(p));
                }
                if (t.Items.Count > 0) tabs.Add(t);
            }
            _hud.ShowPlaybook("OFFENSE  ·  " + _m.DownText() + "  ·  " + _m.SpotText(), Situation(), tabs, tab, OnOffensePick, "FLIP", _flip, on => { _flip = on; ShowOffenseBook(_hud.CurrentTab); });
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
            _hud.ShowPlaybook("DEFENSE  ·  " + _m.DownText() + "  ·  " + _m.SpotText(), Situation(), tabs, tab, id => { CallDefense(id); _menuShown = false; _hud.HideMenu(); });
            Tips.Show(_hud, "defcall", "COACH'S PICKS read the situation. ZONE drops into areas, MAN follows a receiver, BLITZ sends extra rushers.");
        }
    
        // ---------------------------------------------------------------- Dec 17: defensive audibles

        bool _audibleOpen;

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
            if (!_m.CanAudible || _hud.MenuOpen || _drill != null) return;
            var cur = _m.Call;
            var tab = new MatchHud.Tab { Name = "AUDIBLES" };
            tab.Items.Add(new CardItem("KEEP: " + cur.Name, cur.Desc, cur.Id, Art.PlayArt.Defense(cur), "CALLED"));
            foreach (var c in AudibleChoices())
                tab.Items.Add(new CardItem(c.Name, c.Desc, c.Id, Art.PlayArt.Defense(c), c.Cat));
            _audibleOpen = true;
            _hud.ShowPlaybook("AUDIBLE  ·  " + _m.DownText() + "  ·  " + _m.SpotText(), "YOUR CALL: " + cur.Name + "  ·  PICK A NEW ONE OR KEEP IT",
                new List<MatchHud.Tab> { tab }, 0, id =>
                {
                    CloseAudible();
                    if (id != cur.Id && _m.CanAudible) { CallAudible(id); _hud.Toast("AUDIBLE: " + DefenseCalls.ById(id).Name, 1.2f); }
                });
            Tips.Show(_hud, "audible", "Check out of your call before the snap. The game waits while you pick (in head-to-head it doesn't).");
        }

        void CloseAudible() { if (!_audibleOpen) return; _audibleOpen = false; _hud.HideMenu(); }

        /// <summary>The audible goes through the same channels as a play call: the online log, the tape, or straight in.</summary>
        void CallAudible(string id)
        {
            if (_peer != null) _peer.Call(CmdKind.Audible, id);
            else if (_tape != null) _tape.Audible(_m, id);
            else _m.Audible(id);
        }
}
}
