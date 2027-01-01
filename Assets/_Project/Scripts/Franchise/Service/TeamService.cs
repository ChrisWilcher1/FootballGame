using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    public enum LoadResult { Ok, Missing, Damaged, NewerVersion }

    /// <summary>Where the team is kept. Save throws when it can't write.</summary>
    public interface ITeamStore
    {
        /// <summary>The newest save that <paramref name="valid"/> accepts: the last one, or else its backup.</summary>
        LoadResult Load(Func<FranchiseState, bool> valid, out FranchiseState state);
        void Save(FranchiseState state);
        /// <summary>Put a damaged save out of the way without deleting it, before a new team is written.</summary>
        void SetAside();
    }

    /// <summary>One player on the team, with everything a screen needs to show him.</summary>
    public sealed class PlayerInfo
    {
        public OwnedPlayer Owned;
        public PlayerTemplate Template;
        /// <summary>His starting spot (<see cref="Lineup"/>), or -1 for a reserve.</summary>
        public int Spot;
        /// <summary>The job he is shown at: his spot's, or his own position on the bench.</summary>
        public Position Job;
        public int Overall;
        /// <summary>His ratings now, upgrades and all.</summary>
        public IReadOnlyDictionary<string, int> Ratings;
        public string Id => Owned.OwnedId;
        public int Points => UpgradeRules.PointsLeft(Owned);
    }

    /// <summary>What a swap would do, before it is done.</summary>
    public sealed class SwapPreview
    {
        /// <summary>Null when the swap is allowed; otherwise why not, in words for the screen.</summary>
        public string Problem;
        public double PowerBefore, PowerAfter;
        public bool Allowed => Problem == null;
    }

    /// <summary>
    /// The owner's team: reads it, and changes it only through requests that the rules accept. A change is written to the
    /// store before it counts, so the screen never shows something that would be lost.
    /// </summary>
    public sealed partial class TeamService
    {
        readonly Catalog _catalog;
        readonly IRatingBook _book;
        readonly ITeamStore _store;
        readonly IClubBook _clubs;
        FranchiseState _state;

        /// <summary>How opening the save went. With NewerVersion there is no team, and nothing is ever written.</summary>
        public LoadResult Opened { get; private set; }
        public bool HasTeam => _state != null;
        public TeamIdentity Identity => _state.Identity;
        public int Revision => _state.Revision;
        public OffenseStyle OffenseStyle => _state.OffenseStyle;
        public DefenseStyle DefenseStyle => _state.DefenseStyle;
        public SetupStep Setup => _state.Setup;
        /// <summary>The season being played (Number 0: none). For reading; only <see cref="RecordGame"/> changes it.</summary>
        public SeasonState Season => _state.Season;

        public TeamService(Catalog catalog, IRatingBook book, ITeamStore store, IClubBook clubs) { _catalog = catalog; _book = book; _store = store; _clubs = clubs; }

        /// <summary>Open the saved team, or make a new owner's first one.</summary>
        public void Open()
        {
            Opened = _store.Load(s => { _catalog.BringUpToDate(s); return Check(s) == null; }, out _state);
            if (Opened == LoadResult.Ok || Opened == LoadResult.NewerVersion) return;
            if (Opened == LoadResult.Damaged) _store.SetAside();
            var fresh = _catalog.NewTeam();
            string wrong = Check(fresh);
            if (wrong != null) throw new FormatException("The catalog's first team is not legal: " + wrong);
            _store.Save(fresh);
            _state = fresh;
        }

        /// <summary>Null when the team follows the rules; otherwise the first thing wrong with it.</summary>
        public string Check(FranchiseState s)
        {
            if (s?.Identity == null || s.Players == null || s.Starters == null) return "parts are missing";
            if (s.Players.Length < Lineup.Roster || s.Players.Length > PackRules.MostPlayers) return $"{s.Players.Length} players";
            if (s.Starters.Length != Lineup.Starters) return $"{s.Starters.Length} starting spots";
            var byId = new Dictionary<string, PlayerTemplate>();
            var templates = new HashSet<string>();
            foreach (var p in s.Players)
            {
                var t = _catalog.Find(p?.TemplateId);
                if (t == null) return $"unknown player '{p?.TemplateId}'";
                if (string.IsNullOrEmpty(p.OwnedId) || byId.ContainsKey(p.OwnedId) || !templates.Add(p.TemplateId)) return $"{t.Name} is there twice";
                if (p.Level < 1 || p.Xp < 0 || p.Extra < 0 || p.Mastery < 0 || p.Bought < 0 || p.Ups == null) return $"{t.Name} has level {p.Level}";
                foreach (var u in p.Ups) if (u?.Rating == null || !t.Start.ContainsKey(u.Rating) || u.Times < 1 || u.Added < 1 || u.Added > u.Times * UpgradeRules.Step) return $"{t.Name} has an upgrade that can't be";
                if (UpgradeRules.PointsLeft(p) < 0) return $"{t.Name} has more upgrades than Skill Points";
                byId[p.OwnedId] = t;
            }
            if (s.Coins < 0 || s.Xp < 0 || s.FreeUpgrades < 0 || s.Fragments < 0 || s.Milestones < 0 || s.Goals == null || !s.Goals.Whole) return "less than nothing";
            string odd = CheckCollection(s);
            if (odd != null) return odd;
            var used = new HashSet<string>();
            for (int i = 0; i < Lineup.Starters; i++)
            {
                if (s.Starters[i] == null || !byId.TryGetValue(s.Starters[i], out var t)) return $"nobody at {Lineup.NameOf(i)}";
                if (!used.Add(s.Starters[i])) return $"{t.Name} starts twice";
                if (Lineup.FitAt(t, Lineup.PositionAt(i)) == Fit.NotEligible) return $"{t.Name} can't play {Lineup.NameOf(i)}";
            }
            if (!Enum.IsDefined(typeof(OffenseStyle), s.OffenseStyle) || !Enum.IsDefined(typeof(DefenseStyle), s.DefenseStyle) || !Enum.IsDefined(typeof(SetupStep), s.Setup)) return "an unknown style or step";
            return IdentityRules.Check(s.Identity) ?? SeasonRules.Check(s.Season, _clubs);
        }

        // ------------------------------------------------------------------ reading

        /// <summary>The 15 starters in lineup order, then the reserves.</summary>
        public List<PlayerInfo> Players()
        {
            var list = new List<PlayerInfo>(Lineup.Roster);
            for (int i = 0; i < Lineup.Starters; i++) list.Add(Info(_state, _state.Starters[i]));
            foreach (var p in _state.Players) if (Array.IndexOf(_state.Starters, p.OwnedId) < 0) list.Add(Info(_state, p.OwnedId));
            return list;
        }

        public PlayerInfo Find(string ownedId) => Info(_state, ownedId);

        /// <summary>His overall at any job, or null where he isn't eligible.</summary>
        public int? OverallAt(PlayerInfo p, Position job) =>
            Lineup.FitAt(p.Template, job) == Fit.NotEligible ? (int?)null : _book.Overall(p.Ratings, job);

        /// <summary>The team as it takes the field now. A match gets this and nothing else.</summary>
        public RosterSnapshot Snapshot() => SnapshotOf(_state);

        internal RosterSnapshot SnapshotOf(FranchiseState s)
        {
            var men = new List<PlayerInfo>();
            foreach (var id in s.Starters) men.Add(Info(s, id));
            return new RosterSnapshot
            {
                Identity = s.Identity.Copy(), Power = PowerOf(s), OffenseStyle = s.OffenseStyle, DefenseStyle = s.DefenseStyle,
                Starters = men.ConvertAll(p => new SnapshotPlayer
                {
                    OwnedId = p.Id, Name = p.Template.Name, Number = p.Template.Number, Skin = p.Template.Skin,
                    Ratings = string.Join(", ", System.Linq.Enumerable.Select(p.Ratings, r => r.Key + " " + r.Value))
                }).ToArray()
            };
        }

        public string[] KeyRatings(Position job) => _book.KeyRatings(job);

        public double Power => PowerOf(_state);

        /// <summary>The Team OVR of any legal team, by the same rules as this one's.</summary>
        public double OvrOf(FranchiseState s) => PowerOf(s);

        /// <summary>A copy of the team as it is saved.</summary>
        public FranchiseState Saved() => _state.Copy();

        PlayerInfo Info(FranchiseState s, string ownedId)
        {
            var o = Array.Find(s.Players, x => x.OwnedId == ownedId);
            if (o == null) return null;
            var t = _catalog.Find(o.TemplateId);
            int spot = Array.IndexOf(s.Starters, ownedId);
            var job = spot >= 0 ? Lineup.PositionAt(spot) : t.Pos;
            var ratings = UpgradeRules.RatingsOf(t, o);
            return new PlayerInfo { Owned = o, Template = t, Spot = spot, Job = job, Ratings = ratings, Overall = _book.Overall(ratings, job) };
        }

        double PowerOf(FranchiseState s)
        {
            var ovr = new int[Lineup.Starters];
            for (int i = 0; i < ovr.Length; i++) ovr[i] = Info(s, s.Starters[i]).Overall;
            return TeamPower.Of(ovr);
        }

        // ------------------------------------------------------------------ swapping

        public SwapPreview PreviewSwap(string a, string b)
        {
            var after = Swapped(a, b, out string problem);
            double now = Power;
            return new SwapPreview { Problem = problem, PowerBefore = now, PowerAfter = after != null ? PowerOf(after) : now };
        }

        /// <summary>Trade the places of two players. Null when it is done and saved; otherwise why not.</summary>
        public string Swap(string a, string b)
        {
            var after = Swapped(a, b, out string problem);
            return after == null ? problem : Keep(after);
        }

        /// <summary>Saves a changed copy of the team and only then makes it the team. Null when that worked; otherwise why not.</summary>
        string Keep(FranchiseState after)
        {
            after.Revision++;
            try { _store.Save(after); }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) { return "The change could not be saved. Free some space and try again."; }
            _state = after;
            return null;
        }

        /// <summary>The team the server has becomes the team here. Null when that is done and saved; otherwise why not.</summary>
        public string Take(FranchiseState theirs)
        {
            if (theirs?.Players == null || theirs.Starters == null) return Check(theirs);
            var s = theirs.Copy();
            _catalog.BringUpToDate(s);
            string wrong = Check(s);
            if (wrong != null) return wrong;
            s.Revision = _state.Revision;
            return Keep(s);
        }

        FranchiseState Swapped(string a, string b, out string problem)
        {
            var pa = Info(_state, a); var pb = Info(_state, b);
            if (pa == null || pb == null || a == b) { problem = "Pick two different players."; return null; }
            if (pa.Spot < 0 && pb.Spot < 0) { problem = "Both are reserves already."; return null; }
            problem = Misfit(pa, pb.Spot) ?? Misfit(pb, pa.Spot);
            if (problem != null) return null;
            var s = _state.Copy();
            if (pa.Spot >= 0) s.Starters[pa.Spot] = b;
            if (pb.Spot >= 0) s.Starters[pb.Spot] = a;
            return s;
        }

        static string Misfit(PlayerInfo p, int spot) =>
            spot < 0 || Lineup.FitAt(p.Template, Lineup.PositionAt(spot)) != Fit.NotEligible ? null
                : $"{p.Template.Name} can't play {Lineup.NameOf(spot)}.";

        // ------------------------------------------------------------------ setting the team up (each request: null when done and saved)

        /// <summary>Name, colors and badge. The letter on the badge is the team name's first.</summary>
        public string SetIdentity(TeamIdentity id)
        {
            var s = _state.Copy();
            s.Identity = id.Copy();
            s.Identity.City = IdentityRules.Tidy(id.City); s.Identity.Name = IdentityRules.Tidy(id.Name);
            string wrong = IdentityRules.Check(s.Identity);
            if (wrong != null) return wrong;
            s.Identity.Mono = s.Identity.Name.Substring(0, 1).ToUpperInvariant();
            return Keep(s);
        }

        /// <summary>
        /// Both playing styles. Until a new owner has accepted the roster the first players come with them; after that a
        /// style only changes which plays are suggested.
        /// </summary>
        public string SetStyles(OffenseStyle offense, DefenseStyle defense)
        {
            if (offense == OffenseStyle && defense == DefenseStyle) return null;
            var s = _state.Copy();
            s.OffenseStyle = offense; s.DefenseStyle = defense;
            if (DrawingRoster) _catalog.DrawRoster(s);
            return Keep(s);
        }

        /// <summary>The first players still follow the styles.</summary>
        public bool DrawingRoster => Setup != SetupStep.Done && Setup < SetupStep.Roster;

        /// <summary>Where a new owner is; Done ends the setup, and nothing starts it again.</summary>
        public string GoToStep(SetupStep step)
        {
            if (Setup == step) return null;
            if (Setup == SetupStep.Done) return "The team is set up already.";
            var s = _state.Copy(); s.Setup = step;
            return Keep(s);
        }

        // ------------------------------------------------------------------ the season

        /// <summary>Starts the first season, or another one when the last is over.</summary>
        public string StartSeason(int seed)
        {
            if (Season.Number > 0 && SeasonRules.Champion(Season) < 0) return "This season isn't over yet.";
            var s = _state.Copy();
            s.Season = SeasonRules.Start(Season.Number + 1, seed, _clubs.FirstSeason);
            return Keep(s);
        }

        /// <summary>
        /// Writes down how a season game ended and plays the rest of the week. A game counts once: a result for a game
        /// that isn't the next one is refused.
        /// </summary>
        public string RecordGame(int season, int round, int us, int them)
        {
            var s = _state.Copy();
            var g = s.Season.Number == season && season > 0 ? SeasonRules.Next(s.Season) : null;
            if (g == null || g.Round != round) return "That game has been played already.";
            var power = new double[SeasonRules.Teams];
            power[0] = Power;
            for (int i = 1; i < power.Length; i++) power[i] = _clubs.Power(s.Season.Clubs[i - 1]) ?? power[0];
            SeasonRules.Record(s.Season, g, us, them, power);
            return Keep(s);
        }
    }
}
