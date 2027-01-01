using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>
    /// The pages of a screen that has a canvas of its own (career, head-to-head, rosters, profile, My Team): one page
    /// shows at a time, and going to another one pans or swaps in place. Touches wait until a pan has landed.
    /// </summary>
    public sealed class MenuPages : MonoBehaviour
    {
        /// <summary>Captures that only want finished pages turn this off; pages then change at once.</summary>
        public static bool Moving = true;

        public readonly MenuStyle Style = new MenuStyle();
        public MenuPage Page { get; private set; }

        CanvasGroup _touch;
        MenuPage _leaving;
        Coroutine _move;

        /// <summary>Pages opened over the field of a match have nothing of their own behind them.</summary>
        public static MenuPages Open(Transform parent, string name, int order, bool overField = false)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            UiKit.Fill(UiKit.Img(go.transform, "Night", null, overField ? Color.clear : new Color(0.027f, 0.031f, 0.039f))).GetComponent<Image>().raycastTarget = true;   // nothing underneath can be tapped
            var pages = go.AddComponent<MenuPages>();
            pages._touch = go.GetComponent<CanvasGroup>();
            return pages;
        }

        /// <summary>
        /// Shows a page: the same one again is swapped in place, another one pans in. The way it pans follows how deep the
        /// two pages are, unless <paramref name="dir"/> says so (1 going deeper, -1 coming back).
        /// </summary>
        public void Go(MenuPage page, int dir = 0)
        {
            if (Page == null || !Moving || Page.Name == page.Name) Put(page);
            else Turn(page, dir != 0 ? dir : page.Depth < Page.Depth ? -1 : 1);
        }

        /// <summary>Shows a page at once, in place of the one before.</summary>
        public void Put(MenuPage page)
        {
            FinishMove();
            var old = Page;
            Page = page;
            Make();
            Drop(old);
        }

        /// <summary>Pans to a page: 1 going deeper, -1 coming back.</summary>
        public void Turn(MenuPage page, int dir)
        {
            FinishMove();
            if (!Moving) { Put(page); return; }
            _leaving = Page;
            Page = page;
            Make();
            Block();
            Play(Style.Motion.Turn(_leaving, Page, dir));
        }

        /// <summary>A card on the page now showing springs up, unless the page is still coming in.</summary>
        public void Pop(RectTransform card) { if (card != null && _move == null) Play(Style.Motion.Pop(Page, card)); }

        /// <summary>A move of the page now showing, which ends with everything in its place.</summary>
        public void Play(IEnumerator move)
        {
            FinishMove(false);
            if (!Moving) { EndMove(); return; }
            _move = StartCoroutine(Run(move));
        }

        /// <summary>A move is still going on.</summary>
        public bool Busy => _move != null;

        /// <summary>No more taps: something else has taken over.</summary>
        public void Block() => _touch.blocksRaycasts = false;

        void Make() { Page.Create(null, (RectTransform)transform, Style); Page.Refresh(); }
        static void Drop(MenuPage page) { if (page != null) { page.Root.gameObject.SetActive(false); Destroy(page.Root.gameObject); } }

        IEnumerator Run(IEnumerator move) { yield return move; EndMove(); }

        public void FinishMove() => FinishMove(true);
        void FinishMove(bool settle)
        {
            if (_move == null) return;
            StopCoroutine(_move);
            _move = null;
            if (settle) EndMove();
        }

        void EndMove()
        {
            _move = null;
            _touch.blocksRaycasts = true;
            MenuMotion.Settle(Page);
            Drop(_leaving);
            _leaving = null;
        }

        void Update() => Page?.Tick(Time.unscaledDeltaTime);
    }

    /// <summary>A page laid out by the screen it belongs to, for screens that keep all they know in one place.</summary>
    public sealed class MenuSheet : MenuPage
    {
        readonly Action<MenuSheet> _build;
        readonly Action _back;
        readonly bool _overField;
        public override string Name { get; }
        public override int Depth { get; }

        public MenuSheet(string name, int depth, Action<MenuSheet> build, Action back, bool overField = false) { Name = name; Depth = depth; _build = build; _back = back; _overField = overField; }

        protected override void Build() { if (_overField) Piece(Style.Veil(Root), PieceKind.Backdrop).SetAsFirstSibling(); else Behind(); _build(this); }
        protected override void GoBack() => _back();

        /// <summary>A panel that moves as one piece.</summary>
        public RectTransform Box(float x, float y, float w, float h) => Piece(Style.Panel(Stage, x, y, w, h));
        /// <summary>The page's own buttons and words move by themselves.</summary>
        public Button Press(float x, float y, float w, float h, string label, MenuTone tone, Action click, int size = 34) => Piece(Style.Button(Stage, x, y, w, h, label, tone, click, size));
        public Text Say(float x, float y, float w, float h, string text, int size, MenuTone tone = MenuTone.Soft, TextAnchor align = TextAnchor.MiddleLeft, bool strong = false) =>
            Piece(Style.Words(Stage, x, y, w, h, text, size, tone, align, strong));
        /// <summary>A small heading over something on the page.</summary>
        public Text Above(float x, float y, float w, string text) => Say(x, y, w, 30, text, 24);
    }
}
