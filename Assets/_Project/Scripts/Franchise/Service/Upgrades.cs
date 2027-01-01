using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>A request to raise one rating of one player, as the owner saw it on the screen.</summary>
    [Serializable]
    public sealed class Purchase
    {
        public string OwnedId, Rating;
        /// <summary>The rating before; a request made on an old screen is refused, so one tap never counts twice.</summary>
        public int From;
        public int Times = 1;
        /// <summary>Use the free upgrade a new owner has.</summary>
        public bool Free;
    }

    /// <summary>What a list of upgrades would cost and do, before anything is paid.</summary>
    public sealed class UpgradePreview
    {
        /// <summary>Null when it can be bought; otherwise why not, in words for the screen.</summary>
        public string Problem;
        public int Coins, Points;
        public double PowerBefore, PowerAfter;
        public bool Allowed => Problem == null;
        internal FranchiseState After;
    }

    /// <summary>One line of the suggested upgrades.</summary>
    public sealed class Suggestion
    {
        public Purchase Buy;
        public PlayerInfo Player;
        public int To, Coins;
    }

    /// <summary>
    /// Raising players. The server runs <see cref="Upgrade"/> on its own copy of the team; the phone runs the same code to
    /// show what would happen, and its team changes only when the server's answer arrives.
    /// </summary>
    public sealed partial class TeamService
    {
        public int Coins => _state.Coins;
        public int TeamXp => _state.Xp;
        public int TeamLevel => UpgradeRules.TeamLevel(_state);
        public int FreeUpgrades => _state.FreeUpgrades;
        public int Fragments => _state.Fragments;
        /// <summary>Milestones reached (<see cref="Milestones"/>).</summary>
        public int MilestonesHad => _state.Milestones;
        /// <summary>Goals as they stand on this day (<see cref="GoalRules.DayOf"/>).</summary>
        public GoalState GoalsOn(int day) => GoalRules.At(_state.Goals, day);
        public int Matches => _state.Matches;
        public int Wins => _state.Wins;

        /// <summary>The ratings of his that can be raised, the ones that make his overall first, then the rest.</summary>
        public List<string> Raisable(PlayerInfo p)
        {
            var list = new List<string>(KeyRatings(p.Job));
            foreach (var r in p.Ratings.Keys) if (!list.Contains(r)) list.Add(r);
            list.RemoveAll(r => !p.Ratings.ContainsKey(r) || !UpgradeRules.HasJob(p.Template.Pos, r));
            return list;
        }

        public UpgradePreview Preview(params Purchase[] list)
        {
            var p = new UpgradePreview { PowerBefore = Power };
            p.After = Upgrade(_state, list, out p.Problem, out p.Coins, out p.Points);
            p.PowerAfter = p.After != null ? PowerOf(p.After) : p.PowerBefore;
            return p;
        }

        /// <summary>The player as the preview leaves him.</summary>
        public PlayerInfo After(UpgradePreview p, string ownedId) => Info(p.After ?? _state, ownedId);

        /// <summary>
        /// The team after these upgrades, or null and why not. All of them happen or none does. Nothing goes past a
        /// ceiling, and each +2 takes one Skill Point and the Coins for the rating as it is at that moment.
        /// </summary>
        internal FranchiseState Upgrade(FranchiseState now, Purchase[] list, out string problem, out int coins, out int points)
        {
            problem = null; coins = points = 0;
            if (list == null || list.Length == 0 || list.Length > 400) { problem = "Pick a rating to raise."; return null; }
            var s = now.Copy();
            foreach (var b in list)
            {
                var o = Array.Find(s.Players, x => x.OwnedId == b?.OwnedId);
                var t = o == null ? null : _catalog.Find(o.TemplateId);
                if (t == null) { problem = "That player isn't on the team."; return null; }
                if (b.Rating == null || !t.Start.ContainsKey(b.Rating) || !UpgradeRules.HasJob(t.Pos, b.Rating)) { problem = "That rating can't be raised."; return null; }
                int v = UpgradeRules.RatingsOf(t, o)[b.Rating], top = UpgradeRules.Ceiling(t, b.Rating);
                if (v != b.From) { problem = $"{t.Name} has changed since. Look again."; return null; }
                if (b.Times < 1 || b.Times > 60 || b.Free && b.Times != 1) { problem = "That many upgrades can't be bought at once."; return null; }
                for (int i = 0; i < b.Times; i++)
                {
                    if (v >= top) { problem = $"{t.Name} can't go higher than {top} there."; return null; }
                    int price = UpgradeRules.PriceAt(v);
                    if (b.Free)
                    {
                        if (s.FreeUpgrades < 1) { problem = "The free upgrade has been used."; return null; }
                        s.FreeUpgrades--; o.Extra++; price = 0;
                    }
                    else points++;
                    if (UpgradeRules.PointsLeft(o) < 1) { problem = $"{t.Name} has no Skill Points left."; return null; }
                    if (s.Coins < price) { problem = "You don't have enough Coins."; return null; }
                    s.Coins -= price; coins += price;
                    int add = Math.Min(UpgradeRules.Step, top - v);
                    Raise(o, b.Rating, add);
                    v += add;
                }
            }
            return s;
        }

        static void Raise(OwnedPlayer o, string rating, int add)
        {
            var u = Array.Find(o.Ups, x => x.Rating == rating);
            if (u == null)
            {
                u = new RatingUp { Rating = rating };
                Array.Resize(ref o.Ups, o.Ups.Length + 1);
                o.Ups[o.Ups.Length - 1] = u;
            }
            u.Times++; u.Added += add;
        }

        // ------------------------------------------------------------------ suggested upgrades

        /// <summary>
        /// How to spend what there is: again and again the upgrade that brings the team the most for its Coins, leaning
        /// toward what each player is made for. Starters only: with up to 26 reserves the Coins would be gone before they
        /// reach anybody who plays.
        /// </summary>
        public List<Suggestion> Suggest()
        {
            var men = Players().FindAll(p => p.Spot >= 0);
            var now = new Dictionary<string, Dictionary<string, int>>(); var left = new Dictionary<string, int>();
            foreach (var p in men)
            {
                var r = new Dictionary<string, int>(); foreach (var kv in p.Ratings) r[kv.Key] = kv.Value;
                now[p.Id] = r; left[p.Id] = UpgradeRules.PointsLeft(p.Owned);
            }
            int coins = Coins;
            var list = new List<Suggestion>();
            while (true)
            {
                PlayerInfo who = null; string what = null; double best = 0; int pay = 0;
                foreach (var p in men)
                {
                    if (left[p.Id] < 1) continue;
                    foreach (var (rating, percent) in _book.Weights(p.Job))
                    {
                        if (!now[p.Id].TryGetValue(rating, out int v) || !UpgradeRules.HasJob(p.Template.Pos, rating)) continue;
                        int top = UpgradeRules.Ceiling(p.Template, rating);
                        if (v >= top) continue;
                        int price = UpgradeRules.PriceAt(v);
                        if (price > coins) continue;
                        double worth = percent * Math.Min(UpgradeRules.Step, top - v) * TeamPower.Weight(p.Job)
                            * (UpgradeRules.IsSpecialty(p.Template, rating) ? 1.25 : 1) / price;
                        if (worth > best) { best = worth; who = p; what = rating; pay = price; }
                    }
                }
                if (who == null) break;
                var s = list.Find(x => x.Player.Id == who.Id && x.Buy.Rating == what);
                if (s == null) list.Add(s = new Suggestion { Player = who, Buy = new Purchase { OwnedId = who.Id, Rating = what, From = now[who.Id][what], Times = 0 }, To = now[who.Id][what] });
                int to = Math.Min(s.To + UpgradeRules.Step, UpgradeRules.Ceiling(who.Template, what));
                s.To = to; s.Buy.Times++; s.Coins += pay;
                now[who.Id][what] = to; left[who.Id]--; coins -= pay;
            }
            return list;
        }

        // ------------------------------------------------------------------ what the server's answer brings

        /// <summary>
        /// Puts what only the server decides (Coins, XP, levels, upgrades) into the team here, and leaves the owner's own
        /// choices as they are. Null when that is done and saved, or nothing was different; otherwise why not.
        /// </summary>
        public string TakeEarnings(FranchiseState theirs)
        {
            var s = _state.Copy();
            CopyEarnings(theirs, s);
            if (AccountRules.SameEarnings(s, _state)) return null;
            string wrong = Check(s);
            return wrong ?? Keep(s);
        }

        internal static void CopyEarnings(FranchiseState from, FranchiseState to)
        {
            to.Coins = from.Coins; to.Xp = from.Xp; to.FreeUpgrades = from.FreeUpgrades; to.Matches = from.Matches; to.Wins = from.Wins;
            to.Milestones = from.Milestones; to.Fragments = from.Fragments; to.Goals = from.Goals?.Copy() ?? new GoalState(); to.Collection = from.Collection?.Copy() ?? new CollectionState();
            to.Players = from.Copy().Players;
        }
    }
}
