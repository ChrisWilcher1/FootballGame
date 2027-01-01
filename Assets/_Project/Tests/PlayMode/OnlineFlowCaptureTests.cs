using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 21 (Chris: online play should be user-friendly): every head-to-head screen at iPhone and iPad sizes, driven
    /// the way a player goes through it. Change the team, paste with nothing to paste, host, copy the code, a friend
    /// joins from the pasted invite, the versus screen, the game ends, the friend asks for a rematch and then leaves; plus
    /// the rivals list and both "looking" screens (with a stand-in for the internet, so no real player is ever matched).
    /// Logs/online_flow/*.png + report.txt. Silent; the clipboard is put back afterwards.
    /// </summary>
    public class OnlineFlowCaptureTests
    {
        const string Dir = "Logs/online_flow";
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        readonly StringBuilder _log = new StringBuilder();
        int _w, _h; string _dev; RenderTexture _rt;
        LanMatch _guest;
        string _place;
        const ulong Dave = 77;

        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, Any).GetValue(o);
        static void Call(object o, string m, params object[] a) => o.GetType().GetMethod(m, Any).Invoke(o, a);

        [UnityTest, Timeout(600000)]
        public IEnumerator FilmTheWholeFlow()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            FootballGame.Game.Menu.MenuPages.Moving = false;   // only finished pages
            string clipboard = GUIUtility.systemCopyBuffer;
            int oldHome = GameSetup.Home, oldAway = GameSetup.Away;
            bool offered = Tutorial.Offered;
            Tutorial.Offered = true;
            string book = PlayerPrefs.GetString("fg.online.rivals", ""), name = Rivals.MyName;
            var meet = OnlineSession.InternetMeet;
            OnlineSession.InternetMeet = (place, setup) => { _place = place; return LanMatch.Pending(true, setup, "LOOKING FOR YOUR OPPONENT"); };
            try
            {
                Time.timeScale = 1f;
                yield return Flow("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393));
                yield return Flow("ipad", 1180, 820, new Rect(0, 20f / 820, 1, 1 - 20f / 820));
            }
            finally
            {
                _guest?.Dispose(); _guest = null;
                OnlineSession.End();
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                GUIUtility.systemCopyBuffer = clipboard;
                Tutorial.Offered = offered;
                PlayerPrefs.SetString("fg.online.rivals", book); Rivals.Reload(); Rivals.MyName = name;
                OnlineSession.InternetMeet = meet;
                MatchRunner.Autoplay = false;
                GameSetup.Started = false; GameSetup.Home = oldHome; GameSetup.Away = oldAway;
                SafeFrame.Override = null; MatchControls.ScreenOverride = null;
                Unrig();
                File.WriteAllText(Dir + "/report.txt", _log.ToString());
            }
        }

        IEnumerator Flow(string dev, int w, int h, Rect safe)
        {
            _dev = dev; _w = w; _h = h;
            SafeFrame.Override = safe;
            MatchControls.ScreenOverride = new Vector2(w, h);
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(w, h, 24);
            GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Drill = false; GameSetup.Practice = -1;
            PlayerPrefs.SetString("fg.online.rivals", ""); Rivals.Reload(); Rivals.MyName = "CHRIS";
            for (int i = 0; i < 6; i++) Rivals.Record(100ul + (ulong)i, "PLAYER " + (i + 1), i % 3 - 1, 7 * i, 14);
            for (int i = 0; i < 7; i++) Rivals.Record(Dave, "DAVE", i < 3 ? -1 : 1, i < 3 ? 6 : 21, 14);
            for (int i = 0; i < 5; i++) Rivals.RecordQuick(i < 2 ? -1 : 1, 7, 6);
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(1f);
            Call(Object.FindFirstObjectByType<FrontEnd>(), "OpenOnline");
            yield return Wait(0.5f);
            var screen = Object.FindFirstObjectByType<OnlineScreen>();
            Assert.IsNotNull(screen);
            Shot("1_choose");
            Call(screen, "ShowJoin", new object[] { null });
            yield return Wait(0.3f);
            Shot("1b_join");
            int team = screen.Home;
            Call(screen, "ChangeTeam", 1);
            Assert.AreNotEqual(team, screen.Home, "the arrows change the team");
            GUIUtility.systemCopyBuffer = "see you at eight";
            Call(screen, "PasteAndJoin");
            yield return Wait(0.4f);
            Assert.IsTrue(Showing("No code to paste"), "says there was no code");
            Shot("2_nothing_to_paste");

            Call(screen, "ShowRivals", 0);
            yield return Wait(0.4f);
            Assert.IsTrue(Showing("You lead 4 - 3"));
            Shot("2b_rivals");
            Call(screen, "PlayRival", Rivals.Find(Dave));
            yield return Wait(0.4f);
            Assert.AreEqual(Rivals.MeetKey(Dave, Rivals.MyId), _place, "both phones go to the same place");
            Shot("2c_calling_out");
            Call(screen, "Cancel");
            Call(screen, "QuickMatch");
            yield return Wait(0.4f);
            Assert.AreEqual(OnlineSession.QuickKey, _place);
            Assert.AreEqual(0ul, Get<LanMatch>(screen, "_lan").MyId, "a stranger is told nothing");
            Shot("2d_quick_match");
            Call(screen, "Cancel");

            Call(screen, "HostLan");
            yield return Wait(0.5f);
            var lan = Get<LanMatch>(screen, "_lan");
            Assert.IsNotNull(lan, "hosting failed: " + screen.LastError);
            Assert.AreEqual(SleepTimeout.NeverSleep, Screen.sleepTimeout, "the phone stays awake while a code is out");
            Shot("3_code");
            Call(screen, "SendInvite");
            yield return Wait(0.3f);
            Shot("4_invite_copied");
            var code = InviteCode.Find(GUIUtility.systemCopyBuffer);
            Assert.AreEqual(lan.Code.Replace("-", ""), code, "the invite carries the code");

            _guest = LanMatch.Join(code);
            _guest.MyId = Dave; _guest.MyName = "DAVE"; _guest.MyTeam = 8;
            float t = 0;
            while (_guest.Now != LanMatch.State.Ready && _guest.Now != LanMatch.State.Failed && t < 10f) { _guest.Poll(); yield return Frame(); t += Time.unscaledDeltaTime; }
            Assert.AreEqual(LanMatch.State.Ready, _guest.Now, _guest.Status);
            yield return Wait(1.2f);
            Assert.IsTrue(Showing("You lead 4 - 3"), "the versus screen says what's at stake");
            Shot("4b_versus");
            yield return Wait(3f);
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            var hud = Get<MatchHud>(runner, "_hud");
            var m = Get<Match>(runner, "_m");
            Assert.AreSame(OnlineSession.Peer.Match, m, "the online game started");
            Call(runner, "ConfirmLeaveOnline");
            yield return Wait(0.3f);
            Shot("5_leave_confirm");

            hud.HideMenu();
            m.Score = new Score { H = 21, A = 14 };
            Call(m, "Final", "clock");
            t = 0;
            while (!hud.MenuOpen && t < 10f) { yield return Frame(); t += Time.unscaledDeltaTime; }
            yield return Wait(1.2f);
            Assert.IsTrue(Showing("ALL-TIME  5 - 3"), "the rivalry shows between the scores");
            Assert.IsTrue(Showing("YOU BEAT DAVE"));
            Shot("6_final");
            _guest.Peer.AskRematch();
            yield return Wait(0.8f);
            Assert.IsTrue(Showing("THEY'RE READY"), "the friend's rematch shows");
            Shot("7_rematch_wanted");
            _guest.Dispose(); _guest = null;
            yield return Wait(0.8f);
            Assert.IsTrue(Showing("OPPONENT LEFT"), "the friend leaving shows");
            Assert.IsTrue(Showing("Total yards"), "the stats stay up");
            Shot("8_opponent_left");
            OnlineSession.End();
        }

        static bool Showing(string text)
        {
            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
                if (t.isActiveAndEnabled && t.text != null && t.text.Contains(text)) return true;
            return false;
        }

        // ------------------------------------------------------------ device rig (as GameStatsCaptureTests)

        void Rig()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (cam.targetTexture != _rt) cam.targetTexture = _rt;
            float k = Mathf.Min(_w / 1920f, _h / 1080f);
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                if (c.renderMode == RenderMode.ScreenSpaceOverlay || c.worldCamera != cam)
                {
                    if (c.renderMode == RenderMode.WorldSpace) continue;
                    c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam;
                    c.planeDistance = cam.nearClipPlane + 0.1f + 0.001f * (1000 - c.sortingOrder);
                }
                var sc = c.GetComponent<CanvasScaler>();
                if (sc != null && sc.enabled) sc.enabled = false;
                c.scaleFactor = sc != null ? k : 1f;
            }
        }

        static void Unrig()
        {
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.targetTexture = null;
        }

        IEnumerator Frame() { Rig(); yield return null; Rig(); }

        IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { Rig(); yield return null; t += Time.unscaledDeltaTime; }
            Rig();
        }

        void Shot(string name)
        {
            Rig();
            var cam = Camera.main;
            if (cam == null) { _log.AppendLine("no camera for " + name); return; }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_w, _h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes($"{Dir}/{_dev}_{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
            _log.AppendLine(_dev + "_" + name);
        }
    }
}
