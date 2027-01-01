using System;

namespace FootballGame.Franchise
{
    /// <summary>
    /// What the server does with a request. The owner decides the name, colors, styles, lineup and season (which earns
    /// nothing); which players there are and how good they are is the server's alone, whatever the phone says.
    /// No server code in here, so the game's own tests run it.
    /// </summary>
    public sealed partial class AccountRules
    {
        readonly Catalog _catalog;
        readonly TeamService _rules;

        public AccountRules(Catalog catalog, IRatingBook book, IClubBook clubs)
        {
            _catalog = catalog;
            _rules = new TeamService(catalog, book, null, clubs);
        }

        /// <param name="now">What is stored, or null.</param>
        /// <param name="store">What to store instead, or null when nothing changes.</param>
        /// <param name="utc">The time, for what is once a day.</param>
        public SyncReply Handle(AccountRecord now, SyncRequest ask, out AccountRecord store, long utc = 0)
        {
            store = null;
            if (now != null) _catalog.BringUpToDate(now.Team);
            if (now != null && now.Chosen == 0) now.Chosen = now.Revision;   // from before earnings had revisions of their own
            if (ask == null) return new SyncReply { Result = SyncResult.Refused, Problem = "nothing was sent" };
            if (ask.Format > AccountRecord.CurrentFormat || ask.SaveVersion > FranchiseState.CurrentVersion) return new SyncReply { Result = SyncResult.ServerBehind };
            if (ask.Format < AccountRecord.CurrentFormat || now != null && ask.SaveVersion < now.Team.Version) return new SyncReply { Result = SyncResult.UpdateGame };
            if (ask.Look) return now == null ? new SyncReply { Result = SyncResult.NoTeam } : Answer(SyncResult.Found, now);
            if (ask.Buy != null && ask.Buy.Length > 0) return Buy(now, ask, out store);
            if (ask.IsCollect) return Collect(now, ask, utc, out store);
            if (string.IsNullOrEmpty(ask.Id) || ask.Id.Length > 64) return new SyncReply { Result = SyncResult.Refused, Problem = "the request has no number" };
            if (now != null && now.LastRequest == ask.Id) return Answer(SyncResult.Saved, now);   // it came twice

            string wrong = ask.Team == null || ask.Team.Setup != SetupStep.Done ? "the team isn't set up yet" : null;
            FranchiseState team = null;
            if (wrong == null)
            {
                team = Merge(now?.Team, ask.Team);
                wrong = _rules.Check(team);
            }
            bool elsewhere = now != null && (now.Chosen > ask.BaseRevision || ask.BaseRevision > now.Revision) && Array.IndexOf(ask.Unanswered ?? new string[0], now.LastRequest) < 0;
            if (elsewhere && !ask.Replace)
                return wrong == null && Same(team, now.Team) ? Answer(SyncResult.Saved, now) : Answer(SyncResult.Changed, now);
            if (wrong != null) return new SyncReply { Result = SyncResult.Refused, Problem = wrong };

            store = now?.Copy() ?? new AccountRecord();
            store.LastRequest = ask.Id; store.Team = team;
            store.Chosen = Up(store);
            return Answer(SyncResult.Saved, store);
        }

        SyncReply Answer(SyncResult result, AccountRecord r) => new SyncReply { Result = result, Revision = r.Revision, Chosen = r.Chosen, Team = r.Team.Copy(), TeamOvr = _rules.OvrOf(r.Team) };

        static int Up(AccountRecord r) { r.Revision++; r.Team.Revision = r.Revision; return r.Revision; }

        const int Remembered = 20;
        /// <summary>The list with one more at the end, and only the newest ones kept.</summary>
        static T[] Add<T>(T[] list, T one, int most)
        {
            var l = new System.Collections.Generic.List<T>(list) { one };
            if (l.Count > most) l.RemoveRange(0, l.Count - most);
            return l.ToArray();
        }

        /// <summary>Upgrades, on the server's own copy of the team.</summary>
        SyncReply Buy(AccountRecord now, SyncRequest ask, out AccountRecord store)
        {
            store = null;
            if (now == null) return new SyncReply { Result = SyncResult.NoTeam };
            if (string.IsNullOrEmpty(ask.Id) || ask.Id.Length > 64) return new SyncReply { Result = SyncResult.Refused, Problem = "the request has no number" };
            if (Array.IndexOf(now.Bought, ask.Id) >= 0) return Answer(SyncResult.Bought, now);   // it came twice
            var team = _rules.Upgrade(now.Team, ask.Buy, out string problem, out _, out _);
            if (team == null) { var no = Answer(SyncResult.Refused, now); no.Problem = problem; return no; }   // with the team as it is, so the screen can catch up
            store = now.Copy();
            store.Team = team; store.Bought = Add(store.Bought, ask.Id, Remembered);
            Up(store);
            return Answer(SyncResult.Bought, store);
        }

        /// <summary>Packs, trades and the like, on the server's own copy of the team. Nobody but the server rolls.</summary>
        SyncReply Collect(AccountRecord now, SyncRequest ask, long utc, out AccountRecord store)
        {
            store = null;
            if (now == null) return new SyncReply { Result = SyncResult.NoTeam };
            if (string.IsNullOrEmpty(ask.Id) || ask.Id.Length > 64 || ask.Collect == null) return new SyncReply { Result = SyncResult.Refused, Problem = "the request has no number" };
            if (Array.IndexOf(now.Bought, ask.Id) >= 0) return Answer(SyncResult.Bought, now);   // it came twice
            var team = _rules.Request(now.Team, ask.Collect, GoalRules.DayOf(utc), Roll, out string problem, out var came);
            if (team == null) { var no = Answer(SyncResult.Refused, now); no.Problem = problem; return no; }
            store = now.Copy();
            store.Team = team; store.Bought = Add(store.Bought, ask.Id, Remembered);
            Up(store);
            var yes = Answer(SyncResult.Bought, store); yes.Came = came;
            return yes;
        }

