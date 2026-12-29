using System;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Head-to-head setup, over the internet or on the same Wi-Fi: pick a team, then HOST gets an invite code (SEND
    /// INVITE texts it without leaving the game) and waits, or JOIN takes the code, typed or pasted straight from the
    /// friend's message. When the two phones have shaken hands (<see cref="LanMatch"/>), the game reloads into the
    /// online match. The host plays at home, the guest away with the team they picked.
    /// </summary>
    public sealed class OnlineScreen : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);
        static readonly Color Panel = new Color(0.06f, 0.075f, 0.12f, 0.97f);
        static readonly Color Btn = new Color(0.12f, 0.15f, 0.22f, 0.95f);
        static readonly Color Soft = new Color(0.78f, 0.84f, 0.95f);

        public Action OnClose;
        public int Home, Away;
        /// <summary>The last reason hosting or joining failed (shown on the page; tests read it).</summary>
        public string LastError;

        Canvas _canvas;
        RectTransform _root, _page;
        Sprite _round, _slant, _fade;
        LanMatch _lan;
        Text _status;
        InputField _field;
        bool _starting;
        Text _code;
        string _shownCode;
        bool _internet, _hosting;
        string _typed = "", _notice;
        bool _meeting, _quick;
        Rivals.Rival _rival;
        float _lookingSince, _startAt;
        const float VersusSeconds = 2.4f, Quiet = 25f;
        // a failed handshake's connection, kept a moment so this phone's last words reach the other one
        LanMatch _closing;
        float _closeAt;

        void Start()
        {
            var go = new GameObject("OnlineCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 95;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            _round = UiKit.RoundRect(64, 16); _slant = UiKit.Slant(512, 96, 0.35f); _fade = UiKit.Fade(64, false);
            _root = go.GetComponent<RectTransform>();
            UiKit.Fill(Img(_root, "Dim", _fade, new Color(0.01f, 0.02f, 0.04f, 0.95f)));
            UiKit.Fill(Img(_root, "Dim2", null, new Color(0.01f, 0.02f, 0.04f, 0.9f)));
            _root = UiKit.SetupCanvas(go);   // everything else stays inside the safe area
            LanMatch.BuildId = OnlineSession.BuildId();
            ShowChoice();
        }

        RectTransform NewPage()
        {
            if (_page != null) Destroy(_page.gameObject);
            _page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
            _page.SetParent(_root, false);
            UiKit.Fill(_page);
            _status = null; _field = null; _code = null;
            return _page;
        }

        void ShowChoice(string error = null)
        {
            if (error != null) { LastError = error; Debug.LogWarning("Head-to-head: " + error); }
            var p = NewPage();
            Title(p, "HEAD-TO-HEAD", OnlineSession.Internet ? "PLAY A FRIEND ANYWHERE  ·  OR ON THE SAME WI-FI" : "TWO PHONES ON THE SAME WI-FI");
            TeamPicker(p);

            bool three = OnlineSession.InternetMeet != null;   // three boxes with quick match, two without internet play
            float bw = three ? 590 : 720, side = three ? 620 : 420;
            if (three)
            {
                var quick = Img(p, "QuickBox", _round, Panel); UiKit.Place(quick, new Vector2(0.5f, 0.5f), new Vector2(-side, -70), new Vector2(bw, 440));
                Label(quick, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(bw - 50, 50), 44, "QUICK MATCH", Gold, FontStyle.BoldAndItalic);
                Label(quick, new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(bw - 50, 80), 28, "PLAY THE NEXT PERSON LOOKING\nNO CODE NEEDED", Color.white);
                Button(quick, new Vector2(0.5f, 0f), new Vector2(0, 155), new Vector2(480, 110), "PLAY NOW", 60, new Color(0.13f, 0.6f, 0.36f, 0.98f), QuickMatch);
                var q = Rivals.All.Quick;
                Label(quick, new Vector2(0.5f, 0f), new Vector2(0, 52), new Vector2(bw - 50, 40), 26,
                    q.Games == 0 ? "YOUR FIRST WIN IS WAITING" : $"YOUR RECORD  {q.W} - {q.L}" + (q.T > 0 ? $" - {q.T}" : "") + (q.Streak > 1 ? $"  ·  {q.Streak} IN A ROW" : ""), Soft);
            }
            var host = Img(p, "HostBox", _round, Panel); UiKit.Place(host, new Vector2(0.5f, 0.5f), new Vector2(three ? 0 : -side, -70), new Vector2(bw, 440));
            Label(host, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(bw - 50, 50), 44, "INVITE A FRIEND", Gold, FontStyle.BoldAndItalic);
            Label(host, new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(bw - 50, 80), 28, "GET A CODE AND SEND IT TO THEM\nTHEY PICK THEIR OWN TEAM", Color.white);
            if (OnlineSession.Internet)
            {
                Button(host, new Vector2(0.5f, 0f), new Vector2(0, 155), new Vector2(480, 110), "HOST", 60, Gold, Host, Ink);
                Button(host, new Vector2(0.5f, 0f), new Vector2(0, 52), new Vector2(480, 68), "HOST ON THIS WI-FI", 28, Btn, HostLan);
            }
            else Button(host, new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(480, 110), "HOST", 60, Gold, HostLan, Ink);

            var join = Img(p, "JoinBox", _round, Panel); UiKit.Place(join, new Vector2(0.5f, 0.5f), new Vector2(side, -70), new Vector2(bw, 440));
            Label(join, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(bw - 50, 50), 44, "JOIN A FRIEND", Gold, FontStyle.BoldAndItalic);
            var box = Img(join, "Code", _round, new Color(1, 1, 1, 0.1f)); UiKit.Place(box, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(520, 100));
            box.GetComponent<Image>().raycastTarget = true;
            var text = UiKit.Label(box, "", 60, Color.white); text.resizeTextForBestFit = false;
            var hint = UiKit.Label(box, "TYPE CODE", 60, new Color(1, 1, 1, 0.25f)); hint.resizeTextForBestFit = false;
            _field = box.gameObject.AddComponent<InputField>();
            _field.textComponent = text; _field.placeholder = hint; _field.targetGraphic = box.GetComponent<Image>();
            _field.characterLimit = 9; _field.lineType = InputField.LineType.SingleLine;
            _field.keyboardType = TouchScreenKeyboardType.ASCIICapable; _field.characterValidation = InputField.CharacterValidation.None;
            _field.onValidateInput += (t, i, c) => char.ToUpperInvariant(c);
            _field.text = _typed;   // a wrong letter is fixed, not typed all over again
            _field.onValueChanged.AddListener(v => _typed = v);
            Button(join, new Vector2(0.5f, 0f), new Vector2(0, 155), new Vector2(480, 110), "JOIN", 60, new Color(0.25f, 0.5f, 1f, 0.98f), Join);
            Button(join, new Vector2(0.5f, 0f), new Vector2(0, 52), new Vector2(480, 68), "PASTE CODE AND JOIN", 28, Btn, PasteAndJoin);

            if (error != null) Label(p, new Vector2(0.5f, 0f), new Vector2(0, 205), new Vector2(1500, 44), 30, error, new Color(1f, 0.45f, 0.4f));
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, Close);
            int n = Rivals.All.List.Count;
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 72), new Vector2(480, 84), n > 0 ? $"RIVALS  ({n})" : "RIVALS", 38, new Color(0.62f, 0.16f, 0.2f, 0.97f), () => ShowRivals(0));
            Button(p, new Vector2(0.5f, 0f), new Vector2(-405, 72), new Vector2(270, 60), "DEVICE CHECK", 24, Btn, OpenDeviceCheck);
            NameBox(p);
        }

        /// <summary>Whether this phone works out the same plays as every other one (Dec 29).</summary>
        void OpenDeviceCheck()
        {
            _root.parent.gameObject.SetActive(false);
            var dc = gameObject.AddComponent<DeviceCheckScreen>();
            dc.OnClose = () => { if (_root != null) _root.parent.gameObject.SetActive(true); };
        }

        /// <summary>The name friends see: tap it and type.</summary>
        void NameBox(RectTransform p)
        {
            var box = Img(p, "Name", _round, new Color(0.12f, 0.15f, 0.22f, 0.95f)); UiKit.Place(box, new Vector2(1f, 0f), new Vector2(-260, 72), new Vector2(400, 84));
            box.GetComponent<Image>().raycastTarget = true;
            var text = UiKit.Label(box, "", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic); text.resizeTextForBestFit = false;
            var hint = UiKit.Label(box, "TAP TO ADD YOUR NAME", 26, Gold, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic); hint.resizeTextForBestFit = false;
            var field = box.gameObject.AddComponent<InputField>();
            field.textComponent = text; field.placeholder = hint; field.targetGraphic = box.GetComponent<Image>();
            field.characterLimit = Rivals.NameMax; field.lineType = InputField.LineType.SingleLine;
            field.onValidateInput += (t, i, c) => char.IsLetterOrDigit(c) || c == ' ' ? char.ToUpperInvariant(c) : '\0';
            field.text = Rivals.MyName;
            field.onEndEdit.AddListener(v => { Rivals.MyName = v; field.text = Rivals.MyName; });
        }

        const int RivalRows = 5;

        /// <summary>Every friend played so far, the last one first: the record, and PLAY to meet again without a code.</summary>
        void ShowRivals(int page)
        {
            var p = NewPage();
            var list = Rivals.All.List;
            int pages = Mathf.Max(1, (list.Count + RivalRows - 1) / RivalRows);
            page = Mathf.Clamp(page, 0, pages - 1);
            Title(p, "RIVALS", OnlineSession.InternetMeet != null ? "TAP PLAY ON BOTH PHONES AND YOU MEET  ·  NO CODE NEEDED" : "YOUR RECORD AGAINST EVERY FRIEND YOU'VE PLAYED");
            if (list.Count == 0)
                Label(p, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1400, 120), 34, "NO RIVALS YET\nPLAY A FRIEND WITH A CODE AND THEY SHOW UP HERE", Color.white);
            for (int i = 0; i < RivalRows && page * RivalRows + i < list.Count; i++)
            {
                var r = list[page * RivalRows + i];
                var row = Img(p, "Rival", _round, Panel); UiKit.Place(row, new Vector2(0.5f, 0.5f), new Vector2(0, 225 - i * 118), new Vector2(1500, 106));
                Label(row, new Vector2(0f, 0.5f), new Vector2(230, 0), new Vector2(400, 60), 44, r.Name, Color.white, FontStyle.BoldAndItalic);
                Label(row, new Vector2(0f, 0.5f), new Vector2(790, 20), new Vector2(660, 46), 36, Rivals.Standing(r), r.W > r.L ? Gold : Color.white, FontStyle.BoldAndItalic);
                string last = $"LAST GAME  {r.LastMine} - {r.LastTheirs}", streak = Rivals.StreakLine(r);
                Label(row, new Vector2(0f, 0.5f), new Vector2(790, -26), new Vector2(660, 32), 23, streak != null ? last + "  ·  " + streak : last, Soft);
                if (OnlineSession.InternetMeet != null) Button(row, new Vector2(1f, 0.5f), new Vector2(-165, 0), new Vector2(280, 82), "PLAY", 44, Gold, () => PlayRival(r), Ink);
            }
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, () => ShowChoice());
            if (pages > 1) Button(p, new Vector2(1f, 0f), new Vector2(-230, 72), new Vector2(300, 84), $"MORE  {page + 1}/{pages}", 34, Btn, () => ShowRivals((page + 1) % pages));
        }

        void QuickMatch()
        {
            var s = NewSetup(); s.Difficulty = Sim.Players.Difficulty.Pro;   // the same game for every stranger, whatever the title screen says
            _quick = true; _rival = null;
            Begin(OnlineSession.InternetMeet(OnlineSession.QuickKey, s), true, true, true);
        }

        void PlayRival(Rivals.Rival r)
        {
            if (!ulong.TryParse(r.Id, out var id)) return;
            _quick = false; _rival = r;
            Begin(OnlineSession.InternetMeet(Rivals.MeetKey(Rivals.MyId, id), NewSetup()), true, true, true);
        }

        /// <summary>Looking for a stranger, or for one rival who has to tap PLAY too.</summary>
        void ShowLooking()
        {
            var p = NewPage();
            _shownCode = null;
            var h = League.Teams[Home];
            Title(p, _quick ? "QUICK MATCH" : "CALLING OUT " + _rival.Name, _quick ? "LOOKING FOR SOMEONE TO PLAY" : "THEY TAP HEAD-TO-HEAD, RIVALS, THEN PLAY ON YOUR NAME");
            var box = Img(p, "LookBox", _round, Panel); UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1000, 300));
            var logo = Img(box, "Logo", Art.LogoPainter.Sprite(h, 256), Color.white); UiKit.Place(logo, new Vector2(0f, 0.5f), new Vector2(170, 0), new Vector2(230, 230));
            logo.GetComponent<Image>().preserveAspect = true;
            Label(box, new Vector2(0f, 0.5f), new Vector2(630, 40), new Vector2(660, 70), 54, $"{h.City} {h.Name}".ToUpperInvariant(), Color.white, FontStyle.BoldAndItalic);
            var line = Label(box, new Vector2(0f, 0.5f), new Vector2(630, -40), new Vector2(660, 44), 32, "", Gold, FontStyle.BoldAndItalic);
            var q = Rivals.All.Quick;
            line.text = _quick ? q.Games == 0 ? "YOUR FIRST QUICK MATCH" : $"YOUR RECORD  {q.W} - {q.L}" : Rivals.Standing(_rival);
            if (!_quick) Button(p, new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(620, 100), "TEXT THEM TO JOIN", 44, Gold, SendInvite, Ink);
            _status = Label(p, new Vector2(0.5f, 0.5f), new Vector2(0, _quick ? -130 : -225), new Vector2(1500, 50), 34, "", Color.white, FontStyle.Bold);
            _lookingSince = Time.unscaledTime;
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(340, 84), "CANCEL", 40, Btn, Cancel);
        }

        /// <summary>The moment before kickoff: who's playing whom, and what's at stake.</summary>
        void ShowVersus()
        {
            var p = NewPage();
            var s = _lan.Peer.Session.Log.Setup;
            int me = _lan.Peer.Side;
            string them = _quick ? null : Rivals.CleanName(_lan.TheirName);
            string mine = _quick || Rivals.MyName.Length == 0 ? "YOU" : Rivals.MyName;
            // the home side keeps its team when both picked the same one: say so instead of handing over another without a word
            bool swapped = me == 1 && _lan.MyTeam >= 0 && _lan.MyTeam != s.Away;
            Title(p, _quick ? "QUICK MATCH" : "HEAD-TO-HEAD", (swapped ? $"YOU BOTH PICKED {League.Teams[s.Home].Name}  ·  THE HOME SIDE KEEPS THEM" : $"AT {League.Teams[s.Home].City}").ToUpperInvariant());
            for (int i = 0; i < 2; i++)
            {
                var t = League.Teams[i == 0 ? s.Home : s.Away];
                Color c = Art.LogoPainter.C(t.Primary);
                var card = Img(p, "Side", _round, new Color(c.r, c.g, c.b, 0.97f)); UiKit.Place(card, new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? -470 : 470, 0), new Vector2(720, 460));
                var shade = Img(card, "Shade", _round, new Color(0, 0, 0, 0.3f)); UiKit.Fill(shade);
                var logo = Img(card, "Logo", Art.LogoPainter.Sprite(t, 256), Color.white); UiKit.Place(logo, new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(260, 260));
                logo.GetComponent<Image>().preserveAspect = true;
                Label(card, new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(660, 60), 48, i == me ? mine : string.IsNullOrEmpty(them) ? "OPPONENT" : them, i == me ? Gold : Color.white, FontStyle.BoldAndItalic);
                Label(card, new Vector2(0.5f, 0f), new Vector2(0, 52), new Vector2(660, 40), 30, $"{t.City} {t.Name}".ToUpperInvariant(), Color.white);
            }
            Label(p, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 140), 96, "VS", Gold, FontStyle.BoldAndItalic);
            var r = _quick ? null : Rivals.Find(_lan.TheirId);
            var q = Rivals.All.Quick;
            string stake = _quick ? q.Games == 0 ? "YOUR FIRST QUICK MATCH" : $"YOUR RECORD  {q.W} - {q.L}" : r == null ? "FIRST MEETING" : Rivals.Standing(r) + (Rivals.StreakLine(r) != null ? "  ·  " + Rivals.StreakLine(r) : "");
            Label(p, new Vector2(0.5f, 0.5f), new Vector2(0, -310), new Vector2(1500, 60), 44, stake, Color.white, FontStyle.BoldAndItalic);
        }

        /// <summary>Your team, changed right here with the arrows.</summary>
        void TeamPicker(RectTransform p)
        {
            var h = League.Teams[Home];
            var strip = Img(p, "Team", _round, Panel); UiKit.Place(strip, new Vector2(0.5f, 0.5f), new Vector2(0, 232), new Vector2(1100, 108));
            var logo = Img(strip, "Logo", Art.LogoPainter.Sprite(h, 128), Color.white); UiKit.Place(logo, new Vector2(0f, 0.5f), new Vector2(190, 0), new Vector2(92, 92));
            logo.GetComponent<Image>().preserveAspect = true;
            Label(strip, new Vector2(0.5f, 0.5f), new Vector2(45, 18), new Vector2(690, 54), 42, $"{h.City} {h.Name}".ToUpperInvariant(), Color.white, FontStyle.BoldAndItalic);
            Label(strip, new Vector2(0.5f, 0.5f), new Vector2(45, -28), new Vector2(690, 32), 24, $"YOUR TEAM  ·  OVR {League.Grades(Home).Ovr}", Soft);
            Button(strip, new Vector2(0f, 0.5f), new Vector2(66, 0), new Vector2(116, 92), "<", 56, Btn, () => ChangeTeam(-1));
            Button(strip, new Vector2(1f, 0.5f), new Vector2(-66, 0), new Vector2(116, 92), ">", 56, Btn, () => ChangeTeam(1));
        }

        void ChangeTeam(int dir)
        {
            int n = League.Teams.Length;
            Home = (Home + dir + n) % n;
            GameSetup.Home = Home;
            ShowChoice();
        }

        void ShowWaiting(bool hosting)
        {
            var p = NewPage();
            _shownCode = null;
            string where = _internet ? "ANYWHERE" : "SAME WI-FI";
            Title(p, hosting ? "YOUR INVITE CODE" : "JOINING",
                hosting ? "YOUR FRIEND TYPES OR PASTES THIS ON THEIR PHONE  ·  " + where : _internet ? "LOOKING FOR YOUR FRIEND'S GAME" : "LOOKING FOR THE GAME ON THIS WI-FI");
            if (hosting)
            {
                var box = Img(p, "CodeBox", _round, Panel); UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(900, 230));
                var edge = Img(box, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(900, 6));
                _code = Label(box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 190), 150, "", Gold, FontStyle.BoldAndItalic);
                ShowCode();
                Button(p, new Vector2(0.5f, 0.5f), new Vector2(-170, -40), new Vector2(540, 104), "SEND INVITE", 50, Gold, SendInvite, Ink);
                Button(p, new Vector2(0.5f, 0.5f), new Vector2(285, -40), new Vector2(330, 104), "COPY CODE", 34, Btn, CopyCode);
                Label(p, new Vector2(0.5f, 0.5f), new Vector2(0, -235), new Vector2(1500, 40), 26, _notice ?? "KEEP THE GAME OPEN WHILE YOU WAIT  ·  IT STARTS BY ITSELF WHEN THEY JOIN", _notice != null ? Gold : Soft);
            }
            _status = Label(p, new Vector2(0.5f, 0.5f), new Vector2(0, hosting ? -165 : -20), new Vector2(1400, 50), 34, "", Color.white, FontStyle.Bold);
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(340, 84), "CANCEL", 40, Btn, Cancel);
        }

        float _toldUntil;
        int _retries;

        /// <summary>A short note in the status line (it goes back to the connection's own status by itself).</summary>
        void Tell(string line) { if (_status == null) return; _status.text = line; _toldUntil = Time.unscaledTime + 2.5f; }

        void SendInvite()
        {
            if (string.IsNullOrEmpty(_lan?.Code)) { Tell("ONE MOMENT  ·  YOUR CODE IS ON ITS WAY"); return; }
            if (!Share.Text(OnlineSession.InviteText(_lan.Code, _internet, _meeting))) Tell("INVITE COPIED  ·  PASTE IT IN A MESSAGE");
        }

        void CopyCode()
        {
            if (string.IsNullOrEmpty(_lan?.Code)) { Tell("ONE MOMENT  ·  YOUR CODE IS ON ITS WAY"); return; }
            Share.Copy(_lan.Code);
            Tell("CODE COPIED");
        }

        void PasteAndJoin()
        {
            var code = InviteCode.Find(Share.Pasted);
            if (code == null) { ShowChoice("NO CODE TO PASTE  ·  COPY YOUR FRIEND'S MESSAGE FIRST"); return; }
            _typed = code;
            if (_field != null) _field.text = code;
            Join();
        }

        MatchSetup NewSetup()
        {
            uint seed = (uint)Environment.TickCount | 1u;
            int away = Away != Home ? Away : (Home + 1) % League.Teams.Length;   // only until the guest's own pick arrives
            return new MatchSetup { Seed = seed, Home = Home, Away = away, HomeSeed = seed ^ 0x51u, AwaySeed = seed ^ 0xA7u, Difficulty = GameSetup.Difficulty };
        }

        /// <summary>Host over the internet (Relay) when it's in the build, else on this Wi-Fi.</summary>
        void Host() { _quick = false; if (OnlineSession.Internet) Begin(OnlineSession.InternetHost(NewSetup()), true, true); else HostLan(); }

        void HostLan() { _quick = false; Begin(LanMatch.Host(NewSetup()), true, false); }

        void Join()
        {
            _quick = false;
            string code = _field != null ? _field.text : "";
            bool internet = OnlineSession.Internet && OnlineSession.IsInternetCode(code);
            Begin(internet ? OnlineSession.InternetJoin(OnlineSession.Clean(code)) : LanMatch.Join(code), false, internet);
        }

        void Begin(LanMatch lan, bool hosting, bool internet, bool meeting = false)
        {
            DropClosing();   // its port or relay spot is needed again
            _lan = lan; _internet = internet; _hosting = hosting; _meeting = meeting;
            _lan.MyTeam = Home;   // a guest plays the team they picked (unless it's the host's)
            if (!_quick) { _lan.MyId = Rivals.MyId; _lan.MyName = Rivals.MyName; }   // strangers get no name and no id
            if (_lan.Now == LanMatch.State.Failed) { var e = _lan.Status; _lan.Dispose(); _lan = null; ShowChoice(e); return; }
            OnlineSession.KeepAwake(true);
            if (meeting) ShowLooking(); else ShowWaiting(hosting);
        }

        void DropClosing() { _closing?.Dispose(); _closing = null; }

        /// <summary>
        /// The code went dead while the game was in the background: get another by itself. An internet game's new code
        /// is a different one, so say so; a Wi-Fi code is the phone's address and stays the same.
        /// </summary>
        void HostAgain()
        {
            _lan?.Dispose(); _lan = null;
            _notice = _internet ? "YOUR OLD CODE RAN OUT WHILE YOU WERE AWAY  ·  SEND THIS NEW ONE" : null;
            if (_internet) Host(); else HostLan();
            _notice = null;
        }

        System.DateTime _pausedAt;

        void OnApplicationPause(bool paused)
        {
            if (paused) { _pausedAt = System.DateTime.UtcNow; return; }
            // iOS may take a listening socket back from an app in the background
            if (_lan != null && _hosting && !_internet && !_starting && _lan.Now == LanMatch.State.Hosting && (System.DateTime.UtcNow - _pausedAt).TotalSeconds > 3) HostAgain();
        }

        /// <summary>An internet code arrives a moment after HOST (the relay hands it out): dots until then.</summary>
        void ShowCode()
        {
            if (_code == null || _lan == null || _lan.Code == _shownCode && _code.text.Length > 0) return;
            _shownCode = _lan.Code;
            _code.text = _shownCode ?? "· · ·";
        }

        void Cancel() { _lan?.Dispose(); _lan = null; _retries = 0; OnlineSession.KeepAwake(false); ShowChoice(); }

        void Update()
        {
            if (_closing != null && Time.unscaledTime > _closeAt) DropClosing();
            if (_startAt > 0 && Time.unscaledTime >= _startAt) { _startAt = 0; StartGame(); return; }
            if (_lan == null || _starting) return;
            _lan.Poll();
            if (_lan == null) return;
            if (_status != null && Time.unscaledTime > _toldUntil) _status.text = _quick && _lan.Now == LanMatch.State.Hosting && Time.unscaledTime - _lookingSince > Quiet
                ? "NO ONE ELSE IS LOOKING RIGHT NOW  ·  KEEP WAITING, OR CANCEL AND INVITE A FRIEND" : _lan.Status;
            ShowCode();
            if (_lan.Now == LanMatch.State.Failed)
            {
                if (_hosting && !_meeting && _lan.Status == OnlineSession.InviteExpired) { HostAgain(); return; }
                var e = _lan.Status;
                DropClosing(); _closing = _lan; _closeAt = Time.unscaledTime + 1.5f; _lan = null;
                // a stranger who backed out while the phones were connecting: look for the next one
                if (_quick && _meeting && e.StartsWith("CONNECTION LOST") && ++_retries <= 3) { QuickMatch(); return; }
                _retries = 0;
                OnlineSession.KeepAwake(false);
                ShowChoice(e);
                return;
            }
            if (_lan.Now == LanMatch.State.Ready)
            {
                _starting = true;
                Haptics.Medium();
                ShowVersus();
                _startAt = Time.unscaledTime + VersusSeconds;
            }
        }

        void StartGame()
        {
            OnlineSession.Start(_lan, _quick);
            GameSetup.Online = true; GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false;
            LoadingScreen.Load(gameObject.scene.name);
        }

        void Close()
        {
            _lan?.Dispose(); _lan = null; DropClosing(); _startAt = 0;
            OnlineSession.KeepAwake(false);
            OnClose?.Invoke();
            Destroy(_canvas.gameObject);
            Destroy(this);
        }

        // ------------------------------------------------------------------ widgets

        void Title(RectTransform p, string title, string sub)
        {
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(1400, 120), 96, title, Color.white, FontStyle.BoldAndItalic);
            var bar = Img(p, "Bar", _slant, Gold); UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(520, 8));
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(1400, 40), 28, sub, Soft, FontStyle.BoldAndItalic);
        }

        RectTransform Button(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, int fontSize, Color bg, Action click, Color? fg = null)
        {
            var b = Img(parent, "Btn", _slant, bg);
            UiKit.Place(b, anchor, pos, size);
            var img = b.GetComponent<Image>(); img.raycastTarget = true;
            b.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => click());
            Label(b, new Vector2(0.5f, 0.5f), new Vector2(0, 2), size - new Vector2(30, 10), fontSize, text, fg ?? Color.white, FontStyle.BoldAndItalic);
            return b;
        }

        static RectTransform Img(Transform parent, string name, Sprite sprite, Color c)
        {
            var rt = UiKit.Img(parent, name, sprite, c);
            var img = rt.GetComponent<Image>();
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return rt;
        }

        static Text Label(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, string text, Color color, FontStyle style = FontStyle.Bold)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size);
            return UiKit.Label(holder, text, fontSize, color, TextAnchor.MiddleCenter, style);
        }
    }
}
