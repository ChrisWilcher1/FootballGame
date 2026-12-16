using System;
using FootballGame.Game;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Online
{
    /// <summary>
    /// ACCOUNT on the title screen: who you're playing as, and one row per way to sign in (Game Center, Apple,
    /// Google, Facebook, Unity account) with SIGN IN or REMOVE, plus SIGN OUT. Rows that need setup outside the
    /// game say what they need instead of a button.
    /// </summary>
    public sealed class AccountScreen : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);
        static readonly Color Panel = new Color(0.06f, 0.075f, 0.12f, 0.97f);
        static readonly Color Btn = new Color(0.12f, 0.15f, 0.22f, 0.95f);
        static readonly Color Soft = new Color(0.78f, 0.84f, 0.95f);
        static readonly Color Green = new Color(0.3f, 0.85f, 0.45f);

        public Action OnClose;
        Canvas _canvas;
        RectTransform _root, _page;
        Sprite _round, _slant, _fade;
        bool _dirty = true;

        public static void Open(GameObject host, Action onClose)
        {
            var s = host.AddComponent<AccountScreen>();
            s.OnClose = onClose;
        }

        void Start()
        {
            var go = new GameObject("AccountCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 96;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            _round = UiKit.RoundRect(64, 16); _slant = UiKit.Slant(512, 96, 0.35f); _fade = UiKit.Fade(64, false);
            _root = go.GetComponent<RectTransform>();
            UiKit.Fill(Img(_root, "Dim", _fade, new Color(0.01f, 0.02f, 0.04f, 0.95f)));
            UiKit.Fill(Img(_root, "Dim2", null, new Color(0.01f, 0.02f, 0.04f, 0.6f)));
            AccountService.Changed += MarkDirty;
        }

        void OnDestroy() => AccountService.Changed -= MarkDirty;
        void MarkDirty() => _dirty = true;

        void Update()
        {
            if (!_dirty) return;
            _dirty = false;
            Build();
        }

        void Build()
        {
            if (_page != null) Destroy(_page.gameObject);
            _page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
            _page.SetParent(_root, false);
            UiKit.Fill(_page);

            Label(_page, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(1400, 120), 96, "ACCOUNT", Color.white, FontStyle.BoldAndItalic);
            var bar = Img(_page, "Bar", _slant, Gold); UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(520, 8));
            string who = AccountService.Problem != null ? AccountService.Problem.ToUpperInvariant() + "  ·  EVERYTHING ELSE WORKS OFFLINE"
                : !AccountService.Ready ? "SIGNING IN…"
                : "PLAYER " + Short(AccountService.PlayerId) + (AccountService.LinkedCount == 0 ? "  ·  GUEST: SIGN IN TO KEEP YOUR PLAYER ON A NEW PHONE" : "");
            Label(_page, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(1600, 40), 28, who, Soft, FontStyle.BoldAndItalic);

            var list = Img(_page, "List", _round, Panel); UiKit.Place(list, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1240, 600));
            var providers = (Provider[])Enum.GetValues(typeof(Provider));
            for (int i = 0; i < providers.Length; i++) Row(list, providers[i], i);

            if (!string.IsNullOrEmpty(AccountService.LastMessage))
                Label(_page, new Vector2(0.5f, 0f), new Vector2(0, 190), new Vector2(1500, 40), 28, AccountService.LastMessage, AccountService.Busy ? Soft : Gold);
            Button(_page, new Vector2(0.5f, 0f), new Vector2(-200, 80), new Vector2(340, 84), "BACK", 40, Btn, Close);
            if (AccountService.Ready && AccountService.LinkedCount > 0)
                Button(_page, new Vector2(0.5f, 0f), new Vector2(200, 80), new Vector2(340, 84), "SIGN OUT", 36, new Color(0.45f, 0.14f, 0.16f, 0.95f), AccountService.SignOut);
        }

        void Row(RectTransform list, Provider p, int i)
        {
            float y = -70 - i * 112;
            var row = Img(list, "Row" + i, _round, new Color(1, 1, 1, i % 2 == 0 ? 0.05f : 0.02f));
            UiKit.Place(row, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(1180, 100));
            Label(row, new Vector2(0f, 0.5f), new Vector2(250, 0), new Vector2(440, 60), 40, AccountService.Name(p), Color.white, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft);
            bool linked = AccountService.IsLinked(p);
            string why = AccountService.Unavailable(p);
            string state = linked ? "LINKED" : why ?? "NOT LINKED";
            Label(row, new Vector2(0.5f, 0.5f), new Vector2(90, 0), new Vector2(400, 50), why != null && !linked ? 22 : 28, state, linked ? Green : why != null ? new Color(1f, 0.6f, 0.45f) : Soft);
            if (AccountService.Busy || !AccountService.Ready) return;
            if (linked) Button(row, new Vector2(1f, 0.5f), new Vector2(-150, 0), new Vector2(260, 74), "REMOVE", 30, Btn, () => AccountService.Unlink(p));
            else if (why == null) Button(row, new Vector2(1f, 0.5f), new Vector2(-150, 0), new Vector2(260, 74), "SIGN IN", 32, Gold, () => AccountService.Use(p), Ink);
        }

        static string Short(string id) => string.IsNullOrEmpty(id) ? "—" : id.Length > 8 ? id.Substring(0, 8).ToUpperInvariant() : id.ToUpperInvariant();

        void Close()
        {
            OnClose?.Invoke();
            Destroy(_canvas.gameObject);
            Destroy(this);
        }

        // ------------------------------------------------------------------ widgets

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

        static Text Label(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, string text, Color color, FontStyle style = FontStyle.Bold, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size);
            return UiKit.Label(holder, text, fontSize, color, align, style);
        }
    }
}
