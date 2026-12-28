using System;

namespace FootballGame.Franchise
{
    /// <summary>
    /// What the server does with a request. The owner decides the name, colors, styles, lineup and season (which earns
    /// nothing); which players there are and how good they are is the server's alone, whatever the phone says.
    /// No server code in here, so the game's own tests run it.
    /// </summary>
    public sealed class AccountRules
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
        public SyncReply Handle(AccountRecord now, SyncRequest ask, out AccountRecord store)
        {
            store = null;
            if (ask == null) return new SyncReply { Result = SyncResult.Refused, Problem = "nothing was sent" };
            if (ask.Format > AccountRecord.CurrentFormat || ask.SaveVersion > FranchiseState.CurrentVersion) return new SyncReply { Result = SyncResult.ServerBehind };
            if (ask.Format < AccountRecord.CurrentFormat || now != null && ask.SaveVersion < now.Team.Version) return new SyncReply { Result = SyncResult.UpdateGame };
            if (ask.Look) return now == null ? new SyncReply { Result = SyncResult.NoTeam } : Answer(SyncResult.Found, now);
            if (string.IsNullOrEmpty(ask.Id) || ask.Id.Length > 64) return new SyncReply { Result = SyncResult.Refused, Problem = "the request has no number" };
            if (now != null && now.LastRequest == ask.Id) return Answer(SyncResult.Saved, now);   // it came twice

            string wrong = ask.Team == null || ask.Team.Setup != SetupStep.Done ? "the team isn't set up yet" : null;
            FranchiseState team = null;
            if (wrong == null)
            {
                team = Merge(now?.Team, ask.Team);
                wrong = _rules.Check(team);
            }
            bool elsewhere = now != null && now.Revision != ask.BaseRevision && Array.IndexOf(ask.Unanswered ?? new string[0], now.LastRequest) < 0;
            if (elsewhere && !ask.Replace)
                return wrong == null && Same(team, now.Team) ? Answer(SyncResult.Saved, now) : Answer(SyncResult.Changed, now);
            if (wrong != null) return new SyncReply { Result = SyncResult.Refused, Problem = wrong };

            store = new AccountRecord { Revision = (now?.Revision ?? 0) + 1, LastRequest = ask.Id, Team = team };
            team.Revision = store.Revision;
            return Answer(SyncResult.Saved, store);
        }

        SyncReply Answer(SyncResult result, AccountRecord r) => new SyncReply { Result = result, Revision = r.Revision, Team = r.Team.Copy(), TeamOvr = _rules.OvrOf(r.Team) };

        /// <summary>The owner's choices on the server's players. The first time, the players are the ones his styles bring.</summary>
        FranchiseState Merge(FranchiseState mine, FranchiseState sent)
        {
            var s = new FranchiseState
            {
                Players = (mine ?? FirstTeam(sent)).Copy().Players, Starters = (string[])(sent.Starters ?? new string[0]).Clone(),
                Identity = sent.Identity?.Copy(), OffenseStyle = sent.OffenseStyle, DefenseStyle = sent.DefenseStyle, Setup = SetupStep.Done,
                Season = sent.Season?.Copy() ?? new SeasonState()
            };
            if (s.Identity?.Name != null && s.Identity.Name.Length > 0) s.Identity.Mono = s.Identity.Name.Substring(0, 1).ToUpperInvariant();
            return s;
        }

        /// <summary>
        /// Of the teams a new owner can have, the one he says he has. A style changed later leaves the players alone, so
        /// every pair of styles is tried; a list that is none of them gets the players of the styles he has now.
        /// </summary>
        FranchiseState FirstTeam(FranchiseState sent)
        {
            var s = new FranchiseState();
            if (sent.Players != null)
                foreach (OffenseStyle o in Enum.GetValues(typeof(OffenseStyle)))
                    foreach (DefenseStyle d in Enum.GetValues(typeof(DefenseStyle)))
                    {
                        s.OffenseStyle = o; s.DefenseStyle = d; _catalog.DrawRoster(s);
                        if (Array.TrueForAll(s.Players, p => Array.Exists(sent.Players, q => q != null && q.OwnedId == p.OwnedId && q.TemplateId == p.TemplateId))) return s;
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
            if (!SameList(a.Starters, b.Starters, (x, y) => x == y) || !SameList(a.Players, b.Players, (x, y) => x.OwnedId == y.OwnedId && x.TemplateId == y.TemplateId && x.Level == y.Level)) return false;
            return a.Season.Number == b.Season.Number && a.Season.Seed == b.Season.Seed && SameList(a.Season.Clubs, b.Season.Clubs, (x, y) => x == y)
                && SameList(a.Season.Games, b.Season.Games, (x, y) => x.Round == y.Round && x.Home == y.Home && x.Away == y.Away && x.HomeScore == y.HomeScore && x.AwayScore == y.AwayScore && x.Played == y.Played);
        }

        static bool SameList<T>(T[] a, T[] b, Func<T, T, bool> same)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (!same(a[i], b[i])) return false;
            return true;
        }
    }
}
