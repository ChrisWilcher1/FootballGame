using System;
using FootballGame.Game.Art;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Team rosters outside a game (Dec 18, Chris: "be able to view the roster's ratings"): every player on a team,
    /// one unit at a time, with his overall, his estimated 40-yard dash and every rating that matters on that side of
    /// the ball. Arrows flip through the league. Opened from team select (ROSTERS) and the career hub (STANDINGS);
    /// the in-game pause menu keeps its shorter TEAM RATINGS page.
    /// </summary>
    public sealed class RosterScreen : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);
        static readonly Color Panel = new Color(0.06f, 0.075f, 0.12f, 0.97f);
        static readonly Color Btn = new Color(0.12f, 0.15f, 0.22f, 0.95f);
        static readonly Color Soft = new Color(0.78f, 0.84f, 0.95f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.35f);

        /// <summary>Builds team i (0..Count-1).</summary>
        public Func<int, TeamInfo> Build;
        public int Count;
        public int Index;
        public bool Defense;
        /// <summary>Optional: a row to highlight (your career player).</summary>
        public Func<RosterSpot, bool> Highlight;
        public Action OnClose;

        static readonly Rating[] OffCols = { Rating.SPD, Rating.ACL, Rating.AGI, Rating.STA, Rating.STR, Rating.AWR, Rating.ACC, Rating.PWR, Rating.CTH, Rating.RTE, Rating.CAR, Rating.BTK, Rating.PBK, Rating.RBK };
        static readonly Rating[] DefCols = { Rating.SPD, Rating.ACL, Rating.AGI, Rating.STA, Rating.STR, Rating.AWR, Rating.TAK, Rating.PRS, Rating.BSH, Rating.MCV, Rating.ZCV, Rating.CTH, Rating.JMP };

        Canvas _canvas;
        RectTransform _root, _page;
        Sprite _round, _slant, _fade, _circle;
        TeamInfo[] _cache;

        void Start()
        {
            var go = new GameObject("RosterCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 110;
            _round = UiKit.RoundRect(64, 16); _slant = UiKit.Slant(512, 96, 0.35f); _fade = UiKit.Fade(64, false); _circle = UiKit.Circle(64);
            var full = go.GetComponent<RectTransform>();
            UiKit.Bleed(Img(full, "Dim", null, new Color(0.01f, 0.02f, 0.04f, 0.97f)));
            _root = UiKit.SetupCanvas(go);
            _cache = new TeamInfo[Mathf.Max(1, Count)];
            Show();
        }

        TeamInfo Team(int i) => _cache[i] ??= Build(i);

        /// <summary>Flip to a team and unit (tests and captures).</summary>
        public void ShowTeam(int index, bool defense) { Index = index; Defense = defense; Show(); }

        void Show()
        {
            if (_page != null) Destroy(_page.gameObject);
            _page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
            _page.SetParent(_root, false);
            UiKit.Fill(_page);
            var t = Team(Index);
            var style = t.Style;

            // header: logo, team, unit grades, identity; arrows flip through the league
            var head = Img(_page, "Header", _slant, style != null ? Darken(LogoPainter.C(style.Primary)) : Btn);
            UiKit.Place(head, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(1500, 112));
            var edge = Img(head, "Edge", _slant, Gold); UiKit.Place(edge, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1420, 5), new Vector2(0.5f, 0f));
            if (style != null)
            {
                var logo = Img(head, "Logo", LogoPainter.Sprite(style, 128), Color.white); UiKit.Place(logo, new Vector2(0f, 0.5f), new Vector2(150, 2), new Vector2(96, 96));
                logo.GetComponent<Image>().preserveAspect = true;
            }
            int off = UnitOvr(t.Offense), def = UnitOvr(t.Defense);
            Label(head, new Vector2(0f, 0.5f), new Vector2(590, 18), new Vector2(760, 56), 46, (t.City + " " + t.Name).ToUpperInvariant(), Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Label(head, new Vector2(0f, 0.5f), new Vector2(590, -30), new Vector2(760, 30), 22, style != null ? (style.Identity ?? "").ToUpperInvariant() : "", Soft, TextAnchor.MiddleLeft, FontStyle.Italic);
            Label(head, new Vector2(1f, 0.5f), new Vector2(-300, 0), new Vector2(460, 56), 34, $"OVR {TeamOvr(t)}   OFF {off}   DEF {def}", Gold, TextAnchor.MiddleRight, FontStyle.BoldAndItalic);
            for (int d = -1; d <= 1; d += 2)
            {
                int dir = d;
                var a = Img(_page, d < 0 ? "Prev" : "Next", _circle, new Color(0, 0, 0, 0.55f));
                UiKit.Place(a, new Vector2(0.5f, 1f), new Vector2(d * 830, -70), new Vector2(96, 96));
                Clickable(a, () => { Index = (Index + dir + Count) % Count; Show(); });
                Label(a, new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(80, 80), 60, d < 0 ? "<" : ">", Color.white);
            }

            // unit tabs
            string[] tabs = { "OFFENSE", "DEFENSE" };
            for (int i = 0; i < 2; i++)
            {
                bool on = (i == 1) == Defense; bool dv = i == 1;
                Button(_page, new Vector2(0.5f, 1f), new Vector2(-150 + i * 300, -168), new Vector2(290, 60), tabs[i], 28, on ? Gold : Btn, () => { Defense = dv; Show(); }, on ? Ink : (Color?)null);
            }

            // the table
            var unit = Defense ? t.Defense : t.Offense;
            var cols = Defense ? DefCols : OffCols;
            var box = Img(_page, "Table", _round, Panel);
            UiKit.Place(box, new Vector2(0.5f, 1f), new Vector2(0, -540), new Vector2(1780, 640));
            const float rowH = 72, top = -48;
            // columns: POS, #, NAME, OVR, SPD, 40 YD, then the rest; centered in the panel
            float[] fixedW = { 90, 80, 330, 96 };
            float colW = Defense ? 82 : 76;   // Dec 28: a column narrower each, to fit Stamina
            float x0 = -(fixedW[0] + fixedW[1] + fixedW[2] + fixedW[3] + colW * (cols.Length + 1)) / 2;
            void Head(float x, float w, string s) => Label(box, new Vector2(0.5f, 1f), new Vector2(x + w / 2, top), new Vector2(w, 40), 22, s, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            float hx = x0;
            string[] fixedNames = { "POS", "#", "NAME", "OVR" };
            for (int i = 0; i < 4; i++) { Head(hx, fixedW[i], fixedNames[i]); hx += fixedW[i]; }
            for (int c = 0; c < cols.Length; c++)
            {
                Head(hx, colW, cols[c].ToString()); hx += colW;
                if (cols[c] == Rating.SPD) { Head(hx, colW, "40 YD"); hx += colW; }
            }
            var line = Img(box, "Rule", null, new Color(1, 1, 1, 0.15f)); UiKit.Place(line, new Vector2(0.5f, 1f), new Vector2(0, top - 26), new Vector2(1740, 2));

            for (int r = 0; r < unit.Length; r++)
            {
                var sp = unit[r];
                float y = top - 66 - r * rowH;
                bool me = Highlight != null && Highlight(sp);
                if (me || (r & 1) == 0)
                {
                    var band = Img(box, "Row" + r, _round, me ? new Color(1f, 0.8f, 0.18f, 0.2f) : new Color(1, 1, 1, 0.04f));
                    UiKit.Place(band, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(1750, rowH - 6));
                }
                var keys = RosterFactory.KeyRatings(sp.Group);
                string pos = Defense ? Roles.ShortName((DefRole)r) : Roles.ShortName((OffRole)r);
                float x = x0;
                Cell(box, x, y, fixedW[0], pos, Soft, 24, FontStyle.Bold); x += fixedW[0];
                Cell(box, x, y, fixedW[1], "#" + sp.Number, Soft, 24, FontStyle.Normal); x += fixedW[1];
                Cell(box, x + 8, y, fixedW[2] - 8, sp.Name.ToUpperInvariant(), me ? Gold : Color.white, 26, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft); x += fixedW[2];
                Cell(box, x, y, fixedW[3], sp.Overall.ToString(), Gold, 32, FontStyle.BoldAndItalic); x += fixedW[3];
                for (int c = 0; c < cols.Length; c++)
                {
                    var k = cols[c];
                    double? v = sp.Athlete.Ratings.Get(k);
                    bool key = Array.IndexOf(keys, k) >= 0;
                    Cell(box, x, y, colW, v.HasValue ? ((int)Math.Round(v.Value)).ToString() : "–", v.HasValue ? Shade(v.Value) : Dim, key ? 28 : 24, key ? FontStyle.Bold : FontStyle.Normal);
                    x += colW;
                    if (k == Rating.SPD)
                    {
                        Cell(box, x, y, colW, v.HasValue ? RosterFactory.FortyTime(v.Value).ToString("0.00") : "–", Soft, 22, FontStyle.Italic);
                        x += colW;
                    }
                }
            }
            Label(_page, new Vector2(0.5f, 0f), new Vector2(160, 66), new Vector2(1300, 30), 20,
                "BOLD = THE RATINGS THAT MAKE HIS OVERALL   ·   GOLD 90+   ·   40 YD = ESTIMATED FORTY TIME   ·   – = NOT HIS JOB", Soft, TextAnchor.MiddleCenter, FontStyle.Italic);
            Button(_page, new Vector2(0f, 0f), new Vector2(200, 70), new Vector2(260, 80), "DONE", 36, Btn, Close);
        }

        /// <summary>All fourteen players averaged, the way team select's grades are (League.Grades).</summary>
        static int TeamOvr(TeamInfo t) { double s = 0; foreach (var p in t.Offense) s += p.Overall; foreach (var p in t.Defense) s += p.Overall; return (int)Math.Round(s / 14); }

        static int UnitOvr(RosterSpot[] u) { double s = 0; foreach (var p in u) s += p.Overall; return (int)Math.Round(s / u.Length); }

        static Color Shade(double v) => v >= 90 ? Gold : v >= 80 ? Color.white : v >= 70 ? new Color(0.8f, 0.85f, 0.95f) : new Color(0.62f, 0.66f, 0.74f);

        static Color Darken(Color c) => Color.Lerp(c, new Color(0.03f, 0.04f, 0.07f), 0.45f);

        void Cell(RectTransform box, float x, float y, float w, string s, Color c, int size, FontStyle style, TextAnchor anchor = TextAnchor.MiddleCenter) =>
            Label(box, new Vector2(0.5f, 1f), new Vector2(x + w / 2, y), new Vector2(w, 50), size, s, c, anchor, style);

        void Close()
        {
            OnClose?.Invoke();
            Destroy(_canvas.gameObject);
            Destroy(this);
        }

        // ------------------------------------------------------------------ widgets

        RectTransform Img(Transform parent, string name, Sprite sprite, Color c)
        {
            var rt = UiKit.Img(parent, name, sprite, c);
            var img = rt.GetComponent<Image>();
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return rt;
        }

        static Text Label(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, string text, Color c, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size);
            return UiKit.Label(holder, text, fontSize, c, align, style);
        }

        RectTransform Button(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, int fontSize, Color bg, Action click, Color? fg = null)
        {
            var b = Img(parent, "Btn " + text, _slant, bg);
            UiKit.Place(b, anchor, pos, size);
            Clickable(b, click);
            var t = Label(b, new Vector2(0.5f, 0.5f), new Vector2(0, 2), size - new Vector2(30, 10), fontSize, text, fg ?? Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            if (fg.HasValue && fg.Value == Ink) t.GetComponent<Shadow>().enabled = false;
            return b;
        }

        static void Clickable(RectTransform rt, Action click)
        {
            var img = rt.GetComponent<Image>(); img.raycastTarget = true;
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
        }
    }
}
