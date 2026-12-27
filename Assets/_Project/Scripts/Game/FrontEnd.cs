using System;
using System.Collections;
using System.Collections.Generic;
using FootballGame.Game.Menu;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// The menus before a game: an opening screen when the app is freshly opened, the main menu, and a page each for the
    /// matchup, training and settings. It keeps the way back and moves between pages; what is on a page is in the page
    /// itself (Game/Menu). Career, My Team, head-to-head, rosters and the account have screens of their own, which slide in
    /// over the page they were opened from. A game starts by reloading the scene with the choices in <see cref="GameSetup"/>.
    /// </summary>
    public sealed class FrontEnd : MonoBehaviour
    {
        /// <summary>The opening screen has been shown since the app was opened (it never comes back after a game).</summary>
        public static bool Opened;
        static bool _choicesRead;
        const string HomeKey = "fg.menu.home", AwayKey = "fg.menu.away", LevelKey = "fg.menu.level";

        MenuStyle _style;
        RectTransform _canvas;
        CanvasGroup _touch;
        MenuPage _page;
        readonly Stack<MenuPage> _back = new Stack<MenuPage>();
        MenuPage _leaving;
        Coroutine _turn;
        bool _starting;

        /// <summary>The page being shown, by name (tests).</summary>
        public string PageName => _page != null ? _page.Name : "";
        public bool Moving => _turn != null;

        void Start()
        {
            ReadChoices();
            _style = new MenuStyle();
            var go = new GameObject("FrontEndCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _touch = go.GetComponent<CanvasGroup>();
            _canvas = go.GetComponent<RectTransform>();
            UiKit.Fill(UiKit.Img(_canvas, "Night", null, new Color(0.027f, 0.031f, 0.039f)));   // behind a moving page

            bool first = !Opened && !CareerSession.OpenHub && !TeamMode.Reopen && !GameSetup.OpenTutorial;
            Opened = true;
            if (first) { Show(new OpeningPage(), false); return; }
            Show(new MainMenuPage(), false);
            Arrive();
        }

        /// <summary>What happens on reaching the main menu: back into the career or the lessons, or the offer to a new player.</summary>
        void Arrive()
        {
            if (CareerSession.OpenHub) { CareerSession.OpenHub = false; OpenCareer(); }
            else if (TeamMode.Reopen) { TeamMode.Reopen = false; if (TeamMode.Open != null) OpenTeam(); }
            else if (GameSetup.OpenTutorial) { GameSetup.OpenTutorial = false; OpenTraining(); }
            else if (!Tutorial.Offered && !Tutorial.AnyDone) OfferTutorial();
        }

        // ------------------------------------------------------------------ pages

        void Update()
        {
            if (_page != null && _turn == null) _page.Tick(MenuMotion.Step);   // the first frame carries the whole load, which must not eat the opening screen
        }

        T Make<T>(T page) where T : MenuPage { page.Create(this, _canvas, _style); page.Refresh(); return page; }

        /// <summary>Puts up a page; with <paramref name="keep"/>, BACK returns to the one before.</summary>
        void Show(MenuPage page, bool keep)
        {
            if (_starting) return;
            FinishTurn();
            var from = _page;
            if (keep && from != null) _back.Push(from);
            _page = Make(page);
            if (from != null) TurnTo(from, _page, 1, !keep);
        }

        public void Back()
        {
            if (_starting || _back.Count == 0) return;
            FinishTurn();
            var from = _page;
            _page = _back.Pop();
            _page.Root.gameObject.SetActive(true);
            _page.Refresh();
            TurnTo(from, _page, -1, true);
        }

        void TurnTo(MenuPage from, MenuPage to, int dir, bool drop)
        {
            _leaving = from; _dropLeaving = drop;
            _touch.blocksRaycasts = false;
            _turn = StartCoroutine(Run(_style.Motion.Turn(from, to, dir)));
        }
        bool _dropLeaving;

        IEnumerator Run(IEnumerator move) { yield return move; _turn = null; EndTurn(); }

        /// <summary>A new move while one is still going: the old one jumps to its end.</summary>
        void FinishTurn()
        {
            if (_turn == null) return;
            StopCoroutine(_turn); _turn = null;
            EndTurn();
        }

        void EndTurn()
        {
            _touch.blocksRaycasts = true;
            MenuMotion.Settle(_page);
            if (_leaving == null) return;
            if (_dropLeaving) Destroy(_leaving.Root.gameObject);
            else { MenuMotion.Settle(_leaving); _leaving.Root.gameObject.SetActive(false); }
            _leaving = null;
        }

        public void ShowMain() { if (_page is OpeningPage && _turn == null) { Show(new MainMenuPage(), false); Arrive(); } }
        public void ShowMatchup() => Show(new MatchupPage(), true);
        public void ShowSettings() => Show(new SettingsPage(), true);
        public void OpenTraining() => Show(new TrainingPage(), true);

        // ------------------------------------------------------------------ screens with a canvas of their own

        public void OpenCareer() => Open(done => gameObject.AddComponent<CareerScreen>().OnClose = done);
        public void OpenTeam() => Open(done => TeamMode.Open(gameObject, done), true);
        public void OpenAccount() => Open(done => Accounts.Open(gameObject, done));

        public void OpenRosters() => Open(done =>
        {
            var rs = gameObject.AddComponent<RosterScreen>();
            rs.Build = i => League.Build(i, 0); rs.Count = League.Teams.Length; rs.Index = GameSetup.Home;
            rs.OnClose = done;
        });

        public void OpenOnline() => Open(done =>
        {
            var os = gameObject.AddComponent<OnlineScreen>();
            os.Home = GameSetup.Home; os.Away = GameSetup.Away;
            os.OnClose = () =>
            {
                GameSetup.Home = os.Home;   // the team can be changed on the online screen too
                if (GameSetup.Away == GameSetup.Home) GameSetup.Away = (GameSetup.Away + 1) % League.Teams.Length;
                done();
            };
        });

        /// <summary>
        /// Opens another screen over this one and slides it in while the page slides out; the page slides back when it
        /// closes. <paramref name="rebuild"/> makes the page afresh then, for what it shows about that screen.
        /// </summary>
        void Open(Action<Action> open, bool rebuild = false)
        {
            if (_starting) return;
            FinishTurn();
            bool closed = false;
            open(() =>
            {
                if (closed || this == null || _canvas == null) return;
                closed = true;
                if (_slide != null) { StopCoroutine(_slide); _slide = null; }
                _canvas.gameObject.SetActive(true);
                _touch.blocksRaycasts = true;
                if (rebuild) { var old = _page; _page = Make((MenuPage)Activator.CreateInstance(old.GetType())); Destroy(old.Root.gameObject); }
                else { MenuMotion.Settle(_page); _page.Refresh(); }
                TurnTo(null, _page, -1, false);
            });
            _touch.blocksRaycasts = false;
            _slide = StartCoroutine(SlideIn());
        }
        Coroutine _slide;

        IEnumerator SlideIn()
        {
            yield return null;   // the new screen builds itself in its Start
            Canvas top = null;
            foreach (var c in GetComponentsInChildren<Canvas>())
                if (c.isRootCanvas && c.transform != _canvas && (top == null || c.sortingOrder > top.sortingOrder) && c.GetComponentInChildren<SafeFrame>() != null) top = c;
            if (top != null)
            {
                var group = top.gameObject.GetComponent<CanvasGroup>(); if (group == null) group = top.gameObject.AddComponent<CanvasGroup>();
                var body = (RectTransform)top.GetComponentInChildren<SafeFrame>().transform;
                var move = _style.Motion.Turn(_page, null, 1);
                const float time = 0.42f;
                for (float t = 0f; t < time && body != null; t += MenuMotion.Step)
                {
                    move.MoveNext();
                    float k = MenuMotion.EaseOut(t / time);
                    group.alpha = Mathf.Clamp01(t / time * 2f);
                    body.anchoredPosition = new Vector2(620f * (1f - k), 0f);
                    yield return null;
                }
                if (body != null) { group.alpha = 1f; body.anchoredPosition = Vector2.zero; }
            }
            _slide = null;
            _canvas.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ starting a game

        /// <summary>The teams and level of the last game, once each time the app is opened.</summary>
        static void ReadChoices()
        {
            if (_choicesRead) return;
            _choicesRead = true;
            int n = League.Teams.Length, h = PlayerPrefs.GetInt(HomeKey, GameSetup.Home), a = PlayerPrefs.GetInt(AwayKey, GameSetup.Away);
            if (h >= 0 && h < n && a >= 0 && a < n && h != a) { GameSetup.Home = h; GameSetup.Away = a; }
            GameSetup.Difficulty = (Sim.Players.Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(LevelKey, (int)GameSetup.Difficulty), 0, 2);
            GameSetup.HalfSec = PlayerPrefs.GetInt("fg.halfsec", GameSetup.HalfSec);
        }

        public void KickOff()
        {
            if (_starting) return;
            PlayerPrefs.SetInt(HomeKey, GameSetup.Home); PlayerPrefs.SetInt(AwayKey, GameSetup.Away); PlayerPrefs.SetInt(LevelKey, (int)GameSetup.Difficulty);
            PlayerPrefs.Save();
            StartGame("KICK OFF", League.Teams[GameSetup.Home], League.Teams[GameSetup.Away], () =>
            {
                GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false; GameSetup.TeamGame = null;
                GameSetup.Practice = -1; GameSetup.Tutorial = -1;
                ResumeStore.Clear();   // a new game replaces the one left unfinished
                return true;
            });
        }

        public void ResumeGame() { if (!_starting) StartGame("GAME ON", null, null, ResumeStore.Arm); }

        void StartGame(string words, TeamStyle home, TeamStyle away, Func<bool> set)
        {
            FinishTurn();
            _starting = true; _touch.blocksRaycasts = false;
            // set() says no when the saved game turns out to be from another version: then the page stays
            KickoffDoors.Run(_style, words, home, away, gameObject.scene.name, set, () => { _starting = false; _touch.blocksRaycasts = true; });
        }

        // ------------------------------------------------------------------ first launch

        /// <summary>First launch: a new player is offered the lessons once (they stay under TRAINING either way).</summary>
        void OfferTutorial()
        {
            Tutorial.Offered = true;
            var shade = UiKit.Fill(UiKit.Img(_canvas, "TutorialOffer", null, new Color(0.01f, 0.02f, 0.04f, 0.88f)));
            shade.GetComponent<Image>().raycastTarget = true;   // the menu underneath waits for an answer
            var stage = MenuPage.NewRect(UiKit.SafeChild(shade), "Stage");
            stage.gameObject.AddComponent<MenuStage>().Apply();
            var box = _style.Panel(stage, 270, 150, 800, 380);
            _style.Title(box, 40, 44, 720, "NEW HERE?", 66, TextAnchor.MiddleCenter);
            _style.Words(box, 60, 126, 680, 110, "Learn to pass, run, tackle and kick in four quick lessons on the field. You can find them under TRAINING any time.", 28, MenuTone.Soft, TextAnchor.MiddleCenter);
            _style.Button(box, 60, 260, 330, 88, "START LESSONS", MenuTone.Main, () => Tutorial.Begin(0, GameSetup.Home, GameSetup.Away)).name = "Start";
            _style.Button(box, 410, 260, 330, 88, "NOT NOW", MenuTone.Plain, () => Destroy(shade.gameObject)).name = "Later";
        }
    }
}
