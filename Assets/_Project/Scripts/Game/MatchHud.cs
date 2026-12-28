using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>One play-call or menu card: title, subtitle, id, optional diagram art and a tag (e.g. formation).</summary>
    public struct CardItem
    {
        public string Title, Sub, Id, Tag;
        public Texture Art;
        public CardItem(string title, string sub, string id, Texture art = null, string tag = null) { Title = title; Sub = sub; Id = id; Art = art; Tag = tag; }
    }

    /// <summary>
    /// Broadcast-style match HUD built at runtime: a bottom scorebug with team logos, possession, clock and
    /// down-and-distance; slide-in moment banners in the team's colors; toasts; receiver markers over the field;
    /// play-call cards with diagrams of the actual plays; and a pause menu.
    /// </summary>
    public sealed partial class MatchHud : MonoBehaviour
    {
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);
        static readonly Color Panel2 = new Color(0.09f, 0.11f, 0.17f, 0.97f);
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);

        Canvas _canvas;
        Sprite _round, _circle, _slant, _fadeUp, _fadeDown;
        Text _home, _away, _homeScore, _awayScore, _down, _clock, _half, _banner, _bannerSub, _toast, _result, _hint, _menuHeader, _menuSub;
        RectTransform _menuSubPlate;
        Image _homeBlock, _awayBlock, _homeLogo, _awayLogo, _possH, _possA, _bannerBar, _bannerEdge, _toastBg, _downBg;
        RectTransform _bannerRt, _toastRt, _menu, _menuGrid, _pauseBtn, _safe;
        float _bannerT, _bannerDur = 1, _toastT, _scoreFlashH, _scoreFlashA;
        int _lastH = -1, _lastA = -1;
        readonly List<GameObject> _cards = new List<GameObject>();
        readonly RectTransform[] _markers = new RectTransform[3];
        TeamStyle _hs, _as;
        Color _accent = new Color(0.2f, 0.5f, 1f);

        /// <summary>Called when the pause button is pressed.</summary>
        public Action OnPause;

        void Awake()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }
            var go = new GameObject("HudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 80;
            _safe = UiKit.SetupCanvas(go);   // Expand scaling (iPad fits) + a safe-area rect for edge-anchored pieces
            _round = UiKit.RoundRect(64, 14);
            _circle = UiKit.Circle(64);
            _slant = UiKit.Slant(512, 96, 0.35f);
            _fadeUp = UiKit.Fade(64, true);
            _fadeDown = UiKit.Fade(64, false);

            BuildScorebug();
            BuildBanner();
            _result = MakeText(_canvas.transform, "Result", new Vector2(0.5f, 0.86f), new Vector2(1300, 56), 34);
            _hint = MakeText(_canvas.transform, "Hint", new Vector2(0.5f, 0.79f), new Vector2(1300, 40), 26);   // up top: down low it ran under the thumb buttons
            _hint.color = new Color(1, 1, 1, 0.75f);
            for (int i = 0; i < 3; i++)
            {
                var col = i == 0 ? PlayArt.Route1 : i == 1 ? PlayArt.Route2 : PlayArt.Route3;
                var shape = MatchControls.TargetShape(i);
                var m = Img(_canvas.transform, "Marker" + i, shape, new Color(0, 0, 0, 0.55f));
                m.sizeDelta = new Vector2(62, 62);
                var inner = Img(m, "Fill", shape, col);
                UiKit.Fill(inner, 5, 5, 5, 5);
                UiKit.Label(inner, i == 2 ? "RB" : (i + 1).ToString(), 30, i == 1 ? Ink : Color.white);
                m.gameObject.SetActive(false);
                _markers[i] = m;
            }
            // pause
            _pauseBtn = Img(_safe, "Pause", _circle, new Color(0, 0, 0, 0.45f));
            UiKit.Place(_pauseBtn, new Vector2(1, 1), new Vector2(-70, -60), new Vector2(76, 76));
            for (int k = -1; k <= 1; k += 2)
            {
                var bar = Img(_pauseBtn, "Bar", _round, Color.white);
                UiKit.Place(bar, new Vector2(0.5f, 0.5f), new Vector2(k * 9, 0), new Vector2(11, 32));
            }
            var pimg = _pauseBtn.GetComponent<Image>(); pimg.raycastTarget = true;
            _pauseBtn.gameObject.AddComponent<Button>().onClick.AddListener(() => OnPause?.Invoke());
        }

        // ------------------------------------------------------------ scorebug

        /// <summary>The scorebug's screen rect in pixels, when it is showing (the kick hint keeps clear of it).</summary>
        public bool ScorebugScreenRect(out Rect r)
        {
            r = default;
            if (_bug == null || !_bug.gameObject.activeInHierarchy) return false;
            r = ScreenRect(_bug);
            return true;
        }

        /// <summary>The receiver markers now showing, in screen pixels; the pass tag must not cover them.</summary>
        public void MarkerScreenRects(List<Rect> into)
        {
            into.Clear();
            foreach (var m in _markers) if (m.gameObject.activeInHierarchy) into.Add(ScreenRect(m));
        }

        Rect ScreenRect(RectTransform rt)
        {
            rt.GetWorldCorners(_corners);
            // an overlay canvas has no camera and its corners are pixels already; the captures draw through a camera
            var cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            Vector2 lo = RectTransformUtility.WorldToScreenPoint(cam, _corners[0]), hi = RectTransformUtility.WorldToScreenPoint(cam, _corners[2]);
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        void BuildScorebug()
        {
            var bug = _bug = new GameObject("Scorebug", typeof(RectTransform)).GetComponent<RectTransform>();
            bug.SetParent(_canvas.transform, false);
            UiKit.Place(bug, new Vector2(0.5f, 0f), new Vector2(0, 62), new Vector2(1180, 78));
            var shadow = Img(bug, "Shadow", _round, new Color(0, 0, 0, 0.35f));
            UiKit.Fill(shadow, -6, -8, -6, -2);
            var bg = Img(bug, "Bg", _round, Ink);
            UiKit.Fill(bg);

            _homeBlock = Img(bug, "Home", _round, Color.blue).GetComponent<Image>();
            UiKit.Place(_homeBlock.rectTransform, new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(290, 70), new Vector2(0, 0.5f));
            _awayBlock = Img(bug, "Away", _round, Color.red).GetComponent<Image>();
            UiKit.Place(_awayBlock.rectTransform, new Vector2(0, 0.5f), new Vector2(298, 0), new Vector2(290, 70), new Vector2(0, 0.5f));
            foreach (var (blk, isHome) in new[] { (_homeBlock, true), (_awayBlock, false) })
            {
                var rt = blk.rectTransform;
                var sheen = Img(rt, "Sheen", _fadeUp, new Color(1, 1, 1, 0.16f)); UiKit.Fill(sheen, 0, 35, 0, 0);
                // Dec 18 (Chris): the team's logo, big, rather than just its initials; it rides a little proud of the bar
                var logo = Img(rt, "Logo", null, Color.white); UiKit.Place(logo, new Vector2(0, 0.5f), new Vector2(50, 2), new Vector2(88, 88));
                var abbr = TextAt(rt, new Vector2(0, 0.5f), new Vector2(102, 0), new Vector2(116, 56), 36, TextAnchor.MiddleLeft, new Vector2(0, 0.5f));
                var scoreBg = Img(rt, "ScoreBg", _round, new Color(0, 0, 0, 0.35f)); UiKit.Place(scoreBg, new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(64, 58), new Vector2(1, 0.5f));
                var score = TextAt(scoreBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 58), 46, TextAnchor.MiddleCenter);
                var poss = Img(rt, "Poss", _round, Gold); UiKit.Place(poss, new Vector2(0.5f, 0f), new Vector2(0, 3), new Vector2(230, 6), new Vector2(0.5f, 0f));
                // Dec 28: the timeout light over the initials: gold while the team has one, dark once it's used
                var to = Img(rt, "Timeout", _round, Gold); UiKit.Place(to, new Vector2(0, 1f), new Vector2(104, -6), new Vector2(44, 7), new Vector2(0, 1f));
                if (isHome) _toH = to.GetComponent<Image>(); else _toA = to.GetComponent<Image>();
                if (isHome) { _homeLogo = logo.GetComponent<Image>(); _home = abbr; _homeScore = score; _possH = poss.GetComponent<Image>(); }
                else { _awayLogo = logo.GetComponent<Image>(); _away = abbr; _awayScore = score; _possA = poss.GetComponent<Image>(); }
            }
            var clockBg = Img(bug, "ClockBg", _round, Panel2);
            UiKit.Place(clockBg, new Vector2(0, 0.5f), new Vector2(594, 0), new Vector2(200, 70), new Vector2(0, 0.5f));
            _half = TextAt(clockBg, new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(60, 50), 24, TextAnchor.MiddleLeft, new Vector2(0, 0.5f));
            _half.color = new Color(0.75f, 0.8f, 0.9f);
            _clock = TextAt(clockBg, new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(130, 56), 40, TextAnchor.MiddleRight, new Vector2(1, 0.5f));
            var downBg = Img(bug, "DownBg", _round, Panel2);
            UiKit.Place(downBg, new Vector2(0, 0.5f), new Vector2(800, 0), new Vector2(376, 70), new Vector2(0, 0.5f));
            _downBg = downBg.GetComponent<Image>();
            var stripe = Img(downBg, "Stripe", _round, Gold); UiKit.Place(stripe, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(8, 70), new Vector2(0, 0.5f));
            _down = TextAt(downBg, new Vector2(0.5f, 0.5f), new Vector2(6, 0), new Vector2(350, 56), 32, TextAnchor.MiddleCenter);
        }

        public void SetTeams(TeamStyle home, TeamStyle away)
        {
            _hs = home; _as = away;
            _homeBlock.color = Shade(LogoPainter.C(home.Primary));
            _awayBlock.color = Shade(LogoPainter.C(away.Primary));
            _homeLogo.sprite = LogoPainter.Sprite(home, 128); _homeLogo.preserveAspect = true;
            _awayLogo.sprite = LogoPainter.Sprite(away, 128); _awayLogo.preserveAspect = true;
            _home.text = home.Abbr; _away.text = away.Abbr;
        }

        static Color Shade(Color c) => LogoPainter.Luma(c) < 0.12f ? Color.Lerp(c, Color.white, 0.12f) : c;

        public void SetScore(int hs, int @as, int poss, string down, string half, string clock, bool redZone)
        {
            if (_lastH >= 0 && hs != _lastH) _scoreFlashH = 1.4f;
            if (_lastA >= 0 && @as != _lastA) _scoreFlashA = 1.4f;
            _lastH = hs; _lastA = @as;
            _homeScore.text = hs.ToString(); _awayScore.text = @as.ToString();
            _possH.enabled = poss == 0; _possA.enabled = poss == 1;
            _down.text = down; _clock.text = clock; _half.text = half;
            _downBg.color = redZone ? new Color(0.45f, 0.06f, 0.08f, 0.97f) : Panel2;
            _accent = poss == 0 && _hs != null ? LogoPainter.C(_hs.Primary) : _as != null ? LogoPainter.C(_as.Primary) : _accent;
        }

        // ------------------------------------------------------------ banners and toasts

        void BuildBanner()
        {
            _bannerRt = new GameObject("Banner", typeof(RectTransform)).GetComponent<RectTransform>();
            _bannerRt.SetParent(_canvas.transform, false);
            UiKit.Place(_bannerRt, new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(1300, 150));
            _bannerEdge = Img(_bannerRt, "Edge", _slant, Gold).GetComponent<Image>();
            UiKit.Fill(_bannerEdge.rectTransform, -16, -10, -16, -10);
            _bannerBar = Img(_bannerRt, "Bar", _slant, Color.blue).GetComponent<Image>();
            UiKit.Fill(_bannerBar.rectTransform);
            var sheen = Img(_bannerBar.rectTransform, "Sheen", _fadeUp, new Color(1, 1, 1, 0.18f)); UiKit.Fill(sheen, 40, 75, 40, 0);
            _banner = TextAt(_bannerRt, new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(1180, 120), 92, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            _banner.GetComponent<Shadow>().effectDistance = new Vector2(4, -4);
            _bannerSub = TextAt(_bannerRt, new Vector2(0.5f, 0f), new Vector2(0, -26), new Vector2(900, 40), 28, TextAnchor.MiddleCenter);
            _bannerRt.gameObject.SetActive(false);

            _toastRt = new GameObject("Toast", typeof(RectTransform)).GetComponent<RectTransform>();
            _toastRt.SetParent(_canvas.transform, false);
            UiKit.Place(_toastRt, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(560, 70));
            _toastBg = Img(_toastRt, "Bg", _slant, new Color(0, 0, 0, 0.6f)).GetComponent<Image>();
            UiKit.Fill(_toastBg.rectTransform);
            _toast = TextAt(_toastRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 60), 44, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            _toastRt.gameObject.SetActive(false);
        }

        /// <summary>Takes a banner down at once (a replay starting shouldn't play under the last play's banner).</summary>
        public void ClearBanner() { _bannerT = 0; if (_bannerRt != null) _bannerRt.gameObject.SetActive(false); }

        public void Banner(string text, float secs = 1.6f, string sub = null)
        {
            if (string.IsNullOrEmpty(text) || MenuOpen) return;   // never on top of a menu's cards
            _banner.text = text; _bannerSub.text = sub ?? "";
            _bannerT = _bannerDur = secs;
            _bannerBar.color = new Color(_accent.r * 0.85f, _accent.g * 0.85f, _accent.b * 0.85f, 0.95f);
            _bannerRt.gameObject.SetActive(true);
        }

        public void Toast(string text, float secs = 1.0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toast.text = text; _toastT = secs;
            _toastRt.gameObject.SetActive(true);
        }

        Image _resultPlate;
        /// <summary>
        /// The play's result (TOUCHDOWN RIV, GAIN OF 7, ...) up top. Dec 21: on a dark plate like the coach's tip;
        /// bare white text floated over the light banks and the crowd.
        /// </summary>
        public void Result(string text)
        {
            if (_result.text == text && _resultPlate != null) return;
            _result.text = text;
            if (_resultPlate == null)
            {
                var holder = (RectTransform)_result.transform.parent;
                var plate = Img(holder, "Plate", _round, new Color(0.03f, 0.04f, 0.08f, 0.82f));
                plate.SetAsFirstSibling();
                _resultPlate = plate.GetComponent<Image>();
            }
            bool on = !string.IsNullOrEmpty(text);
            _resultPlate.gameObject.SetActive(on);
            if (on) UiKit.Place(_resultPlate.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Mathf.Min(1300, _result.preferredWidth + 56), 54));
        }
        Image _hintPlate;
        /// <summary>The coach's one-line tip, on a dark plate so it reads over yard numbers and name tags.</summary>
        public void Hint(string text)
        {
            if (_hint.text == text) return;
            _hint.text = text;
            if (_hintPlate == null)
            {
                var holder = (RectTransform)_hint.transform.parent;
                var plate = Img(holder, "Plate", _round, new Color(0.03f, 0.04f, 0.08f, 0.8f));
                plate.SetAsFirstSibling();
                _hintPlate = plate.GetComponent<Image>();
            }
            bool on = !string.IsNullOrEmpty(text);
            _hintPlate.gameObject.SetActive(on);
            if (on) UiKit.Place(_hintPlate.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Mathf.Min(1300, _hint.preferredWidth + 48), 42));
        }

        RectTransform _playClockRoot; Text _playClock;
        /// <summary>
        /// Head-to-head play clock / forfeit warning, top right and above every menu (the playbook is open while it runs).
        /// Null or empty hides it.
        /// </summary>
        public void PlayClock(string text, bool urgent = false)
        {
            bool on = !string.IsNullOrEmpty(text);
            if (_playClockRoot == null)
            {
                if (!on) return;
                _playClockRoot = UiKit.SafeChild(_canvas.transform);
                _playClockRoot.name = "PlayClock";
                var plate = Img(_playClockRoot, "Plate", _round, new Color(0.03f, 0.04f, 0.08f, 0.88f));
                UiKit.Place(plate, new Vector2(1f, 1f), new Vector2(-200, -150), new Vector2(360, 64));
                _playClock = TextAt(plate, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(350, 60), 30, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            }
            _playClockRoot.gameObject.SetActive(on);
            if (!on) return;
            _playClockRoot.SetAsLastSibling();
            _playClock.text = text;
            _playClock.color = urgent ? new Color(1f, 0.42f, 0.35f) : Gold;
        }

        /// <summary>Puts a receiver marker over a world position (or hides it).</summary>
        public void Marker(int i, Camera cam, Vector3 world, bool show, bool you = false)
        {
            var m = _markers[i];
            var ring = m.Find("You");
            if (you && ring == null)
            {
                var r = Img(m, "You", _circle, Gold); UiKit.Fill(r, -9, -9, -9, -9); r.SetAsFirstSibling();
                var tag = Img(m, "YouTag", _round, Gold); UiKit.Place(tag, new Vector2(0.5f, 1f), new Vector2(0, 26), new Vector2(70, 28));
                var tt = TextAt(tag, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66, 26), 20, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic); tt.text = "YOU"; tt.color = Ink;
                ring = r;
            }
            if (ring != null) { ring.gameObject.SetActive(you); var yt = m.Find("YouTag"); if (yt != null) yt.gameObject.SetActive(you); }
            if (!show || cam == null) { if (m.gameObject.activeSelf) m.gameObject.SetActive(false); return; }
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) { m.gameObject.SetActive(false); return; }
            if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
            m.position = sp;
        }

        // ------------------------------------------------------------ line to gain (Dec 21, Chris: nothing showed the 50 was the first down)

        RectTransform _ltg, _ltgUp, _ltgDown;
        Text _ltgText;
        readonly List<Rect> _ltgBlock = new List<Rect>();

        /// <summary>
        /// A yellow "1ST DOWN" chip that rides the yellow line on the field. When the line is off the top or bottom
        /// of the screen (1st and 30 from your own 20, the 50 is far out of the pre-snap camera) the chip pins to that
        /// edge with an arrow and the yards to go, so you always know where the line to gain is.
        /// leftEnd/rightEnd: the line's ends on the two sidelines (world). pinOk: allow the pinned version.
        /// </summary>
        public void LineToGain(Camera cam, Vector3 leftEnd, Vector3 rightEnd, string spot, int yards, bool show, bool pinOk, List<Rect> buttonScreenRects = null)
        {
            if (_ltg == null)
            {
                var yellow = new Color(1f, 0.85f, 0.1f);
                _ltg = Img(_canvas.transform, "LineToGain", _round, yellow);
                _ltg.sizeDelta = new Vector2(250, 40);
                _ltg.anchorMin = _ltg.anchorMax = new Vector2(0.5f, 0.5f);
                _ltg.pivot = new Vector2(0.5f, 0.5f);
                var ink = Img(_ltg, "Ink", _round, Ink); UiKit.Fill(ink, 3, 3, 3, 3);
                var bar = Img(_ltg, "Bar", _round, yellow); UiKit.Place(bar, new Vector2(0, 0.5f), new Vector2(3, 0), new Vector2(10, 34), new Vector2(0, 0.5f));
                _ltgText = TextAt(_ltg, new Vector2(0.5f, 0.5f), new Vector2(6, 0), new Vector2(236, 36), 22, TextAnchor.MiddleCenter);
                _ltgText.color = yellow;
                var tri = UiKit.Triangle(32);
                _ltgUp = Img(_ltg, "Up", tri, yellow); UiKit.Place(_ltgUp, new Vector2(0.5f, 1f), new Vector2(0, 2), new Vector2(34, 20), new Vector2(0.5f, 0f));
                _ltgDown = Img(_ltg, "Down", tri, yellow); UiKit.Place(_ltgDown, new Vector2(0.5f, 0f), new Vector2(0, -2), new Vector2(34, 20), new Vector2(0.5f, 1f));
                _ltgDown.localRotation = Quaternion.Euler(0, 0, 180f);
                _ltg.SetAsFirstSibling();   // under the menus, banners and buttons
                _ltg.gameObject.SetActive(false);
            }
            if (!show || cam == null) { if (_ltg.gameObject.activeSelf) _ltg.gameObject.SetActive(false); return; }
            var crt = (RectTransform)_canvas.transform;
            Vector2 half = crt.rect.size * 0.5f;
            Vector3 a = cam.WorldToScreenPoint(leftEnd), b = cam.WorldToScreenPoint(rightEnd);
            float topY = half.y - 150f, botY = -half.y + 200f;   // clear of the top banners and of the scorebug
            Vector2 at; int pin = 0;
            if (a.z <= 0 || b.z <= 0) { pin = 1; at = new Vector2(0, topY); }   // behind the camera: it's downfield
            else
            {
                var uiCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, a, uiCam, out var la);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, b, uiCam, out var lb);
                if (la.x > lb.x) { var t = la; la = lb; lb = t; }
                // ride the line near the right edge of the screen (the line itself runs across the middle of the play);
                // where the touch buttons would cover it, try the left edge, then further in
                _ltgBlock.Clear();
                if (buttonScreenRects != null)
                    foreach (var r in buttonScreenRects)
                        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, r.min, uiCam, out var r0) &&
                            RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, r.max, uiCam, out var r1))
                            _ltgBlock.Add(Rect.MinMaxRect(Mathf.Min(r0.x, r1.x) - 8f, Mathf.Min(r0.y, r1.y) - 8f, Mathf.Max(r0.x, r1.x) + 8f, Mathf.Max(r0.y, r1.y) + 8f));
                float[] xsTry = { half.x - 190f, -half.x + 190f, half.x * 0.45f, -half.x * 0.45f, 0f };
                at = Vector2.zero;
                for (int k = 0; k < xsTry.Length; k++)
                {
                    float xs = Mathf.Clamp(xsTry[k], la.x, lb.x);
                    float u = lb.x - la.x > 1f ? (xs - la.x) / (lb.x - la.x) : 0.5f;
                    var p = new Vector2(xs, Mathf.Lerp(la.y, lb.y, u));
                    if (k == 0) at = p;
                    var box = new Rect(p.x - _ltg.sizeDelta.x * 0.5f, p.y + 30f - 20f, _ltg.sizeDelta.x, 40f);
                    bool clear = true;
                    foreach (var q in _ltgBlock) if (q.Overlaps(box)) { clear = false; break; }
                    if (clear) { at = p; break; }
                }
                if (at.y > half.y - 12f) { pin = 1; at = new Vector2(Mathf.Clamp((la.x + lb.x) * 0.5f, -half.x + 200f, half.x - 200f), topY); }   // line off the top
                else if (at.y < -half.y + 12f) { pin = -1; at = new Vector2(Mathf.Clamp((la.x + lb.x) * 0.5f, -half.x + 200f, half.x - 200f), botY); }
                else if (at.y + 30f > topY) at.y = Mathf.Min(at.y - 30f, topY);   // line in shot but high up: hang just under it
                else if (at.y + 30f < botY) at.y = botY;
                else at.y += 30f;   // sit just above the yellow stripe
            }
            if (pin != 0 && !pinOk) { if (_ltg.gameObject.activeSelf) _ltg.gameObject.SetActive(false); return; }
            if (!_ltg.gameObject.activeSelf) _ltg.gameObject.SetActive(true);
            string text = pin != 0 && yards > 0 ? $"1ST DOWN  {spot}  ·  {yards} YDS" : $"1ST DOWN  {spot}";
            if (_ltgText.text != text)
            {
                _ltgText.text = text;
                float w = Mathf.Max(200f, _ltgText.preferredWidth + 40f);
                _ltg.sizeDelta = new Vector2(w, 40); _ltgText.rectTransform.sizeDelta = new Vector2(w - 14f, 36);
            }
            _ltgUp.gameObject.SetActive(pin > 0); _ltgDown.gameObject.SetActive(pin < 0);
            _ltg.anchoredPosition = at;
        }

        // ------------------------------------------------------------ career: your player's tag and big-play pops

        RectTransform _star, _pop;
        Text _starText, _popText;
        Image _popBg;
        float _popT;

        /// <summary>A small gold name tag that floats over your career player (or hides).</summary>
        public void StarTag(Camera cam, Vector3 world, string text, bool show)
        {
            if (_star == null)
            {
                _star = Img(_canvas.transform, "StarTag", _round, new Color(0, 0, 0, 0.55f));
                _star.sizeDelta = new Vector2(190, 34);
                _star.pivot = new Vector2(0.5f, 0f);
                var edge = Img(_star, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(190, 4), new Vector2(0.5f, 0f));
                _starText = TextAt(_star, new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(184, 30), 21, TextAnchor.MiddleCenter);
                _starText.color = Gold;
                _star.SetAsFirstSibling();   // under the menus and banners
                _star.gameObject.SetActive(false);
            }
            if (!show || cam == null) { if (_star.gameObject.activeSelf) _star.gameObject.SetActive(false); return; }
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) { _star.gameObject.SetActive(false); return; }
            if (!_star.gameObject.activeSelf) _star.gameObject.SetActive(true);
            if (_starText.text != text) _starText.text = text;
            var crt = (RectTransform)_canvas.transform;
            var uiCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, sp, uiCam, out var local))
            {
                _star.anchorMin = _star.anchorMax = new Vector2(0.5f, 0.5f);
                _star.anchoredPosition = local;
            }
        }

        /// <summary>A gold pop near the top of the screen when your player's big play earns development.</summary>
        // ------------------------------------------------------------ rating tags under every player before the snap

        readonly List<RectTransform> _rtags = new List<RectTransform>();
        readonly List<Text> _rtagTop = new List<Text>(), _rtagSub = new List<Text>();
        readonly List<Image> _rtagEdge = new List<Image>();

        /// <summary>
        /// A small rating tag under player i's feet: position and position overall on top, his key rating below.
        /// The edge is the team's color, gold when it is the player you control.
        /// </summary>
        public void RatingTag(int i, Camera cam, Vector3 world, string top, string sub, Color edge, bool show)
        {
            while (_rtags.Count <= i)
            {
                var t = Img(_canvas.transform, "RatingTag", _round, new Color(0.02f, 0.03f, 0.06f, 0.72f));
                t.sizeDelta = new Vector2(104, 50);
                t.pivot = new Vector2(0.5f, 1f);
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
                var e = Img(t, "Edge", _round, Color.white); UiKit.Place(e, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(104, 4), new Vector2(0.5f, 1f));
                var a = TextAt(t, new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(100, 24), 20, TextAnchor.MiddleCenter);
                var b = TextAt(t, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(100, 20), 15, TextAnchor.MiddleCenter, null, FontStyle.Normal);
                b.color = new Color(0.8f, 0.86f, 0.96f);
                t.SetAsFirstSibling();   // under the menus, banners and buttons
                t.gameObject.SetActive(false);
                _rtags.Add(t); _rtagTop.Add(a); _rtagSub.Add(b); _rtagEdge.Add(e.GetComponent<Image>());
            }
            var tag = _rtags[i];
            if (!show || cam == null) { if (tag.gameObject.activeSelf) tag.gameObject.SetActive(false); return; }
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) { tag.gameObject.SetActive(false); return; }
            if (!tag.gameObject.activeSelf) tag.gameObject.SetActive(true);
            if (_rtagTop[i].text != top) _rtagTop[i].text = top;
            if (_rtagSub[i].text != sub) _rtagSub[i].text = sub;
            _rtagEdge[i].color = edge;
            var crt = (RectTransform)_canvas.transform;
            var uiCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, sp, uiCam, out var local))
                tag.anchoredPosition = Settle(local + new Vector2(0, -6), tag.sizeDelta);
        }

        // tags step out of each other's way (the line of scrimmage piles them up) and out from under the buttons
        readonly List<Rect> _tagPlaced = new List<Rect>(), _tagBlock = new List<Rect>();

        /// <summary>Call once a frame before the rating tags, with the touch buttons' screen rects (pixels).</summary>
        public void BeginTags(List<Rect> buttonScreenRects)
        {
            _tagPlaced.Clear(); _tagBlock.Clear();
            if (buttonScreenRects == null) return;
            var crt = (RectTransform)_canvas.transform;
            var uiCam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            foreach (var r in buttonScreenRects)
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, r.min, uiCam, out var a) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(crt, r.max, uiCam, out var b))
                    _tagBlock.Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)));
            // the coach's tip line too
            if (_hintPlate != null && _hintPlate.gameObject.activeInHierarchy)
            {
                var c = new Vector3[4]; _hintPlate.rectTransform.GetWorldCorners(c);
                Vector2 lo = crt.InverseTransformPoint(c[0]), hi = crt.InverseTransformPoint(c[2]);
                _tagBlock.Add(Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y));
            }
        }

        /// <summary>Top-center anchor point -> the first nearby spot where the tag hides nothing (else where it was).</summary>
        Vector2 Settle(Vector2 at, Vector2 size)
        {
            float w = size.x + 4, h = size.y + 3;
            Vector2[] tries = { Vector2.zero, new Vector2(0, -h), new Vector2(-w * 0.55f, 0), new Vector2(w * 0.55f, 0),
                                new Vector2(-w * 0.55f, -h), new Vector2(w * 0.55f, -h), new Vector2(0, -2 * h) };
            foreach (var o in tries)
            {
                var p = at + o;
                var r = new Rect(p.x - size.x * 0.5f, p.y - size.y, size.x, size.y);
                bool clear = true;
                foreach (var q in _tagPlaced) if (q.Overlaps(r)) { clear = false; break; }
                if (clear) foreach (var q in _tagBlock) if (q.Overlaps(r)) { clear = false; break; }
                if (!clear) continue;
                _tagPlaced.Add(r);
                return p;
            }
            _tagPlaced.Add(new Rect(at.x - size.x * 0.5f, at.y - size.y, size.x, size.y));
            return at;
        }

        public void HideRatingTags() { foreach (var t in _rtags) if (t.gameObject.activeSelf) t.gameObject.SetActive(false); }

        public void DevPop(string text, float secs = 2.4f)
        {
            if (_pop == null)
            {
                _pop = new GameObject("DevPop", typeof(RectTransform)).GetComponent<RectTransform>();
                _pop.SetParent(_canvas.transform, false);
                UiKit.Place(_pop, new Vector2(0.5f, 1f), new Vector2(0, -170), new Vector2(760, 64));
                _popBg = Img(_pop, "Bg", _round, new Color(Gold.r * 0.9f, Gold.g * 0.75f, 0.05f, 0.92f)).GetComponent<Image>();
                UiKit.Fill(_popBg.rectTransform);
                _popText = TextAt(_pop, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740, 56), 34, TextAnchor.MiddleCenter);
                _popText.color = Ink;
            }
            _popText.text = text; _popT = secs;
            _pop.gameObject.SetActive(true);
        }

        void UpdatePop(float dt)
        {
            if (_pop == null || !_pop.gameObject.activeSelf) return;
            _popT -= dt;
            float k = Mathf.Clamp01(_popT / 0.3f);
            _pop.localScale = Vector3.one * (1f + Mathf.Max(0, _popT - 2.1f) * 0.5f);
            var c = _popBg.color; c.a = 0.92f * k; _popBg.color = c;
            SetAlpha(_popText, k);
            if (_popT <= 0) _pop.gameObject.SetActive(false);
        }

        RectTransform _intro;
        float _introT;

        /// <summary>Broadcast-style matchup card at kickoff: both logos, names and records, then it slides away.</summary>
        public void ShowMatchup(TeamStyle home, TeamStyle away, string line)
        {
            if (_intro != null) Destroy(_intro.gameObject);
            _intro = new GameObject("Matchup", typeof(RectTransform)).GetComponent<RectTransform>();
            _intro.SetParent(_canvas.transform, false);
            UiKit.Place(_intro, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(1500, 380));
            for (int k = 0; k < 2; k++)
            {
                var st = k == 0 ? home : away;
                float sx = k == 0 ? -1f : 1f;
                var band = Img(_intro, k == 0 ? "HomeBand" : "AwayBand", _slant, Shade(LogoPainter.C(st.Primary)));
                UiKit.Place(band, new Vector2(0.5f, 0.5f), new Vector2(sx * 390, 0), new Vector2(760, 230));
                var sheen = Img(band, "Sheen", _fadeUp, new Color(1, 1, 1, 0.15f)); UiKit.Fill(sheen, 30, 115, 30, 0);
                var logo = Img(_intro, "Logo", LogoPainter.Sprite(st, 256), Color.white);
                logo.GetComponent<Image>().preserveAspect = true;
                UiKit.Place(logo, new Vector2(0.5f, 0.5f), new Vector2(sx * 600, 0), new Vector2(260, 260));
                var city = TextAt(_intro, new Vector2(0.5f, 0.5f), new Vector2(sx * 300, 46), new Vector2(420, 44), 34, TextAnchor.MiddleCenter);
                city.text = st.City.ToUpperInvariant(); city.color = new Color(1, 1, 1, 0.85f);
                var name = TextAt(_intro, new Vector2(0.5f, 0.5f), new Vector2(sx * 300, -14), new Vector2(440, 80), 70, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
                name.text = st.Name.ToUpperInvariant();
                var ovr = TextAt(_intro, new Vector2(0.5f, 0.5f), new Vector2(sx * 300, -70), new Vector2(420, 34), 24, TextAnchor.MiddleCenter);
                int ti = League.IndexOf(st); var g = ti >= 0 ? League.Grades(ti) : (st.Overall, st.Overall, st.Overall);
                ovr.text = $"OVR {g.Item1}  ·  OFF {g.Item2}  DEF {g.Item3}"; ovr.color = Gold;
            }
            var vsBg = Img(_intro, "VsBg", _circle, Ink); UiKit.Place(vsBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150));
            var vsRing = Img(vsBg, "Ring", _circle, Gold); UiKit.Fill(vsRing, -6, -6, -6, -6); vsRing.SetAsFirstSibling();
            var vs = TextAt(vsBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130, 110), 72, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic); vs.text = "VS"; vs.color = Gold;
            var sub = TextAt(_intro, new Vector2(0.5f, 0f), new Vector2(0, -20), new Vector2(1200, 40), 28, TextAnchor.MiddleCenter); sub.text = line;
            _introT = 3.4f;
        }

        /// <summary>Shows or hides the in-game layer (scorebug, pause, hints), e.g. under the front end.</summary>
        public void ShowGameUi(bool on)
        {
            foreach (var n in new[] { "Scorebug", "Pause", "Result", "Hint" })
            {
                var t = n == "Pause" ? _pauseBtn : _canvas.transform.Find(n);   // the pause button lives in the safe-area rect
                if (t != null) t.gameObject.SetActive(on);
            }
        }

        RectTransform _bug;
        readonly Vector3[] _corners = new Vector3[4];

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // iPad (4:3): the canvas is taller than 16:9, so the stick's TURBO tag reaches the scorebug's left end;
            // a slightly smaller scorebug clears it
            if (_bug != null)
            {
                var cr = ((RectTransform)_canvas.transform).rect;
                float asp = cr.height > 0 ? cr.width / cr.height : 2f, k = asp < 1.4f ? 0.68f : asp < 1.6f ? 0.76f : 1f;   // 12.9" iPad Pro is 4:3
                if (!Mathf.Approximately(_bug.localScale.x, k)) _bug.localScale = Vector3.one * k;
            }
            if (_bannerRt.gameObject.activeSelf)
            {
                _bannerT -= dt;
                float age = _bannerDur - _bannerT;
                float inK = Mathf.Clamp01(age / 0.18f), outK = Mathf.Clamp01(_bannerT / 0.25f);
                float sx = Mathf.SmoothStep(0, 1, inK);
                _bannerRt.localScale = new Vector3(sx, Mathf.Lerp(0.6f, 1f, sx), 1);
                _bannerRt.anchoredPosition = new Vector2((1 - outK) * 900f, 0);
                SetAlpha(_banner, outK); SetAlpha(_bannerSub, outK);
                if (_bannerT <= 0) _bannerRt.gameObject.SetActive(false);
            }
            if (_toastRt.gameObject.activeSelf)
            {
                _toastT -= dt;
                float k = Mathf.Clamp01(_toastT / 0.25f);
                _toastRt.localScale = Vector3.one * (1f + Mathf.Max(0, _toastT - 0.8f) * 0.6f);
                SetAlpha(_toast, k);
                var c = _toastBg.color; c.a = 0.6f * k; _toastBg.color = c;
                if (_toastT <= 0) _toastRt.gameObject.SetActive(false);
            }
            if (_intro != null)
            {
                _introT -= dt;
                float k = Mathf.Clamp01(_introT / 0.4f), inK = Mathf.SmoothStep(0, 1, Mathf.Clamp01((3.4f - _introT) / 0.35f));
                _intro.localScale = new Vector3(1f, inK, 1f);
                _intro.anchoredPosition = new Vector2(0, (1 - k) * 700f);
                if (_introT <= 0) { Destroy(_intro.gameObject); _intro = null; }
            }
            UpdatePop(dt);
            _scoreFlashH -= dt; _scoreFlashA -= dt;
            Flash(_homeScore, _scoreFlashH); Flash(_awayScore, _scoreFlashA);
            // possession bar pulse
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            _possH.color = new Color(Gold.r, Gold.g, Gold.b, pulse); _possA.color = _possH.color;
        }

        static void Flash(Text t, float left)
        {
            bool on = left > 0 && Mathf.Repeat(left, 0.3f) > 0.15f;
            t.color = on ? Gold : Color.white;
            t.rectTransform.localScale = Vector3.one * (left > 0 ? 1.15f : 1f);
        }

        static void SetAlpha(Text t, float a) { var c = t.color; c.a = a; t.color = c; }

        // ------------------------------------------------------------ menus

        public bool MenuOpen => _menu != null && _menu.gameObject.activeSelf;

        public void HideMenu() { if (_menu != null) _menu.gameObject.SetActive(false); HideUnderMenu(false); }

        readonly List<GameObject> _hidden = new List<GameObject>();
        void HideUnderMenu(bool hide)
        {
            if (hide)
            {
                foreach (var n in new[] { "Scorebug", "Result", "Hint" })
                {
                    var t = _canvas.transform.Find(n);
                    if (t != null && t.gameObject.activeSelf) { t.gameObject.SetActive(false); _hidden.Add(t.gameObject); }
                }
                return;
            }
            foreach (var g in _hidden) if (g != null) g.SetActive(true);
            _hidden.Clear();
        }

        /// <summary>Simple text cards (title, subtitle, id).</summary>
        public void ShowMenu(string header, IList<(string title, string sub, string id)> items, Action<string> pick)
        {
            var list = new List<CardItem>();
            foreach (var it in items) list.Add(new CardItem(it.title, it.sub, it.id));
            ShowCards(header, null, list, pick);
        }

        /// <summary>
        /// Full-screen card picker. Cards with art get a diagram panel; header shows the situation and an optional
        /// second line. Grid is sized to the number of cards.
        /// </summary>
        public void ShowCards(string header, string sub, IList<CardItem> items, Action<string> pick)
        {
            OpenMenu(header, sub, false);
            LayoutCards(items, pick);
        }

        /// <summary>One tab of the playbook: its name and its cards.</summary>
        public sealed class Tab { public string Name; public List<CardItem> Items = new List<CardItem>(); }

        readonly List<GameObject> _tabBtns = new List<GameObject>();
        RectTransform _tabBar, _toggleBtn;
        List<Tab> _tabs;
        int _tab;
        Action<string> _tabPick;

        /// <summary>
        /// The playbook (P1): tabs across the top (COACH'S PICKS, QUICK, SHORT, DEEP, RUN, SPECIAL), at most a row
        /// or two of cards per tab, and an optional toggle on the right (FLIP).
        /// </summary>
        public void ShowPlaybook(string header, string sub, List<Tab> tabs, int start, Action<string> pick, string toggle = null, bool toggleOn = false, Action<bool> onToggle = null)
        {
            OpenMenu(header, sub, true);
            _tabs = tabs; _tabPick = pick;
            foreach (var g in _tabBtns) Destroy(g);
            _tabBtns.Clear();
            float w = Mathf.Min(270, 1500f / Mathf.Max(1, tabs.Count));
            for (int i = 0; i < tabs.Count; i++)
            {
                int k = i;
                var b = Img(_tabBar, "Tab", _round, new Color(0.1f, 0.13f, 0.2f, 0.98f));
                UiKit.Place(b, new Vector2(0.5f, 0.5f), new Vector2((i - (tabs.Count - 1) * 0.5f) * (w + 10) - (toggle != null ? 110 : 0), 0), new Vector2(w, 58));
                b.GetComponent<Image>().raycastTarget = true;
                b.gameObject.AddComponent<Button>().onClick.AddListener(() => SelectTab(k));
                var t = TextAt(b, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w - 12, 50), 26, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
                t.text = tabs[i].Name;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 16; t.resizeTextMaxSize = 26;
                _tabBtns.Add(b.gameObject);
            }
            if (_toggleBtn != null) Destroy(_toggleBtn.gameObject);
            _toggleBtn = null;
            if (toggle != null)
            {
                _toggleBtn = Img(_tabBar, "Toggle", _round, toggleOn ? Gold : new Color(0, 0, 0, 0.55f));
                UiKit.Place(_toggleBtn, new Vector2(1f, 0.5f), new Vector2(-10, 0), new Vector2(190, 58), new Vector2(1f, 0.5f));
                _toggleBtn.GetComponent<Image>().raycastTarget = true;
                var tt = TextAt(_toggleBtn, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180, 50), 26, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
                tt.text = toggle; tt.color = toggleOn ? Ink : Color.white;
                bool on = toggleOn;
                _toggleBtn.gameObject.AddComponent<Button>().onClick.AddListener(() => onToggle?.Invoke(!on));
            }
            SelectTab(Mathf.Clamp(start, 0, tabs.Count - 1));
        }

        /// <summary>The playbook tab showing now (so a FLIP redraw can stay on it).</summary>
        public int CurrentTab => _tab;

        public void SelectTab(int k)
        {
            if (_tabs == null || k < 0 || k >= _tabs.Count) return;
            _tab = k;
            for (int i = 0; i < _tabBtns.Count; i++)
            {
                bool on = i == k;
                _tabBtns[i].GetComponent<Image>().color = on ? Gold : new Color(0.1f, 0.13f, 0.2f, 0.98f);
                var t = _tabBtns[i].GetComponentInChildren<Text>(); if (t != null) t.color = on ? Ink : Color.white;
            }
            LayoutCards(_tabs[k].Items, _tabPick);
        }

        void OpenMenu(string header, string sub, bool tabs)
        {
            if (_menu == null)
            {
                _menu = new GameObject("Menu", typeof(RectTransform)).GetComponent<RectTransform>();
                _menu.SetParent(_canvas.transform, false);
                UiKit.Fill(_menu);
                var dim = Img(_menu, "Dim", _fadeDown, new Color(0.01f, 0.015f, 0.03f, 0.92f)); UiKit.Fill(dim, 0, 0, 0, 0);
                var dim2 = Img(_menu, "Dim2", _round, new Color(0.01f, 0.015f, 0.03f, 0.55f)); UiKit.Fill(dim2, -20, -20, -20, -20);
                var head = Img(_menu, "Header", _slant, new Color(0.08f, 0.1f, 0.16f, 0.97f));
                UiKit.Place(head, new Vector2(0.5f, 1f), new Vector2(0, -78), new Vector2(1400, 92));
                var headEdge = Img(head, "Edge", _slant, Gold); UiKit.Place(headEdge, new Vector2(0.5f, 0f), new Vector2(0, 0), new Vector2(1330, 6), new Vector2(0.5f, 0f));
                _menuHeader = TextAt(head, new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(1200, 56), 46, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
                _menuHeader.resizeTextForBestFit = true; _menuHeader.resizeTextMinSize = 30; _menuHeader.resizeTextMaxSize = 46;   // long finals ("YOU LOSE BY MERCY RULE ...") shrink, never spill
                // the second line sits over the stadium (end-zone wordmarks, the midfield logo): a dark plate keeps it readable
                _menuSubPlate = Img(_menu, "SubPlate", _round, new Color(0.03f, 0.04f, 0.08f, 0.88f));
                UiKit.Place(_menuSubPlate, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(700, 42));
                _menuSub = TextAt(_menu, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(1200, 36), 26, TextAnchor.MiddleCenter);
                _menuSub.color = new Color(0.78f, 0.84f, 0.95f);
                _menuGrid = new GameObject("Grid", typeof(RectTransform)).GetComponent<RectTransform>();
                var menuSafe = UiKit.SafeChild(_menu);   // cards and tabs stay clear of the Dynamic Island and corners
                _menuGrid.SetParent(menuSafe, false);
                _tabBar = new GameObject("Tabs", typeof(RectTransform)).GetComponent<RectTransform>();
                _tabBar.SetParent(menuSafe, false);
                UiKit.Place(_tabBar, new Vector2(0.5f, 1f), new Vector2(0, -212), new Vector2(1800, 64));
            }
            UiKit.Fill(_menuGrid, 40, 40, 40, tabs ? 250 : 175);
            _tabBar.gameObject.SetActive(tabs);
            if (!tabs) _tabs = null;
            _menu.SetAsLastSibling();
            _menu.gameObject.SetActive(true);
            TimeoutButton(false, false);   // the runner brings it back over the playbook, never over another menu
            if (_bannerRt != null) _bannerRt.gameObject.SetActive(false);   // a lingering FINAL / TOUCHDOWN banner sat on top of the cards
            // the scorebug and the play result sit where the cards and the menu's second line go: hide them under the menu
            HideUnderMenu(true);
            _menuHeader.text = header; _menuSub.text = sub ?? "";
            _menuSubPlate.gameObject.SetActive(!string.IsNullOrEmpty(sub));
            _menuSubPlate.sizeDelta = new Vector2(Mathf.Min(1240, _menuSub.preferredWidth + 56), 42);
        }

        /// <summary>
        /// Dec 17 (Chris: the pause menu should be cleaner and simpler): a single column of rows. Each row is a title
        /// on the left and, for a setting, its value in gold on the right (CardItem.Tag); no descriptions. The first
        /// row can be the primary action (gold), and ids starting with "~" are drawn as a quiet text link at the bottom.
        /// Section headers: an item whose Id is null.
        /// </summary>
        public void ShowList(string header, string sub, IList<CardItem> items, Action<string> pick, bool primaryFirst = false)
        {
            OpenMenu(header, sub, false);
            foreach (var c in _cards) Destroy(c);
            _cards.Clear();
            const float w = 820, gap = 10, secH = 46;
            int nRows = 0, nSec = 0; foreach (var it in items) { if (it.Id == null) nSec++; else nRows++; }
            float h = Mathf.Clamp((820 - nSec * (secH + gap)) / Mathf.Max(1, nRows) - gap, 48, 78);   // long lists get slimmer rows (Dec 20: 48 so the career settings page, 12 rows, still fits)
            float total = 0;
            foreach (var it in items) total += (it.Id == null ? secH : h) + gap;
            float y = Mathf.Min(total * 0.5f, 380);
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.Id == null)
                {
                    var sec = TextAt(_menuGrid, new Vector2(0.5f, 0.5f), new Vector2(0, y - secH * 0.5f), new Vector2(w, secH), 24, TextAnchor.LowerLeft, null, FontStyle.Bold);
                    sec.text = it.Title; sec.color = new Color(0.62f, 0.7f, 0.85f);
                    _cards.Add(sec.gameObject);
                    y -= secH + gap; continue;
                }
                bool link = it.Id.StartsWith("~");
                bool prime = primaryFirst && i == 0;
                var row = Img(_menuGrid, "Row", _round, link ? new Color(0, 0, 0, 0) : prime ? Gold : new Color(0.1f, 0.13f, 0.2f, 0.98f));
                UiKit.Place(row, new Vector2(0.5f, 0.5f), new Vector2(0, y - h * 0.5f), new Vector2(link ? 420 : w, link ? 56 : h));
                row.GetComponent<Image>().raycastTarget = true;
                var btn = row.gameObject.AddComponent<Button>();
                var colors = btn.colors; colors.highlightedColor = new Color(1.2f, 1.2f, 1.3f); colors.pressedColor = new Color(0.7f, 0.85f, 1.2f); btn.colors = colors;
                string id = link ? it.Id.Substring(1) : it.Id;
                btn.onClick.AddListener(() => pick(id));
                bool val = !string.IsNullOrEmpty(it.Tag);
                var t = TextAt(row, new Vector2(0.5f, 0.5f), new Vector2(val ? -w * 0.5f + 30 + (w - 300) * 0.5f : 0, 0), new Vector2(val ? w - 300 : w - 40, h - 14),
                               link ? 24 : 34, val ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, null, link ? FontStyle.Normal : FontStyle.BoldAndItalic);
                t.text = link ? it.Title : it.Title.ToUpperInvariant(); t.color = prime ? Ink : link ? new Color(0.7f, 0.78f, 0.92f) : Color.white;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = link ? 24 : 34;
                if (val)
                {
                    var v = TextAt(row, new Vector2(1f, 0.5f), new Vector2(-30 - 120, 0), new Vector2(240, h - 14), 30, TextAnchor.MiddleRight, null, FontStyle.Bold);
                    v.text = it.Tag; v.color = Gold;
                }
                _cards.Add(row.gameObject);
                y -= (link ? 56 : h) + gap;
            }
        }

        void LayoutCards(IList<CardItem> items, Action<string> pick)
        {
            foreach (var c in _cards) Destroy(c);
            _cards.Clear();

            bool art = false; foreach (var it in items) if (it.Art != null) art = true;
            int n = items.Count;
            bool few = art && n <= 6;   // a playbook tab: bigger cards, at most two rows of three
            int cols = art ? (n > 15 ? 6 : few ? (n <= 4 ? Math.Max(2, n) : 3) : Math.Max(2, Math.Min(5, n))) : Math.Min(n, 4);
            int rows = (n + cols - 1) / cols;
            float cw = art ? (cols >= 6 ? 290 : few ? 380 : 316) : 360, ch = art ? (rows >= 3 ? 268 : few ? 330 : 300) : 170, gx = 18, gy = 18;
            float gridTop = rows * ch + (rows - 1) * gy;
            for (int i = 0; i < n; i++)
            {
                int r = i / cols, c = i % cols;
                int inRow = Math.Min(cols, n - r * cols);
                float x = (c - (inRow - 1) * 0.5f) * (cw + gx);
                float y = gridTop * 0.5f - r * (ch + gy) - ch * 0.5f;
                var it = items[i];
                var card = Img(_menuGrid, "Card", _round, new Color(0.1f, 0.13f, 0.2f, 0.98f));
                UiKit.Place(card, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(cw, ch));
                var img = card.GetComponent<Image>(); img.raycastTarget = true;
                var btn = card.gameObject.AddComponent<Button>();
                var colors = btn.colors; colors.highlightedColor = new Color(1.2f, 1.2f, 1.3f); colors.pressedColor = new Color(0.7f, 0.85f, 1.2f); btn.colors = colors;
                var id = it.Id;
                btn.onClick.AddListener(() => pick(id));
                var top = Img(card, "Accent", _round, Gold); UiKit.Place(top, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(cw - 24, 5), new Vector2(0.5f, 1f));
                if (it.Art != null)
                {
                    var field = Img(card, "Field", _round, new Color(0.07f, 0.24f, 0.12f, 1f));
                    UiKit.Place(field, new Vector2(0.5f, 1f), new Vector2(0, -14), new Vector2(cw - 20, ch - 96), new Vector2(0.5f, 1f));
                    var raw = UiKit.Raw(field, "Diagram", it.Art);
                    float side = Mathf.Min(cw - 28, ch - 104);
                    UiKit.Place(raw.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(side * 1.25f, side));
                    if (!string.IsNullOrEmpty(it.Tag))
                    {
                        bool star = it.Tag == "FEATURED" || it.Tag == "CLUTCH";   // career: plays built around your player stand out in gold
                        var tag = Img(field, "Tag", _round, star ? Gold : new Color(0, 0, 0, 0.55f)); UiKit.Place(tag, new Vector2(0, 1), new Vector2(8, -8), new Vector2(150, 30), new Vector2(0, 1));
                        var tt = TextAt(tag, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140, 26), 18, TextAnchor.MiddleCenter); tt.text = it.Tag;
                        if (star) tt.color = Ink;
                    }
                    var t = TextAt(card, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(cw - 20, 40), 32, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic); t.text = it.Title;
                    var s = TextAt(card, new Vector2(0.5f, 0f), new Vector2(0, 20), new Vector2(cw - 20, 28), 21, TextAnchor.MiddleCenter); s.text = it.Sub; s.color = new Color(0.75f, 0.82f, 0.95f);
                }
                else
                {
                    var t = TextAt(card, new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(cw - 24, 60), 40, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic); t.text = it.Title;
                    var s = TextAt(card, new Vector2(0.5f, 0.5f), new Vector2(0, -32), new Vector2(cw - 24, 40), 24, TextAnchor.MiddleCenter); s.text = it.Sub; s.color = new Color(0.75f, 0.82f, 0.95f);
                    s.resizeTextForBestFit = true; s.resizeTextMinSize = 15; s.resizeTextMaxSize = 24;
                    t.resizeTextForBestFit = true; t.resizeTextMinSize = 24; t.resizeTextMaxSize = 40;
                    if (!string.IsNullOrEmpty(it.Tag))
                    {
                        // a text card with a tag (the opponent wants a rematch): gold edge and a gold tag on top
                        card.GetComponent<Image>().color = new Color(0.2f, 0.17f, 0.06f, 0.98f);
                        var tag = Img(card, "Tag", _round, Gold); UiKit.Place(tag, new Vector2(0.5f, 1f), new Vector2(0, 18), new Vector2(220, 40), new Vector2(0.5f, 1f));
                        var tt = TextAt(tag, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210, 36), 26, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic); tt.text = it.Tag; tt.color = Ink;
                    }
                }
                _cards.Add(card.gameObject);
            }
        }

        // ------------------------------------------------------------ helpers

        static RectTransform Img(Transform parent, string name, Sprite sprite, Color c)
        {
            var rt = UiKit.Img(parent, name, sprite, c);
            var img = rt.GetComponent<Image>();
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return rt;
        }

        Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 size, int fontSize)
        {
            var holder = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, Vector2.zero, size);
            return UiKit.Label(holder, "", fontSize, Color.white);
        }

        static Text TextAt(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Vector2? pivot = null, FontStyle style = FontStyle.Bold)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size, pivot);
            return UiKit.Label(holder, "", fontSize, Color.white, align, style);
        }
    }
}
