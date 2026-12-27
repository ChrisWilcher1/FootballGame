using System;
using System.Collections;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// MY TEAM: the owner's 20 players as cards. It keeps what is chosen and moves between its pages (the cards, one
    /// player's details, two players side by side, who to play), which look and move like the rest of the menus. It shows
    /// data and sends requests to <see cref="TeamService"/>; it holds no rules of its own.
    /// </summary>
    public sealed class MyTeamScreen : MonoBehaviour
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

        string _chosen, _other;
        readonly MenuStyle _style = new MenuStyle();
        Canvas _canvas;
        CanvasGroup _touch;
        PortraitStudio _studio;
        MenuPage _page, _leaving;
        Coroutine _move;

        /// <summary>Every portrait is ready (captures wait for it).</summary>
        public bool PortraitsDone => _studio == null || _studio.Done;
        public Texture PortraitOf(PlayerInfo p) => _studio != null ? _studio.Of(p.Id) : null;

        void Start()
        {
            var go = new GameObject("MyTeamCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 110;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _touch = go.GetComponent<CanvasGroup>();
            UiKit.Fill(UiKit.Img(go.transform, "Night", null, new Color(0.027f, 0.031f, 0.039f))).GetComponent<Image>().raycastTarget = true;   // nothing underneath can be tapped

            Team = TeamSession.Open();
            if (!Team.HasTeam) { Put(new NewerSavePage(this)); return; }
            _studio = PortraitStudio.Create(transform, Team.Identity, Team.Players());
            _chosen = OnPage()[0].Id;
            if (TeamGames.TakeResult() is (string text, bool won)) { Note = text; NoteTone = won ? MenuTone.Good : MenuTone.Plain; }   // how the game just played ended
            Put(new CardsPage(this));
        }

        // ------------------------------------------------------------------ moving around (buttons, tests and captures)

        /// <summary>One side's seven starters, or the reserves.</summary>
        public void ShowCards(bool defense, bool bench)
        {
            bool here = _page is CardsPage;
            int from = Bench ? 2 : Defense ? 1 : 0, to = bench ? 2 : defense ? 1 : 0;
            Defense = defense; Bench = bench; Note = null;
            var on = OnPage();
            if (on.Find(p => p.Id == _chosen) == null) _chosen = on[0].Id;
            if (!here) Turn(new CardsPage(this), -1);
            else if (from != to) { Put(new CardsPage(this)); Play(_style.Motion.Deal(_page, to > from ? 1 : -1)); }
        }

        public void Choose(string ownedId)
        {
            _chosen = ownedId; Note = null;
            var page = new CardsPage(this);
            Put(page);
            Play(_style.Motion.Pop(page, page.ChosenCard));
        }

        public void ShowDetails() => Turn(new DetailsPage(this), 1);

        /// <summary>The chosen player beside another one (the best option when none is named).</summary>
        public void ShowCompare(string other = null)
        {
            var with = Rivals(Chosen);
            if (with.Count == 0) return;
            _other = other ?? with[0].Id;
            Note = null;
            var page = new ComparePage(this);
            if (!(_page is ComparePage)) { Turn(page, 1); return; }
            Put(page);
            Play(_style.Motion.Pop(page, page.OtherCard));
        }

        public void ShowOpponents() { Note = null; Turn(new OpponentsPage(this), 1); }

        public void ConfirmSwap()
        {
            var a = Chosen; var b = Other;
            string problem = Team.Swap(_chosen, _other);
            if (problem != null) { Note = problem; NoteTone = MenuTone.Bad; Put(new ComparePage(this)); return; }
            // follow the man who now starts
            _chosen = Team.Find(a.Id).Spot >= 0 ? a.Id : b.Id;
            Defense = Chosen.Spot >= Lineup.PerSide; Bench = false;
            Note = $"{b.Template.Name} and {a.Template.Name} traded places. Saved."; NoteTone = MenuTone.Good;
            Turn(new CardsPage(this), -1);
        }

        /// <summary>Kicks it off: the scene reloads into the game with the starters as they are now.</summary>
        public void Play(Opponent club)
        {
            FinishMove();
            _touch.blocksRaycasts = false;
            KickoffDoors.Run(_style, "KICK OFF", SnapshotToTeam.StyleOf(Team.Identity), club.Style, gameObject.scene.name,
                () => { TeamGames.Arm(Team, club); return true; }, null);
        }

        public void Close()
        {
            OnClose?.Invoke();
            if (_studio != null) Destroy(_studio.gameObject);
            Destroy(_canvas.gameObject);
            Destroy(this);
        }

        // ------------------------------------------------------------------ who is where

        public List<PlayerInfo> OnPage() => Team.Players().FindAll(p => Bench ? p.Spot < 0 : p.Spot >= 0 && p.Spot >= Lineup.PerSide == Defense);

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

        // ------------------------------------------------------------------ pages

        T Make<T>(T page) where T : MenuPage { page.Create(null, (RectTransform)_canvas.transform, _style); return page; }

        /// <summary>Shows a page at once, in place of the one before.</summary>
        void Put(MenuPage page)
        {
            FinishMove();
            var old = _page;
            _page = Make(page);
            if (old != null) { old.Root.gameObject.SetActive(false); Destroy(old.Root.gameObject); }
        }

        /// <summary>Pans to a page: 1 going deeper, -1 coming back.</summary>
        void Turn(MenuPage page, int dir)
        {
            FinishMove();
            _leaving = _page;
            _page = Make(page);
            _touch.blocksRaycasts = false;
            Play(_style.Motion.Turn(_leaving, _page, dir));
        }

        void Play(IEnumerator move) => _move = StartCoroutine(Run(move));
        IEnumerator Run(IEnumerator move) { yield return move; EndMove(); }

        void FinishMove()
        {
            if (_move == null) return;
            StopCoroutine(_move);
            EndMove();
        }

        void EndMove()
        {
            _move = null;
            _touch.blocksRaycasts = true;
            MenuMotion.Settle(_page);
            if (_leaving != null) { _leaving.Root.gameObject.SetActive(false); Destroy(_leaving.Root.gameObject); }
            _leaving = null;
        }
    }
}
