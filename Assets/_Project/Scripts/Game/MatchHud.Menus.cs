using System;
using System.Collections.Generic;
using FootballGame.Game.Menu;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    // The menus of a match, made of the same pages and pieces as the main menu's: the playbook, the pause menu and
    // everything that asks one question. They open over the field, which stays visible in the dark behind them.
    public sealed partial class MatchHud
    {
        /// <summary>Over the touch controls (90) and the tutorial's card (92).</summary>
        const int MenuOrder = 94;
        const float W = MenuPage.Width, H = MenuPage.Height;
        const string Dot = "  ·  ";

        MenuPages _menus;

        public bool MenuOpen => _menus != null && _menus.gameObject.activeSelf;

        public void HideMenu()
        {
            if (MenuOpen) { _menus.FinishMove(); _menus.gameObject.SetActive(false); }
            HideUnderMenu(false);
        }

        readonly List<GameObject> _hidden = new List<GameObject>();
        void HideUnderMenu(bool hide)
        {
            if (hide)
            {
                foreach (var n in new[] { "Scorebug", "Result", "Hint" }) Hide(_canvas.transform.Find(n));
                return;
            }
            foreach (var g in _hidden) if (g != null) g.SetActive(true);
            _hidden.Clear();
        }
        void Hide(Transform t) { if (t != null && t.gameObject.activeSelf) { t.gameObject.SetActive(false); _hidden.Add(t.gameObject); } }

        MenuPages Menus => _menus != null ? _menus : (_menus = MenuPages.Open(transform, "MatchMenus", MenuOrder, overField: true));

        /// <summary>Opens the menus on a page, or goes to it from the page now open.</summary>
        void Open(MenuPage page)
        {
            bool fresh = !MenuOpen;
            Menus.gameObject.SetActive(true);
            ClearBanner(); EndMatchup();   // nothing of the last moment stays behind the words
            HideUnderMenu(true); Hide(_pauseBtn);
            TimeoutButton(false, false);   // the runner brings it back over the playbook, never over another menu
            if (fresh) Deal(page, 1); else _menus.Go(page);
        }

        /// <summary>A page at once, with its cards springing in; they can be tapped while they do.</summary>
        void Deal(MenuPage page, int dir) { _menus.Put(page); _menus.Play(_menus.Style.Motion.Deal(page, dir)); }

        void Open(string name, int depth, Action<MenuSheet> build) => Open(new MenuSheet(name, depth, build, HideMenu, overField: true));

        /// <summary>"OFFENSE  ·  3RD &amp; 7  ·  OPP 24": the title, and the rest.</summary>
        static (string title, string rest) Split(string header)
        {
            int k = header.IndexOf(Dot, StringComparison.Ordinal);
            return k < 0 ? (header, "") : (header.Substring(0, k), header.Substring(k + Dot.Length));
        }

        static string Lines(string a, string b)
        {
            a = MenuWords.Plain(a); b = MenuWords.Plain(b);
            return a == "" ? b : b == "" ? a : a + ". " + b;
        }

        // ------------------------------------------------------------------ one question, a few answers

        /// <summary>Simple text cards (title, subtitle, id) that all count the same.</summary>
        public void ShowMenu(string header, IList<(string title, string sub, string id)> items, Action<string> pick)
        {
            var list = new List<CardItem>();
            foreach (var it in items) list.Add(new CardItem(it.title, it.sub, it.id));
            ShowChoices(header, null, list, pick, false);
        }

        /// <summary>A question or a result with a few big answers; the first one is what most people want, in red.</summary>
        public void ShowCards(string header, string sub, IList<CardItem> items, Action<string> pick) => ShowChoices(header, sub, items, pick, true);

        void ShowChoices(string header, string sub, IList<CardItem> items, Action<string> pick, bool mainFirst)
        {
            var (title, rest) = Split(header);
            string line = Lines(rest, sub);
            int n = items.Count, cols = n == 4 ? 2 : Mathf.Min(n, 3), rows = (n + cols - 1) / cols;
            float w = Mathf.Min(560f, (W - (cols - 1) * 20f) / cols), h = rows > 1 ? 210f : 250f, top = rows > 1 ? 188f : 236f;
            Open("Choices " + title, 2, s =>
            {
                s.Piece(s.Style.Title(s.Stage, 0, top - 146, W, title, 78, TextAnchor.MiddleCenter));
                if (line != "") s.Say(0, top - 68, W, 36, line, 29, MenuTone.Soft, TextAnchor.MiddleCenter);
                for (int i = 0; i < n; i++)
                {
                    var it = items[i]; int row = i / cols, inRow = Mathf.Min(cols, n - row * cols);
                    float x = W * 0.5f + (i % cols - inRow * 0.5f) * (w + 20f) + 10f;
                    var c = s.Piece(s.Style.Choice(s.Stage, x, top + row * (h + 20f), w, h, mainFirst && i == 0, () => pick(it.Id)), PieceKind.Card);
                    bool tag = !string.IsNullOrEmpty(it.Tag), words = !string.IsNullOrEmpty(it.Sub);
                    if (tag) s.Style.Tag(c, w * 0.5f - 110, 20, 220, 36, it.Tag, 24, MenuTone.Star);
                    float y = h * 0.5f - (words ? 54 : 30) + (tag ? 14 : 0);
                    s.Style.Name(c, 24, y, w - 48, it.Title, 62, TextAnchor.MiddleCenter);
                    if (words) s.Style.Words(c, 24, y + 68, w - 48, 36, MenuWords.Plain(it.Sub), 27, mainFirst && i == 0 ? MenuTone.Plain : MenuTone.Soft, TextAnchor.MiddleCenter);
                }
            });
        }

        /// <summary>What a game did for your career player: a few facts side by side and the way on. The last button is the main one.</summary>
        public void ShowReport(string header, string sub, IList<CardItem> facts, IList<CardItem> buttons, Action<string> pick)
        {
            var (title, rest) = Split(header);
            Open("Report", 1, s =>
            {
                s.Piece(s.Style.Title(s.Stage, 0, 12, W, title, 66));
                s.Say(2, 82, W, 34, rest == "" ? sub : rest + ". " + sub, 27);
                float w = (W - (facts.Count - 1) * 16f) / facts.Count;
                for (int i = 0; i < facts.Count; i++)
                {
                    var f = facts[i];
                    var p = s.Piece(s.Style.Panel(s.Stage, i * (w + 16f), 140, w, 400), PieceKind.Card);
                    s.Style.Words(p, 24, 24, w - 48, 34, f.Tag, 27, MenuTone.Soft, TextAnchor.MiddleCenter);
                    s.Style.Name(p, 20, 92, w - 40, f.Title, 104, TextAnchor.MiddleCenter);
                    s.Style.Words(p, 24, 218, w - 48, 156, f.Sub, 28, MenuTone.Plain, TextAnchor.UpperCenter);
                }
                Ways(s, buttons, pick, 564, 104, mainLast: true);
            });
        }

        /// <summary>The buttons along the bottom of a page: the main one wide on the right, the others from the left.</summary>
        void Ways(MenuSheet s, IList<CardItem> buttons, Action<string> pick, float y, float h, bool mainLast = false)
        {
            int main = mainLast ? buttons.Count - 1 : 0, left = 0;
            for (int i = 0; i < buttons.Count; i++)
            {
                var it = buttons[i];
                float w = i == main ? 500 : 300, x = i == main ? W - w : left++ * (w + 16f);
                var b = s.Press(x, y, w, h, it.Title, i == main ? MenuTone.Main : MenuTone.Plain, () => pick(it.Id), i == main ? 52 : 34);
                if (!string.IsNullOrEmpty(it.Tag)) s.Style.Tag((RectTransform)b.transform, w * 0.5f - 110, -20, 220, 34, it.Tag, 23, MenuTone.Star);
            }
        }

        // ------------------------------------------------------------------ pause

        /// <summary>
        /// Paused: the score (or a line saying where you are), RESUME as big as a thumb could want, and the rest in a grid.
        /// The first item is the way back.
        /// </summary>
        public void ShowPause(string line, Sim.Matches.Match m, IList<CardItem> items, Action<string> pick)
        {
            Open("Pause", 1, s =>
            {
                s.Piece(s.Style.Title(s.Stage, 0, 12, 600, "PAUSED", 66));
                if (line != null) s.Say(2, 82, W, 34, line, 27);
                float top = 140;
                if (m != null) { s.Piece(ScoreStrip(s, 0, 96, 130, m, null)); top = 246; }
                float h = H - top;
                s.Piece(s.Style.Button(s.Stage, 0, top, 660, h, items[0].Title, MenuTone.Main, () => pick(items[0].Id), 110), PieceKind.Card);
                int n = items.Count - 1, rows = (n + 1) / 2;
                float each = (h - (rows - 1) * 14f) / rows;
                for (int i = 0; i < n; i++)
                {
                    var it = items[i + 1];
                    s.Piece(s.Style.Button(s.Stage, 676 + i % 2 * 339, i / 2 * (each + 14f) + top, 325, each, it.Title, MenuTone.Plain, () => pick(it.Id), 36), PieceKind.Card);
                }
            });
        }

        /// <summary>Every setting, on the main menu's own page, and the ones that only make sense in a match.</summary>
        public void ShowSettings(bool career, Action changed, Action back) => Open(new SettingsPage(back, changed, career));

        /// <summary>Both teams' players and ratings, on the roster pages of the menus.</summary>
        public void ShowRatings(RosterBook book, Action back) => Open(new RosterPage(book, Menus, back, 2));

        // ------------------------------------------------------------------ the playbook

        /// <summary>One tab of the playbook: its name and its cards.</summary>
        public sealed class Tab { public string Name; public List<CardItem> Items = new List<CardItem>(); }

        List<Tab> _tabs;
        int _tab;
        Func<MenuPage> _book;

        /// <summary>The playbook tab showing now (so a FLIP redraw can stay on it).</summary>
        public int CurrentTab => _tab;

        public void SelectTab(int k)
        {
            if (_tabs == null || k < 0 || k >= _tabs.Count || !MenuOpen) return;
            int dir = k < _tab ? -1 : 1;
            _tab = k;
            Deal(_book(), dir);
        }

        /// <summary>
        /// The playbook: tabs across the top (COACH'S PICKS, QUICK, SHORT, DEEP, RUN, SPECIAL), a tab's plays as cards, and
        /// an optional toggle on the right (FLIP). A single tab needs no name. The header is "OFFENSE  ·  3RD &amp; 7  ·  OPP 24".
        /// </summary>
        public void ShowPlaybook(string header, string sub, List<Tab> tabs, int start, Action<string> pick, string toggle = null, bool toggleOn = false, Action<bool> onToggle = null)
        {
            _tabs = tabs; _tab = Mathf.Clamp(start, 0, tabs.Count - 1);
            var (title, rest) = Split(header);
            _book = () => new MenuSheet("Playbook " + title, 1, s =>
            {
                // the middle of the top line is left for a head-to-head game's play clock
                s.Piece(s.Style.Title(s.Stage, 0, 6, 530, title, 60));
                s.Piece(s.Style.Name(s.Stage, 810, 2, 530, rest.Replace(Dot, "    "), 44, TextAnchor.MiddleRight));
                s.Say(810, 40, 530, 32, sub, 25, MenuTone.Soft, TextAnchor.MiddleRight);
                _bookSlot = MenuPage.At(MenuPage.NewRect(s.Stage, "TimeoutSlot"), 268, 4, 218, 66);
                float top = 92;
                if (tabs.Count > 1 || toggle != null)
                {
                    float w = (W - (toggle != null ? 166f : 0f) - (tabs.Count - 1) * 8f) / tabs.Count;
                    for (int i = 0; i < tabs.Count; i++) { int k = i; s.Press(i * (w + 8f), 82, w, 62, tabs[i].Name, i == _tab ? MenuTone.Chosen : MenuTone.Plain, () => SelectTab(k), 28); }
                    if (toggle != null) s.Press(W - 150, 82, 150, 62, toggle, toggleOn ? MenuTone.Main : MenuTone.Plain, () => onToggle?.Invoke(!toggleOn), 32);
                    top = 158;
                }
                Plays(s, tabs[_tab].Items, top, pick);
            }, HideMenu, overField: true);
            Open(_book());
        }

        /// <summary>A tab's cards, as large as their number lets them be.</summary>
        void Plays(MenuSheet s, List<CardItem> items, float top, Action<string> pick)
        {
            const float gap = 14f;
            int n = items.Count, cols = n <= 3 ? Mathf.Max(2, n) : n == 4 ? 4 : n <= 6 ? 3 : n <= 8 ? 4 : 5, rows = (n + cols - 1) / cols;
            float w = Mathf.Min(437f, (W - (cols - 1) * gap) / cols), h = Mathf.Min(rows == 1 ? 340f : 400f, (H - top - (rows - 1) * gap) / rows);
            if (rows == 1) top += (H - top - h) * 0.4f;
            for (int i = 0; i < n; i++)
            {
                var it = items[i]; int row = i / cols, inRow = Mathf.Min(cols, n - row * cols);
                float x = W * 0.5f + (i % cols - inRow * 0.5f) * (w + gap) + gap * 0.5f;
                var c = s.Piece(s.Style.Choice(s.Stage, x, top + row * (h + gap), w, h, false, () => pick(it.Id)), PieceKind.Card);
                float words = Mathf.Min(78f, h * 0.36f);
                if (it.Art != null)
                {
                    s.Style.Play(c, 9, 9, w - 18, h - words - 12, it.Art);
                    s.Style.Name(c, 14, h - words + 4, w - 28, it.Title, 35, TextAnchor.MiddleCenter);
                    s.Style.Words(c, 14, h - words * 0.5f + 1, w - 28, 28, it.Sub, 23, MenuTone.Soft, TextAnchor.MiddleCenter);
                }
                else
                {
                    s.Style.Name(c, 20, h * 0.5f - 44, w - 40, it.Title, 56, TextAnchor.MiddleCenter);
                    s.Style.Words(c, 20, h * 0.5f + 14, w - 40, 60, it.Sub, 25, MenuTone.Soft, TextAnchor.MiddleCenter);
                }
                if (string.IsNullOrEmpty(it.Tag)) continue;
                bool star = it.Tag == "FEATURED" || it.Tag == "CLUTCH";   // career: plays built around your player stand out in gold
                s.Style.Tag(c, 18, 18, Mathf.Max(74f, 30f + it.Tag.Length * 11f), 30, it.Tag, 21, star ? MenuTone.Star : MenuTone.Plain);
            }
        }
    }
}
