using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>What an owner can ask for about new players. New ones go at the end.</summary>
    public enum Collect
    {
        None,
        /// <summary>Two players: the pack at Team Level 2, one from daily goals, or one for Coins.</summary>
        OpenFirst, OpenRecruit, BuyRecruit,
        /// <summary>Three players shown, one to keep: from weekly goals, or for Fragments (<see cref="CollectAsk.Who"/> is the rarity).</summary>
        OpenPick, BuyChoice,
        /// <summary>The one he keeps of the three (template id).</summary>
        Keep,
        /// <summary>One player by name, for Fragments or as the daily offer (template id).</summary>
        BuyNamed, BuyOffer,
        /// <summary>A Skill Point for Fragments, or letting a player go (owned id).</summary>
        BuyPoint, Release,
        /// <summary>Somebody who waits for a place is turned into Fragments (template id).</summary>
        LetGo
    }

    [Serializable]
    public sealed class CollectAsk { public Collect What; public string Who = ""; }

    /// <summary>A player who just came, in the order of the pack.</summary>
    [Serializable]
    public sealed class Newcomer
    {
        public string TemplateId;
        /// <summary>He was there already: these Fragments came instead. 0 for a new player.</summary>
        public int Fragments;
        /// <summary>The team has no place for him yet.</summary>
        public bool Waits;
    }

    public sealed partial class TeamService
    {
        // ------------------------------------------------------------------ reading

        public IReadOnlyList<PlayerTemplate> Everybody => _catalog.Players;
        public PlayerTemplate Template(string id) => _catalog.Find(id);

        /// <summary>The player of this template on the team, or null.</summary>
        public PlayerInfo OwnerOf(string templateId) { var o = Array.Find(_state.Players, p => p.TemplateId == templateId); return o == null ? null : Info(_state, o.OwnedId); }

        /// <summary>The level a new player joins at: a little behind the best on the team.</summary>
        static int JoinsAt(FranchiseState s) { int best = 1; foreach (var p in s.Players) best = Math.Max(best, p.Level); return Math.Max(1, best - PackRules.LevelsBehind); }

        /// <summary>How his card looks before he is on the team; when he is, his own.</summary>
        public PlayerInfo CardOf(string templateId)
        {
            var mine = OwnerOf(templateId);
            if (mine != null) return mine;
            var t = _catalog.Find(templateId);
            return t == null ? null : new PlayerInfo { Owned = new OwnedPlayer { OwnedId = "", TemplateId = t.Id, Level = JoinsAt(_state) }, Template = t, Spot = -1, Job = t.Pos, Ratings = t.Start, Overall = _book.Overall(t.Start, t.Pos) };
        }

        static bool Has(FranchiseState s, string template) => Array.Exists(s.Players, p => p.TemplateId == template) || Array.IndexOf(s.Collection.Waiting, template) >= 0;
        static bool InBook(FranchiseState s, string template) => Has(s, template) || Array.IndexOf(s.Collection.Seen, template) >= 0;
        static int BookCount(FranchiseState s)
        {
            var all = new HashSet<string>(s.Collection.Seen); all.UnionWith(s.Collection.Waiting);
            foreach (var p in s.Players) all.Add(p.TemplateId);
            return all.Count;
        }

        public bool InBook(string template) => InBook(_state, template);
        public int BookCount() => BookCount(_state);
        public int BookPaid => _state.Collection.BookPaid;
        public bool PacksOpen => TeamLevel >= PackRules.OpensAtLevel;
        public int FirstPacks => FirstPacksOf(_state);
        public int RecruitPacks => RecruitsOf(_state);
        public int ScoutPicks => PicksOf(_state);
        /// <summary>Days of finished goals on the way to the next pack.</summary>
        public int DaysToward => _state.Goals.Days % PackRules.DaysForAPack;
        /// <summary>Three players to choose from, or none.</summary>
        public string[] Choice => _state.Collection.Choice;
        public string[] Waiting => _state.Collection.Waiting;
        public bool BoughtOn(int day) => _state.Collection.BuyDay == day;
        public PlayerTemplate OfferOn(int day) => PackRules.OfferOn(_catalog, day, id => InBook(_state, id));
        public static int PointsBought(PlayerInfo p) => p.Owned.Bought;

        static int FirstPacksOf(FranchiseState s) => UpgradeRules.TeamLevel(s) >= PackRules.OpensAtLevel && s.Collection.First == 0 ? 1 : 0;
        static int RecruitsOf(FranchiseState s) => UpgradeRules.TeamLevel(s) >= PackRules.OpensAtLevel ? Math.Max(0, s.Goals.Days / PackRules.DaysForAPack - s.Collection.Recruits) : 0;
        static int PicksOf(FranchiseState s) => Math.Max(0, s.Goals.Weeks - s.Collection.Picks);

        /// <summary>Why this player has no place on the team, in words, or null when he has one.</summary>
        string NoRoom(FranchiseState s, PlayerTemplate t)
        {
            if (s.Players.Length >= PackRules.MostPlayers) return $"Your team is full with {PackRules.MostPlayers} players.";
            var (name, most, jobs) = PackRules.PlaceOf(t.Pos); int n = 0;
            foreach (var p in s.Players) if (Array.IndexOf(jobs, _catalog.Find(p.TemplateId).Pos) >= 0) n++;
            return n < most ? null : $"Your team has {most} {name}, the most there can be.";
        }
        public string NoRoom(PlayerTemplate t) => NoRoom(_state, t);

        /// <summary>Why he can't be let go, or null.</summary>
        public string CantRelease(PlayerInfo p) =>
            p.Spot >= 0 ? "Starters can't be released. Swap him with a reserve first." : _state.Players.Length <= Lineup.Roster ? $"Your team needs at least {Lineup.Roster} players." : null;

        // ------------------------------------------------------------------ requests (the server runs them on its own copy)

        /// <summary>The team after this request, or null and why not.</summary>
        /// <param name="roll">A number from 0 up to, not including, the one asked for. Nobody else decides who is in a pack.</param>
        internal FranchiseState Request(FranchiseState now, CollectAsk ask, int day, Func<int, int> roll, out string problem, out Newcomer[] came)
        {
            came = new Newcomer[0]; problem = null;
            string no = null; var list = new List<Newcomer>();
            var s = now.Copy(); var c = s.Collection;
            var t = _catalog.Find(ask.Who); var o = Array.Find(s.Players, p => p.OwnedId == ask.Who);

            // a choice that is open comes first: nothing else can bring three more
            bool Pay(int coins, int fragments)
            {
                if (s.Coins < coins) no = "You don't have enough Coins.";
                else if (s.Fragments < fragments) no = "You don't have enough Fragments.";
                else { s.Coins -= coins; s.Fragments -= fragments; }
                return no == null;
            }
            bool Open() { if (UpgradeRules.TeamLevel(s) < PackRules.OpensAtLevel) no = $"New players come from Team Level {PackRules.OpensAtLevel}."; return no == null; }
            bool BuysToday() { if (c.BuyDay == day) no = "You've bought one today. Tomorrow there's another."; return no == null; }
            bool NoChoice() { if (c.Choice.Length > 0) no = "Choose one of the three players first."; return no == null; }

            switch (ask.What)
            {
                case Collect.OpenFirst:
                    if (FirstPacksOf(s) < 1) no = Open() ? "You've opened your first pack already." : no;
                    else { c.First++; Pack(Rarity.Uncommon); }
                    break;
                case Collect.OpenRecruit:
                    if (RecruitsOf(s) < 1) no = "There's no pack waiting.";
                    else { c.Recruits++; Pack(Rarity.Common); }
                    break;
                case Collect.BuyRecruit:
                    if (Open() && BuysToday() && Pay(PackRules.PackCoins, 0)) { c.BuyDay = day; Pack(Rarity.Common); }
                    break;
                case Collect.BuyOffer:
                    var offer = PackRules.OfferOn(_catalog, day, id => InBook(s, id));
                    if (!Open() || !BuysToday()) break;
                    if (offer == null || t != offer) no = "That offer is over. Look again.";
                    else if (Pay(PackRules.OfferCoins(offer.Tier), 0)) { c.BuyDay = day; Join(offer); }
                    break;
                case Collect.OpenPick:
                    if (!NoChoice()) break;
                    if (PicksOf(s) < 1) no = "There's no Scout Pick waiting.";
                    else { c.Picks++; Show(i => PackRules.RollRarity(roll, i == 0 ? Rarity.Rare : Rarity.Common)); }
                    break;
                case Collect.BuyChoice:
                    if (!Enum.TryParse(ask.Who, out Rarity r) || !Enum.IsDefined(typeof(Rarity), r) || r == Rarity.Common) no = "There's no such choice.";
                    else if (NoChoice() && Pay(0, PackRules.ChoicePrice(r))) Show(i => r);
                    break;
                case Collect.Keep:
                    if (t == null || Array.IndexOf(c.Choice, t.Id) < 0) no = "That player isn't one of the three.";
                    else { c.Choice = new string[0]; Join(t); }
                    break;
                case Collect.BuyNamed:
                    if (t == null) no = "Nobody knows that player.";
                    else if (Has(s, t.Id)) no = $"{t.Name} is on your team already.";
                    else if (Pay(0, PackRules.NamedPrice(t.Tier))) Join(t);
                    break;
                case Collect.BuyPoint:
                    if (o == null) no = "That player isn't on the team.";
                    else if (o.Bought >= PackRules.MostBoughtPoints) no = $"{_catalog.Find(o.TemplateId).Name} has had all {PackRules.MostBoughtPoints}.";
                    else if (Pay(0, PackRules.PointFragments)) { o.Bought++; o.Extra++; }
                    break;
                case Collect.Release:
                    if (o == null) no = "That player isn't on the team.";
                    else if (Array.IndexOf(s.Starters, o.OwnedId) >= 0) no = "Starters can't be released. Swap him with a reserve first.";
                    else if (s.Players.Length <= Lineup.Roster) no = $"Your team needs at least {Lineup.Roster} players.";
                    else
                    {
                        See(o.TemplateId);
                        s.Players = Array.FindAll(s.Players, p => p != o);
                        s.Fragments += PackRules.CopyValue(_catalog.Find(o.TemplateId).Tier);
                        MoveIn();
                    }
                    break;
                case Collect.LetGo:
                    if (t == null || Array.IndexOf(c.Waiting, t.Id) < 0) no = "That player isn't waiting.";
                    else { See(t.Id); c.Waiting = Array.FindAll(c.Waiting, w => w != t.Id); s.Fragments += PackRules.CopyValue(t.Tier); }
                    break;
                default: no = "Nobody knows that request."; break;
            }
            problem = no;
            if (no != null) return null;
            came = list.ToArray();
            return s;

            void Pack(Rarity least)
            {
                string other = null;
                for (int i = 0; i < PackRules.PackPlayers; i++)
                {
                    var pool = PackRules.PoolOf(_catalog, PackRules.RollRarity(roll, i == 0 ? least : Rarity.Common)); pool.RemoveAll(p => p.Id == other);
                    var who = pool[roll(pool.Count)]; other = who.Id; Join(who);
                }
            }

            // three different players; the ones he doesn't have come first
            void Show(Func<int, Rarity> rarity)
            {
                var three = new List<string>();
                for (int i = 0; i < PackRules.Shown; i++)
                {
                    var pool = PackRules.PoolOf(_catalog, rarity(i)); pool.RemoveAll(p => three.Contains(p.Id));
                    var fresh = pool.FindAll(p => !Has(s, p.Id)); if (fresh.Count > 0) pool = fresh;
                    three.Add(pool[roll(pool.Count)].Id);
                }
                c.Choice = three.ToArray();
            }

            void Join(PlayerTemplate who)
            {
                var n = new Newcomer { TemplateId = who.Id }; list.Add(n);
                if (Has(s, who.Id)) { n.Fragments = PackRules.CopyValue(who.Tier); s.Fragments += n.Fragments; return; }
                if (NoRoom(s, who) == null) AddPlayer(who.Id);
                else { n.Waits = true; c.Waiting = With(c.Waiting, who.Id); }
                while (PackRules.NextBook(c.BookPaid) is (int Players, int Coins) b && BookCount(s) >= b.Players) { c.BookPaid++; s.Coins += b.Coins; }
            }

            void AddPlayer(string template)
            {
                c.Numbered++;
                s.Players = With(s.Players, new OwnedPlayer { OwnedId = "n" + c.Numbered, TemplateId = template, Level = JoinsAt(s) });
            }

            // whoever has waited longest and has a place now
            void MoveIn()
            {
                foreach (var w in (string[])c.Waiting.Clone())
                    if (NoRoom(s, _catalog.Find(w)) == null) { c.Waiting = Array.FindAll(c.Waiting, x => x != w); AddPlayer(w); }
            }

            void See(string template) { if (Array.IndexOf(c.Seen, template) < 0) c.Seen = With(c.Seen, template); }
        }

        static T[] With<T>(T[] list, T one) { var l = new T[list.Length + 1]; list.CopyTo(l, 0); l[list.Length] = one; return l; }

        /// <summary>What is wrong with what a team has collected, or null.</summary>
        string CheckCollection(FranchiseState s)
        {
            var c = s.Collection;
            if (c == null || !c.Whole) return "parts of the collection are missing";
            foreach (var list in new[] { c.Seen, c.Waiting, c.Choice })
                foreach (var id in list) if (_catalog.Find(id) == null) return $"unknown player '{id}'";
            foreach (var w in c.Waiting) if (Array.Exists(s.Players, p => p.TemplateId == w)) return $"{_catalog.Find(w).Name} is there twice";
            return null;
        }
    }
}
