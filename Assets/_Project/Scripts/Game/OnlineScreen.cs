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
            UiKit.Fill(Img(_root, "Dim2", null, new Color(0.01f, 0.02f, 0.04f, 0.6f)));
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

            var host = Img(p, "HostBox", _round, Panel); UiKit.Place(host, new Vector2(0.5f, 0.5f), new Vector2(-420, -70), new Vector2(720, 440));
            Label(host, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(660, 50), 44, "HOST A GAME", Gold, FontStyle.BoldAndItalic);
            Label(host, new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(640, 80), 28, "GET A CODE AND SEND IT TO A FRIEND\nTHEY PICK THEIR OWN TEAM", Color.white);
            if (OnlineSession.Internet)
            {
                Button(host, new Vector2(0.5f, 0f), new Vector2(0, 155), new Vector2(480, 110), "HOST", 60, Gold, Host, Ink);
                Button(host, new Vector2(0.5f, 0f), new Vector2(0, 52), new Vector2(480, 68), "HOST ON THIS WI-FI", 28, Btn, HostLan);
            }
            else Button(host, new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(480, 110), "HOST", 60, Gold, HostLan, Ink);

            var join = Img(p, "JoinBox", _round, Panel); UiKit.Place(join, new Vector2(0.5f, 0.5f), new Vector2(420, -70), new Vector2(720, 440));
            Label(join, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(660, 50), 44, "JOIN A GAME", Gold, FontStyle.BoldAndItalic);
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

        /// <summary>A short note in the status line (it goes back to the connection's own status by itself).</summary>
        void Tell(string line) { if (_status == null) return; _status.text = line; _toldUntil = Time.unscaledTime + 2.5f; }

        void SendInvite()
        {
            if (string.IsNullOrEmpty(_lan?.Code)) { Tell("ONE MOMENT  ·  YOUR CODE IS ON ITS WAY"); return; }
            if (!Share.Text(OnlineSession.InviteText(_lan.Code, _internet))) Tell("INVITE COPIED  ·  PASTE IT IN A MESSAGE");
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
        void Host() { if (OnlineSession.Internet) Begin(OnlineSession.InternetHost(NewSetup()), true, true); else HostLan(); }

        void HostLan() => Begin(LanMatch.Host(NewSetup()), true, false);

        void Join()
        {
            string code = _field != null ? _field.text : "";
            bool internet = OnlineSession.Internet && OnlineSession.IsInternetCode(code);
            Begin(internet ? OnlineSession.InternetJoin(OnlineSession.Clean(code)) : LanMatch.Join(code), false, internet);
        }

        void Begin(LanMatch lan, bool hosting, bool internet)
        {
            DropClosing();   // its port or relay spot is needed again
            _lan = lan; _internet = internet; _hosting = hosting;
            _lan.MyTeam = Home;   // a guest plays the team they picked (unless it's the host's)
            if (_lan.Now == LanMatch.State.Failed) { var e = _lan.Status; _lan.Dispose(); _lan = null; ShowChoice(e); return; }
            OnlineSession.KeepAwake(true);
            ShowWaiting(hosting);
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

        void Cancel() { _lan?.Dispose(); _lan = null; OnlineSession.KeepAwake(false); ShowChoice(); }

        void Update()
        {
            if (_closing != null && Time.unscaledTime > _closeAt) DropClosing();
            if (_lan == null || _starting) return;
            _lan.Poll();
            if (_lan == null) return;
            if (_status != null && Time.unscaledTime > _toldUntil) _status.text = _lan.Status;
            ShowCode();
            if (_lan.Now == LanMatch.State.Failed)
            {
                if (_hosting && _lan.Status == OnlineSession.InviteExpired) { HostAgain(); return; }
                var e = _lan.Status;
                DropClosing(); _closing = _lan; _closeAt = Time.unscaledTime + 1.5f; _lan = null;
                OnlineSession.KeepAwake(false);
                ShowChoice(e);
                return;
            }
            if (_lan.Now == LanMatch.State.Ready)
            {
                _starting = true;
                OnlineSession.Start(_lan);
                GameSetup.Online = true; GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
            }
        }

        void Close()
        {
            _lan?.Dispose(); _lan = null; DropClosing();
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
