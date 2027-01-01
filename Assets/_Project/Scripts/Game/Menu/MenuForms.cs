using System;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>What a page needs to choose, count, type and compare: options, steppers, text boxes, table rows, pictures.</summary>
    public sealed partial class MenuStyle
    {
        static readonly Ramp Bright = Ramp.Flat(Color.white), Clear = Ramp.Flat(new Color(1, 1, 1, 0)), Well = Ramp.Flat(Hex(0x07080a, 0.75f));

        /// <summary>A panel that is tapped to choose it; the chosen one has a bright edge.</summary>
        public RectTransform Option(RectTransform parent, float x, float y, float w, float h, bool chosen, Action click)
        {
            var rt = Plate(parent, "Option", x, y, w, h, 18, chosen ? 5 : 3, chosen ? Bright : Edge, chosen ? Dark : Panels);
            Press(rt, rt.GetComponent<MenuPlate>(), click);
            return rt;
        }

        /// <summary>A panel in the red of the page's main button, for the one thing most people come for.</summary>
        public RectTransform MainPanel(RectTransform parent, float x, float y, float w, float h) => Plate(parent, "Panel", x, y, w, h, 22, 4, Edge, Red);

        /// <summary>The strip a table row stands on, from 0 (none) to 1 (white); a tap anywhere on it runs <paramref name="click"/>.</summary>
        public RectTransform Band(RectTransform parent, float x, float y, float w, float h, float light, Action click = null)
        {
            var rt = Plate(parent, "Row", x, y, w, h, 6, 0, null, light <= 0f ? Clear : Ramp.Flat(new Color(1, 1, 1, light)));
            if (click != null) Press(rt, rt.GetComponent<MenuPlate>(), click);
            return rt;
        }

        /// <summary>A result or a stamp: words on a plate of their own color.</summary>
        public RectTransform Tag(RectTransform parent, float x, float y, float w, float h, string text, int size, MenuTone tone)
        {
            var face = tone == MenuTone.Good ? Ramp.Flat(Hex(0x14724f)) : tone == MenuTone.Bad ? Ramp.Flat(Hex(0x8f1f2b)) : tone == MenuTone.Star ? Ramp.Flat(Yellow) : tone == MenuTone.Chosen ? Light : Dark;
            var rt = Plate(parent, "Tag", x, y, w, h, 8, 0, null, face);
            Write(rt, 10, 0, w - 20, h, text, size, tone == MenuTone.Star || tone == MenuTone.Chosen ? Ink : White, TextAnchor.MiddleCenter, "Black");
            return rt;
        }

        /// <summary>A value with an arrow on each side.</summary>
        public Text Stepper(RectTransform parent, float x, float y, float w, float h, string value, Action<int> step)
        {
            var rt = Plate(parent, "Stepper", x, y, w, h, 14, 3, ButtonEdge, Dark);
            Arrow(rt, 5, 5, h - 10, -1, () => step(-1));
            Arrow(rt, w - h + 5, 5, h - 10, 1, () => step(1));
            return Write(rt, h + 2, 0, w - 2 * h - 4, h, value, 34, White, TextAnchor.MiddleCenter, "Bold");
        }

        /// <summary>A small square of a color to choose.</summary>
        public void Swatch(RectTransform parent, float x, float y, float size, Color color, bool chosen, Action click)
        {
            var rt = Plate(parent, "Swatch", x, y, size, size, 14, chosen ? 6 : 3, chosen ? Bright : ButtonEdge, Ramp.Flat(color));
            Press(rt, rt.GetComponent<MenuPlate>(), click);
        }

        /// <summary>Two colors that go together, to choose as one.</summary>
        public void Pair(RectTransform parent, float x, float y, float w, float h, Color deep, Color bright, bool chosen, Action click)
        {
            var rt = Plate(parent, "Pair", x, y, w, h, 14, chosen ? 6 : 3, chosen ? Bright : ButtonEdge, new Ramp(118, (0, deep), (0.58f, deep), (0.581f, bright), (1, bright)));
            Press(rt, rt.GetComponent<MenuPlate>(), click);
        }

        /// <summary>A box to type in; a tap opens the keyboard.</summary>
        public InputField Field(RectTransform parent, float x, float y, float w, float h, string value, string hint, int size, int most)
        {
            var rt = Plate(parent, "Field", x, y, w, h, 12, 3, ButtonEdge, Well);
            var words = Write(rt, 16, 0, w - 32, h, "", size, White, TextAnchor.MiddleCenter, "Bold");
            var ghost = Write(rt, 16, 0, w - 32, h, hint, Mathf.Min(size, 32), Gray, TextAnchor.MiddleCenter, "Medium");
            words.resizeTextForBestFit = false; words.supportRichText = false; words.horizontalOverflow = HorizontalWrapMode.Overflow;
            var plate = rt.GetComponent<MenuPlate>(); plate.raycastTarget = true;
            var field = rt.gameObject.AddComponent<InputField>();
            field.targetGraphic = plate; field.textComponent = words; field.placeholder = ghost;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.characterLimit = most; field.lineType = InputField.LineType.SingleLine;
            field.customCaretColor = true; field.caretColor = White; field.selectionColor = Hex(0xf0243d, 0.5f);
            field.text = value;
            return field;
        }

        /// <summary>A picture, whole and in its own proportions.</summary>
        public RectTransform Image(RectTransform parent, float x, float y, float w, float h, Sprite sprite, float alpha = 1f)
        {
            var rt = MenuPage.At(UiKit.Img(parent, "Picture", sprite, new Color(1, 1, 1, alpha)), x, y, w, h);
            rt.GetComponent<Image>().preserveAspect = true;
            return rt;
        }

        /// <summary>A player from the hips up (the menu's own when none is given), fading out at the bottom, where his name goes.</summary>
        public void Figure(RectTransform panel, float x, float y, float w, float h, Texture player = null)
        {
            var pic = MenuPage.At(MenuPage.NewRect(panel, "Player"), x, y, w, h).gameObject.AddComponent<MenuPortrait>();
            pic.raycastTarget = false; pic.Look(player != null ? player : Picture("player_main"), 0.5f, 0f, 16);
            float top = y + h * 0.55f;
            Shade(panel, x, top, w, panel.sizeDelta.y - x - top, 17, 0.6f * h * 0.45f / (panel.sizeDelta.y - x - top));
        }

        /// <summary>Dark coming up from below, for letters over a picture: its corners follow the panel's, and it is nearly solid from <paramref name="solid"/> of the way down.</summary>
        public void Shade(RectTransform parent, float x, float y, float w, float h, float cut, float solid = 0.6f) =>
            Plate(parent, "Shade", x, y, w, h, cut, 0, null, new Ramp(180, (0, Hex(0x101316, 0)), (solid, Hex(0x101316, 0.94f)), (1, Hex(0x101316))));

        /// <summary>A way to sign in, in its owner's colors and with its logo; <paramref name="ready"/> false leaves it dimmed.</summary>
        public RectTransform Brand(RectTransform parent, float x, float y, float w, float h, string label, Sprite logo, Color face, Color words, bool ready, Action click)
        {
            var rt = Plate(parent, "Btn " + label, x, y, w, h, 12, 2, ButtonEdge, ready ? Ramp.Flat(face) : Idle);
            float size = h * 0.56f, left = w > 500 ? w * 0.5f - 190 : 20;
            if (logo != null) Image(rt, left, (h - size) * 0.5f, size, size, logo, ready ? 1f : 0.55f);
            Write(rt, left + size + 14, 0, w - left - size - 26, h, label, 28, ready ? words : Soft, TextAnchor.MiddleLeft, "Bold");
            Press(rt, rt.GetComponent<MenuPlate>(), click);
            return rt;
        }

        /// <summary>A bar with a second part on its end (points about to be spent), both from 0 to 1.</summary>
        public void Bar(RectTransform parent, float x, float y, float w, float h, float value, float then)
        {
            Bar(parent, x, y, w, h, value);
            if (then > value) Plate(parent, "More", x + w * Mathf.Clamp01(value), y, w * (Mathf.Clamp01(then) - Mathf.Clamp01(value)), h, 0, 0, null, Ramp.Flat(Yellow));
        }

        /// <summary>A bar in a color of its own, returned so that it can grow.</summary>
        public RectTransform Meter(RectTransform parent, float x, float y, float w, float h, MenuTone tone)
        {
            Plate(parent, "Track", x, y, w, h, 0, 0, null, Ramp.Flat(Hex(0xffffff, 0.13f)));
            return Plate(parent, "Fill", x, y, w, h, 0, 0, null, Ramp.Flat(Lettering(tone)));
        }

        /// <summary>Gives words another tone.</summary>
        public Text Tone(Text words, MenuTone tone) { words.color = Lettering(tone); return words; }
    }
}
