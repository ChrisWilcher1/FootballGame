using FootballGame.Game.Art;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Title and team select, drawn over a CPU-vs-CPU game running in the stadium behind it. Pick your team and
    /// the opponent from the league (arrows or swipe on a card), choose a difficulty and tap PLAY; the scene
    /// reloads into the real game with those choices (<see cref="GameSetup"/>).
    /// </summary>
    public sealed class FrontEnd : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);

        Canvas _canvas;
        Sprite _round, _slant, _fade, _circle;
        readonly TeamCard[] _cards = new TeamCard[2];
        readonly Image[] _diff = new Image[3];
        RectTransform _root, _play;
        Text _half;
        float _t;

        sealed class TeamCard
        {
            public RectTransform Root;
            public Image Bg, Logo, Stripe;
            public Text City, Name, Ovr, Role;
            public int Index;
        }

        void Start()
        {
            var go = new GameObject("FrontEndCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 90;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            _round = UiKit.RoundRect(64, 16); _slant = UiKit.Slant(512, 96, 0.35f); _fade = UiKit.Fade(64, false); _circle = UiKit.Circle(64);

            _root = go.GetComponent<RectTransform>();
            var dim = Img(_root, "Dim", _fade, new Color(0.01f, 0.02f, 0.04f, 0.9f)); UiKit.Fill(dim);
            var dim2 = Img(_root, "Dim2", null, new Color(0.01f, 0.02f, 0.04f, 0.45f)); UiKit.Fill(dim2);
            _root = UiKit.SetupCanvas(go);   // everything else stays inside the safe area

            // title
            var title = Txt(_root, new Vector2(0.5f, 1f), new Vector2(0, -105), new Vector2(1200, 150), 140, FontStyle.BoldAndItalic);
            title.text = "7 ON 7";
            title.GetComponent<Shadow>().effectDistance = new Vector2(6, -6);
            var bar = Img(_root, "TitleBar", _slant, Gold); UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(560, 14));
            var sub = Txt(_root, new Vector2(0.5f, 1f), new Vector2(0, -228), new Vector2(1000, 50), 36, FontStyle.BoldAndItalic);
            sub.text = "ARCADE  FOOTBALL"; sub.color = new Color(0.82f, 0.88f, 1f);

            _cards[0] = MakeCard(new Vector2(-430, -5), "YOU", GameSetup.Home);
            _cards[1] = MakeCard(new Vector2(430, -5), "CPU", GameSetup.Away);
            var vs = Txt(_root, new Vector2(0.5f, 0.5f), new Vector2(0, -5), new Vector2(200, 140), 96, FontStyle.BoldAndItalic);
            vs.text = "VS"; vs.color = Gold;

            // difficulty: the opponent's level, named so nobody takes it for a setting of their own
            var dl = Txt(_root, new Vector2(0.5f, 0f), new Vector2(-480, 215), new Vector2(190, 56), 28, FontStyle.BoldAndItalic); dl.text = "DIFFICULTY";
            string[] names = { "ROOKIE", "PRO", "ALL-PRO" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var b = Img(_root, "Diff" + i, _slant, new Color(0.12f, 0.15f, 0.22f, 0.95f));
                UiKit.Place(b, new Vector2(0.5f, 0f), new Vector2(-65 + (i - 1) * 210, 215), new Vector2(200, 66));   // one centered row with HALF
                var img = b.GetComponent<Image>(); img.raycastTarget = true;
                b.gameObject.AddComponent<Button>().onClick.AddListener(() => { GameSetup.Difficulty = (Difficulty)k; Refresh(); });
                var t = Txt(b, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(184, 56), 30, FontStyle.BoldAndItalic); t.text = names[i];
                _diff[i] = img;
            }
            // half length for quick games (O5)
            var half = Img(_root, "Half", _slant, new Color(0.12f, 0.15f, 0.22f, 0.95f));
            UiKit.Place(half, new Vector2(0.5f, 0f), new Vector2(425, 215), new Vector2(300, 66));
            half.GetComponent<Image>().raycastTarget = true;
            _half = Txt(half, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(280, 56), 26, FontStyle.BoldAndItalic);
            half.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                GameSetup.HalfSec = GameSetup.HalfSec <= 120 ? 180 : GameSetup.HalfSec <= 180 ? 300 : 120;
                PlayerPrefs.SetInt("fg.halfsec", GameSetup.HalfSec); Refresh();
            });
            GameSetup.HalfSec = PlayerPrefs.GetInt("fg.halfsec", GameSetup.HalfSec);
            // a quick game the app closed in the middle of (O2): top right, under the account pill
            var ri = ResumeStore.Has ? ResumeStore.Peek() : null;
            if (ri != null && !ri.Career)
            {
                var res = Img(_root, "Resume", _slant, Gold);
                UiKit.Place(res, new Vector2(1f, 1f), new Vector2(-250, Accounts.Open != null ? -165 : -70), new Vector2(400, 84));
                res.GetComponent<Image>().raycastTarget = true;
                res.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (ResumeStore.Arm()) UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
                });
                var rt = Txt(res, new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(370, 40), 30, FontStyle.BoldAndItalic); rt.text = "RESUME GAME"; rt.color = Ink;
                rt.GetComponent<Shadow>().enabled = false;
                var rl = Txt(res, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(370, 28), 18, FontStyle.Bold); rl.text = (ri.Line ?? "").ToUpperInvariant(); rl.color = Ink;
                rl.GetComponent<Shadow>().enabled = false;
            }
            // the bottom row: three buttons, or four with MY TEAM (Dec 26)
            bool team = TeamMode.Open != null;
            void InRow(RectTransform b, float slot) =>
                UiKit.Place(b, new Vector2(0.5f, 0f), new Vector2(slot * (team ? 440 : 470), 105), new Vector2(team ? 420 : 440, 110));
            // play
            _play = Img(_root, "Play", _slant, Gold);
            InRow(_play, team ? -1.5f : -1f);
            _play.GetComponent<Image>().raycastTarget = true;
            _play.gameObject.AddComponent<Button>().onClick.AddListener(Play);
            var pt = Txt(_play, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(400, 96), 72, FontStyle.BoldAndItalic); pt.text = "PLAY"; pt.color = Ink;
            pt.GetComponent<Shadow>().enabled = false;
            // your own team of 20 players
            if (team)
            {
                var mine = Img(_root, "MyTeam", _slant, new Color(0.05f, 0.42f, 0.5f, 0.97f));
                InRow(mine, -0.5f);
                mine.GetComponent<Image>().raycastTarget = true;
                mine.gameObject.AddComponent<Button>().onClick.AddListener(OpenTeam);
                Txt(mine, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(380, 96), 44, FontStyle.BoldAndItalic).text = "MY TEAM";
            }
            // career mode: create a player and climb from the local league to the pros
            var career = Img(_root, "Career", _slant, new Color(0.16f, 0.32f, 0.78f, 0.97f));
            InRow(career, team ? 0.5f : 0f);
            career.GetComponent<Image>().raycastTarget = true;
            career.gameObject.AddComponent<Button>().onClick.AddListener(OpenCareer);
            var ct = Txt(career, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(400, 96), team ? 44 : 64, FontStyle.BoldAndItalic);
            ct.text = !CareerSession.HasSave ? "NEW CAREER" : team ? "MY CAREER" : "CAREER";
            // head-to-head against a friend's phone on the same Wi-Fi
            var online = Img(_root, "Online", _slant, new Color(0.62f, 0.16f, 0.2f, 0.97f));
            InRow(online, team ? 1.5f : 1f);
            online.GetComponent<Image>().raycastTarget = true;
            online.gameObject.AddComponent<Button>().onClick.AddListener(OpenOnline);
            var ot = Txt(online, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(400, 96), team ? 44 : 64, FontStyle.BoldAndItalic);
            ot.text = "HEAD-TO-HEAD";
            // the player's account (Game Center, Apple, Google, Facebook, Unity): top right
            if (Accounts.Open != null)
            {
                var acct = Img(_root, "Account", _slant, new Color(0.12f, 0.15f, 0.22f, 0.95f));
                UiKit.Place(acct, new Vector2(1f, 1f), new Vector2(-250, -70), new Vector2(400, 76));
                acct.GetComponent<Image>().raycastTarget = true;
                acct.gameObject.AddComponent<Button>().onClick.AddListener(OpenAccount);
                _account = Txt(acct, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(370, 60), 26, FontStyle.BoldAndItalic);
                _account.text = "ACCOUNT";
            }
            // practice drills and the tutorial (Dec 21): top left, side by side (narrower so they clear the title on an iPad)
            var prac = Img(_root, "Practice", _slant, new Color(0.1f, 0.5f, 0.36f, 0.97f));   // green, so it stands out from the account pill
            UiKit.Place(prac, new Vector2(0f, 1f), new Vector2(190, -70), new Vector2(290, 76));
            prac.GetComponent<Image>().raycastTarget = true;
            prac.gameObject.AddComponent<Button>().onClick.AddListener(OpenPractice);
            Txt(prac, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(260, 60), 30, FontStyle.BoldAndItalic).text = "PRACTICE";
            var tut = Img(_root, "Tutorial", _slant, new Color(0.85f, 0.55f, 0.08f, 0.97f));   // amber: the first stop for a new player
            UiKit.Place(tut, new Vector2(0f, 1f), new Vector2(495, -70), new Vector2(290, 76));
            tut.GetComponent<Image>().raycastTarget = true;
            tut.gameObject.AddComponent<Button>().onClick.AddListener(OpenTutorial);
            Txt(tut, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(260, 60), 30, FontStyle.BoldAndItalic).text = "TUTORIAL";
            // every team's roster and ratings (Dec 18): top left, under PRACTICE
            var rost = Img(_root, "Rosters", _slant, new Color(0.12f, 0.15f, 0.22f, 0.95f));
            UiKit.Place(rost, new Vector2(0f, 1f), new Vector2(250, -160), new Vector2(400, 76));
            rost.GetComponent<Image>().raycastTarget = true;
            rost.gameObject.AddComponent<Button>().onClick.AddListener(OpenRosters);
            Txt(rost, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(370, 60), 30, FontStyle.BoldAndItalic).text = "ROSTERS";
            var stampAsset = Resources.Load<TextAsset>("build_stamp");
            var ver = Txt(_root, new Vector2(1f, 0f), new Vector2(-90, 32), new Vector2(260, 30), 18, FontStyle.Normal);
            ver.text = stampAsset != null ? stampAsset.text.Trim().ToUpperInvariant() : "DEV BUILD";
            ver.color = new Color(1, 1, 1, 0.45f);
            Refresh();
            if (CareerSession.OpenHub) { CareerSession.OpenHub = false; OpenCareer(); }
            else if (TeamMode.Reopen) { TeamMode.Reopen = false; if (TeamMode.Open != null) OpenTeam(); }
            else if (GameSetup.OpenTutorial) { GameSetup.OpenTutorial = false; OpenTutorial(); }
            else if (!Tutorial.Offered && !Tutorial.AnyDone) OfferTutorial();
        }

        void OpenTutorial()
        {
            _root.parent.gameObject.SetActive(false);
            var ts = gameObject.AddComponent<TutorialScreen>();
            ts.Home = _cards[0].Index; ts.Away = _cards[1].Index;
            ts.OnClose = () => { if (_root != null) _root.parent.gameObject.SetActive(true); };
        }

        /// <summary>First launch: a new player is offered the tutorial once (it stays on the title screen either way).</summary>
        void OfferTutorial()
        {
            Tutorial.Offered = true;
            var shade = Img(_root.parent, "TutorialOffer", null, new Color(0.01f, 0.02f, 0.04f, 0.82f)); UiKit.Bleed(shade);
            shade.GetComponent<Image>().raycastTarget = true;   // the title underneath waits for an answer
            var box = Img(shade, "Box", _round, new Color(0.06f, 0.075f, 0.12f, 0.98f));
            UiKit.Place(box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 470));
            var edge = Img(box, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(1000, 8));
            var head = Txt(box, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(900, 90), 72, FontStyle.BoldAndItalic); head.text = "NEW HERE?";
            var body = Txt(box, new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(880, 110), 32, FontStyle.Bold);
            body.text = "Learn to pass, run, tackle and kick in four quick lessons on the field.\nYou can find the tutorial on the title screen any time.";
            body.color = new Color(0.82f, 0.88f, 1f);
            void Close() => Destroy(shade.gameObject);
            var go = Img(box, "Start", _slant, Gold); UiKit.Place(go, new Vector2(0.5f, 0f), new Vector2(-220, 85), new Vector2(400, 100));
            go.GetComponent<Image>().raycastTarget = true;
            go.gameObject.AddComponent<Button>().onClick.AddListener(() => Tutorial.Begin(0, _cards[0].Index, _cards[1].Index));
            var gt = Txt(go, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(370, 86), 42, FontStyle.BoldAndItalic); gt.text = "START TUTORIAL"; gt.color = Ink;
            gt.GetComponent<Shadow>().enabled = false;
            var no = Img(box, "Later", _slant, new Color(0.12f, 0.15f, 0.22f, 0.95f)); UiKit.Place(no, new Vector2(0.5f, 0f), new Vector2(220, 85), new Vector2(400, 100));
            no.GetComponent<Image>().raycastTarget = true;
            no.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            Txt(no, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(370, 86), 42, FontStyle.BoldAndItalic).text = "NOT NOW";
        }

        void OpenCareer()
        {
            _root.parent.gameObject.SetActive(false);
            var cs = gameObject.AddComponent<CareerScreen>();
            cs.OnClose = () => { if (_root != null) _root.parent.gameObject.SetActive(true); };
        }

        void OpenTeam()
        {
            _root.parent.gameObject.SetActive(false);
            TeamMode.Open(gameObject, () => { if (_root != null) _root.parent.gameObject.SetActive(true); });
        }

        Text _account;

        void OpenAccount()
        {
            _root.parent.gameObject.SetActive(false);
            Accounts.Open(gameObject, () => { if (_root != null) _root.parent.gameObject.SetActive(true); });
        }

        void OpenPractice()
        {
            _root.parent.gameObject.SetActive(false);
            var ps = gameObject.AddComponent<PracticeScreen>();
            ps.Home = _cards[0].Index; ps.Away = _cards[1].Index;
            ps.OnClose = () => { if (_root != null) _root.parent.gameObject.SetActive(true); };
        }

        void OpenRosters()
        {
            _root.parent.gameObject.SetActive(false);
            var rs = gameObject.AddComponent<RosterScreen>();
            rs.Build = i => League.Build(i, 0); rs.Count = League.Teams.Length; rs.Index = _cards[0].Index;
            rs.OnClose = () => { if (_root != null) _root.parent.gameObject.SetActive(true); };
        }

        void OpenOnline()
        {
            _root.parent.gameObject.SetActive(false);
            var os = gameObject.AddComponent<OnlineScreen>();
            os.Home = _cards[0].Index; os.Away = _cards[1].Index;
            os.OnClose = () =>
            {
                if (_root == null) return;
                _root.parent.gameObject.SetActive(true);
                _cards[0].Index = os.Home;   // the team can be changed on the online screen too
                if (_cards[1].Index == os.Home) Cycle(_cards[1], 1); else Refresh();
            };
        }

        TeamCard MakeCard(Vector2 pos, string role, int index)
        {
            var c = new TeamCard { Index = index };
            c.Root = Img(_root, "Team" + role, _round, Ink);
            UiKit.Place(c.Root, new Vector2(0.5f, 0.5f), pos, new Vector2(620, 520));   // clears the subtitle on an iPhone's safe area
            var bg = Img(c.Root, "Bg", _round, Color.blue); UiKit.Fill(bg, 8, 8, 8, 8); c.Bg = bg.GetComponent<Image>();
            var sheen = Img(bg, "Sheen", UiKit.Fade(64, true), new Color(1, 1, 1, 0.14f)); UiKit.Fill(sheen, 0, 300, 0, 0);
            var shade = Img(bg, "Shade", UiKit.Fade(64, false), new Color(0, 0, 0, 0.55f)); UiKit.Fill(shade, 0, 0, 0, 260);
            var roleTag = Img(c.Root, "Role", _slant, Gold); UiKit.Place(roleTag, new Vector2(0.5f, 1f), new Vector2(0, 0), new Vector2(170, 48));
            c.Role = Txt(roleTag, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 40), 30, FontStyle.BoldAndItalic); c.Role.text = role; c.Role.color = Ink;
            c.Role.GetComponent<Shadow>().enabled = false;
            var logo = Img(c.Root, "Logo", null, Color.white); UiKit.Place(logo, new Vector2(0.5f, 1f), new Vector2(0, -178), new Vector2(256, 256));
            c.Logo = logo.GetComponent<Image>(); c.Logo.preserveAspect = true;
            c.City = Txt(c.Root, new Vector2(0.5f, 0f), new Vector2(0, 170), new Vector2(560, 44), 34, FontStyle.Bold); c.City.color = new Color(1, 1, 1, 0.85f);
            c.Name = Txt(c.Root, new Vector2(0.5f, 0f), new Vector2(0, 118), new Vector2(560, 74), 66, FontStyle.BoldAndItalic);
            var stripe = Img(c.Root, "Stripe", _slant, Color.white); UiKit.Place(stripe, new Vector2(0.5f, 0f), new Vector2(0, 74), new Vector2(330, 8)); c.Stripe = stripe.GetComponent<Image>();
            c.Ovr = Txt(c.Root, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(480, 44), 28, FontStyle.Bold);
            for (int d = -1; d <= 1; d += 2)
            {
                int dir = d;
                var arrow = Img(c.Root, d < 0 ? "Prev" : "Next", _circle, new Color(0, 0, 0, 0.5f));
                UiKit.Place(arrow, new Vector2(d < 0 ? 0f : 1f, 0.5f), new Vector2(d * -2, 40), new Vector2(96, 96));
                arrow.GetComponent<Image>().raycastTarget = true;
                arrow.gameObject.AddComponent<Button>().onClick.AddListener(() => Cycle(c, dir));
                var at = Txt(arrow, new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(80, 80), 64, FontStyle.Bold); at.text = d < 0 ? "<" : ">";
            }
            return c;
        }

        void Cycle(TeamCard c, int dir)
        {
            int n = League.Teams.Length;
            var other = c == _cards[0] ? _cards[1] : _cards[0];
            do c.Index = (c.Index + dir + n) % n; while (c.Index == other.Index);
            Refresh();
        }

        void Refresh()
        {
            foreach (var c in _cards)
            {
                var s = League.Teams[c.Index];
                Color p = LogoPainter.C(s.Primary);
                c.Bg.color = LogoPainter.Luma(p) < 0.12f ? Color.Lerp(p, Color.white, 0.1f) : p;
                c.Logo.sprite = LogoPainter.Sprite(s, 256);
                c.City.text = s.City.ToUpperInvariant();
                c.Name.text = s.Name.ToUpperInvariant();
                c.Stripe.color = LogoPainter.Contrast(p, LogoPainter.C(s.Secondary), LogoPainter.C(s.Accent));
                var g = League.Grades(c.Index);
                c.Ovr.text = $"OVR {g.Ovr}   ·   OFF {g.Off}   DEF {g.Def}";
            }
            for (int i = 0; i < 3; i++)
                _diff[i].color = (int)GameSetup.Difficulty == i ? new Color(0.25f, 0.5f, 1f, 0.98f) : new Color(0.12f, 0.15f, 0.22f, 0.95f);
            if (_half != null) _half.text = (GameSetup.HalfSec / 60) + " MIN HALVES";
        }

        void Update()
        {
            _t += Time.unscaledDeltaTime;
            if (_account != null && Accounts.Status != null) _account.text = Accounts.Status();
            if (_play != null) _play.localScale = Vector3.one * (1f + 0.035f * Mathf.Sin(_t * 4f));
            // gently bob the logos
            for (int i = 0; i < 2; i++)
                if (_cards[i] != null) _cards[i].Logo.rectTransform.anchoredPosition = new Vector2(0, -200 + 6f * Mathf.Sin(_t * 2f + i * 1.7f));
        }

        void Play()
        {
            GameSetup.Home = _cards[0].Index;
            GameSetup.Away = _cards[1].Index;
            GameSetup.Started = true;
            GameSetup.Career = false; GameSetup.TeamGame = null;
            GameSetup.Practice = -1; GameSetup.Tutorial = -1;
            ResumeStore.Clear();   // a new game replaces the one left unfinished
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
        }

        static RectTransform Img(Transform parent, string name, Sprite sprite, Color c)
        {
            var rt = UiKit.Img(parent, name, sprite, c);
            var img = rt.GetComponent<Image>();
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return rt;
        }

        static Text Txt(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, FontStyle style)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size);
            return UiKit.Label(holder, "", fontSize, Color.white, TextAnchor.MiddleCenter, style);
        }
    }
}
