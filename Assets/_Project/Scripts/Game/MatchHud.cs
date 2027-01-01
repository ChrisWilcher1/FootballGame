using System;
using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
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
    /// Everything drawn over the field, in the menus' steel: a scorebug with team logos, possession, clock and
    /// down-and-distance; banners in the team's colors; toasts; receiver markers. The menus of a match are in
    /// MatchHud.Menus, its biggest moments in MatchHud.Moments.
    /// </summary>
    public sealed partial class MatchHud : MonoBehaviour
    {
        static readonly Color Ink = new Color(0.071f, 0.078f, 0.09f, 0.94f);
        static readonly Color Panel2 = new Color(0.17f, 0.19f, 0.21f, 1f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.41f);

        Canvas _canvas;
        Sprite _circle;
        Text _home, _away, _homeScore, _awayScore, _down, _clock, _half, _banner, _bannerSub, _toast, _result, _hint;
        RectTransform _bannerSubPlate;
        CanvasGroup _bannerFade, _toastFade;
        Image _homeLogo, _awayLogo;
        Graphic _homeBlock, _awayBlock, _possH, _possA, _bannerBar, _downBg;
        RectTransform _bannerRt, _toastRt, _pauseBtn, _safe;
        float _bannerT, _bannerDur = 1, _toastT, _scoreFlashH, _scoreFlashA;
        int _lastH = -1, _lastA = -1;
        readonly RectTransform[] _markers = new RectTransform[3];
        TeamStyle _hs, _as;
        readonly MenuStyle _style = new MenuStyle();
        TeamStyle _ball;   // the side with the ball: a banner wears its colors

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
            _circle = UiKit.Circle(64);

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
                MenuStyle.Dress(UiKit.Label(inner, i == 2 ? "RB" : (i + 1).ToString(), 30, i == 1 ? Ink : Color.white), FontStyle.BoldAndItalic);
                m.gameObject.SetActive(false);
                _markers[i] = m;
            }
            // pause
            _pauseBtn = MenuStyle.Steel(_safe, "Pause", 16, 3);
            UiKit.Place(_pauseBtn, new Vector2(1, 1), new Vector2(-70, -60), new Vector2(76, 76));
            for (int k = -1; k <= 1; k += 2)
            {
                var bar = Chip(_pauseBtn, "Bar", Color.white);
                UiKit.Place(bar, new Vector2(0.5f, 0.5f), new Vector2(k * 10, 0), new Vector2(11, 32));
            }
            _pauseBtn.GetComponent<Graphic>().raycastTarget = true;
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
            UiKit.Fill(Chip(bug, "Shadow", new Color(0, 0, 0, 0.35f), 20), -6, -8, -6, -2);
            UiKit.Fill(MenuStyle.Steel(bug, "Bg", 18, 4));

            for (int s = 0; s < 2; s++)
            {
                var blk = Chip(bug, s == 0 ? "Home" : "Away", Color.white, 14);
                UiKit.Place(blk, new Vector2(0, 0.5f), new Vector2(s == 0 ? 5 : 298, 0), new Vector2(290, 68), new Vector2(0, 0.5f));
                // Dec 18 (Chris): the team's logo, big, rather than just its initials; it rides a little proud of the bar
                var logo = Img(blk, "Logo", null, Color.white); UiKit.Place(logo, new Vector2(0, 0.5f), new Vector2(50, 2), new Vector2(88, 88));
                var abbr = TextAt(blk, new Vector2(0, 0.5f), new Vector2(102, 0), new Vector2(110, 56), 40, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), FontStyle.BoldAndItalic);
                var scoreBg = Chip(blk, "ScoreBg", new Color(0, 0, 0, 0.42f)); UiKit.Place(scoreBg, new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(72, 56), new Vector2(1, 0.5f));
                var score = TextAt(scoreBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72, 56), 48, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
                var poss = Chip(blk, "Poss", Gold); UiKit.Place(poss, new Vector2(0f, 0f), new Vector2(98, 5), new Vector2(104, 6), new Vector2(0f, 0f));   // under the letters of the side with the ball
                if (s == 0) { _homeBlock = blk.GetComponent<Graphic>(); _homeLogo = logo.GetComponent<Image>(); _home = abbr; _homeScore = score; _possH = poss.GetComponent<Graphic>(); }
                else { _awayBlock = blk.GetComponent<Graphic>(); _awayLogo = logo.GetComponent<Image>(); _away = abbr; _awayScore = score; _possA = poss.GetComponent<Graphic>(); }
                // the timeout light over the letters: gold while the team has one, dark once it's used
                var to = Chip(blk, "Timeout", Gold); UiKit.Place(to, new Vector2(0f, 1f), new Vector2(104, -5), new Vector2(44, 6), new Vector2(0f, 1f));
                if (s == 0) _toH = to.GetComponent<Graphic>(); else _toA = to.GetComponent<Graphic>();
            }
            var clockBg = Chip(bug, "ClockBg", Panel2);
            UiKit.Place(clockBg, new Vector2(0, 0.5f), new Vector2(594, 0), new Vector2(200, 64), new Vector2(0, 0.5f));
            _half = TextAt(clockBg, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(60, 50), 26, TextAnchor.MiddleLeft, new Vector2(0, 0.5f));
            _half.color = new Color(0.76f, 0.8f, 0.82f);
            _clock = TextAt(clockBg, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(130, 56), 42, TextAnchor.MiddleRight, new Vector2(1, 0.5f), FontStyle.BoldAndItalic);
            var downBg = Chip(bug, "DownBg", Panel2, 12);
            UiKit.Place(downBg, new Vector2(0, 0.5f), new Vector2(800, 0), new Vector2(374, 64), new Vector2(0, 0.5f));
            _downBg = downBg.GetComponent<Graphic>();
            _down = TextAt(downBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(350, 56), 34, TextAnchor.MiddleCenter);
        }

        public void SetTeams(TeamStyle home, TeamStyle away)
        {
            _hs = home; _as = away; _ball = home;
            MenuStyle.Wear(_homeBlock, home, 14, 0);
            MenuStyle.Wear(_awayBlock, away, 14, 0);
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
            _downBg.color = redZone ? new Color(0.6f, 0.05f, 0.11f, 1f) : Panel2;
            _ball = poss == 0 && _hs != null ? _hs : _as != null ? _as : _ball;
        }

        // ------------------------------------------------------------ banners and toasts

        void BuildBanner()
        {
            _bannerRt = new GameObject("Banner", typeof(RectTransform)).GetComponent<RectTransform>();
            _bannerRt.SetParent(_canvas.transform, false);
            UiKit.Place(_bannerRt, new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(1240, 150));
            _bannerBar = MenuStyle.Steel(_bannerRt, "Bar", 34, 6).GetComponent<Graphic>();
            UiKit.Fill(_bannerBar.rectTransform);
            _banner = TextAt(_bannerRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1140, 120), 104, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            _banner.GetComponent<Shadow>().effectDistance = new Vector2(4, -4);
            var sub = _bannerSubPlate = Chip(_bannerRt, "SubPlate", new Color(0.03f, 0.035f, 0.04f, 0.9f)); UiKit.Place(sub, new Vector2(0.5f, 0f), new Vector2(0, -30), new Vector2(900, 44));
            _bannerSub = TextAt(sub, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880, 40), 28, TextAnchor.MiddleCenter);
            _bannerFade = _bannerRt.gameObject.AddComponent<CanvasGroup>(); _bannerFade.blocksRaycasts = false;
            _bannerRt.gameObject.SetActive(false);

            _toastRt = new GameObject("Toast", typeof(RectTransform)).GetComponent<RectTransform>();
            _toastRt.SetParent(_canvas.transform, false);
            UiKit.Place(_toastRt, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(560, 72));
            UiKit.Fill(MenuStyle.Steel(_toastRt, "Bg", 18, 3));
            _toast = TextAt(_toastRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160, 60), 46, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            _toastFade = _toastRt.gameObject.AddComponent<CanvasGroup>(); _toastFade.blocksRaycasts = false;
            _toastRt.gameObject.SetActive(false);
        }

        /// <summary>Takes a banner down at once (a replay starting shouldn't play under the last play's banner).</summary>
        public void ClearBanner() { _bannerT = 0; if (_bannerRt != null) _bannerRt.gameObject.SetActive(false); EndTouchdown(); }

        public void Banner(string text, float secs = 1.6f, string sub = null)
        {
            if (string.IsNullOrEmpty(text) || MenuOpen) return;   // never on top of a menu's cards
            _banner.text = text; _bannerSub.text = sub ?? "";
            _bannerT = _bannerDur = secs;
            _bannerSubPlate.gameObject.SetActive(!string.IsNullOrEmpty(sub));
            _bannerSubPlate.sizeDelta = new Vector2(Mathf.Min(1200, _bannerSub.preferredWidth + 56), 44);
            _bannerRt.sizeDelta = new Vector2(Mathf.Clamp(_banner.preferredWidth + 170, 620, 1240), 150);
            if (_ball != null) MenuStyle.Wear(_bannerBar, _ball, 34, 6);
            _bannerRt.gameObject.SetActive(true);
        }

        public void Toast(string text, float secs = 1.0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toast.text = text; _toastT = secs;
            _toastRt.sizeDelta = new Vector2(Mathf.Clamp(_toast.preferredWidth + 80, 300, 1240), 72);
            _toastRt.gameObject.SetActive(true);
        }

        Graphic _resultPlate;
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
                var plate = Chip(holder, "Plate", new Color(0.03f, 0.04f, 0.08f, 0.82f));
                plate.SetAsFirstSibling();
                _resultPlate = plate.GetComponent<Graphic>();
            }
            bool on = !string.IsNullOrEmpty(text);
            _resultPlate.gameObject.SetActive(on);
            if (on) UiKit.Place(_resultPlate.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Mathf.Min(1300, _result.preferredWidth + 56), 54));
        }
        Graphic _hintPlate;
        /// <summary>The coach's one-line tip, on a dark plate so it reads over yard numbers and name tags.</summary>
        public void Hint(string text)
        {
            if (_hint.text == text) return;
            _hint.text = text;
            if (_hintPlate == null)
            {
                var holder = (RectTransform)_hint.transform.parent;
                var plate = Chip(holder, "Plate", new Color(0.03f, 0.04f, 0.08f, 0.8f));
                plate.SetAsFirstSibling();
                _hintPlate = plate.GetComponent<Graphic>();
            }
            bool on = !string.IsNullOrEmpty(text);
            _hintPlate.gameObject.SetActive(on);
            if (on) UiKit.Place(_hintPlate.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Mathf.Min(1300, _hint.preferredWidth + 48), 42));
        }

        RectTransform _playClockRoot; Text _playClock;
        /// <summary>
        /// Head-to-head play clock / forfeit warning, top middle and above every menu (the playbook is open while it runs).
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
                var over = _playClockRoot.gameObject.AddComponent<Canvas>(); over.overrideSorting = true; over.sortingOrder = MenuOrder + 1;
                var plate = MenuStyle.Steel(_playClockRoot, "Plate", 14, 3);
                UiKit.Place(plate, new Vector2(0.5f, 1f), new Vector2(0, -56), new Vector2(360, 64));
                _playClock = TextAt(plate, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(350, 60), 30, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            }
            _playClockRoot.gameObject.SetActive(on);
            if (!on) return;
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
                var tag = Chip(m, "YouTag", Gold); UiKit.Place(tag, new Vector2(0.5f, 1f), new Vector2(0, 26), new Vector2(70, 28));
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
                _ltg = Chip(_canvas.transform, "LineToGain", yellow);
                _ltg.sizeDelta = new Vector2(250, 40);
                _ltg.anchorMin = _ltg.anchorMax = new Vector2(0.5f, 0.5f);
                _ltg.pivot = new Vector2(0.5f, 0.5f);
                var ink = Chip(_ltg, "Ink", Ink); UiKit.Fill(ink, 3, 3, 3, 3);
                var bar = Chip(_ltg, "Bar", yellow); UiKit.Place(bar, new Vector2(0, 0.5f), new Vector2(3, 0), new Vector2(10, 34), new Vector2(0, 0.5f));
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
        Graphic _popBg;
        float _popT;

        /// <summary>A small gold name tag that floats over your career player (or hides).</summary>
        public void StarTag(Camera cam, Vector3 world, string text, bool show)
        {
            if (_star == null)
            {
                _star = Chip(_canvas.transform, "StarTag", new Color(0, 0, 0, 0.55f));
                _star.sizeDelta = new Vector2(190, 34);
                _star.pivot = new Vector2(0.5f, 0f);
                var edge = Chip(_star, "Edge", Gold); UiKit.Place(edge, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(190, 4), new Vector2(0.5f, 0f));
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
        readonly List<Graphic> _rtagEdge = new List<Graphic>();

        /// <summary>
        /// A small rating tag under player i's feet: position and position overall on top, his key rating below.
        /// The edge is the team's color, gold when it is the player you control.
        /// </summary>
        public void RatingTag(int i, Camera cam, Vector3 world, string top, string sub, Color edge, bool show)
        {
            while (_rtags.Count <= i)
            {
                var t = Chip(_canvas.transform, "RatingTag", new Color(0.02f, 0.03f, 0.06f, 0.72f));
                t.sizeDelta = new Vector2(104, 50);
                t.pivot = new Vector2(0.5f, 1f);
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
                var e = Chip(t, "Edge", Color.white); UiKit.Place(e, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(104, 4), new Vector2(0.5f, 1f));
                var a = TextAt(t, new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(100, 24), 20, TextAnchor.MiddleCenter);
                var b = TextAt(t, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(100, 20), 15, TextAnchor.MiddleCenter, null, FontStyle.Normal);
                b.color = new Color(0.8f, 0.86f, 0.96f);
                t.SetAsFirstSibling();   // under the menus, banners and buttons
                t.gameObject.SetActive(false);
                _rtags.Add(t); _rtagTop.Add(a); _rtagSub.Add(b); _rtagEdge.Add(e.GetComponent<Graphic>());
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
                _popBg = Chip(_pop, "Bg", new Color(Gold.r * 0.9f, Gold.g * 0.75f, 0.05f, 0.92f)).GetComponent<Graphic>();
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
                // it lands big and springs into place, then flies off to the right
                float outK = Mathf.Clamp01(_bannerT / 0.22f), size = Mathf.LerpUnclamped(1.7f, 1f, MenuMotion.Bounce(age / 0.3f));
                _bannerRt.localScale = new Vector3(size, size, 1f);
                _bannerRt.anchoredPosition = new Vector2(MenuMotion.EaseIn(1f - outK) * 900f, 0f);
                _bannerFade.alpha = Mathf.Clamp01(age / 0.08f) * outK;
                if (_bannerT <= 0) _bannerRt.gameObject.SetActive(false);
            }
            if (_toastRt.gameObject.activeSelf)
            {
                _toastT -= dt;
                float k = Mathf.Clamp01(_toastT / 0.25f);
                _toastRt.localScale = Vector3.one * (1f + Mathf.Max(0, _toastT - 0.8f) * 0.6f);
                _toastFade.alpha = k;
                if (_toastT <= 0) _toastRt.gameObject.SetActive(false);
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

        // ------------------------------------------------------------ helpers

        static RectTransform Chip(Transform parent, string name, Color c, float cut = 9f) => MenuStyle.Chip(parent, name, c, cut);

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
            return MenuStyle.Dress(UiKit.Label(holder, "", fontSize, Color.white), FontStyle.Bold);
        }

        static Text TextAt(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Vector2? pivot = null, FontStyle style = FontStyle.Bold)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size, pivot);
            return MenuStyle.Dress(UiKit.Label(holder, "", fontSize, Color.white, align, style), style);
        }
    }
}
