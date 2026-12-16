using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace FootballGame.Online
{
    /// <summary>The iPhone's own sign-in sheets (Plugins/iOS/FGAccounts.mm): Game Center, Sign in with Apple, and a secure web sheet for Google and Facebook.</summary>
    public sealed class NativeSignIn : MonoBehaviour
    {
        [Serializable]
        public sealed class Answer
        {
            public string op, error, teamPlayerId, name, publicKeyUrl, signature, salt, timestamp, idToken, url;
            public bool ok, silent, cancelled;
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void FG_GameCenter(bool interactive);
        [DllImport("__Internal")] static extern void FG_AppleSignIn();
        [DllImport("__Internal")] static extern void FG_WebAuth(string url, string scheme);
        public static bool OnIPhone => true;
#else
        static void FG_GameCenter(bool interactive) => Answered(new Answer { op = "gamecenter", error = "Game Center works on iPhone only", silent = !interactive });
        static void FG_AppleSignIn() => Answered(new Answer { op = "apple", error = "Sign in with Apple works on iPhone only" });
        static void FG_WebAuth(string url, string scheme) { Application.OpenURL(url); Answered(new Answer { op = "web", error = "This sign-in finishes on iPhone only" }); }
        public static bool OnIPhone => false;
#endif

        static NativeSignIn _me;
        static readonly Dictionary<string, TaskCompletionSource<Answer>> _waiting = new Dictionary<string, TaskCompletionSource<Answer>>();

        static void Ensure()
        {
            if (_me != null) return;
            var go = new GameObject("FGAccounts");   // the name the native side sends to
            DontDestroyOnLoad(go);
            _me = go.AddComponent<NativeSignIn>();
        }

        static Task<Answer> Ask(string op, Action call)
        {
            Ensure();
            if (_waiting.TryGetValue(op, out var old)) old.TrySetResult(new Answer { op = op, error = "replaced", cancelled = true });
            var tcs = new TaskCompletionSource<Answer>();
            _waiting[op] = tcs;
            call();
            return tcs.Task;
        }

        public static Task<Answer> GameCenter(bool interactive) => Ask("gamecenter", () => FG_GameCenter(interactive));
        public static Task<Answer> Apple() => Ask("apple", FG_AppleSignIn);
        public static Task<Answer> Web(string url, string callbackScheme) => Ask("web", () => FG_WebAuth(url, callbackScheme));

        // from the native side
        public void OnNative(string json)
        {
            Answer a;
            try { a = JsonUtility.FromJson<Answer>(json); }
            catch (Exception e) { Debug.LogWarning("Sign-in: bad answer " + e.Message); return; }
            Answered(a);
        }

        static void Answered(Answer a)
        {
            if (a == null || a.op == null) return;
            if (_waiting.TryGetValue(a.op, out var tcs)) { _waiting.Remove(a.op); tcs.TrySetResult(a); }
        }
    }
}
