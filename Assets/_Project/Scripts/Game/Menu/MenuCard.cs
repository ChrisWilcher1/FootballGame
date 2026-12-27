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
    }

    /// <summary>The player cards, and the bars and lines that go with their numbers.</summary>
    public sealed partial class MenuStyle
    {
        sealed class Metal
        {
            public Ramp Frame, Face; public Color Words;
            public Metal(int light, int mid, int deep, int glint, int low, int top, int bottom, int words)
            {
                Frame = new Ramp(150, (0, Hex(light)), (0.28f, Hex(mid)), (0.5f, Hex(deep)), (0.72f, Hex(glint)), (1, Hex(low)));
                Face = new Ramp(180, (0, Hex(top)), (0.2f, Hex(top)), (0.8f, Hex(bottom)));
                Words = Hex(words);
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
            if (card.Portrait != null)
            {
                var pic = MenuPage.At(MenuPage.NewRect(face, "Portrait"), 0, 0, iw, ih).gameObject.AddComponent<MenuPortrait>();
                pic.raycastTarget = false; pic.Look(card.Portrait, 0.6f, big ? 0.12f : 0f, inner);   // higher on a large card, whose name is taller, so his number still shows
            }
            // the name stands on the dark the player's hips fade into
            float dark = Mathf.Min(0.6f, (big ? 158f : 138f) * k / ih);
            Plate(face, "Dark", 0, 0, iw, ih, inner, 0, null, new Ramp(180, (0, Hex(0x0c0e10, 0)), (1f - dark, Hex(0x0c0e10, 0)), (1f - dark * 0.5f, Hex(0x0c0e10)), (1, Hex(0x0c0e10))));

            float left = 9f * k, width = iw - 2 * left, foot = ih - (big ? 30f : 8f) * k;
            Lift(Write(face, left, 5 * k, 0.55f * iw, 54 * k, card.Overall.ToString(), Mathf.RoundToInt(58 * k), White, TextAnchor.MiddleLeft, "Black"));
            var pos = Write(face, left, 58 * k, 0.4f * iw, 26 * k, card.Position, Mathf.RoundToInt(25 * k), White, TextAnchor.MiddleLeft, "Bold"); Lift(pos);
            Write(face, left, foot - 57 * k, width, 20 * k, card.First, Mathf.RoundToInt(Mathf.Max(19, 17 * k)), Soft, TextAnchor.MiddleLeft, "Medium");
            Write(face, left, foot - 38 * k, width, 34 * k, card.Last.ToUpperInvariant(), Mathf.RoundToInt(35 * k), White, TextAnchor.MiddleLeft, "Black");
            if (big)
            {
                int size = Mathf.RoundToInt(13 * k);
                Write(face, left, foot, width * 0.6f, 18 * k, card.Rarity, size, metal.Words, TextAnchor.MiddleLeft, "Bold");
                Write(face, left + width * 0.5f, foot, width * 0.5f, 18 * k, card.Level, size, Soft, TextAnchor.MiddleRight, "Bold");
            }
            if (click != null) Press(all, body.GetComponent<MenuPlate>(), click);
            return all;
        }

        /// <summary>A shadow under letters that lie over a player.</summary>
        static void Lift(Text t)
        {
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
