using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Art;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// MY TEAM: the owner's 20 players as cards. Seven starters a side or the six reserves on one screen, no scrolling.
    /// Tap a card to choose him, then look at his details, compare him or swap him. Shows data and sends requests to
    /// <see cref="TeamService"/>; it holds no rules of its own.
    /// </summary>
    public sealed partial class MyTeamScreen : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.79f, 0.24f);
        static readonly Color Back = new Color(0.043f, 0.067f, 0.11f);
        static readonly Color Card = new Color(0.075f, 0.12f, 0.2f);
        static readonly Color Photo = new Color(0.23f, 0.37f, 0.58f);
        static readonly Color Btn = new Color(0.095f, 0.145f, 0.24f);
        static readonly Color Line = new Color(0.21f, 0.29f, 0.41f);
        static readonly Color Soft = new Color(0.72f, 0.78f, 0.87f);
        static readonly Color Off = new Color(0.47f, 0.53f, 0.63f);
        static readonly Color Good = new Color(0.36f, 0.84f, 0.6f);
        static readonly Color Bad = new Color(1f, 0.5f, 0.45f);

        /// <summary>The layout's size in canvas units; it fits every phone's safe area and is centered on taller screens.</summary>
        const float W = 1834, H = 990;

        public Action OnClose;
        public TeamService Team { get; private set; }

        enum Page { Cards, Details, Compare, Opponents }
        Page _show;
        bool _defense, _bench;
        string _chosen, _other;
        string _note;
        Color _noteColor;

        Canvas _canvas;
        RectTransform _root, _page;
        Sprite _round, _fade;
        PortraitStudio _studio;

        /// <summary>Every portrait is ready (captures wait for it).</summary>
        public bool PortraitsDone => _studio == null || _studio.Done;

        void Start()
        {
            var go = new GameObject("MyTeamCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 110;
            _round = UiKit.RoundRect(64, 12); _fade = UiKit.Fade(64, false);
            UiKit.Bleed(Img(go.GetComponent<RectTransform>(), "Back", null, Back)).GetComponent<Image>().raycastTarget = true;
            _root = UiKit.Place(Box(UiKit.SetupCanvas(go), "Frame"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
            Team = TeamSession.Open();
            if (Team.HasTeam)
            {
                _studio = PortraitStudio.Create(transform, Team.Identity, Team.Players());
                ShowCards(false, false);
                if (TeamGames.TakeResult() is (string text, bool won)) { _note = text; _noteColor = won ? Good : Color.white; Draw(); }   // how the game just played ended
            }
            else Draw();
        }

        // ------------------------------------------------------------------ moving around (buttons, tests and captures)

        /// <summary>One side's seven starters, or the reserves.</summary>
        public void ShowCards(bool defense, bool bench)
        {
            _defense = defense; _bench = bench; _show = Page.Cards; _note = null;
            var on = OnPage();
            if (on.Find(p => p.Id == _chosen) == null) _chosen = on[0].Id;
            Draw();
        }

        public void Choose(string ownedId) { _chosen = ownedId; _note = null; Draw(); }

        public void ShowDetails() { _show = Page.Details; Draw(); }

        /// <summary>The chosen player beside another one (the best option when none is named).</summary>
        public void ShowCompare(string other = null)
        {
            var with = Rivals(Team.Find(_chosen));
            if (with.Count == 0) return;
            _other = other ?? with[0].Id;
            _note = null;
            _show = Page.Compare;
            Draw();
        }

        public void ConfirmSwap()
        {
            var a = Team.Find(_chosen); var b = Team.Find(_other);
            string problem = Team.Swap(_chosen, _other);
            if (problem != null) { _note = problem; Draw(); return; }
            // follow the man who now starts
            var starter = Team.Find(a.Id).Spot >= 0 ? a : b;
            _chosen = starter.Id;
            ShowCards(Team.Find(_chosen).Spot >= Lineup.PerSide, false);
            _note = $"{b.Template.Name} and {a.Template.Name} traded places. Saved."; _noteColor = Good;
            Draw();
        }

        public void Close()
        {
            OnClose?.Invoke();
            if (_studio != null) Destroy(_studio.gameObject);
            Destroy(_canvas.gameObject);
            Destroy(this);
        }

        List<PlayerInfo> OnPage() => Team.Players().FindAll(p => _bench ? p.Spot < 0 : p.Spot >= 0 && p.Spot >= Lineup.PerSide == _defense);

        // ------------------------------------------------------------------ drawing

        void Draw()
        {
            if (_page != null) { _page.gameObject.SetActive(false); Destroy(_page.gameObject); }
            _page = UiKit.Fill(Box(_root, "Page"));
            if (!Team.HasTeam) { DrawNewerSave(); return; }
            switch (_show)
            {
                case Page.Details: DrawDetails(); break;
                case Page.Compare: DrawCompare(); break;
                case Page.Opponents: DrawOpponents(); break;
                default: DrawCards(); break;
            }
        }

        void DrawNewerSave()
        {
            Text(_page, 0, 330, W, 70, 48, "This team was saved by a newer version of the game", Color.white, TextAnchor.MiddleCenter);
            Text(_page, 0, 410, W, 50, 32, "Update the game to open it. Nothing has been changed.", Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
            Button(_page, W / 2 - 150, 520, 300, 104, "BACK", Btn, Close);
        }

        void DrawCards()
        {
            var id = Team.Identity;
            var logo = Img(_page, "Badge", LogoPainter.Sprite(SnapshotToTeam.StyleOf(id), 128), Color.white);
            At(logo, 0, 0, 92, 92); logo.GetComponent<Image>().preserveAspect = true;
            Text(_page, 112, 2, 520, 54, 44, id.Name.ToUpperInvariant(), Color.white);
            Text(_page, 112, 56, 520, 32, 24, "14 starters, 6 reserves", Soft, style: FontStyle.Normal);
            Text(_page, 660, 0, 200, 58, 54, Team.Power.ToString("0.0"), Gold);
            Text(_page, 660, 56, 260, 32, 24, "Team Power", Soft, style: FontStyle.Normal);
            Button(_page, W - 594, 0, 360, 84, "PLAY A MATCH", Gold, ShowOpponents, Back);
            Button(_page, W - 220, 0, 220, 84, "BACK", Btn, Close);

            Tab(0, 260, "STARTERS 14", !_bench, () => ShowCards(_defense, false));
            Tab(274, 260, "RESERVES 6", _bench, () => ShowCards(_defense, true));
            if (!_bench)
            {
                Tab(W - 494, 240, "OFFENSE", !_defense, () => ShowCards(false, false));
                Tab(W - 240, 240, "DEFENSE", _defense, () => ShowCards(true, false));
            }

            var players = OnPage();
            const float cw = 250, gap = 14, top = 234;
            for (int i = 0; i < players.Count; i++)
            {
                // a heading over each run of the same kind of player
                string head = Heading(players[i]);
                if (i == 0 || Heading(players[i - 1]) != head)
                {
                    int n = 1; while (i + n < players.Count && Heading(players[i + n]) == head) n++;
                    float w = n * cw + (n - 1) * gap;
                    Text(_page, i * (cw + gap), top - 46, w, 32, 24, head, Soft);
                    At(Img(_page, "Rule", null, Line), i * (cw + gap), top - 13, w, 3);
                }
                DrawCard(players[i], i * (cw + gap), top, cw, 622);
            }

            var me = Team.Find(_chosen);
            Text(_page, 0, 884, 700, 104, 28, _note ?? me.Template.Name + ", " + JobName(me) + ", " + me.Template.Archetype.ToLowerInvariant(), _note != null ? _noteColor : Soft, style: FontStyle.Normal);
            Button(_page, W - 1040, 884, 256, 104, "DETAILS", Btn, ShowDetails);
            MainButtons(me);
        }

        void MainButtons(PlayerInfo me)
        {
            if (Rivals(me).Count > 0) Button(_page, W - 770, 884, 460, 104, "COMPARE AND SWAP", _show == Page.Cards ? Btn : Gold, () => ShowCompare(), _show == Page.Cards ? Color.white : Back);
            else IdleButton(W - 770, 460, "COMPARE AND SWAP", "Nobody else can play " + JobName(me));
            IdleButton(W - 296, 296, "UPGRADE", "Coming later");   // does nothing until players earn upgrades
        }

        /// <summary>A button that can't be used now, and why.</summary>
        void IdleButton(float x, float w, string s, string why)
        {
            var b = At(Img(_page, "Idle " + s, _round, new Color(0.075f, 0.1f, 0.15f)), x, 884, w, 104);
            Text(b, 10, 14, w - 20, 46, 34, s, Off, TextAnchor.MiddleCenter);
            Text(b, 10, 58, w - 20, 30, 22, why, Off, TextAnchor.MiddleCenter, FontStyle.Normal);
        }

        void DrawCard(PlayerInfo p, float x, float y, float w, float h)
        {
            var t = p.Template;
            bool on = p.Id == _chosen;
            if (on) At(Img(_page, "Ring", _round, Color.white), x - 6, y - 6, w + 12, h + 12);
            var card = At(Img(_page, "Card " + t.Name, _round, Card), x, y, w, h);
            string id = p.Id;
            Clickable(card, () => { if (id == _chosen) ShowDetails(); else Choose(id); });
            DrawPhoto(card, p, w, 228);

            Text(card, 18, 238, w - 30, 38, 30, t.Name, Color.white);
            Text(card, 18, 276, w - 30, 30, 23, t.Rarity, RarityColor(t.Tier));
            var keys = Team.KeyRatings(p.Job);
            for (int i = 0; i < keys.Length; i++)
            {
                float ry = 316 + i * 45;
                int v = p.Ratings[keys[i]];
                Text(card, 18, ry, 62, 36, 25, keys[i], Soft);
                Bar(card, 84, ry + 14, w - 146, 10, v);
                Text(card, w - 60, ry, 44, 36, 26, v.ToString(), v >= Top ? Gold : Color.white, TextAnchor.MiddleRight);
            }
            At(Img(card, "Rule", null, Line), 18, h - 62, w - 36, 2);
            Text(card, 18, h - 54, w - 36, 44, 24, t.Archetype, Color.white);
        }

        /// <summary>The top of a card: portrait, overall, job, rarity stripes and level.</summary>
        void DrawPhoto(RectTransform card, PlayerInfo p, float w, float h)
        {
            var box = At(Img(card, "Photo", _round, Photo), 0, 0, w, h);
            At(Img(box, "Shade", _fade, new Color(0.03f, 0.06f, 0.11f, 0.45f)), 0, 0, w, h);
            // pushed right, with the far shoulder cut off at the card's edge, to leave room for the overall
            float pw = h * PortraitStudio.Aspect * 0.88f;
            var face = UiKit.Raw(box, "Portrait", _studio != null ? _studio.Of(p.Id) : null);
            face.uvRect = new Rect(0, 0, 0.88f, 1);
            At(face.rectTransform, w - pw, 0, pw, h);
            for (int i = 0; i <= (int)p.Template.Tier; i++) At(Img(box, "Stripe", null, RarityColor(p.Template.Tier)), i * 10, 0, 6, h);
            float left = 18 + (int)p.Template.Tier * 8;
            Text(box, left, 6, 110, 76, 68, p.Overall.ToString(), Color.white);
            Text(box, left, 80, 110, 34, 27, JobName(p), Color.white);
            var lv = At(Img(box, "Level", _round, new Color(0.03f, 0.05f, 0.09f, 0.92f)), left, h - 48, 74, 38);
            Text(lv, 0, 0, 74, 38, 23, "Lv " + p.Owned.Level, Color.white, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ words and colors

        const int Top = 80;

        static string JobName(PlayerInfo p) => p.Spot >= 0 ? Lineup.NameOf(p.Spot) : p.Template.Position;

        static string Heading(PlayerInfo p) => p.Job switch
        {
            Position.QB => "QUARTERBACK", Position.RB => "BACK", Position.WR => "RECEIVERS",
            Position.C => "LINE", Position.G => "LINE", Position.DT => "LINE",
            Position.OLB => "LINEBACKERS", Position.MLB => "LINEBACKERS",
            Position.CB => "CORNERS", _ => "SAFETY"
        };

        static Color RarityColor(Rarity r) => r switch
        {
            Rarity.Uncommon => new Color(0.22f, 0.77f, 0.65f), Rarity.Rare => new Color(0.36f, 0.66f, 1f),
            Rarity.Elite => new Color(1f, 0.33f, 0.49f), _ => new Color(0.79f, 0.83f, 0.89f)
        };

        /// <summary>The engine's rating names in plain words. Jumping counts only when a person picks the high catch.</summary>
        static string RatingName(string k) => k switch
        {
            "ACC" => "Throw accuracy", "PWR" => "Throw power", "SPD" => "Speed", "ACL" => "Acceleration", "AGI" => "Agility",
            "AWR" => "Awareness", "STR" => "Strength", "CAR" => "Carrying", "BTK" => "Break tackle", "VIS" => "Vision",
            "CTH" => "Catching", "RTE" => "Routes", "REL" => "Release", "JMP" => "High catches", "RBK" => "Run block",
            "PBK" => "Pass block", "MCV" => "Man coverage", "ZCV" => "Zone coverage", "TAK" => "Tackling",
            "PRS" => "Pass rush", "BSH" => "Block shedding", "CMP" => "Composure", _ => k
        };

        // ------------------------------------------------------------------ widgets; x and y run right and down from the parent's top left

        static RectTransform Box(Transform parent, string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        static RectTransform At(RectTransform rt, float x, float y, float w, float h) =>
            UiKit.Place(rt, new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h), new Vector2(0, 1));

        static RectTransform Img(Transform parent, string name, Sprite sprite, Color c)
        {
            var rt = UiKit.Img(parent, name, sprite, c);
            if (sprite != null && sprite.border != Vector4.zero) rt.GetComponent<Image>().type = Image.Type.Sliced;
            return rt;
        }

        static Text Text(RectTransform parent, float x, float y, float w, float h, int size, string s, Color c,
                         TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Bold)
        {
            var t = UiKit.Label(At(Box(parent, "Text"), x, y, w, h), s, size, c, align, style);
            t.GetComponent<Shadow>().enabled = false;
            return t;
        }

        void Bar(RectTransform parent, float x, float y, float w, float h, int v)
        {
            At(Img(parent, "Track", null, new Color(0.16f, 0.22f, 0.33f)), x, y, w, h);
            // 40 is the lowest rating there is, so a bar starts there
            At(Img(parent, "Fill", null, v >= Top ? Gold : new Color(0.89f, 0.92f, 0.97f)), x, y, w * Mathf.Clamp01((v - 35) / 64f), h);
        }

        RectTransform Button(RectTransform parent, float x, float y, float w, float h, string s, Color bg, Action click, Color? fg = null)
        {
            var b = At(Img(parent, "Btn " + s, _round, bg), x, y, w, h);
            Text(b, 10, 0, w - 20, h, 34, s, fg ?? Color.white, TextAnchor.MiddleCenter);
            Clickable(b, click);
            return b;
        }

        void Tab(float x, float w, string s, bool on, Action click) =>
            Button(_page, x, 100, w, 80, s, on ? Color.white : Btn, click, on ? Back : (Color?)null);

        static void Clickable(RectTransform rt, Action click)
        {
            rt.GetComponent<Image>().raycastTarget = true;
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
        }
    }
}
