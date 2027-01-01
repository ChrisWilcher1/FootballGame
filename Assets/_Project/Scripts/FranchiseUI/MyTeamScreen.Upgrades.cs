using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.Game;
using FootballGame.Game.Menu;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// Raising players. The pages show what an upgrade would do before anything is paid; the server does it, and the team
    /// here changes when its answer arrives.
    /// </summary>
    public sealed partial class MyTeamScreen
    {
        /// <summary>The rating being looked at on the upgrade page, and how many upgrades at once.</summary>
        public string Rating { get; private set; }
        public int Times { get; private set; } = 1;
        /// <summary>An upgrade is on its way to the server.</summary>
        public bool Buying { get; private set; }

        /// <summary>Upgrades need the server, and the team has to be saved there.</summary>
        public bool CanUpgrade => _online != null && Team.Setup == SetupStep.Done;
        /// <summary>A new owner's first upgrade costs nothing.</summary>
        public bool FreeOne => Team.FreeUpgrades > 0;

        /// <summary>Skill Points the whole team has left.</summary>
        public int Points { get { int n = 0; foreach (var p in Team.Players()) n += p.Points; return n; } }

        /// <summary>The page for raising the chosen player.</summary>
        public void ShowUpgrade()
        {
            Note = null; Times = 1;
            var p = Chosen; var open = Team.Raisable(p);
            // start on the rating that helps the team most for its Coins
            Rating = open[0]; double best = double.MinValue;
            foreach (var r in open)
            {
                int now = p.Ratings[r];
                if (now >= UpgradeRules.Ceiling(p.Template, r)) continue;
                var s = Team.Preview(Ask(p, r, 1, FreeOne));
                double worth = (s.PowerAfter - s.PowerBefore) / (FreeOne ? 1 : UpgradeRules.PriceAt(now));
                if (worth > best) { best = worth; Rating = r; }
            }
            _pages.Turn(new UpgradePage(this), 1);
        }

        /// <summary>The free upgrade without a player picked: it opens on the one it helps the team most with.</summary>
        public void ShowFreeUpgrade()
        {
            double best = double.MinValue;
            foreach (var p in Team.Players())
                if (p.Spot >= 0)
                    foreach (var r in Team.Raisable(p))
                    {
                        if (p.Ratings[r] >= UpgradeRules.Ceiling(p.Template, r)) continue;
                        double power = Team.Preview(Ask(p, r, 1, true)).PowerAfter;
                        if (power > best) { best = power; _chosen = p.Id; Bench = false; Defense = Lineup.UnitOf(p.Spot) == 1; }
                    }
            ShowUpgrade();
        }

        /// <summary>A request for what is on the page. With <paramref name="look"/> only to see what it would do.</summary>
        static Purchase Ask(PlayerInfo p, string rating, int times, bool free) => new Purchase { OwnedId = p.Id, Rating = rating, From = p.Ratings[rating], Times = free ? 1 : times, Free = free };
        public Purchase Wanted => Ask(Chosen, Rating, Times, FreeOne);

        public void PickRating(string rating) { if (Buying) return; Rating = rating; Times = 1; Note = null; _pages.Put(new UpgradePage(this)); }

        public void ChangeTimes(int by)
        {
            if (Buying || FreeOne) return;
            int was = Times;
            Times = Math.Max(1, Times + by); Note = null;
            if (by > 0 && !Team.Preview(Wanted).Allowed) Times = was;
            _pages.Put(new UpgradePage(this));
        }

        /// <summary>The rating that went up this moment. Only the page that celebrates it sees it.</summary>
        internal sealed class Raise { public string Rating; public int From, To, OverallWas; }
        internal Raise Raised { get; private set; }

        /// <summary>The one tap that pays.</summary>
        public void BuyUpgrade()
        {
            var p = Chosen; bool first = FreeOne; var want = Wanted; double power = Team.Power;
            Buy(new[] { want }, () =>
            {
                var now = Chosen;
                Note = first ? $"{p.Template.Last}'s {TeamPage.RatingName(want.Rating).ToLowerInvariant()} is {now.Ratings[want.Rating]} now. That one was free."
                    : $"{p.Template.Last}'s {TeamPage.RatingName(want.Rating).ToLowerInvariant()} is {now.Ratings[want.Rating]} now.";
                if (!first && Team.Power.ToString("0.0") != power.ToString("0.0")) Note += $" Team OVR {power:0.0} to {Team.Power:0.0}.";
                Times = 1;
                Raised = new Raise { Rating = want.Rating, From = want.From, To = now.Ratings[want.Rating], OverallWas = p.Overall };
            });
        }

        // ------------------------------------------------------------------ suggested upgrades

        public List<Suggestion> Suggested { get; private set; }
        public void ShowSuggested() { Note = null; Bought = null; Suggested = Team.Suggest(); _pages.Turn(new SuggestedPage(this), 1); }

        /// <summary>What UPGRADE ALL just did, and the Team OVR before it. Null before the tap.</summary>
        public List<Suggestion> Bought { get; private set; }
        public double PowerWas { get; private set; }

        public void BuySuggested()
        {
            var list = Suggested; double was = Team.Power;
            Buy(list.ConvertAll(s => s.Buy).ToArray(), () => { Bought = list; PowerWas = was; _cheer = true; });
        }

        void Buy(Purchase[] list, Action done) => Order(() => _online.Buy(list), done);

        /// <summary>One request to the server at a time; the page shows that it is under way.</summary>
        async void Order(Func<System.Threading.Tasks.Task<string>> work, Action done)
        {
            if (Buying || _online == null) return;
            Buying = true; Note = null;
            Redo();
            string problem;
            try { problem = await work(); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("My Team request: " + e); problem = "That didn't work. Nothing was paid; please try again."; }
            if (this == null) return;   // the screen was closed meanwhile
            Buying = false;
            Note = problem; NoteTone = problem == null ? MenuTone.Good : MenuTone.Bad;
            var was = _pages.Page;
            if (problem == null) done();
            if (_pages.Page == was) Redo();   // otherwise it moved on to a page that already knows, and may still be turning its cards
        }

        /// <summary>The page for raising players is drawn again, if it is the one showing.</summary>
        void Redo()
        {
            bool cheer = _cheer || Raised != null; _cheer = false;
            if (_pages.Page is UpgradePage) _pages.Put(new UpgradePage(this));
            else if (RedoPlayers()) { }
            else if (_pages.Page is SuggestedPage) { if (!Buying) Suggested = Team.Suggest(); _pages.Put(new SuggestedPage(this)); }
            Raised = null;
            if (cheer && (_pages.Page as TeamPage)?.Rise is MenuRise rise) { Haptics.Medium(); if (MenuPages.Moving) _pages.Play(rise.Play()); else rise.Done(); }
        }
        bool _cheer;

        /// <summary>Coins, XP or upgrades came from the server: the old copy must never be saved over them.</summary>
        void OnlineBrought()
        {
            bool same = Team.Revision == _sentRevision;
            Team = TeamSession.Open();
            if (same) _sentRevision = Team.Revision;
            _refresh = true;
        }
        bool _refresh;
    }
}
