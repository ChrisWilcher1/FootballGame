using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Menu;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// MY TEAM: the owner's players as cards, the season, and the steps that set a new team up. It keeps what is chosen
    /// and moves between its pages, which look and move like the rest of the menus. It shows data and sends requests to
    /// <see cref="TeamService"/>; it holds no rules of its own.
    /// </summary>
    public sealed partial class MyTeamScreen : MonoBehaviour
    {
        public Action OnClose;
        public TeamService Team { get; private set; }

        // what the pages show
        public bool Defense { get; private set; }
        public bool Bench { get; private set; }
        public PlayerInfo Chosen => Team.Find(_chosen);
        public PlayerInfo Other => Team.Find(_other);
        /// <summary>What just happened, in a sentence, or null.</summary>
        public string Note { get; private set; }
        public MenuTone NoteTone { get; private set; }

        string _chosen, _other, _filmed;
        MenuPages _pages;
        PortraitStudio _studio;

        /// <summary>Every portrait is ready (captures wait for it).</summary>
        public bool PortraitsDone => (_studio == null || _studio.Done) && (_theirs == null || _theirs.Done);
        public Texture PortraitOf(PlayerInfo p) => _studio != null ? _studio.Of(p.Template.Id) : null;

        void Start()
        {
            _pages = MenuPages.Open(transform, "MyTeamCanvas", 110);
            Team = TeamSession.Open();
            if (!Team.HasTeam) { _pages.Put(new NewerSavePage(this)); return; }
            JustPlayed = TeamOnline.TakePlayed();
            GoOnline();
            var result = TeamGames.TakeResult();   // how the game just played ended
            if (result != null) { Note = result.Text; NoteTone = result.Won ? MenuTone.Good : MenuTone.Plain; }
            if (Team.Setup != SetupStep.Done) { ShowStep(Team.Setup, 1); return; }
            Film();
            _chosen = OnPage()[0].Id;
            if (JustPlayed.Count > 0) _pages.Put(new RewardsPage(this));
            else if (result != null && result.Kind != TeamGameKind.Friendly) ShowSeason(true);
            else _pages.Put(new CardsPage(this));
        }

        /// <summary>Takes the players' pictures in the team's uniform as it is now, the starters first. Who has one already keeps it.</summary>
        void Film()
        {
            var id = Team.Identity;
            string key = $"{id.Mono}/{id.Badge}/{id.Primary}/{id.Secondary}/{id.Accent}";
            if (_studio == null || _filmed != key)
            {
                if (_studio != null) Destroy(_studio.gameObject);
                _studio = PortraitStudio.Create(transform, id); _filmed = key;
            }
            foreach (var p in Team.Players()) _studio.Want(p.Template);
        }

        /// <summary>Another owner's players, in their own uniform.</summary>
        PortraitStudio _theirs;
        public Texture PortraitOf(PlayerTemplate t, bool theirs) => theirs ? _theirs?.Of(t.Id) : _studio?.Of(t.Id);

        /// <summary>A card shows somebody who may not be on the team.</summary>
        void FilmToo(string template, bool small = false) { var t = Team.Template(template); if (t != null && _studio != null) _studio.Want(t, small); }

        // ------------------------------------------------------------------ moving around (buttons, tests and captures)

        /// <summary>One side's seven starters, or the reserves.</summary>
        public void ShowCards(bool defense, bool bench)
        {
            bool here = _pages.Page is CardsPage;
            if (!bench || !Bench) BenchFrom = 0;
            int from = Bench ? 2 : Defense ? 1 : 0, to = bench ? 2 : defense ? 1 : 0;
            Defense = defense; Bench = bench; Note = null;
            var on = OnPage();
            if (on.Find(p => p.Id == _chosen) == null) _chosen = on[0].Id;
            if (!here) _pages.Turn(new CardsPage(this), -1);
            else if (from != to) { _pages.Put(new CardsPage(this)); _pages.Play(_pages.Style.Motion.Deal(_pages.Page, to > from ? 1 : -1)); }
        }

        public void Choose(string ownedId)
        {
            _chosen = ownedId; Note = null;
            var page = new CardsPage(this);
            _pages.Put(page);
            _pages.Pop(page.ChosenCard);
        }

        public void ShowDetails() => _pages.Turn(new DetailsPage(this), 1);

        /// <summary>The chosen player beside another one (the best option when none is named).</summary>
        public void ShowCompare(string other = null)
        {
            var with = Rivals(Chosen);
            if (with.Count == 0) return;
            _other = other ?? with[0].Id;
            Note = null;
            var page = new ComparePage(this);
            if (!(_pages.Page is ComparePage)) { _pages.Turn(page, 1); return; }
            _pages.Put(page);
            _pages.Pop(page.OtherCard);
        }

        public void ShowOpponents() { Note = null; _pages.Turn(new OpponentsPage(this), 1); }

        public void ConfirmSwap()
        {
            var a = Chosen; var b = Other;
            string problem = Team.Swap(_chosen, _other);
            if (problem != null) { Note = problem; NoteTone = MenuTone.Bad; _pages.Put(new ComparePage(this)); return; }
            // follow the man who now starts
            _chosen = Team.Find(a.Id).Spot >= 0 ? a.Id : b.Id;
            Defense = Lineup.UnitOf(Chosen.Spot) == 1; Bench = false;
            Note = $"{b.Template.Name} and {a.Template.Name} traded places. Saved."; NoteTone = MenuTone.Good;
            _pages.Turn(new CardsPage(this), -1);
        }

        /// <summary>A friendly against this club.</summary>
        public void Play(Opponent club) => KickOff(club, false, () => { TeamGames.ArmFriendly(Team, club); return true; });

        /// <summary>Kicks it off: the scene reloads into the game with the starters as they are now.</summary>
        void KickOff(Opponent club, bool away, Func<bool> arm)
        {
            _pages.FinishMove();
            _pages.Block();
            var mine = SnapshotToTeam.StyleOf(Team.Identity);
            KickoffDoors.Run(_pages.Style, "KICK OFF", away ? club.Style : mine, away ? mine : club.Style, gameObject.scene.name, arm, null);
        }

        public void Close()
        {
            OnClose?.Invoke();
            if (_studio != null) Destroy(_studio.gameObject);
            Destroy(_pages.gameObject);
            Destroy(this);
        }

        void OnDestroy() => LeaveOnline();

        // ------------------------------------------------------------------ who is where

        public List<PlayerInfo> OnPage()
        {
            if (!Bench) return Team.Players().FindAll(p => p.Spot >= 0 && Lineup.UnitOf(p.Spot) == 1 == Defense);
            var all = Reserves();
            if (all.Count <= Lineup.PerSide) return all;
            if (BenchFrom >= all.Count) BenchFrom = 0;
            return all.GetRange(BenchFrom, Math.Min(BenchAtOnce, all.Count - BenchFrom));
        }

        /// <summary>Everybody who doesn't start, by position once they no longer fit on one page.</summary>
        public List<PlayerInfo> Reserves()
        {
            var all = Team.Players().FindAll(p => p.Spot < 0);
            if (all.Count > Lineup.PerSide) all.Sort((a, b) => a.Template.Pos != b.Template.Pos ? a.Template.Pos.CompareTo(b.Template.Pos) : a.Overall != b.Overall ? b.Overall - a.Overall : string.CompareOrdinal(a.Id, b.Id));
            return all;
        }

        /// <summary>Reserves shown at once when there are too many for one page, and the first one showing.</summary>
        public const int BenchAtOnce = Lineup.PerSide - 1;
        public int BenchFrom { get; private set; }
        public void MoreReserves()
        {
            BenchFrom += BenchAtOnce; if (BenchFrom >= Reserves().Count) BenchFrom = 0;
            _chosen = OnPage()[0].Id; Note = null;
            _pages.Put(new CardsPage(this)); _pages.Play(_pages.Style.Motion.Deal(_pages.Page, 1));
        }

        /// <summary>The job two players are compared at: the starting spot in question, or else the chosen player's own.</summary>
        public static Position JobFor(PlayerInfo a, PlayerInfo b) => a.Spot >= 0 || b.Spot < 0 ? a.Job : b.Job;

        /// <summary>Everybody who can be compared with him, the swaps that help the team most first.</summary>
        public List<PlayerInfo> Rivals(PlayerInfo me)
        {
            var list = Team.Players().FindAll(p =>
            {
                if (p.Id == me.Id) return false;
                var job = JobFor(me, p);
                return Team.OverallAt(p, job) != null && Team.OverallAt(me, job) != null;
            });
            var worth = new Dictionary<string, double>();
            foreach (var p in list)
            {
                var s = Team.PreviewSwap(me.Id, p.Id);
                // a reserve for a starter comes before two starters trading places, and a swap that isn't allowed comes last
                worth[p.Id] = !s.Allowed ? -1000 : (p.Spot >= 0 && me.Spot >= 0 ? -100 : 0) + s.PowerAfter - s.PowerBefore;
            }
            list.Sort((x, y) => worth[x.Id] != worth[y.Id] ? worth[y.Id].CompareTo(worth[x.Id]) : string.CompareOrdinal(x.Id, y.Id));
            return list;
        }
    }
}
