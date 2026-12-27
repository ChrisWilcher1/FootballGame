using System.Collections;
using System.IO;
using System.Linq;
using FootballGame.FranchiseUI;
using FootballGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Opens My Team from the title screen, uses it through its real buttons, and films it at an iPhone 16 Pro, an iPhone
    /// SE and an iPad shape. Writes Logs/my_team/*.png.
    /// </summary>
    public class MyTeamCaptureTests
    {
        const string Dir = "Logs/my_team";
        int _w, _h; string _dev; RenderTexture _rt;

        [UnityTest, Timeout(600000)]
        public IEnumerator MyTeamWorksFromTheTitleScreen()
        {
            Directory.CreateDirectory(Dir);
            float volume = AudioListener.volume; AudioListener.volume = 0f;
            string save = Path.Combine(Application.temporaryCachePath, "my_team_capture.json");
            TeamSession.PathOverride = save;
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "my_team_capture_career.json");
            bool offered = Tutorial.Offered; Tutorial.Offered = true;
            FrontEnd.Opened = true; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Practice = -1; MatchRunner.Autoplay = false;
            try
            {
                yield return Tour(save, "iphone", 2340, 1080, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393));
                yield return Tour(save, "iphone_se", 1334, 750, new Rect(0, 0, 1, 1));
                yield return Tour(save, "ipad", 1640, 1140, new Rect(0, 20f / 820, 1, 1 - 20f / 820));
            }
            finally
            {
                foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (cam.targetTexture == _rt) cam.targetTexture = null;
                foreach (var f in new[] { save, save + ".bak" }) if (File.Exists(f)) File.Delete(f);
                AudioListener.volume = volume; Tutorial.Offered = offered;
                TeamSession.PathOverride = null; CareerSession.PathOverride = null; SafeFrame.Override = null;
            }
        }

        IEnumerator Tour(string save, string dev, int w, int h, Rect safe)
        {
            foreach (var f in new[] { save, save + ".bak" }) if (File.Exists(f)) File.Delete(f);
            _dev = dev; _w = w; _h = h; SafeFrame.Override = safe;
            _rt = new RenderTexture(w, h, 24);
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(1f);
            Shot("0_title");
            Press("MyTeam"); yield return Wait(1.2f);
            var screen = Object.FindFirstObjectByType<MyTeamScreen>();
            Assert.IsNotNull(screen, "MY TEAM opens the screen");
            float t0 = Time.realtimeSinceStartup;
            while (!screen.PortraitsDone) { Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 60f, "portraits"); }
            Debug.Log($"my team {dev}: portraits took {Time.realtimeSinceStartup - t0:0.0} s");
            yield return Wait(0.2f); Shot("1_offense");
            Press("Btn DEFENSE"); yield return Wait(0.9f); Shot("2_defense");
            Press("Btn RESERVES"); yield return Wait(0.9f); Shot("3_reserves");
            Press("Card Rafe Colley"); yield return Wait(0.9f);
            Press("Btn DETAILS"); yield return Wait(0.9f); Shot("4_details");
            Press("Btn COMPARE AND SWAP"); yield return Wait(0.9f); Shot("5_compare");
            Press("Btn SWAP THESE TWO"); yield return Wait(0.9f); Shot("6_swapped");
            Assert.AreEqual(4, screen.Team.Players().Single(p => p.Template.Last == "Colley").Spot, "the reserve starts now");
            // a receiver has more than one man to be compared with
            Press("Card Cassius Wray"); yield return Wait(0.5f);
            Press("Btn COMPARE AND SWAP"); yield return Wait(0.9f);
            string first = screen.Other.Id;
            Press("Btn NEXT"); yield return Wait(0.5f); Shot("6b_compare_next");
            Assert.AreNotEqual(first, screen.Other.Id, "NEXT shows somebody else");
            Press("Btn PREVIOUS"); yield return Wait(0.5f);
            Assert.AreEqual(first, screen.Other.Id);
            Press("Btn BACK"); yield return Wait(0.9f);
            Press("Card Teague Marlow"); yield return Wait(0.9f); Shot("7_quarterback");
            Press("Btn BACK"); yield return Wait(1f);
            Assert.IsNull(Object.FindFirstObjectByType<MyTeamScreen>(), "BACK closes it");
            Assert.IsNotNull(Find("MyTeam"), "and the title screen is back");
            // open it again: the lineup is still there
            Press("MyTeam"); yield return Wait(1.2f);
            screen = Object.FindFirstObjectByType<MyTeamScreen>();
            Assert.AreEqual(4, screen.Team.Players().Single(p => p.Template.Last == "Colley").Spot);
            screen.Close(); yield return Wait(0.2f);
        }

        static Button Find(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == name);

        static void Press(string name)
        {
            var b = Find(name);
            Assert.IsNotNull(b, "button " + name);
            b.onClick.Invoke();
        }

        /// <summary>The main camera draws every canvas into the device-sized texture, scaled as on the device.</summary>
        void Rig()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.targetTexture = _rt;
            // on the phone the menu is drawn after the camera's color grading, so it isn't graded; here it goes through the camera
            foreach (var v in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (v.GetType().FullName == "UnityEngine.Rendering.Volume") v.enabled = Object.FindFirstObjectByType<FrontEnd>() == null;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.1f + 0.001f * (1000 - c.sortingOrder);
                var sc = c.GetComponent<CanvasScaler>(); if (sc != null) sc.enabled = false;
                c.scaleFactor = Mathf.Min(_w / 1920f, _h / 1080f);
            }
        }

        IEnumerator Wait(float s) { float t = 0; while (t < s) { Rig(); yield return null; t += FootballGame.Game.Menu.MenuMotion.Step; } Rig(); }

        void Shot(string name)
        {
            Rig(); Canvas.ForceUpdateCanvases();
            Camera.main.Render();
            var was = RenderTexture.active; RenderTexture.active = _rt;
            var tex = new Texture2D(_w, _h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0); tex.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes($"{Dir}/{_dev}_{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
