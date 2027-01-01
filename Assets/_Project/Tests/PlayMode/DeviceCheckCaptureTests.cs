using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 29: the device check, opened from the head-to-head page at iPhone and iPad sizes. It runs, says that this
    /// machine matches, copies its result, shows a device that doesn't match, and goes back where it came from.
    /// Logs/device_check/*.png + report.txt. Silent; the clipboard is put back afterwards.
    /// </summary>
    public class DeviceCheckCaptureTests
    {
        const string Dir = "Logs/device_check";
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        readonly StringBuilder _log = new StringBuilder();
        int _w, _h; string _dev; RenderTexture _rt;

        static void Call(object o, string m, params object[] a) => o.GetType().GetMethod(m, Any).Invoke(o, a);

        [UnityTest, Timeout(600000)]
        public IEnumerator RunsAndSaysWhetherItMatches()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            string clipboard = GUIUtility.systemCopyBuffer;
            bool offered = Tutorial.Offered;
            Tutorial.Offered = true;
            try
            {
                Time.timeScale = 1f;
                yield return Flow("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393));
                yield return Flow("ipad", 1180, 820, new Rect(0, 20f / 820, 1, 1 - 20f / 820));
            }
            finally
            {
                AudioListener.volume = oldVolume;
                GUIUtility.systemCopyBuffer = clipboard;
                Tutorial.Offered = offered;
                SafeFrame.Override = null; MatchControls.ScreenOverride = null;
                Unrig();
                if (_rt != null) { _rt.Release(); _rt = null; }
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
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(1f);
            Call(Object.FindFirstObjectByType<FrontEnd>(), "OpenOnline");
            yield return Wait(0.5f);
            var online = Object.FindFirstObjectByType<OnlineScreen>();
            Shot("1_head_to_head");
            Call(online, "OpenDeviceCheck");
            yield return Wait(0.4f);
            var screen = Object.FindFirstObjectByType<DeviceCheckScreen>();
            Assert.IsNotNull(screen);
            Assert.IsFalse(screen.Finished, "the page shows while it runs");
            Assert.IsTrue(Showing("TEST GAME"));
            Assert.IsFalse(Showing("SEND RESULT"), "nothing to send yet");
            Shot("2_checking");
            float t = 0;
            while (!screen.Finished && t < 200f) { yield return Frame(); t += Time.unscaledDeltaTime; }
            yield return Wait(0.2f);
            _log.AppendLine(screen.Report());
            Assert.IsTrue(screen.Check.Matches, screen.Report());
            Assert.IsTrue(Showing("THIS DEVICE MATCHES"));
            Assert.IsTrue(Showing($"{DeviceCheck.Count} OF {DeviceCheck.Count}"));
            Shot("3_matches");
            Call(screen, "Send");
            StringAssert.Contains(screen.Check.Code, GUIUtility.systemCopyBuffer);
            yield return Wait(0.2f);
            Assert.IsTrue(Showing("RESULT COPIED"));

            screen.Check.Games[3] ^= 1;
            Call(screen, "Show");
            yield return Wait(0.2f);
            Assert.IsTrue(Showing("DOESN'T MATCH"));
            Shot("4_does_not_match");
            Call(screen, "Close");
            yield return Wait(0.2f);
            Assert.IsTrue(Showing("INVITE A FRIEND"), "back on the head-to-head page");
        }

        static bool Showing(string text)
        {
            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
                if (t.isActiveAndEnabled && t.text != null && t.text.Contains(text)) return true;
            return false;
        }

        // ------------------------------------------------------------ device rig (as OnlineFlowCaptureTests)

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
