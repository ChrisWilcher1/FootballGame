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
            _root = UiKit.SetupCanvas(go);   // everything else stays inside the safe area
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
            string who = AccountService.Problem != null ? "OFFLINE RIGHT NOW  ·  EVERYTHING ELSE STILL WORKS"
                : !AccountService.Ready ? "CONNECTING…"
                : AccountService.LinkedCount == 0 ? "PLAYING AS A GUEST  ·  SIGN IN TO KEEP YOUR PLAYER ON ANY PHONE"
                : "SIGNED IN  ·  YOUR PLAYER FOLLOWS YOU TO ANY PHONE";
            Label(_page, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(1600, 40), 28, who, Soft, FontStyle.BoldAndItalic);

            // one branded button per way to sign in, available ones first
            var providers = new System.Collections.Generic.List<Provider>((Provider[])Enum.GetValues(typeof(Provider)));
            providers.Sort((x, y) => Rank(x).CompareTo(Rank(y)));
            for (int i = 0; i < providers.Count; i++) Row(_page, providers[i], i);

            if (!string.IsNullOrEmpty(AccountService.LastMessage))
                Label(_page, new Vector2(0.5f, 0f), new Vector2(0, 190), new Vector2(1500, 40), 28, AccountService.LastMessage, AccountService.Busy ? Soft : Gold);
            Button(_page, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, Close);
            if (AccountService.Ready && AccountService.LinkedCount > 0)
                Button(_page, new Vector2(0.5f, 0f), new Vector2(0, 72), new Vector2(340, 84), "SIGN OUT", 36, new Color(0.45f, 0.14f, 0.16f, 0.95f), AccountService.SignOut);
            if (AccountService.Ready)
                Label(_page, new Vector2(1f, 0f), new Vector2(-220, 40), new Vector2(380, 30), 18, "PLAYER ID " + Short(AccountService.PlayerId), new Color(1, 1, 1, 0.35f), FontStyle.Normal);
        }

        static int Rank(Provider p) => (AccountService.Unavailable(p) == null || AccountService.IsLinked(p) ? 0 : 10) + (int)p;

        // brand colors: Apple black, Google white, Facebook blue, Game Center white, Unity near-black
        static Color Face(Provider p) => p == Provider.Apple ? Color.black : p == Provider.Facebook ? new Color(0.094f, 0.467f, 0.949f)
            : p == Provider.Unity ? new Color(0.13f, 0.13f, 0.14f) : Color.white;
        static Color Words(Provider p) => p == Provider.Google || p == Provider.GameCenter ? new Color(0.12f, 0.12f, 0.12f) : Color.white;
        static string Verb(Provider p) => p == Provider.Facebook ? "Continue with Facebook" : p == Provider.GameCenter ? "Sign in with Game Center"
            : p == Provider.Apple ? "Sign in with Apple" : p == Provider.Google ? "Sign in with Google" : "Sign in with Unity";
        static string LogoName(Provider p) => p == Provider.GameCenter ? "gamecenter" : p.ToString().ToLowerInvariant();

        static readonly System.Collections.Generic.Dictionary<string, Sprite> _logos = new System.Collections.Generic.Dictionary<string, Sprite>();
        static Sprite Logo(Provider p)
        {
            string n = LogoName(p);
            if (_logos.TryGetValue(n, out var s)) return s;
            var t = Resources.Load<Texture2D>("SignIn/" + n);
            s = t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100) : null;
            _logos[n] = s;
            return s;
        }

        void Row(RectTransform page, Provider p, int i)
        {
            bool linked = AccountService.IsLinked(p);
            string why = AccountService.Unavailable(p);
            bool can = why == null && !linked && AccountService.Ready && !AccountService.Busy;
            bool soon = why != null && !linked;
            float y = -270 - i * 112;
            var btn = Img(page, "Sign" + p, _round, Face(p));
            UiKit.Place(btn, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(820, 96));
            if (soon) btn.GetComponent<Image>().color = Color.Lerp(Face(p), new Color(0.06f, 0.075f, 0.12f), Face(p).grayscale > 0.5f ? 0.8f : 0.55f);   // light faces dim further so the dimmed white words stay readable
            var lg = Logo(p);
            if (lg != null)
            {
                var li = Img(btn, "Logo", lg, soon ? new Color(1, 1, 1, 0.45f) : Color.white);
                UiKit.Place(li, new Vector2(0f, 0.5f), new Vector2(64, 0), new Vector2(56, 56));
                li.GetComponent<Image>().preserveAspect = true;
            }
            var words = soon ? new Color(1, 1, 1, 0.5f) : Words(p);
            var t = Label(btn, new Vector2(0.5f, 0.5f), new Vector2(-20, 0), new Vector2(560, 60), 34, Verb(p), words, FontStyle.Bold, TextAnchor.MiddleCenter);
            t.GetComponent<Shadow>().enabled = false;
            if (linked)
            {
                var tag = Img(btn, "Linked", _round, new Color(0.18f, 0.6f, 0.3f)); UiKit.Place(tag, new Vector2(1f, 0.5f), new Vector2(-90, 0), new Vector2(140, 44));
                Label(tag, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130, 40), 20, "SIGNED IN", Color.white, FontStyle.BoldAndItalic);
                if (AccountService.Ready && !AccountService.Busy)
                    Button(page, new Vector2(0.5f, 1f), new Vector2(560, y), new Vector2(220, 88), "REMOVE", 28, Btn, () => AccountService.Unlink(p));
            }
            else if (soon)
            {
                var tag = Img(btn, "Soon", _round, new Color(1, 1, 1, 0.12f)); UiKit.Place(tag, new Vector2(1f, 0.5f), new Vector2(-100, 0), new Vector2(170, 44));
                Label(tag, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160, 40), 20, why == "IPHONE ONLY" ? "ON IPHONE" : "COMING SOON", new Color(1, 1, 1, 0.7f), FontStyle.BoldAndItalic);
            }
            if (can || soon)
            {
                var img = btn.GetComponent<Image>(); img.raycastTarget = true;
                btn.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                {
                    if (can) AccountService.Use(p);
                    else AccountService.Say(why == "IPHONE ONLY" ? AccountService.Name(p) + " SIGN-IN WORKS ON IPHONE AND IPAD" : AccountService.Name(p) + " SIGN-IN IS COMING IN A LATER UPDATE");
                });
            }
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