        /// <summary>A number from 0 up to, not including, this one. Tests bring their own.</summary>
        public Func<int, int> Roll = Fair;
        static readonly System.Security.Cryptography.RandomNumberGenerator Dice = System.Security.Cryptography.RandomNumberGenerator.Create();
        static int Fair(int n)
        {
            var b = new byte[4]; uint most = uint.MaxValue - uint.MaxValue % (uint)n, x;
            do { lock (Dice) Dice.GetBytes(b); x = BitConverter.ToUInt32(b, 0); } while (x >= most);
            return (int)(x % (uint)n);
        }

        /// <summary>The owner's choices on the server's players. The first time, the players are the ones his styles bring.</summary>
        FranchiseState Merge(FranchiseState mine, FranchiseState sent)
        {
            var s = new FranchiseState
            {
                Starters = (string[])(sent.Starters ?? new string[0]).Clone(),
                Identity = sent.Identity?.Copy(), OffenseStyle = sent.OffenseStyle, DefenseStyle = sent.DefenseStyle, Setup = SetupStep.Done,
                Season = sent.Season?.Copy() ?? new SeasonState()
            };
            TeamService.CopyEarnings(mine ?? FirstTeam(sent), s);
            if (s.Identity?.Name != null && s.Identity.Name.Length > 0) s.Identity.Mono = s.Identity.Name.Substring(0, 1).ToUpperInvariant();
            return s;
        }

        /// <summary>
        /// Of the teams a new owner can have, the one he says he has. A style changed later leaves the players alone, so
        /// every pair of styles is tried; a list that is none of them gets the players of the styles he has now.
        /// </summary>
        FranchiseState FirstTeam(FranchiseState sent)
        {
            var s = new FranchiseState(); s.GiveStart();
            if (sent.Players != null)
                foreach (OffenseStyle o in Enum.GetValues(typeof(OffenseStyle)))
                    foreach (DefenseStyle d in Enum.GetValues(typeof(DefenseStyle)))
                    {
                        s.OffenseStyle = o; s.DefenseStyle = d; _catalog.DrawRoster(s);
                        if (Array.TrueForAll(s.Players, p => p.OwnedId == Catalog.TightEndId || Array.Exists(sent.Players, q => q != null && q.OwnedId == p.OwnedId && q.TemplateId == p.TemplateId))) return s;
                    }
            s.OffenseStyle = Enum.IsDefined(typeof(OffenseStyle), sent.OffenseStyle) ? sent.OffenseStyle : OffenseStyle.Balanced;
            s.DefenseStyle = Enum.IsDefined(typeof(DefenseStyle), sent.DefenseStyle) ? sent.DefenseStyle : DefenseStyle.Balanced;
            _catalog.DrawRoster(s);
            return s;
        }

        /// <summary>Do two teams have the same players and choices?</summary>
        public static bool Same(FranchiseState a, FranchiseState b)
        {
            if (a.Identity.City != b.Identity.City || a.Identity.Name != b.Identity.Name || a.Identity.Badge != b.Identity.Badge || a.Identity.Primary != b.Identity.Primary
                || a.Identity.Secondary != b.Identity.Secondary || a.Identity.Accent != b.Identity.Accent || a.OffenseStyle != b.OffenseStyle || a.DefenseStyle != b.DefenseStyle || a.Setup != b.Setup) return false;
            if (!SameList(a.Starters, b.Starters, (x, y) => x == y) || !SameEarnings(a, b)) return false;
            return a.Season.Number == b.Season.Number && a.Season.Seed == b.Season.Seed && SameList(a.Season.Clubs, b.Season.Clubs, (x, y) => x == y)
                && SameList(a.Season.Games, b.Season.Games, (x, y) => x.Round == y.Round && x.Home == y.Home && x.Away == y.Away && x.HomeScore == y.HomeScore && x.AwayScore == y.AwayScore && x.Played == y.Played);
        }

        /// <summary>The same Coins, XP, players, levels and upgrades?</summary>
        public static bool SameEarnings(FranchiseState a, FranchiseState b) =>
            a.Coins == b.Coins && a.Xp == b.Xp && a.FreeUpgrades == b.FreeUpgrades && a.Matches == b.Matches && a.Wins == b.Wins && a.Milestones == b.Milestones && a.Fragments == b.Fragments && a.Goals.Same(b.Goals) && a.Collection.Same(b.Collection)
            && SameList(a.Players, b.Players, (x, y) => x.OwnedId == y.OwnedId && x.TemplateId == y.TemplateId && x.Level == y.Level && x.Xp == y.Xp && x.Extra == y.Extra && x.Mastery == y.Mastery && x.Bought == y.Bought
                && SameList(x.Ups, y.Ups, (u, v) => u.Rating == v.Rating && u.Times == v.Times && u.Added == v.Added));

        static bool SameList<T>(T[] a, T[] b, Func<T, T, bool> same)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (!same(a[i], b[i])) return false;
            return true;
        }
    }
}
