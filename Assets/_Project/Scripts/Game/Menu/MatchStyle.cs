using System;
using FootballGame.Game.Art;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>What a match needs on top of the menus: menus over a field that is still there, the score, plays drawn on grass, plates that change color.</summary>
    public sealed partial class MenuStyle
    {
        static readonly Ramp Grass = new Ramp(180, (0, Hex(0x1f5131)), (1, Hex(0x0d2817)));

        /// <summary>The dark between the field and a menu that is opened in the middle of a match.</summary>
        public RectTransform Veil(RectTransform root)
        {
            var all = UiKit.Fill(MenuPage.NewRect(root, "Veil"));
            UiKit.Bleed(UiKit.Img(all, "Dark", null, Hex(0x07080a, 0.84f)));
            return all;
        }

        static Color Team(TeamStyle t) => Color.Lerp(LogoPainter.C(t.Primary), LogoPainter.C(t.Secondary), 0.4f);
        static Color Night(TeamStyle t) => Color.Lerp(LogoPainter.C(t.Primary), Color.black, 0.45f);

        /// <summary>The two teams and their score, side by side; a side that is behind at the end is dimmed.</summary>
        public RectTransform Score(RectTransform parent, float x, float y, float w, float h, TeamStyle home, TeamStyle away, int homePts, int awayPts, bool final, string middle, string under = null, MenuTone underTone = MenuTone.Soft)
        {
            var rt = Plate(parent, "Score", x, y, w, h, 24, 4, Edge, new Ramp(90, (0, Team(home)), (0.4f, Night(home)), (0.5f, Hex(0x0b0d10)), (0.6f, Night(away)), (1, Team(away))));
            float logo = h - 20, mid = 220, pts = 130, name = w * 0.5f - logo - mid * 0.5f - pts - 56;
            for (int s = 0; s < 2; s++)
            {
                var t = s == 0 ? home : away; int mine = s == 0 ? homePts : awayPts, theirs = s == 0 ? awayPts : homePts;
                float Side(float left, float width) => s == 0 ? left : w - left - width;
                var align = s == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                Image(rt, Side(22, logo), 10, logo, logo, LogoPainter.Sprite(t, 256));
                Name(rt, Side(40 + logo, name), h * 0.5f - 34, name, t.Name, 44, align);
                Words(rt, Side(41 + logo, name), h * 0.5f + 8, name, 30, t.City, 24, MenuTone.Plain, align);
                var number = Name(rt, Side(w * 0.5f - mid * 0.5f - pts, pts), (h - 82) * 0.5f, pts, mine.ToString(), 92, TextAnchor.MiddleCenter);
                if (final && mine < theirs) number.color = new Color(1f, 1f, 1f, 0.55f);
            }
            bool two = !string.IsNullOrEmpty(under);
            Title(rt, (w - mid) * 0.5f, h * 0.5f - (two ? 38 : 21), mid, middle, 42, TextAnchor.MiddleCenter);
            if (two) Words(rt, (w - mid) * 0.5f, h * 0.5f + 8, mid, 30, under, 25, underTone, TextAnchor.MiddleCenter, true);
            return rt;
        }

        /// <summary>A play drawn on a piece of grass.</summary>
        public void Play(RectTransform parent, float x, float y, float w, float h, Texture art)
        {
            var field = Plate(parent, "Field", x, y, w, h, 14, 0, null, Grass);
            float tall = Mathf.Min(h - 8, (w - 8) / 1.25f);
            MenuPage.At(UiKit.Raw(field, "Diagram", art).rectTransform, (w - tall * 1.25f) * 0.5f, (h - tall) * 0.5f, tall * 1.25f, tall);
        }

        /// <summary>A panel to tap, red when it is what most people come for.</summary>
        public RectTransform Choice(RectTransform parent, float x, float y, float w, float h, bool main, Action click)
        {
            if (!main) return Option(parent, x, y, w, h, false, click);
            var rt = MainPanel(parent, x, y, w, h);
            Press(rt, rt.GetComponent<MenuPlate>(), click);
            return rt;
        }

        /// <summary>A flat strip in any color.</summary>
        public void Strip(RectTransform parent, float x, float y, float w, float h, Color color) => Plate(parent, "Strip", x, y, w, h, 0, 0, null, Ramp.Flat(color));

        // ------------------------------------------------------------------ the pieces over the field, placed by whoever asks for them

        /// <summary>A flat plate whose color can be changed at any time.</summary>
        public static RectTransform Chip(Transform parent, string name, Color color, float cut = 9f)
        {
            var rt = MenuPage.NewRect(parent, name);
            var p = rt.gameObject.AddComponent<MenuPlate>();
            p.raycastTarget = false; p.color = color; p.Look(cut, 0, null, Bright);
            return rt;
        }

        /// <summary>A dark plate with a steel edge.</summary>
        public static RectTransform Steel(Transform parent, string name, float cut = 16f, float edge = 3f)
        {
            var rt = MenuPage.NewRect(parent, name);
            var p = rt.gameObject.AddComponent<MenuPlate>();
            p.raycastTarget = false; p.Look(cut, edge, Edge, Panels);
            return rt;
        }

        /// <summary>Puts a plate in a team's colors.</summary>
        public static void Wear(Graphic plate, TeamStyle team, float cut, float edge)
        {
            Color a = Team(team), b = LogoPainter.C(team.Primary);
            if (LogoPainter.Luma(b) < 0.05f) b = Color.Lerp(b, Color.white, 0.06f);
            ((MenuPlate)plate).Look(cut, edge, Edge, new Ramp(180, (0, a), (0.5f, b), (1, Color.Lerp(b, Color.black, 0.4f))));
        }

        /// <summary>
        /// Puts a label that was laid out for the system font in the menus' letters. They are narrower, so they can be a little
        /// larger, but their lines are taller: the label gets room above and below or it would shrink.
        /// </summary>
        public static Text Dress(Text t, FontStyle weight)
        {
            int size = Mathf.RoundToInt(t.fontSize * 1.14f);
            t.font = Face(weight == FontStyle.BoldAndItalic ? "Black" : weight == FontStyle.Normal ? "Medium" : "Bold");
            t.fontStyle = FontStyle.Normal; t.fontSize = size; t.lineSpacing = 0.72f;
            if (t.resizeTextForBestFit) t.resizeTextMaxSize = size;
            float room = size * 0.5f; int row = (int)t.alignment / 3;   // upper, middle, lower
            t.rectTransform.offsetMax += new Vector2(0, row == 0 ? size * 0.24f : room);
            t.rectTransform.offsetMin -= new Vector2(0, row == 2 ? size * 0.24f : room);
            return t;
        }

        /// <summary>Gives a big word the steel letters.</summary>
        public static void Brush(Text t) => t.gameObject.AddComponent<SteelLetters>().Ramp = SmallLetters;
    }
}
