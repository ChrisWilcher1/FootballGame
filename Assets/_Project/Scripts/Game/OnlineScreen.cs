using System;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Head-to-head setup on the same Wi-Fi: HOST shows an invite code and waits; JOIN takes the code. When the two
    /// phones have shaken hands (<see cref="LanMatch"/>), the game reloads into the online match. The host plays the
    /// home team picked on the title screen and the guest the away team.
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
        bool _internet;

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
            ShowChoice();
        }

        RectTransform NewPage()
        {
            if (_page != null) Destroy(_page.gameObject);
            _page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
            _page.SetParent(_root, false);
            UiKit.Fill(_page);
            _status = null; _field = null;
            return _page;
        }

        void ShowChoice(string error = null)
        {
            if (error != null) { LastError = error; Debug.LogWarning("Head-to-head: " + error); }
            var p = NewPage();
            Title(p, "HEAD-TO-HEAD", OnlineSession.Internet ? "PLAY A FRIEND ANYWHERE  ·  OR ON THE SAME WI-FI" : "TWO PHONES ON THE SAME WI-FI");
            var h = League.Teams[Home];

            var host = Img(p, "HostBox", _round, Panel); UiKit.Place(host, new Vector2(0.5f, 0.5f), new Vector2(-420, -20), new Vector2(720, 520));
            Label(host, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(660, 50), 44, "HOST A GAME", Gold, FontStyle.BoldAndItalic);
            Label(host, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(640, 80), 28, $"YOU PLAY THE {h.City} {h.Name}\nYOUR FRIEND PICKS THEIR OWN TEAM".ToUpperInvariant(), Color.white);
            Label(host, new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(640, 40), 22, "PICK YOUR TEAM ON THE TITLE SCREEN FIRST", Soft);
            if (OnlineSession.Internet)
            {
                Button(host, new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(480, 110), "HOST", 60, Gold, Host, Ink);
                Button(host, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(440, 64), "HOST ON THIS WI-FI", 26, Btn, HostLan);
            }
            else Button(host, new Vector2(0.5f, 0f), new Vector2(0, 90), new Vector2(480, 110), "HOST", 60, Gold, HostLan, Ink);

            var join = Img(p, "JoinBox", _round, Panel); UiKit.Place(join, new Vector2(0.5f, 0.5f), new Vector2(420, -20), new Vector2(720, 520));
            Label(join, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(660, 50), 44, "JOIN A GAME", Gold, FontStyle.BoldAndItalic);
            Label(join, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(640, 40), 26, "TYPE THE CODE ON YOUR FRIEND'S SCREEN", Color.white);
            Label(join, new Vector2(0.5f, 0f), new Vector2(0, 175), new Vector2(640, 34), 22, $"YOU PLAY THE {h.City} {h.Name}".ToUpperInvariant(), Soft);
            var box = Img(join, "Code", _round, new Color(1, 1, 1, 0.1f)); UiKit.Place(box, new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(520, 100));
            box.GetComponent<Image>().raycastTarget = true;
            var text = UiKit.Label(box, "", 60, Color.white); text.resizeTextForBestFit = false;
            var hint = UiKit.Label(box, OnlineSession.Internet ? "CODE" : "ABCD-EFG", 60, new Color(1, 1, 1, 0.25f)); hint.resizeTextForBestFit = false;
            _field = box.gameObject.AddComponent<InputField>();
            _field.textComponent = text; _field.placeholder = hint; _field.targetGraphic = box.GetComponent<Image>();
            _field.characterLimit = 9; _field.lineType = InputField.LineType.SingleLine;
            _field.keyboardType = TouchScreenKeyboardType.ASCIICapable; _field.characterValidation = InputField.CharacterValidation.None;
            _field.onValidateInput += (s, i, c) => char.ToUpperInvariant(c);
            Button(join, new Vector2(0.5f, 0f), new Vector2(0, 90), new Vector2(480, 110), "JOIN", 60, new Color(0.25f, 0.5f, 1f, 0.98f), Join);

            if (error != null) Label(p, new Vector2(0.5f, 0f), new Vector2(0, 190), new Vector2(1400, 40), 28, error, new Color(1f, 0.45f, 0.4f));
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, Close);
        }

        void ShowWaiting(bool hosting)
        {
            var p = NewPage();
            _code = null; _shownCode = null;
            string where = _internet ? "ANYWHERE" : "SAME WI-FI";
            Title(p, hosting ? "YOUR INVITE CODE" : "JOINING",
                hosting ? "YOUR FRIEND TYPES THIS ON THEIR PHONE  ·  " + where : _internet ? "LOOKING FOR YOUR FRIEND'S GAME" : "LOOKING FOR THE GAME ON THIS WI-FI");
            if (hosting)
            {
                var box = Img(p, "CodeBox", _round, Panel); UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(900, 240));
                var edge = Img(box, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(900, 6));
                _code = Label(box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 200), 150, "", Gold, FontStyle.BoldAndItalic);
                ShowCode();
            }
            _status = Label(p, new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(1400, 50), 34, "", Color.white, FontStyle.Bold);
            Button(p, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(340, 84), "CANCEL", 40, Btn, Cancel);
        }

        MatchSetup NewSetup()
        {
            uint seed = (uint)Environment.TickCount | 1u;
            return new MatchSetup { Seed = seed, Home = Home, Away = Away, HomeSeed = seed ^ 0x51u, AwaySeed = seed ^ 0xA7u, Difficulty = GameSetup.Difficulty };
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
            _lan = lan; _internet = internet;
            _lan.MyTeam = Home;   // a guest plays the team they picked (unless it's the host's)
            if (_lan.Now == LanMatch.State.Failed) { var e = _lan.Status; _lan.Dispose(); _lan = null; ShowChoice(e); return; }
            ShowWaiting(hosting);
        }

        /// <summary>An internet code arrives a moment after HOST (the relay hands it out): dots until then.</summary>
        void ShowCode()
        {
            if (_code == null || _lan == null || _lan.Code == _shownCode && _code.text.Length > 0) return;
            _shownCode = _lan.Code;
            _code.text = _shownCode ?? "· · ·";
        }

        void Cancel() { _lan?.Dispose(); _lan = null; ShowChoice(); }

        void Update()
        {
            if (_lan == null || _starting) return;
            _lan.Poll();
            if (_lan == null) return;
            if (_status != null) _status.text = _lan.Status;
            ShowCode();
            if (_lan.Now == LanMatch.State.Failed) { var e = _lan.Status; _lan.Dispose(); _lan = null; ShowChoice(e); return; }
            if (_lan.Now == LanMatch.State.Ready)
            {
                _starting = true;
                OnlineSession.Lan = _lan;
                GameSetup.Online = true; GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false;
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
            }
        }

        void Close()
        {
            _lan?.Dispose(); _lan = null;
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
