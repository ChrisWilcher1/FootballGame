using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using FootballGame.FranchiseUI;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Plays one match with the owner's team, through the real buttons: a swap on My Team, a club to play, the kickoff, a
    /// game closed and picked back up, the final whistle and the way back to My Team. Then films some plays with the
    /// computer playing both sides. Writes Logs/team_game/*.png.
    /// </summary>
    public class TeamGameCaptureTests
    {
        const string Dir = "Logs/team_game";
        int _w, _h; string _dev; RenderTexture _rt;

        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
        static void Call(object o, string f, params object[] a) => o.GetType().GetMethod(f, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, a);
        static MatchRunner Runner => Object.FindFirstObjectByType<MatchRunner>();
        static Match Game => Get<Match>(Runner, "_m");

        [UnityTest, Timeout(900000)]
        public IEnumerator YourTeamPlaysAMatch()
        {
            Directory.CreateDirectory(Dir);
            float volume = AudioListener.volume; AudioListener.volume = 0f;
            string save = Path.Combine(Application.temporaryCachePath, "team_game_capture.json"), resume = Path.Combine(Application.temporaryCachePath, "team_game_resume");
            Directory.CreateDirectory(resume);
            TeamSession.PathOverride = save; ResumeStore.PathOverride = resume; ResumeStore.Clear();
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "team_game_capture_career.json");
            bool offered = Tutorial.Offered; Tutorial.Offered = true; int half = GameSetup.HalfSec;
            FrontEnd.Opened = true; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Practice = -1; GameSetup.TeamGame = null; MatchRunner.Autoplay = false;
            try
            {
                yield return Tour(save, "iphone", 2340, 1080, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), true);
                yield return Tour(save, "iphone_se", 1334, 750, new Rect(0, 0, 1, 1), false);
                yield return Tour(save, "ipad", 1640, 1140, new Rect(0, 20f / 820, 1, 1 - 20f / 820), false);
            }
            finally
            {
                Time.timeScale = 1f;
                foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (cam.targetTexture == _rt) cam.targetTexture = null;
                foreach (var f in new[] { save, save + ".bak" }) if (File.Exists(f)) File.Delete(f);
                ResumeStore.Clear(); MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.TeamGame = null; GameSetup.Resume = false; TeamMode.Reopen = false;
                AudioListener.volume = volume; Tutorial.Offered = offered; GameSetup.HalfSec = half;
                TeamSession.PathOverride = null; CareerSession.PathOverride = null; ResumeStore.PathOverride = null; SafeFrame.Override = null; MatchControls.ScreenOverride = null;
            }
        }

        IEnumerator Tour(string save, string dev, int w, int h, Rect safe, bool all)
        {
            foreach (var f in new[] { save, save + ".bak" }) if (File.Exists(f)) File.Delete(f);
            _dev = dev; _w = w; _h = h; SafeFrame.Override = safe; MatchControls.ScreenOverride = new Vector2(w, h);
            _rt = new RenderTexture(w, h, 24);
            GameSetup.Started = false; GameSetup.TeamGame = null; GameSetup.Resume = false; TeamMode.Reopen = false; ResumeStore.Clear();   // from the title screen, not the last match
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(1f);
            GameSetup.HalfSec = 120;   // whatever this computer's saved setting is (the title screen has just read it)
            Press("MyTeam"); yield return Portraits();
            Press("Btn RESERVES"); yield return Wait(0.9f);
            Press("Card Rafe Colley"); yield return Wait(0.9f);
            Press("Btn COMPARE AND SWAP"); yield return Wait(0.9f);
            Press("Btn SWAP THESE TWO"); yield return Wait(0.9f); Shot("1_my_team");
            Press("Btn PLAY A MATCH"); yield return Wait(0.9f); Shot("2_opponents");

            // kickoff
            MatchRunner.SeedOverride = 20261227;
            var title = Runner;
            Press("Btn PLAY THE HERONS");
            while (Runner == null || Runner == title) yield return null;
            MatchRunner.SeedOverride = 0;
            yield return Wait(1.6f); Shot("3_matchup");
            CheckTeams();
            Assert.AreEqual(0, Game.Human, "you play the home side");

            if (all)
            {
                // the app closes and the game is picked back up from the title screen
                float t0 = Time.realtimeSinceStartup;
                while (Game.TickNo < 60) { Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 60f, "the game starts"); }
                Call(Runner, "SaveForResume");
                int tick = Game.TickNo; string text = GameSetup.TeamGame;
                GameSetup.Started = false; GameSetup.TeamGame = null;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(0.5f); Shot("4_resume_card");
                title = Runner;
                Assert.IsTrue(ResumeStore.Arm(), "there is a game to pick up");
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(0.5f); Shot("5_picked_up");
                Assert.AreEqual(text, GameSetup.TeamGame); Assert.GreaterOrEqual(Game.TickNo, tick, "where it left off");
                CheckTeams();
                Time.timeScale = 1f;
                Runner.GetType().GetField("_paused", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(Runner, false);
            }

            // the final whistle, and back to My Team with the result
            Game.Score = new Score { H = 21, A = 14 };
            Call(Game, "Final", "time");
            yield return Wait(1.5f); Shot("6_final");
            title = Runner;
            Call(Runner, "Leave", "team");
            while (Runner == null || Runner == title) yield return null;
            yield return Portraits(); Shot("7_back");
            Assert.IsNull(GameSetup.TeamGame);
            Assert.IsTrue(Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text == "You beat the Copper Bay Herons 21 to 14."), "My Team says how it went");

            if (!all) yield break;
            // some plays, with the computer on both sides
            var screen = Object.FindFirstObjectByType<MyTeamScreen>();
            TeamGames.Arm(screen.Team, FranchiseMatch.Opponents.Find("copperbay"));
            MatchRunner.Autoplay = true; MatchRunner.SeedOverride = 20261227;
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(0.5f);   // the match is made in the first frame after the scene loads
            CheckTeams();
            // five pictures with each side on offense, so both of the owner's units are seen
            int shots = 0; int last = -1; var side = new int[2]; float start = Time.realtimeSinceStartup;
            while (shots < 10 && Time.realtimeSinceStartup - start < 300f)
            {
                Rig(); yield return null;
                var m = Game;
                if (m.Phase == Phase.PreSnap || m.Phase == Phase.Live)
                {
                    int key = m.TickNo / 90;
                    if (key != last && side[m.Poss] < 5) { last = key; side[m.Poss]++; Shot($"8_play_{shots++:00}_{(m.Poss == 0 ? "ours" : "theirs")}_{m.Phase}"); }
                }
            }
            MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
            Assert.Greater(side[0], 2, "plays with the owner's offense were filmed");
            Assert.Greater(side[1], 2, "plays with the owner's defense were filmed");
        }

        /// <summary>The 14 on the field are the 14 on the screen, after the swap.</summary>
        static void CheckTeams()
        {
            var home = Game.Teams[0];
            Assert.AreEqual("Rafe Colley", home.Offense[(int)OffRole.RB].Name);
            Assert.AreEqual("Teague Marlow", home.Offense[(int)OffRole.QB].Name);
            Assert.AreEqual("Lucan Adair", home.Defense[(int)DefRole.S].Name);
            Assert.AreEqual("Herons", Game.Teams[1].Style.Name);
        }

        IEnumerator Portraits()
        {
            yield return Wait(0.3f);
            var screen = Object.FindFirstObjectByType<MyTeamScreen>();
            Assert.IsNotNull(screen, "My Team is open");
            float t0 = Time.realtimeSinceStartup;
            while (!screen.PortraitsDone) { Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 60f, "portraits"); }
            yield return Wait(0.9f);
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
