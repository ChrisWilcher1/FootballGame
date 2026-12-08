using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Placeholder match HUD built at runtime: broadcast-style scorebug, big moment banners, small toasts,
    /// receiver markers over the field, and the play-call cards. The designed HUD replaces it in the visual slice.
    /// </summary>
    public sealed class MatchHud : MonoBehaviour
    {
        Canvas _canvas;
        Sprite _round, _circle;
        Text _home, _away, _homeScore, _awayScore, _down, _clock, _banner, _toast, _result, _hint;
        Image _homeBar, _awayBar, _possH, _possA;
        float _bannerT, _toastT;
        RectTransform _menu;
        readonly List<GameObject> _cards = new List<GameObject>();
        readonly RectTransform[] _markers = new RectTransform[3];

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
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            _round = UiKit.RoundRect(64, 14);
            _circle = UiKit.Circle(64);
            BuildScorebug();
            _banner = MakeText(_canvas.transform, "Banner", new Vector2(0.5f, 0.62f), new Vector2(1400, 160), 96);
            _toast = MakeText(_canvas.transform, "Toast", new Vector2(0.5f, 0.5f), new Vector2(900, 80), 48);
            _result = MakeText(_canvas.transform, "Result", new Vector2(0.5f, 0.8f), new Vector2(1200, 60), 36);
            _hint = MakeText(_canvas.transform, "Hint", new Vector2(0.5f, 0.1f), new Vector2(1400, 50), 30);
            _hint.color = new Color(1, 1, 1, 0.8f);
            for (int i = 0; i < 3; i++)
            {
                var m = Panel(_canvas.transform, "Marker" + i, _circle, MatchControls.TargetColors[i]);
                m.sizeDelta = new Vector2(54, 54);
                UiKit.Label(m, i == 2 ? "RB" : (i + 1).ToString(), 30, Color.white);
                m.gameObject.SetActive(false);
                _markers[i] = m;
            }
        }

        // ------------------------------------------------------------ scorebug

        void BuildScorebug()
        {
            var bug = Panel(_canvas.transform, "Scorebug", _round, new Color(0.04f, 0.06f, 0.1f, 0.88f));
            Anchor(bug, new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(980, 76));
            _homeBar = Panel(bug, "HomeBar", _round, Color.blue).GetComponent<Image>();
            Anchor(_homeBar.rectTransform, new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(210, 66));
            _awayBar = Panel(bug, "AwayBar", _round, Color.red).GetComponent<Image>();
            Anchor(_awayBar.rectTransform, new Vector2(0, 0.5f), new Vector2(330, 0), new Vector2(210, 66));
            _home = TextIn(_homeBar.rectTransform, new Vector2(-30, 0), new Vector2(120, 60), 36);
            _homeScore = TextIn(_homeBar.rectTransform, new Vector2(60, 0), new Vector2(80, 60), 44);
            _away = TextIn(_awayBar.rectTransform, new Vector2(-30, 0), new Vector2(120, 60), 36);
            _awayScore = TextIn(_awayBar.rectTransform, new Vector2(60, 0), new Vector2(80, 60), 44);
            _possH = Panel(_homeBar.rectTransform, "PossH", _circle, Color.yellow).GetComponent<Image>();
            Anchor(_possH.rectTransform, new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(14, 14));
            _possA = Panel(_awayBar.rectTransform, "PossA", _circle, Color.yellow).GetComponent<Image>();
            Anchor(_possA.rectTransform, new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(14, 14));
            _down = TextIn(bug, new Vector2(170, 0), new Vector2(330, 60), 34);
            _clock = TextIn(bug, new Vector2(400, 0), new Vector2(160, 60), 38);
        }

        public void SetScore(string home, string away, Color homeC, Color awayC, int hs, int @as, int poss, string down, string clock)
        {
            _home.text = home; _away.text = away; _homeScore.text = hs.ToString(); _awayScore.text = @as.ToString();
            _homeBar.color = homeC; _awayBar.color = awayC;
            _possH.enabled = poss == 0; _possA.enabled = poss == 1;
            _down.text = down; _clock.text = clock;
        }

        public void Banner(string text, float secs = 1.6f) { if (string.IsNullOrEmpty(text)) return; _banner.text = text; _bannerT = secs; }
        public void Toast(string text, float secs = 1.0f) { if (string.IsNullOrEmpty(text)) return; _toast.text = text; _toastT = secs; }
        public void Result(string text) { _result.text = text; }
        public void Hint(string text) { _hint.text = text; }

        /// <summary>Puts a receiver marker over a world position (or hides it).</summary>
        public void Marker(int i, Camera cam, Vector3 world, bool show)
        {
            var m = _markers[i];
            if (!show || cam == null) { if (m.gameObject.activeSelf) m.gameObject.SetActive(false); return; }
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) { m.gameObject.SetActive(false); return; }
            if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
            m.position = sp;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _bannerT -= dt; _toastT -= dt;
            Fade(_banner, _bannerT, 0.35f);
            Fade(_toast, _toastT, 0.25f);
        }

        static void Fade(Text t, float left, float fade)
        {
            var c = t.color; c.a = Mathf.Clamp01(left / fade); t.color = c;
            float s = left > 0 ? 1f + Mathf.Max(0, left - 1.2f) * 0.1f : 1f;
            t.rectTransform.localScale = Vector3.one * s;
        }

        // ------------------------------------------------------------ menus

        public bool MenuOpen => _menu != null && _menu.gameObject.activeSelf;

        public void HideMenu() { if (_menu != null) _menu.gameObject.SetActive(false); }

        /// <summary>Shows a grid of play cards. items: (title, subtitle, id).</summary>
        public void ShowMenu(string header, IList<(string title, string sub, string id)> items, Action<string> pick)
        {
            if (_menu == null)
            {
                _menu = Panel(_canvas.transform, "Menu", _round, new Color(0.02f, 0.03f, 0.06f, 0.82f));
                Anchor(_menu, new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(1640, 760));
            }
            _menu.gameObject.SetActive(true);
            foreach (var c in _cards) Destroy(c);
            _cards.Clear();
            var h = TextIn(_menu, new Vector2(0, 330), new Vector2(1500, 70), 44);
            h.text = header; _cards.Add(h.gameObject);
            int cols = 5;
            float cw = 300, ch = 150, gx = 14, gy = 16;
            for (int i = 0; i < items.Count; i++)
            {
                int r = i / cols, c = i % cols;
                int inRow = Math.Min(cols, items.Count - r * cols);
                float x = (c - (inRow - 1) * 0.5f) * (cw + gx);
                float y = 210 - r * (ch + gy);
                var card = Panel(_menu, "Card", _round, new Color(0.12f, 0.2f, 0.36f, 0.95f));
                Anchor(card, new Vector2(0.5f, 0.5f), new Vector2(x, y - ch * 0.5f + 20), new Vector2(cw, ch));
                var img = card.GetComponent<Image>(); img.raycastTarget = true; img.type = Image.Type.Sliced;
                var btn = card.gameObject.AddComponent<Button>();
                var id = items[i].id;
                btn.onClick.AddListener(() => pick(id));
                var t = TextIn(card, new Vector2(0, 22), new Vector2(cw - 20, 60), 36); t.text = items[i].title;
                var s = TextIn(card, new Vector2(0, -32), new Vector2(cw - 20, 40), 24); s.text = items[i].sub; s.color = new Color(0.8f, 0.86f, 1f);
                _cards.Add(card.gameObject);
            }
        }

        // ------------------------------------------------------------ helpers

        RectTransform Panel(Transform parent, string name, Sprite sprite, Color c)
        {
            var rt = UiKit.Img(parent, name, sprite, c);
            rt.GetComponent<Image>().type = Image.Type.Sliced;
            return rt;
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 size, int fontSize)
        {
            var holder = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            Anchor(holder, anchor, Vector2.zero, size);
            var t = UiKit.Label(holder, "", fontSize, Color.white);
            return t;
        }

        Text TextIn(RectTransform parent, Vector2 pos, Vector2 size, int fontSize)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            Anchor(holder, new Vector2(0.5f, 0.5f), pos, size);
            return UiKit.Label(holder, "", fontSize, Color.white);
        }
    }
}
