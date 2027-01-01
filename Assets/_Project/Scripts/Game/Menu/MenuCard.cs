using System;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>What a card is made of, which tells how rare the player is.</summary>
    public enum CardMetal { Steel, Emerald, Sapphire, Gold }

    /// <summary>What a player card says. Any part of the game that has a player can show one.</summary>
    public struct CardFace
    {
        public string First, Last, Position;
        public int Overall;
        public CardMetal Metal;
        /// <summary>The player from the hips up, on nothing; the card fills in behind him.</summary>
        public Texture Portrait;
        /// <summary>The bottom line of a large card: how rare he is on the left, his level on the right.</summary>
        public string Rarity, Level;
        /// <summary>Only his outline shows: he hasn't been found yet.</summary>
        public bool Hidden;
        /// <summary>He was on the team once: the card is there, but faded.</summary>
        public bool Faded;
    }

    /// <summary>The player cards, and the bars and lines that go with their numbers.</summary>
    public sealed partial class MenuStyle
    {
        sealed class Metal
        {
            public Ramp Frame, Face; public Color Words, Light;
            public Metal(int light, int mid, int deep, int glint, int low, int top, int bottom, int words)
            {
                Frame = new Ramp(150, (0, Hex(light)), (0.28f, Hex(mid)), (0.5f, Hex(deep)), (0.72f, Hex(glint)), (1, Hex(low)));
                Face = new Ramp(180, (0, Hex(top)), (0.2f, Hex(top)), (0.8f, Hex(bottom)));
                Words = Hex(words); Light = Hex(glint);
            }
        }

        static readonly Metal[] Metals =
        {
            new Metal(0xf2f5f7, 0xa3acb5, 0x565e67, 0xc7ced5, 0x7d868f, 0x5a636d, 0x20252a, 0xc9d0d7),
            new Metal(0xc9ffe9, 0x36b98c, 0x0b5c43, 0x6fe0b7, 0x1b7f60, 0x168a66, 0x06231b, 0x4fd6a8),
            new Metal(0xd9eaff, 0x4f94ff, 0x153f94, 0x8fbcff, 0x2a63cf, 0x2563d6, 0x071a3f, 0x7db0ff),
            new Metal(0xfff3cf, 0xe9b64a, 0x83560f, 0xffe19a, 0xb9801f, 0xb57a16, 0x2e1c03, 0xffd269),
        };

        /// <summary>Everything on a card is drawn for one this wide and grows with it.</summary>
        const float CardWidth = 190f;

        /// <summary>
        /// A player card: a metal frame with cut corners, the player against his own color, his overall and position at the
        /// top and his name at the bottom. <paramref name="click"/> can be null.
        /// </summary>
        public RectTransform Card(RectTransform parent, float x, float y, float w, float h, CardFace card, bool chosen, Action click)
        {
            float k = w / CardWidth, frame = 6f * k, cut = 18f * k, iw = w - 2 * frame, ih = h - 2 * frame;
            var metal = Metals[(int)card.Metal];
            var all = MenuPage.At(MenuPage.NewRect(parent, "Card " + card.First + " " + card.Last), x, y, w, h);
            Plate(all, "Shadow", -3 * k, 5 * k, w + 6 * k, h + 3 * k, cut, 0, null, Ramp.Flat(Hex(0x000000, 0.35f)));
            if (chosen)
            {
                Plate(all, "Glow", -9, -9, w + 18, h + 18, cut + 5, 0, null, Ramp.Flat(Hex(0xffffff, 0.16f)));
                Plate(all, "Glow", -4, -4, w + 8, h + 8, cut + 2, 0, null, Ramp.Flat(Hex(0xffffff, 0.9f)));
            }
            var body = Plate(all, "Metal", 0, 0, w, h, cut, frame, metal.Frame, metal.Face);
            var face = MenuPage.At(MenuPage.NewRect(all, "Face"), frame, frame, iw, ih);
            float inner = cut - frame * 0.4f;
            bool big = card.Rarity != null;
            if (!card.Hidden) Behind(face, metal, (int)card.Metal, iw, ih, inner);
            if (card.Portrait != null)
            {
                // the rarest step out of their frame
                float over = card.Metal == CardMetal.Gold && !card.Hidden ? ih * (big ? 0.045f : 0.13f) : 0f;
                var pic = MenuPage.At(MenuPage.NewRect(face, "Portrait"), 0, -over, iw, ih + over).gameObject.AddComponent<MenuPortrait>();
                pic.raycastTarget = false; pic.Look(card.Portrait, 0.6f, big ? 0.12f : 0f, inner);   // higher on a large card, whose name is taller, so his number still shows
                if (card.Hidden) pic.color = Hex(0x050608, 0.85f);
            }
            // the name stands on the dark the player's hips fade into
            float dark = Mathf.Min(0.6f, (big ? 158f : 138f) * k / ih);
            Plate(face, "Dark", 0, 0, iw, ih, inner, 0, null, new Ramp(180, (0, Hex(0x0c0e10, 0)), (1f - dark, Hex(0x0c0e10, 0)), (1f - dark * 0.5f, Hex(0x0c0e10)), (1, Hex(0x0c0e10))));

            float left = 9f * k, width = iw - 2 * left, foot = ih - (big ? 30f : 8f) * k;
            Lift(Write(face, left, 5 * k, 0.55f * iw, 54 * k, card.Overall.ToString(), Mathf.RoundToInt(58 * k), White, TextAnchor.MiddleLeft, "Black"), "Overall");
            var pos = Write(face, left, 58 * k, 0.4f * iw, 26 * k, card.Position, Mathf.RoundToInt(Mathf.Max(20, 25 * k)), White, TextAnchor.MiddleLeft, "Bold"); Lift(pos);
            if (w >= 150f) Write(face, left, foot - 57 * k, width, 20 * k, card.First, Mathf.RoundToInt(Mathf.Max(19, 17 * k)), Soft, TextAnchor.MiddleLeft, "Medium");
            Write(face, left, foot - 38 * k, width, 34 * k, card.Last.ToUpperInvariant(), Mathf.RoundToInt(35 * k), White, TextAnchor.MiddleLeft, "Black");
            if (big)
            {
                int size = Mathf.RoundToInt(13 * k);
                Write(face, left, foot, width * 0.6f, 18 * k, card.Rarity, size, metal.Words, TextAnchor.MiddleLeft, "Bold");
                Write(face, left + width * 0.5f, foot, width * 0.5f, 18 * k, card.Level, size, Soft, TextAnchor.MiddleRight, "Bold");
            }
            // how rare he is, also without the color: one stone to four
            for (int i = 0; i <= (int)card.Metal; i++)
            {
                float d = 11f * k;
                Plate(face, "Stone", iw - left - d, 11 * k + i * 14.5f * k, d, d, d, 0, null, new Ramp(150, (0, Color.white), (0.45f, metal.Words), (1, metal.Light)));
            }
            if (card.Hidden || card.Faded) Plate(all, "Veil", 0, 0, w, h, cut, 0, null, Ramp.Flat(Hex(0x0a0c0e, card.Hidden ? 0.42f : 0.55f)));
            else if (card.Metal >= CardMetal.Sapphire)
            {
                bool gold = card.Metal == CardMetal.Gold;
                var shine = Plate(all, "Shine", 0, 0, w, h, cut, 0, null, Ramp.Flat(Color.clear));
                shine.gameObject.AddComponent<MenuShine>().Look(cut, gold ? 0.55f : 0.32f, gold ? 3.4f : 5.5f, 0.6f + x / 900f);   // along a row, one after the other
            }
            if (click != null) Press(all, body.GetComponent<MenuPlate>(), click);
            return all;
        }

        /// <summary>What is behind the player: plain brushed steel, speed stripes, beams of light, or a blaze of gold.</summary>
        static void Behind(RectTransform face, Metal metal, int rank, float w, float h, float cut)
        {
            Color l = metal.Light, clear = l; clear.a = 0f; Color A(float a) { var c = l; c.a = a; return c; }
            var mid = new Vector2(0.6f, 0.36f);
            if (rank <= 1)
            {
                float a = rank == 0 ? 0.09f : 0.24f;
                Plate(face, "Stripes", 0, 0, w, h, cut, 0, null, new Ramp(118, (0.3f, clear), (0.3f, A(a * 0.5f)), (0.37f, A(a * 0.5f)), (0.37f, clear), (0.42f, clear), (0.42f, A(a)), (0.58f, A(a)), (0.58f, clear), (0.63f, clear), (0.63f, A(a * 0.5f)), (0.67f, A(a * 0.5f)), (0.67f, clear)));
            }
            else
            {
                Rays(face, 0, 0, w, h, A(rank == 2 ? 0.5f : 0.85f), rank == 2 ? 14 : 20, 0.5f, mid, cut);
                // a fine line inside the frame
                float e = w * 0.018f, thin = Mathf.Max(1f, w * 0.008f);
                if (rank == 3) foreach (var q in new[] { new Vector4(cut, e, w - 2 * cut, thin), new Vector4(e, cut, thin, h * 0.5f), new Vector4(w - e - thin, cut, thin, h * 0.5f) }) Plate(face, "Fine", q.x, q.y, q.z, q.w, 0, 0, null, Ramp.Flat(A(0.75f)));
            }
            Rays(face, 0, 0, w, h, A(rank == 0 ? 0.3f : 0.5f), 0, 1f, mid, cut, 0.6f);
        }

        static MenuRays Rays(RectTransform parent, float x, float y, float w, float h, Color light, int beams, float share, Vector2 from, float cut = -1f, float reach = 1f)
        {
            var r = MenuPage.At(MenuPage.NewRect(parent, "Rays"), x, y, w, h).gameObject.AddComponent<MenuRays>();
            r.raycastTarget = false; r.Look(light, beams, share, from, cut, reach);
            return r;
        }

        /// <summary>The light that bursts from behind a card: wider and brighter the rarer he is.</summary>
        public MenuRays Burst(RectTransform parent, float x, float y, float size, CardMetal metal)
        {
            var l = Metals[(int)metal].Light; l.a = 0.28f + 0.2f * (int)metal;
            return Rays(parent, x - size * 0.5f, y - size * 0.5f, size, size, l, 12 + 4 * (int)metal, 0.5f, new Vector2(0.5f, 0.5f));
        }

        /// <summary>A green light over something that just went up.</summary>
        public RectTransform Glow(RectTransform over, float w, float h) => Plate(over, "Rise", 0, 0, w, h, 8, 0, null, Ramp.Flat(Hex(0x3ddc97, 0.85f)));

        /// <summary>The back of a card. Its edge has the metal's glow, which gives a good one away a moment early.</summary>
        public RectTransform CardBack(RectTransform parent, float x, float y, float w, float h, Sprite logo, CardMetal metal)
        {
            float k = w / CardWidth, frame = 6f * k, cut = 18f * k;
            var all = MenuPage.At(MenuPage.NewRect(parent, "Back"), x, y, w, h);
            var glow = Metals[(int)metal].Light; glow.a = 0.9f;
            var edge = Plate(all, "Glow", -5 * k, -5 * k, w + 10 * k, h + 10 * k, cut + 3 * k, 0, null, Ramp.Flat(glow)); edge.gameObject.AddComponent<CanvasGroup>().alpha = 0f;
            Plate(all, "Metal", 0, 0, w, h, cut, frame, Edge, Panels);
            Plate(all, "Stripes", frame, frame, w - 2 * frame, h - 2 * frame, cut - frame * 0.4f, 0, null, new Ramp(118, (0.34f, Hex(0xd3162c, 0)), (0.34f, Hex(0xd3162c, 0.9f)), (0.44f, Hex(0xd3162c, 0.9f)), (0.44f, Hex(0xffffff, 0)), (0.47f, Hex(0xffffff, 0)), (0.47f, Hex(0xffffff, 0.16f)), (0.6f, Hex(0xffffff, 0.16f)), (0.6f, Hex(0xffffff, 0))));
            float s = w * 0.62f; Image(all, (w - s) * 0.5f, (h - s) * 0.5f, s, s, logo);
            return all;
        }

        /// <summary>A closed pack: steel foil with crimped ends and the team's logo.</summary>
        public RectTransform Pack(RectTransform parent, float x, float y, float w, float h, string name, Sprite logo)
        {
            var all = MenuPage.At(MenuPage.NewRect(parent, "Pack"), x, y, w, h);
            Plate(all, "Shadow", -4, 8, w + 8, h + 4, 14, 0, null, Ramp.Flat(Hex(0x000000, 0.45f)));
            Plate(all, "Foil", 0, 0, w, h, 12, 4, Edge, new Ramp(115, (0, Hex(0x2b3036)), (0.22f, Hex(0x5d6670)), (0.34f, Hex(0x23272c)), (0.62f, Hex(0x3b4249)), (0.74f, Hex(0x6d7680)), (1, Hex(0x1b1e22))));
            Plate(all, "Sash", 4, h * 0.56f, w - 8, h * 0.25f, 0, 0, null, Red);
            for (int end = 0; end < 2; end++) for (int i = 0; i < 22; i++) Plate(all, "Crimp", 12 + i * (w - 24) / 22f, end == 0 ? 8 : h - 34, (w - 24) / 44f, 26, 0, 0, null, Ramp.Flat(Hex(0xffffff, 0.2f)));
            float s = w * 0.56f; Image(all, (w - s) * 0.5f, h * 0.14f, s, s, logo);
            Name(all, 12, h * 0.56f + h * 0.125f - 25, w - 24, name, 52, TextAnchor.MiddleCenter);
            return all;
        }

        /// <summary>White over the whole page for the blink when something opens.</summary>
        public RectTransform Flash(RectTransform root)
        {
            var rt = UiKit.Bleed(UiKit.Img(root, "Flash", null, Hex(0xf4f8ff))); rt.GetComponent<Image>().raycastTarget = false;
            rt.gameObject.AddComponent<CanvasGroup>().alpha = 0f; rt.GetComponent<CanvasGroup>().blocksRaycasts = false;
            return rt;
        }

        /// <summary>An unseen button over the whole page.</summary>
        public Button Anywhere(RectTransform root, Action click)
        {
            var rt = UiKit.Bleed(UiKit.Img(root, "Btn SKIP", null, Color.clear));
            var b = rt.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None };
            rt.GetComponent<Image>().raycastTarget = true; b.onClick.AddListener(() => click());
            return b;
        }

        /// <summary>A shadow under letters that lie over a player.</summary>
        static void Lift(Text t, string name = null)
        {
            if (name != null) t.name = name;
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = Hex(0x000000, 0.6f); s.effectDistance = new Vector2(0f, -Mathf.Max(1.5f, t.fontSize * 0.04f));
        }

        /// <summary>Words in the color of a card's metal.</summary>
        public Text Tint(Text words, CardMetal metal) { words.color = Metals[(int)metal].Words; return words; }

        /// <summary>A number from 0 to 1 as a thin bar.</summary>
        public void Bar(RectTransform parent, float x, float y, float w, float h, float value)
        {
            Plate(parent, "Track", x, y, w, h, 0, 0, null, Ramp.Flat(Hex(0xffffff, 0.13f)));
            Plate(parent, "Fill", x, y, Mathf.Max(1f, w * Mathf.Clamp01(value)), h, 0, 0, null, new Ramp(90, (0, Gray), (1, White)));
        }

        public void Line(RectTransform parent, float x, float y, float w) => Plate(parent, "Line", x, y, w, 1.5f, 0, 0, null, Ramp.Flat(Hex(0xffffff, 0.12f)));
    }

    /// <summary>A portrait cut to a card's corners: as tall as the card, with the player's middle where the card wants it, raised by a part of the height if need be.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuPortrait : MaskableGraphic
    {
        Texture _picture;
        float _middle, _lift, _cut;

        public override Texture mainTexture => _picture != null ? _picture : base.mainTexture;

        public void Look(Texture picture, float middle, float lift, float cut) { _picture = picture; _middle = middle; _lift = lift; _cut = cut; SetAllDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (_picture == null || r.width <= 0 || r.height <= 0) return;
            float across = r.height * _picture.width / _picture.height, from = r.xMin + r.width * _middle;
            var corners = MenuPlate.Corners(r, _cut);
            foreach (var c in corners) vh.AddVert(c, color, new Vector2((c.x - from) / across + 0.5f, (c.y - r.yMin) / r.height - _lift));
            for (int i = 2; i < corners.Length; i++) vh.AddTriangle(0, i - 1, i);
        }
    }
}
