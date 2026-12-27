using System;
using System.Collections.Generic;
using FootballGame.Game;
using FootballGame.Game.Menu;
using UnityEngine;

namespace FootballGame.Online
{
    /// <summary>
    /// The profile page: who you're playing as and how you're doing, and a button per way to sign in (Game Center, Apple,
    /// Google, Facebook, Unity account), which becomes REMOVE once it is linked. A way that needs setup outside the game
    /// says so when it is tapped.
    /// </summary>
    public sealed class AccountScreen : MonoBehaviour
    {
        public Action OnClose;
        MenuPages _pages;
        bool _dirty;

        public static void Open(GameObject host, Action onClose) => host.AddComponent<AccountScreen>().OnClose = onClose;

        void Start()
        {
            _pages = MenuPages.Open(transform, "AccountCanvas", 96);
            AccountService.Changed += MarkDirty;
            Show();
        }

        void OnDestroy() => AccountService.Changed -= MarkDirty;
        void MarkDirty() => _dirty = true;
        void Update() { if (_dirty) Show(); }

        void Show()
        {
            _dirty = false;
            _pages.Go(new MenuSheet("Profile", 1, Build, Close));
        }

        static bool SignedIn => AccountService.Ready && AccountService.LinkedCount > 0;

        void Build(MenuSheet p)
        {
            var style = p.Style;
            p.Head("PROFILE");
            var you = p.Box(0, 124, 480, 548);
            style.Figure(you, 5, 5, 470, 538);
            style.Name(you, 32, 398, 420, Rivals.MyName.Length > 0 ? Rivals.MyName : SignedIn ? "PLAYER" : "GUEST PLAYER", 54);
            style.Words(you, 33, 454, 420, 34, SignedIn ? "Your player follows you to any phone" : "Your team and career live on this phone only", 25, MenuTone.Soft);
            if (AccountService.Ready) style.Words(you, 33, 490, 420, 30, "Player ID " + Short(AccountService.PlayerId), 22, MenuTone.Dim);

            var box = p.Box(504, 124, 836, 412);
            style.Name(box, 32, 22, 560, SignedIn ? "SIGNED IN" : "KEEP YOUR PROGRESS", 44);
            style.Words(box, 33, 66, 770, 32, Line(out var tone), 25, tone);
            if (SignedIn) style.Button(box, 634, 14, 180, 60, "SIGN OUT", MenuTone.Plain, AccountService.SignOut, 28);

            // the ways that work here come first, the first of them the widest
            var providers = new List<Provider>((Provider[])Enum.GetValues(typeof(Provider)));
            providers.Sort((x, y) => Rank(x).CompareTo(Rank(y)));
            for (int i = 0; i < providers.Count; i++)
                if (i == 0) Way(p, box, providers[i], 32, 112, 772, 88);
                else Way(p, box, providers[i], 32 + (i - 1) % 2 * 392, 212 + (i - 1) / 2 * 90, 380, 80);

            Fact(p, 0, "Head-to-head", Record());
            var career = CareerSession.Load();
            Fact(p, 1, "Career", career != null ? "SEASON " + career.Season : "NOT STARTED");
            string power = TeamMode.Status?.Invoke();
            Fact(p, 2, "Team Power", power != null ? power.Replace("Team Power ", "") : "NO TEAM YET");
        }

        /// <summary>What just happened, or how things stand.</summary>
        static string Line(out MenuTone tone)
        {
            tone = MenuTone.Soft;
            if (!string.IsNullOrEmpty(AccountService.LastMessage)) { if (!AccountService.Busy) tone = MenuTone.Plain; return MenuWords.Plain(AccountService.LastMessage); }
            return AccountService.Problem != null ? "Offline right now. Everything else still works."
                : !AccountService.Ready ? "Connecting…"
                : SignedIn ? "Add another way to sign in, or remove one."
                : "Sign in to link this player to you, not just to this phone.";
        }

        /// <summary>Every head-to-head game, against friends and strangers.</summary>
        static string Record()
        {
            int w = Rivals.All.Quick.W, l = Rivals.All.Quick.L, t = Rivals.All.Quick.T;
            foreach (var r in Rivals.All.List) { w += r.W; l += r.L; t += r.T; }
            return w + l + t == 0 ? "NO GAMES YET" : $"{w}-{l}" + (t > 0 ? $"-{t}" : "");
        }

        void Fact(MenuSheet p, int i, string what, string value)
        {
            var b = p.Box(504 + i * 284, 552, 268, 120);
            p.Style.Words(b, 24, 16, 220, 32, what, 25, MenuTone.Soft);
            p.Style.Name(b, 23, 54, 224, value, 42);
        }

        static int Rank(Provider p) => (AccountService.Unavailable(p) == null || AccountService.IsLinked(p) ? 0 : 10) + (int)p;

        // brand colors: Apple black, Google white, Facebook blue, Game Center white, Unity near-black
        static Color Face(Provider p) => p == Provider.Apple ? Color.black : p == Provider.Facebook ? new Color(0.094f, 0.467f, 0.949f)
            : p == Provider.Unity ? new Color(0.13f, 0.13f, 0.14f) : Color.white;
        static Color Words(Provider p) => p == Provider.Google || p == Provider.GameCenter ? new Color(0.12f, 0.12f, 0.12f) : Color.white;
        static string Verb(Provider p) => p == Provider.Facebook ? "Continue with Facebook" : p == Provider.GameCenter ? "Sign in with Game Center"
            : p == Provider.Apple ? "Sign in with Apple" : p == Provider.Google ? "Sign in with Google" : "Sign in with Unity";

        static readonly Dictionary<Provider, Sprite> _logos = new Dictionary<Provider, Sprite>();
        static Sprite Logo(Provider p)
        {
            if (_logos.TryGetValue(p, out var s) && s != null) return s;
            var t = Resources.Load<Texture2D>("SignIn/" + p.ToString().ToLowerInvariant());
            return _logos[p] = t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100) : null;
        }

        void Way(MenuSheet page, RectTransform box, Provider p, float x, float y, float w, float h)
        {
            string why = AccountService.Unavailable(p);
            if (AccountService.IsLinked(p))
            {
                bool can = AccountService.Ready && !AccountService.Busy;
                page.Style.Brand(box, x, y, w - 136, h, MenuWords.Plain(AccountService.Name(p)), Logo(p), Face(p), Words(p), true, () => { });
                page.Style.Button(box, x + w - 128, y, 128, h, "REMOVE", can ? MenuTone.Plain : MenuTone.Dim, () => { if (can) AccountService.Unlink(p); }, 26);
                return;
            }
            bool ready = why == null && AccountService.Ready && !AccountService.Busy;
            page.Style.Brand(box, x, y, w, h, Verb(p), Logo(p), Face(p), Words(p), why == null, () =>
            {
                string name = MenuWords.Plain(AccountService.Name(p));
                if (ready) AccountService.Use(p);
                else if (why != null) AccountService.Say(why == "IPHONE ONLY" ? name + " sign-in works on iPhone and iPad." : name + " sign-in is coming in a later update.");
            });
        }

        static string Short(string id) => string.IsNullOrEmpty(id) ? "—" : id.Length > 8 ? id.Substring(0, 8).ToUpperInvariant() : id.ToUpperInvariant();

        void Close()
        {
            OnClose?.Invoke();
            Destroy(_pages.gameObject);
            Destroy(this);
        }
    }
}
