using System;
using System.Collections.Generic;
using UnityEngine;

namespace FootballGame.Game.Menu
{
    /// <summary>What a piece of a page is, so a transition can move the player further than the panels in front of him.</summary>
    public enum PieceKind { Backdrop, Hero, Panel, Card }

    /// <summary>One thing on a page that a transition moves by itself.</summary>
    public sealed class MenuPiece
    {
        public RectTransform Rect;
        public CanvasGroup Group;
        public PieceKind Kind;
        /// <summary>Where it sits when nothing is moving.</summary>
        public Vector2 Home;
    }

    /// <summary>
    /// One page of the menus (the main menu's have a FrontEnd, those of a screen with <see cref="MenuPages"/> of its own have none). A page lays itself out on a stage of
    /// <see cref="Width"/> x <see cref="Height"/> units, measured from the top left; <see cref="MenuStage"/> scales the
    /// stage to fit any screen. How panels and buttons look comes from <see cref="MenuStyle"/>, how pages come and go
    /// from <see cref="MenuMotion"/>.
    /// </summary>
    public abstract class MenuPage
    {
        public const float Width = 1340f, Height = 680f;

        public FrontEnd Menu { get; private set; }
        public MenuStyle Style { get; private set; }
        /// <summary>Covers the whole screen, outside the safe area too.</summary>
        public RectTransform Root { get; private set; }
        /// <summary>The page's own units; put everything the player reads or taps here.</summary>
        public RectTransform Stage { get; private set; }
        public readonly List<MenuPiece> Pieces = new List<MenuPiece>();

        public abstract string Name { get; }
        /// <summary>How deep in the menu this page is: going deeper moves one way, coming back the other.</summary>
        public virtual int Depth => 1;

        public void Create(FrontEnd menu, RectTransform canvas, MenuStyle style)
        {
            Menu = menu; Style = style;
            Root = UiKit.Fill(NewRect(canvas, "Page " + Name));
            Stage = NewRect(UiKit.SafeChild(Root), "Stage");
            Stage.gameObject.AddComponent<MenuStage>().Apply();
            Build();
        }

        protected abstract void Build();
        /// <summary>Shows the current choices; runs after building and whenever the page comes back.</summary>
        public virtual void Refresh() { }
        public virtual void Tick(float dt) { }
        /// <summary>A move has ended, or was cut short: anything it was still showing or counting jumps to its end.</summary>
        public virtual void Landed() { }

        /// <summary>Marks something as a piece of its own for the transitions.</summary>
        public T Piece<T>(T rect, PieceKind kind = PieceKind.Panel) where T : Component
        {
            var rt = (RectTransform)rect.transform;
            Pieces.Add(new MenuPiece { Rect = rt, Kind = kind, Home = rt.anchoredPosition, Group = rt.gameObject.AddComponent<CanvasGroup>() });
            return rect;
        }

        /// <summary>What BACK does.</summary>
        protected virtual void GoBack() => Menu.Back();

        /// <summary>The page's stadium, behind everything else on it.</summary>
        public void Behind()
        {
            var back = Style.Backdrop(Root, Name);
            back.SetAsFirstSibling();
            Piece(back, PieceKind.Backdrop);
        }

        /// <summary>The page's title, an optional line under it, and BACK at the top right.</summary>
        public void Head(string title, string line = null)
        {
            Piece(Style.Title(Stage, 0, line == null ? 34 : 20, 900, title, line == null ? 66 : 58));
            if (line != null) Piece(Style.Words(Stage, 2, 74, 1000, 32, line, 25, MenuTone.Soft));
            Piece(Style.Button(Stage, Width - 150, 24, 150, 84, "BACK", MenuTone.Plain, GoBack));
        }

        public static RectTransform NewRect(Transform parent, string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Places a rect by its top left corner and size, in the parent's units.</summary>
        public static RectTransform At(RectTransform rt, float x, float y, float w, float h)
        {
            // the pivot is the middle, so that a piece grows and turns around its own center
            return UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(x + w * 0.5f, -y - h * 0.5f), new Vector2(w, h));
        }
    }

    /// <summary>Scales a page's stage to the largest size that fits the safe area and keeps it centered.</summary>
    public sealed class MenuStage : MonoBehaviour
    {
        /// <summary>Kept clear at the sides of a screen that has no safe-area inset of its own.</summary>
        const float SideGap = 40f, BottomGap = 10f;
        Vector2 _last = new Vector2(-1, -1);

        /// <summary>How much bigger than its own units a stage is drawn in an area of this size.</summary>
        public static float ScaleFor(float width, float height, bool inset) =>
            Mathf.Max(0.01f, Mathf.Min((width - (inset ? 0f : 2f * SideGap)) / MenuPage.Width, (height - BottomGap) / MenuPage.Height));

        public void Apply()
        {
            var rt = (RectTransform)transform;
            var size = ((RectTransform)rt.parent).rect.size;
            UiKit.Place(rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MenuPage.Width, MenuPage.Height));
            float k = ScaleFor(size.x, size.y, SafeFrame.Normalized().width < 0.99f);
            rt.localScale = new Vector3(k, k, 1f);
            _last = size;
        }

        void LateUpdate() { if (((RectTransform)transform.parent).rect.size != _last) Apply(); }
    }
}
