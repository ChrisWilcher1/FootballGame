using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>What something is for; the look decides its colors.</summary>
    public enum MenuTone { Plain, Main, Chosen, Soft, Dim, Good, Bad, Star }
    public enum MenuIcon { Profile, Settings }

    /// <summary>
    /// Night and steel (Dec 27): a stadium at night, dark plates with cut corners and brushed edges, one red button for what
    /// the page is for. Pages say what they need and where, in stage units from the top left, and never pick a font or a
    /// color themselves, so the menu's look lives in this one file.
    /// </summary>
    public sealed partial class MenuStyle
    {
        static Color Hex(int rgb, float a = 1f) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

        static readonly Color White = Hex(0xf2f4f6), Soft = Hex(0xc3cad1), Green = Hex(0x4fd6a8), Pink = Hex(0xff9a8f), Gray = Hex(0x8d97a2), Yellow = Hex(0xffd269), Ink = Hex(0x121417);
        static readonly Ramp
            Edge = new Ramp(160, (0, Hex(0xeef2f5)), (0.3f, Hex(0x89929c)), (0.52f, Hex(0x4a5159)), (0.74f, Hex(0xb8c0c8)), (1, Hex(0x6c757f))),
            ButtonEdge = new Ramp(175, (0, Hex(0xe8edf1)), (0.45f, Hex(0x7a838d)), (0.55f, Hex(0x4a5159)), (1, Hex(0xaab2bb))),
            Panels = new Ramp(180, (0, Hex(0x24282d)), (1, Hex(0x121518))),
            Dark = new Ramp(180, (0, Hex(0x30353b)), (1, Hex(0x1a1d21))),
            Red = new Ramp(180, (0, Hex(0xf0243d)), (1, Hex(0x980b1e))),
            Light = new Ramp(180, (0, Color.white), (1, Hex(0xcfd5db))),
            Off = Ramp.Flat(Hex(0x3a4047)), On = Ramp.Flat(Hex(0xd3162c)), Idle = Ramp.Flat(Hex(0x16191c));
        // the letters sit between about 14% and 82% of the text's own height, so the steps are squeezed into the middle
        static readonly Ramp Letters = new Ramp(180, (0.05f, Hex(0xfdfeff)), (0.36f, Hex(0xc9d0d7)), (0.52f, Hex(0x8b949e)), (0.74f, Hex(0xdfe4e9)), (0.98f, Hex(0x9aa3ad)));

        // small titles stay lighter, or their lower half sinks into the background
        static readonly Ramp SmallLetters = new Ramp(180, (0.05f, Color.white), (0.4f, Hex(0xdde2e7)), (0.52f, Hex(0xaeb7c0)), (0.72f, Hex(0xeef1f4)), (0.98f, Hex(0xc4ccd4)));

        static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();
        static readonly Dictionary<string, Texture2D> _pictures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> _icons = new Dictionary<string, Sprite>();

        static Font Face(string weight)
        {
            if (_fonts.TryGetValue(weight, out var f) && f != null) return f;
            f = Resources.Load<Font>("Menu/SairaCondensed-" + weight);
            return _fonts[weight] = f != null ? f : UiKit.Font;
        }

        static Texture2D Picture(string name)
        {
            if (_pictures.TryGetValue(name, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("Menu/" + name);
            if (t != null) t.wrapMode = TextureWrapMode.Clamp;   // or the bottom of a cutout shows as a hairline above its top
            return _pictures[name] = t;
        }

        static Sprite Glyph(string name)
        {
            if (_icons.TryGetValue(name, out var s) && s != null) return s;
            var t = Picture(name);
            return _icons[name] = t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100);
        }

        public readonly MenuMotion Motion = new MenuMotion();

        // ------------------------------------------------------------------ pictures

        /// <summary>The stadium at night behind a page: sharp where a player is the star, blurred and darker where there is a lot to read.</summary>
        public RectTransform Backdrop(RectTransform root, string page)
        {
            bool star = page == "Opening" || page == "Main";
            var all = UiKit.Fill(MenuPage.NewRect(root, "Backdrop"));
            var pic = UiKit.Raw(all, "Stadium", Picture(star ? "stadium" : "stadium_blur"));
            pic.gameObject.AddComponent<MenuCover>().Apply();
            float shade = page == "Opening" ? 0.12f : page == "Main" ? 0.42f : 0.74f;
            UiKit.Bleed(UiKit.Img(all, "Shade", null, Hex(0x07080a, shade)));
            // darker behind the lettering on the left, so a floodlight never sits right behind a word
            if (star) UiKit.Fill(Plate(all, "Left", 0, 0, 100, 100, 0, 0, null, new Ramp(90, (0, Hex(0x07080a, 0.72f)), (0.32f, Hex(0x07080a, 0.6f)), (0.66f, Hex(0x07080a, 0)), (1, Hex(0x07080a, 0)))), -120, 0, -120, 0);
            else
            {
                var low = Plate(all, "Low", 0, 0, 100, 100, 0, 0, null, new Ramp(180, (0, Hex(0x07080a, 0)), (1, Hex(0x07080a, 0.92f))));
                UiKit.Fill(low, -120, 0, -120, 0); low.anchorMax = new Vector2(1f, 0.3f);
            }
            return all;
        }

        /// <summary>The player on this page, or null.</summary>
        public RectTransform Hero(RectTransform stage, string page)
        {
            var tex = page == "Opening" ? Picture("player_opening") : page == "Main" ? Picture("player_main") : null;
            if (tex == null) return null;
            var r = UiKit.Raw(stage, "Player", tex).rectTransform;
            return page == "Opening" ? MenuPage.At(r, 566, -14, 910, 910) : MenuPage.At(r, 630, 86, 827, 827);
        }

        /// <summary>The dark that a player's legs fade into along the bottom of the screen.</summary>
        public RectTransform Floor(RectTransform root, RectTransform stage)
        {
            var p = MenuPage.At(MenuPage.NewRect(stage, "Floor"), 0, 0, MenuPage.Width, MenuPage.Height);
            var floor = p.gameObject.AddComponent<MenuFloor>();
            floor.Screen = root; floor.Stage = stage;
            floor.Fade = Plate(p, "Fade", 0, 0, 100, 100, 0, 0, null, new Ramp(180, (0, Hex(0x07080a, 0)), (1, Hex(0x07080a))));
            floor.Apply();
            return p;
        }

        // ------------------------------------------------------------------ lettering

        static Text Write(RectTransform parent, float x, float y, float w, float h, string text, int size, Color c, TextAnchor align, string weight)
        {
            // room for the font's own line height, or best fit would shrink the letters
            float tall = Mathf.Max(h, size * 1.7f);
            var t = MenuPage.At(MenuPage.NewRect(parent, "Text"), x, y + (h - tall) * 0.5f, w, tall).gameObject.AddComponent<Text>();
            t.font = Face(weight); t.text = text; t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size;
            return t;
        }

        /// <summary>A page's title, in steel.</summary>
        public Text Title(RectTransform parent, float x, float y, float w, string text, int size, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = Name(parent, x, y, w, text, size, align);
            t.gameObject.AddComponent<SteelLetters>().Ramp = size > 100 ? Letters : SmallLetters;
            return t;
        }

        /// <summary>A name in heavy capitals: a team, a lesson, a group of panels.</summary>
        public Text Name(RectTransform parent, float x, float y, float w, string text, int size, TextAnchor align = TextAnchor.MiddleLeft, MenuTone tone = MenuTone.Plain) =>
            Write(parent, x, y, w, size * 0.9f, text.ToUpperInvariant(), size, Lettering(tone), align, "Black");

        public Text Words(RectTransform parent, float x, float y, float w, float h, string text, int size, MenuTone tone = MenuTone.Plain, TextAnchor align = TextAnchor.MiddleLeft, bool strong = false) =>
            Write(parent, x, y, w, h, text, size, Lettering(tone), align, strong ? "Bold" : "Medium");

        static Color Lettering(MenuTone t) => t switch { MenuTone.Soft => Soft, MenuTone.Dim => Gray, MenuTone.Good => Green, MenuTone.Bad => Pink, MenuTone.Star => Yellow, MenuTone.Chosen => Ink, _ => White };

        // ------------------------------------------------------------------ plates and buttons

        static RectTransform Plate(RectTransform parent, string name, float x, float y, float w, float h, float cut, float edge, Ramp rim, Ramp face)
        {
            var rt = MenuPage.At(MenuPage.NewRect(parent, name), x, y, w, h);
            var p = rt.gameObject.AddComponent<MenuPlate>();
            p.raycastTarget = false; p.Look(cut, edge, rim, face);
            return rt;
        }

        public RectTransform Panel(RectTransform parent, float x, float y, float w, float h) => Plate(parent, "Panel", x, y, w, h, 20, 3, Edge, Panels);

        /// <summary>A panel in a team's colors; call again with the same panel to change them.</summary>
        public void Paint(RectTransform panel, Color deep, Color bright) =>
            panel.GetComponent<MenuPlate>().Look(28, 4, Edge, new Ramp(180, (0, Color.Lerp(deep, bright, 0.55f)), (0.45f, Color.Lerp(deep, bright, 0.22f)), (1, Color.Lerp(deep, Color.black, 0.35f))));

        static Ramp Fill(MenuTone t) => t == MenuTone.Main ? Red : t == MenuTone.Chosen ? Light : t == MenuTone.Dim ? Idle : Dark;

        static Button Press(RectTransform rt, Graphic target, Action click)
        {
            target.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = target;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => click());
            rt.gameObject.AddComponent<MenuPress>();
            return b;
        }

        public Button Button(RectTransform parent, float x, float y, float w, float h, string label, MenuTone tone, Action click, int size = 34)
        {
            var rt = Plate(parent, "Btn " + label, x, y, w, h, tone == MenuTone.Main && h > 100 ? 24 : 14, tone == MenuTone.Main && h > 100 ? 5 : 3, ButtonEdge, Fill(tone));
            Write(rt, 12, 0, w - 24, h, label, size, tone == MenuTone.Main ? White : Lettering(tone), TextAnchor.MiddleCenter, size > 60 ? "Black" : "Bold");
            return Press(rt, rt.GetComponent<MenuPlate>(), click);
        }

        /// <summary>A wide button: its name in big letters on the left, a line of small ones on the right.</summary>
        public Button Row(RectTransform parent, float x, float y, float w, float h, string label, string line, MenuTone tone, Action click, int size = 54)
        {
            var rt = Plate(parent, "Btn " + label, x, y, w, h, tone == MenuTone.Main ? 26 : 18, tone == MenuTone.Main ? 5 : 3, Edge, Fill(tone));
            Write(rt, 42, 0, w * 0.55f, h, label, size, White, TextAnchor.MiddleLeft, "Black");
            if (!string.IsNullOrEmpty(line)) Words(rt, w * 0.5f, 0, w * 0.5f - 42, h, line, 28, MenuTone.Soft, TextAnchor.MiddleRight);
            return Press(rt, rt.GetComponent<MenuPlate>(), click);
        }

        /// <summary>Gives a button another tone and label (the chosen level, a new half length).</summary>
        public void Set(Button button, MenuTone tone, string label = null)
        {
            button.GetComponent<MenuPlate>().Look(14, 3, ButtonEdge, Fill(tone));
            var t = button.GetComponentInChildren<Text>();
            t.color = tone == MenuTone.Chosen ? Ink : White;
            if (label != null) t.text = label;
        }

        /// <summary>An on/off switch, 96 x 48 with the whole row's height to tap; returns what to call when the value changes.</summary>
        public Action<bool> Switch(RectTransform parent, float x, float y, Action click)
        {
            var hit = MenuPage.At(UiKit.Img(parent, "Switch", null, Color.clear), x - 20, y - 15, 136, 78);
            var track = Plate(hit, "Track", 20, 15, 96, 48, 10, 0, null, Off).GetComponent<MenuPlate>();
            var knob = Plate((RectTransform)track.transform, "Knob", 5, 5, 42, 38, 7, 0, null, Light);
            Press(hit, hit.GetComponent<Image>(), click);
            return on => { track.Look(10, 0, null, on ? On : Off); MenuPage.At(knob, on ? 49 : 5, 5, 42, 38); };
        }

        public Button Arrow(RectTransform parent, float x, float y, float size, int dir, Action click)
        {
            var rt = Plate(parent, dir < 0 ? "Prev" : "Next", x, y, size, size, 10, 0, null, Ramp.Flat(new Color(0, 0, 0, 0.5f)));
            var a = MenuPage.At(UiKit.Img(rt, "Arrow", Glyph("icon_next"), White), size * 0.25f, size * 0.25f, size * 0.5f, size * 0.5f);
            if (dir < 0) a.localScale = new Vector3(-1, 1, 1);
            return Press(rt, rt.GetComponent<MenuPlate>(), click);
        }

        public Button Icon(RectTransform parent, float x, float y, float size, MenuIcon icon, Action click)
        {
            var rt = Plate(parent, icon.ToString(), x, y, size, size, 14, 3, ButtonEdge, Dark);
            MenuPage.At(UiKit.Img(rt, "Icon", Glyph(icon == MenuIcon.Profile ? "icon_profile" : "icon_settings"), White), size * 0.25f, size * 0.25f, size * 0.5f, size * 0.5f);
            return Press(rt, rt.GetComponent<MenuPlate>(), click);
        }

        public void Tick(RectTransform parent, float x, float y, float size) =>
            MenuPage.At(UiKit.Img(parent, "Tick", Glyph("icon_done"), Green), x, y, size, size);

        // ------------------------------------------------------------------ kickoff

        /// <summary>One of the two doors that slam shut at kickoff: steel, or in a team's colors.</summary>
        public RectTransform Door(RectTransform parent, float w, float h, TeamStyle team)
        {
            var face = Panels;
            if (team != null)
            {
                Color deep = LogoPainter.C(team.Primary), bright = LogoPainter.C(team.Secondary);
                face = new Ramp(180, (0.15f, Color.Lerp(deep, bright, 0.6f)), (0.5f, Color.Lerp(deep, bright, 0.25f)), (0.85f, Color.Lerp(deep, Color.black, 0.5f)));
            }
            return Plate(parent, "Door", 0, 0, w, h, 0, 10, Edge, face);
        }
        public Text Shout(RectTransform parent, string text, int size) => Title(parent, 0, 0, 1800, text, size, TextAnchor.MiddleCenter);
        /// <summary>The bright streaks behind a big moment.</summary>
        public RectTransform Streak(RectTransform parent, float w, float h) =>
            Plate(parent, "Streak", 0, 0, w, h, 0, 0, null, new Ramp(90, (0, Hex(0xf0243d, 0)), (0.5f, Hex(0xff5a6c, 0.95f)), (1, Hex(0xf0243d, 0))));
    }
}
