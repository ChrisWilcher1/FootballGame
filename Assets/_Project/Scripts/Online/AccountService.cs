using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using FootballGame.Game;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using UnityEngine;
using UnityEngine.Networking;

namespace FootballGame.Online
{
    public enum Provider { GameCenter, Apple, Google, Facebook, Unity }

    /// <summary>
    /// The player's account, through Unity Authentication. On launch: the cached session if there is one, else a
    /// quiet Game Center sign-in on iPhone, else an anonymous player (online play always works). From the
    /// account screen the player adds Game Center, Apple, Google, Facebook or a Unity account to that player (so
    /// it follows them to a new phone), or signs in with one they used before. Settings that need outside
    /// accounts (Google and Facebook app ids, Apple capabilities) come from Resources/accounts.json.
    /// </summary>
    public static class AccountService
    {
        [Serializable]
        sealed class Config
        {
            public string googleIosClientId = "", facebookAppId = "";
            public bool appleSignInCapability, gameCenterCapability, unityPlayerAccounts;
        }

        static Config _cfg;
        static Config Cfg => _cfg ?? (_cfg = LoadConfig());
        static Config LoadConfig()
        {
            var t = Resources.Load<TextAsset>("accounts");
            try { return t != null ? JsonUtility.FromJson<Config>(t.text) ?? new Config() : new Config(); }
            catch { return new Config(); }
        }

        public static bool Ready { get; private set; }
        public static bool Busy { get; private set; }
        /// <summary>Why online accounts don't work in this build (null when they do).</summary>
        public static string Problem { get; private set; }
        public static string LastMessage { get; private set; } = "";
        public static string GameCenterName { get; private set; }
        public static event Action Changed;

        static Task _start;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            Accounts.Status = StatusLine;
            Accounts.Open = AccountScreen.Open;
            _start = Start();
        }

        /// <summary>Signed in (anonymously at least) and ready for online play; throws with a reason when it can't be.</summary>
        public static async Task EnsureSignedIn()
        {
            // a launch with no signal must not rule out online play until the app restarts: try again
            if (_start == null || _start.IsCompleted && Problem != null && !_notSetUp) { Problem = null; _start = Start(); }
            await _start;
            if (Problem != null) throw new InvalidOperationException(Problem);
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        static async Task Start()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync(Where());
                var auth = AuthenticationService.Instance;
                if (!auth.IsSignedIn)
                {
                    if (auth.SessionTokenExists) await auth.SignInAnonymouslyAsync();   // the cached player, whatever they signed in with
                    else if (NativeSignIn.OnIPhone && Cfg.gameCenterCapability && await TryGameCenter(false, false)) { }
                    else await auth.SignInAnonymouslyAsync();
                }
                Ready = true;
                await Refresh();
            }
            catch (Exception e)
            {
                _notSetUp = NotSetUp(e);
                Problem = _notSetUp ? "Online accounts aren't set up in this build yet" : "Couldn't reach the game servers";
                Debug.LogWarning("Accounts: " + e);
            }
            Changed?.Invoke();
        }

        /// <summary>The part of the Unity Cloud project this editor was told to use, with a player of its own; null for the one players are in.</summary>
        public static string TestEnvironment { get; private set; }

        /// <summary>Everybody plays in the project's usual environment. An editor started with "-cloudEnvironment name" uses that one instead.</summary>
        static InitializationOptions Where()
        {
            var options = new InitializationOptions();
#if UNITY_EDITOR
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-cloudEnvironment");
            if (i >= 0 && i + 1 < args.Length)
            {
                TestEnvironment = args[i + 1];
                options.SetEnvironmentName(TestEnvironment).SetProfile("test");
            }
#endif
            return options;
        }

        static bool _notSetUp;
        static bool NotSetUp(Exception e)
        {
            for (var x = e; x != null; x = x.InnerException) if (x.GetType().Name == "UnityProjectNotLinkedException") return true;
            return false;
        }

        // ------------------------------------------------------------------ what the screen shows

        public static string PlayerId => Ready ? AuthenticationService.Instance.PlayerId : null;

        static readonly HashSet<Provider> _linked = new HashSet<Provider>();
        public static bool IsLinked(Provider p) => _linked.Contains(p);
        public static int LinkedCount => _linked.Count;

        static async Task Refresh()
        {
            _linked.Clear();
            try
            {
                var info = await AuthenticationService.Instance.GetPlayerInfoAsync();
                if (info?.Identities != null)
                    foreach (var id in info.Identities)
                    {
                        var t = (id.TypeId ?? "").ToLowerInvariant();
                        if (t.Contains("game-center") || t.Contains("gamecenter")) _linked.Add(Provider.GameCenter);
                        else if (t.Contains("apple")) _linked.Add(Provider.Apple);
                        else if (t.Contains("google")) _linked.Add(Provider.Google);
                        else if (t.Contains("facebook")) _linked.Add(Provider.Facebook);
                        else if (t.Contains("unity")) _linked.Add(Provider.Unity);
                    }
            }
            catch (Exception e) { Debug.LogWarning("Accounts: player info " + e.Message); }
        }

        static string StatusLine()
        {
            if (Problem != null) return "PLAYING OFFLINE";
            if (!Ready) return "SIGNING IN…";
            if (GameCenterName != null && IsLinked(Provider.GameCenter)) return GameCenterName.ToUpperInvariant();
            foreach (Provider p in Enum.GetValues(typeof(Provider))) if (IsLinked(p)) return "SIGNED IN · " + Name(p);
            return "GUEST · SIGN IN";
        }

        public static string Name(Provider p)
        {
            switch (p)
            {
                case Provider.GameCenter: return "GAME CENTER";
                case Provider.Apple: return "APPLE";
                case Provider.Google: return "GOOGLE";
                case Provider.Facebook: return "FACEBOOK";
                default: return "UNITY ACCOUNT";
            }
        }

        /// <summary>Null when the button can work here, else why not (shown on the button's row).</summary>
        public static string Unavailable(Provider p)
        {
            if (Problem != null) return "NOT SET UP IN THIS BUILD";
            switch (p)
            {
                case Provider.GameCenter: return !NativeSignIn.OnIPhone ? "IPHONE ONLY" : !Cfg.gameCenterCapability ? "NEEDS THE GAME CENTER CAPABILITY" : null;
                case Provider.Apple: return !NativeSignIn.OnIPhone ? "IPHONE ONLY" : !Cfg.appleSignInCapability ? "NEEDS THE SIGN IN WITH APPLE CAPABILITY" : null;
                case Provider.Google: return string.IsNullOrEmpty(Cfg.googleIosClientId) ? "NEEDS A GOOGLE CLIENT ID" : !NativeSignIn.OnIPhone ? "IPHONE ONLY" : null;
                case Provider.Facebook: return string.IsNullOrEmpty(Cfg.facebookAppId) ? "NEEDS A FACEBOOK APP ID" : !NativeSignIn.OnIPhone ? "IPHONE ONLY" : null;
                default: return !Cfg.unityPlayerAccounts ? "NEEDS UNITY PLAYER ACCOUNTS" : null;
            }
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Show a line under the sign-in buttons.</summary>
        public static void Say(string line) { LastMessage = line; Changed?.Invoke(); }

        /// <summary>
        /// Add the account to this player; if that account already belongs to another player (signed in on another
        /// phone before), switch to that player instead.
        /// </summary>
        public static async void Use(Provider p)
        {
            if (Busy) return;
            Busy = true; LastMessage = "SIGNING IN WITH " + Name(p) + "…"; Changed?.Invoke();
            try
            {
                await EnsureSignedIn();
                bool ok = p == Provider.GameCenter ? await TryGameCenter(true, true) : await WithToken(p);
                if (ok) LastMessage = Name(p) + " IS LINKED";
            }
            catch (Exception e) { LastMessage = Friendly(e); Debug.LogWarning("Accounts: " + p + " " + e); }
            await SafeRefresh();
            Busy = false;
            Changed?.Invoke();
        }

        public static async void Unlink(Provider p)
        {
            if (Busy || !Ready) return;
            Busy = true; Changed?.Invoke();
            try
            {
                var a = AuthenticationService.Instance;
                switch (p)
                {
                    case Provider.GameCenter: await a.UnlinkAppleGameCenterAsync(); break;
                    case Provider.Apple: await a.UnlinkAppleAsync(); break;
                    case Provider.Google: await a.UnlinkGoogleAsync(); break;
                    case Provider.Facebook: await a.UnlinkFacebookAsync(); break;
                    default: await a.UnlinkUnityAsync(); break;
                }
                LastMessage = Name(p) + " REMOVED";
            }
            catch (Exception e) { LastMessage = Friendly(e); }
            await SafeRefresh();
            Busy = false;
            Changed?.Invoke();
        }

        /// <summary>Start over as a new guest player on this phone (the old one stays with its linked accounts).</summary>
        public static async void SignOut()
        {
            if (Busy || !Ready) return;
            Busy = true;
            try
            {
                AuthenticationService.Instance.SignOut(true);
                if (PlayerAccountService.Instance.IsSignedIn) PlayerAccountService.Instance.SignOut();
                GameCenterName = null;
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
                LastMessage = "SIGNED OUT · PLAYING AS A GUEST";
            }
            catch (Exception e) { LastMessage = Friendly(e); }
            await SafeRefresh();
            Busy = false;
            Changed?.Invoke();
        }

        static async Task SafeRefresh() { try { if (Ready && AuthenticationService.Instance.IsSignedIn) await Refresh(); } catch { } }

        static async Task<bool> TryGameCenter(bool interactive, bool link)
        {
            var a = await NativeSignIn.GameCenter(interactive);
            if (!a.ok) { if (interactive) LastMessage = (a.error ?? "Game Center didn't sign in").ToUpperInvariant(); return false; }
            if (!ulong.TryParse(a.timestamp, out var ts)) { LastMessage = "GAME CENTER GAVE A BAD ANSWER"; return false; }
            GameCenterName = string.IsNullOrEmpty(a.name) ? null : a.name;
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn) { await auth.SignInWithAppleGameCenterAsync(a.signature, a.teamPlayerId, a.publicKeyUrl, a.salt, ts); return true; }
            if (!link) return true;
            await LinkOrSwitch(
                () => auth.LinkWithAppleGameCenterAsync(a.signature, a.teamPlayerId, a.publicKeyUrl, a.salt, ts),
                () => auth.SignInWithAppleGameCenterAsync(a.signature, a.teamPlayerId, a.publicKeyUrl, a.salt, ts));
            return true;
        }

        static async Task<bool> WithToken(Provider p)
        {
            var auth = AuthenticationService.Instance;
            switch (p)
            {
                case Provider.Apple:
                {
                    var a = await NativeSignIn.Apple();
                    if (!a.ok) { LastMessage = a.cancelled ? "CANCELLED" : (a.error ?? "Apple didn't sign in").ToUpperInvariant(); return false; }
                    await LinkOrSwitch(() => auth.LinkWithAppleAsync(a.idToken), () => auth.SignInWithAppleAsync(a.idToken));
                    return true;
                }
                case Provider.Google:
                {
                    var token = await GoogleIdToken();
                    if (token == null) return false;
                    await LinkOrSwitch(() => auth.LinkWithGoogleAsync(token), () => auth.SignInWithGoogleAsync(token));
                    return true;
                }
                case Provider.Facebook:
                {
                    var token = await FacebookToken();
                    if (token == null) return false;
                    await LinkOrSwitch(() => auth.LinkWithFacebookAsync(token), () => auth.SignInWithFacebookAsync(token));
                    return true;
                }
                default:
                {
                    var pas = PlayerAccountService.Instance;
                    if (!pas.IsSignedIn)
                    {
                        var done = new TaskCompletionSource<bool>();
                        Action onIn = () => done.TrySetResult(true);
                        pas.SignedIn += onIn;
                        try
                        {
                            await pas.StartSignInAsync();
                            var first = await Task.WhenAny(done.Task, Task.Delay(180000));
                            if (first != done.Task) { LastMessage = "UNITY SIGN-IN TIMED OUT"; return false; }
                        }
                        finally { pas.SignedIn -= onIn; }
                    }
                    var token = pas.AccessToken;
                    await LinkOrSwitch(() => auth.LinkWithUnityAsync(token), () => auth.SignInWithUnityAsync(token));
                    return true;
                }
            }
        }

        /// <summary>Link to this player; if the account already has its own player, sign out and become that player.</summary>
        static async Task LinkOrSwitch(Func<Task> link, Func<Task> signIn)
        {
            try { await link(); }
            catch (AuthenticationException e) when (e.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                AuthenticationService.Instance.SignOut(true);
                await signIn();
                LastMessage = "WELCOME BACK";
            }
        }

        // ------------------------------------------------------------------ Google and Facebook in the secure web sheet

        static string Verifier()
        {
            var b = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return B64Url(b);
        }

        static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>Google sign-in with an iOS client id (PKCE, no secret): the page returns a code, the code buys an id token.</summary>
        static async Task<string> GoogleIdToken()
        {
            string id = Cfg.googleIosClientId.Trim();
            string scheme = "com.googleusercontent.apps." + id.Replace(".apps.googleusercontent.com", "");
            string redirect = scheme + ":/oauth2redirect";
            string verifier = Verifier();
            string challenge;
            using (var sha = SHA256.Create()) challenge = B64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            string url = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&scope=openid%20profile"
                         + "&client_id=" + Uri.EscapeDataString(id) + "&redirect_uri=" + Uri.EscapeDataString(redirect)
                         + "&code_challenge=" + challenge + "&code_challenge_method=S256";
            var a = await NativeSignIn.Web(url, scheme);
            if (!a.ok) { LastMessage = a.cancelled ? "CANCELLED" : (a.error ?? "Google didn't sign in").ToUpperInvariant(); return null; }
            string code = Param(a.url, "code");
            if (code == null) { LastMessage = "GOOGLE DIDN'T SIGN IN"; return null; }
            var form = new WWWForm();
            form.AddField("code", code); form.AddField("client_id", id); form.AddField("redirect_uri", redirect);
            form.AddField("code_verifier", verifier); form.AddField("grant_type", "authorization_code");
            using (var req = UnityWebRequest.Post("https://oauth2.googleapis.com/token", form))
            {
                var op = req.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                if (req.result != UnityWebRequest.Result.Success) { LastMessage = "GOOGLE SIGN-IN FAILED"; Debug.LogWarning("Accounts: google token " + req.error + " " + req.downloadHandler.text); return null; }
                var tok = JsonUtility.FromJson<GoogleToken>(req.downloadHandler.text);
                return string.IsNullOrEmpty(tok?.id_token) ? null : tok.id_token;
            }
        }

        [Serializable] sealed class GoogleToken { public string id_token; }

        /// <summary>Facebook Login in the web sheet: the redirect carries the access token.</summary>
        static async Task<string> FacebookToken()
        {
            string app = Cfg.facebookAppId.Trim();
            string scheme = "fb" + app;
            string url = "https://www.facebook.com/v19.0/dialog/oauth?response_type=token&scope=public_profile"
                         + "&client_id=" + Uri.EscapeDataString(app) + "&redirect_uri=" + Uri.EscapeDataString(scheme + "://authorize/");
            var a = await NativeSignIn.Web(url, scheme);
            if (!a.ok) { LastMessage = a.cancelled ? "CANCELLED" : (a.error ?? "Facebook didn't sign in").ToUpperInvariant(); return null; }
            string token = Param(a.url, "access_token");
            if (token == null) LastMessage = "FACEBOOK DIDN'T SIGN IN";
            return token;
        }

        /// <summary>A parameter from a callback URL's query or fragment.</summary>
        public static string Param(string url, string key)
        {
            if (string.IsNullOrEmpty(url)) return null;
            int q = url.IndexOfAny(new[] { '?', '#' });
            if (q < 0) return null;
            foreach (var part in url.Substring(q + 1).Split('&', '#', '?'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0 && part.Substring(0, eq) == key) return Uri.UnescapeDataString(part.Substring(eq + 1));
            }
            return null;
        }

        static string Friendly(Exception e)
        {
            if (e is AuthenticationException ae && ae.ErrorCode == AuthenticationErrorCodes.ClientInvalidUserState) return "ALREADY SIGNED IN";
            if (e is InvalidOperationException) return e.Message.ToUpperInvariant();
            if (e is RequestFailedException) return "SIGN-IN FAILED: " + e.Message.ToUpperInvariant();
            return "SIGN-IN FAILED";
        }
    }
}
