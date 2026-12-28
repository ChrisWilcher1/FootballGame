using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Every screen inside a match, one after the other and silent: the teams meeting, the scorebug and what pops up over the
    /// field, a touchdown, the playbook, the pause menu and its pages, and the final. At an iPhone 16 Pro, an iPhone SE and an
    /// iPad shape. Checks that the menus open, change and close. Writes Logs/match_screens/*.png.
    /// </summary>
    public class MatchScreensCaptureTests
    {
        const string Dir = "Logs/match_screens";
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
        int _w, _h; string _dev; RenderTexture _rt;
        int _home, _away, _half; float _volume; bool _replays;

        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, Any).GetValue(o);
        static void Set(object o, string f, object v) => o.GetType().GetField(f, Any).SetValue(o, v);
        static void Call(object o, string m, params object[] a) => o.GetType().GetMethod(m, Any).Invoke(o, a);

        [SetUp]
        public void Keep() { _home = GameSetup.Home; _away = GameSetup.Away; _half = GameSetup.HalfSec; _volume = AudioListener.volume; _replays = MatchRunner.ReplaysOn; }

        [TearDown]
        public void PutBack()
        {
            Unrig();
            Time.timeScale = 1f; Time.captureFramerate = 0;
            GameSetup.Home = _home; GameSetup.Away = _away; GameSetup.HalfSec = _half; GameSetup.Started = false;
            MatchRunner.ReplaysOn = _replays; MatchRunner.SeedOverride = 0;
            Game.Menu.MenuPages.Moving = true;
            if (ResumeStore.PathOverride != null) ResumeStore.Clear();
            ResumeStore.PathOverride = null;
            SafeFrame.Override = null; MatchControls.ScreenOverride = null;
            AudioListener.volume = _volume;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator EveryScreen()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir, "*.png")) File.Delete(f);
            AudioListener.volume = 0f; MatchRunner.ReplaysOn = false; Time.timeScale = 1f;
            string resume = Path.Combine(Application.temporaryCachePath, "match_screens"); Directory.CreateDirectory(resume);
            ResumeStore.PathOverride = resume;
            yield return Tour("iphone", 2340, 1080, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393), 0, 1);
            yield return Tour("iphone_se", 1334, 750, new Rect(0, 0, 1, 1), 2, 7);
            yield return Tour("ipad", 1640, 1140, new Rect(0, 20f / 820, 1, 1 - 20f / 820), 3, 5);
        }

        IEnumerator Tour(string dev, int w, int h, Rect safe, int home, int away)
        {
            _dev = dev; _w = w; _h = h; SafeFrame.Override = safe; MatchControls.ScreenOverride = new Vector2(w, h);
            _rt = new RenderTexture(w, h, 24);
            ResumeStore.Clear();
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Drill = false; GameSetup.Practice = -1; GameSetup.Tutorial = -1; GameSetup.HalfSec = 300;
            GameSetup.Home = home; GameSetup.Away = away;
            MatchRunner.Autoplay = false; MatchRunner.SeedOverride = (uint)(91 + home);
            yield return SceneManager.LoadSceneAsync("Match");
            float t = 0f; while (GameObject.Find("Matchup") == null && t < 10f) { yield return Frame(); t += Time.unscaledDeltaTime; }
            yield return Moment(1.2f); Shot("01_matchup");
            Assert.AreEqual(ControlMode.Hidden, Object.FindFirstObjectByType<MatchControls>().Mode, "no buttons while the teams meet");
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            var hud = Get<MatchHud>(runner, "_hud"); var m = Get<Match>(runner, "_m");
            Set(runner, "_tape", null);
            yield return Moment(3.2f);
            Assert.IsNull(hud.transform.Find("HudCanvas/Matchup"), "the matchup card has gone");

            // a dozen plays, unseen, so that there is something to count; then our own fourth down
            var kick = new MatchInput { KickGo = true };
            for (int i = 0, plays = 0; i < 60 * 60 * 8 && (plays < 12 || !m.NeedOffenseCall); i++)
            {
                if (m.NeedConvChoice) m.ChooseConversion(false);
                if (m.NeedOffenseCall) { if (plays >= 12) break; m.ChooseOffense(plays++ % 3 == 0 ? "slant" : "dive"); }
                if (m.NeedDefenseCall) m.ChooseDefense("cover2");
                m.Tick(m.Phase == Phase.PreSnap ? new MatchInput { Snap = true, KickGo = true } : kick, 1.0 / 60); m.Events.Clear();
            }
            yield return Wait(0.6f);

            hud.HideMenu(); m.SetSituation(4, 72, 80);
            Game.Menu.MenuPages.Moving = false;
            Call(runner, "ShowOffenseBook", 0); yield return Frame();
            Assert.IsTrue(hud.MenuOpen); Shot("02_offense_picks");
            hud.SelectTab(3); yield return Frame(); Assert.AreEqual(3, hud.CurrentTab); Shot("03_offense_deep");
            Set(runner, "_flip", true); Call(runner, "ShowOffenseBook", 4); yield return Frame(); Shot("04_offense_run_flipped"); Set(runner, "_flip", false);
            hud.SelectTab(6); yield return Frame(); Shot("05_special_teams");
            hud.PlayClock("PLAY CLOCK  8"); Call(runner, "ShowDefenseBook", 3); yield return Frame(); Shot("06_defense_blitz"); hud.PlayClock(null);
            m.SetSituation(1, 35, 45);
            Game.Menu.MenuPages.Moving = true;
            hud.HideMenu(); Time.captureFramerate = 60; Call(runner, "ShowOffenseBook", 0);
            for (int i = 0; i < 12; i++) { yield return Frame(); if (i % 4 == 1) Shot($"07_deal_{i:00}"); }
            Time.captureFramerate = 0; Game.Menu.MenuPages.Moving = false;

            Call(runner, "OnOffensePick", "slant"); Assert.IsFalse(hud.MenuOpen, "a pick closes the book");
            t = 0f; while (m.Phase != Phase.PreSnap && t < 8f) { yield return Frame(); t += Time.unscaledDeltaTime; }
            yield return Wait(0.8f); Shot("08_before_the_snap");
            Call(runner, "OpenAudible"); yield return Frame(); Shot("09_audible"); Call(runner, "CloseAudible");

            hud.Banner("FIRST DOWN!", 3f); hud.Toast("BROKEN TACKLE", 1.6f); hud.DevPop("+1 DEV  ·  BIG CATCH", 2f); yield return Wait(0.6f); Shot("10_banner_toast");
            hud.ClearBanner(); hud.Tip("COACH TIP", "Hold a receiver and drag to put the ball where only he can get it.");
            hud.ReplayTag(true); hud.ActionButton("SKIP REPLAY", true, () => { }); yield return Wait(1.6f); Shot("11_tip_replay");
            hud.HideTip(); hud.ReplayTag(false); hud.ActionButton(null, false, null);

            hud.Touchdown(m.Teams[0].Style);
            float at = 0f;
            foreach (float next in new[] { 0.12f, 0.3f, 1.1f, 1.75f }) { yield return Moment(next - at); at = next; Shot($"12_touchdown_{next * 100:000}"); }
            yield return Moment(0.6f);
            Assert.IsNull(hud.transform.Find("HudCanvas/Touchdown"), "the touchdown has gone");

            Call(runner, "Pause"); yield return Frame(); Assert.IsTrue(hud.MenuOpen); Shot("13_pause");
            Press("Btn SETTINGS"); yield return Frame(); Shot("14_settings");
            Assert.IsTrue(System.Array.Exists(Object.FindObjectsByType<Text>(FindObjectsSortMode.None), x => x.isActiveAndEnabled && x.text == (FootballGame.Game.Controls.ControlSettings.LeftHanded ? "Left" : "Right")), "the settings show their values");
            bool tags = MatchRunner.RatingTagsOn; Flip("Ratings before the snap"); Assert.AreNotEqual(tags, MatchRunner.RatingTagsOn, "the switch works"); Flip("Ratings before the snap");
            Press("Btn BACK"); yield return Frame();
            Press("Btn TEAM RATINGS"); yield return Frame(); Shot("15_ratings"); Press("Btn BACK"); yield return Frame();
            Press("Btn GAME STATS"); yield return Frame(); Shot("16_stats"); Press("Btn BACK"); yield return Frame();
            Press("Btn QUIT TO MAIN MENU"); yield return Frame(); Shot("17_quit");
            Call(runner, "ShowPauseMenu"); yield return Frame(); Press("Btn RESUME"); yield return Frame();
            Assert.IsFalse(hud.MenuOpen); Assert.AreEqual(1f, Time.timeScale, "RESUME starts the clock again");

            hud.ShowMenu("TOUCHDOWN! GO FOR", new List<(string, string, string)> { ("1 POINT", "One play from the 3", "1"), ("2 POINTS", "One play from the 10", "2") }, id => { }); yield return Frame(); Shot("18_go_for");
            hud.ShowCards("LESSON 1 COMPLETE  ·  Passing", "5 moves learned", new List<CardItem> { new CardItem("NEXT LESSON", "Lesson 2: running", "a", null, "RUNNING"), new CardItem("RUN IT AGAIN", "The passing lesson from the start", "b"), new CardItem("ALL LESSONS", "Pick any lesson", "c"), new CardItem("MAIN MENU", "Back to the title screen", "d") }, id => { }); yield return Frame(); Shot("19_lesson_done");
            hud.ShowReport("YOU WIN", "Rivets 24, Lights 17. Coach's ask delivered.", new List<CardItem> { new CardItem("B+", "6 REC  84 YDS  1 TD", null, null, "Your grade"), new CardItem("+9", "Your grade +3\nBig plays +3\nCoach's ask +2\nThe win +1", null, null, "Skill points"), new CardItem("64", "Up 5\nYou're now a starter!", null, null, "Coach's trust"), new CardItem("MADE", "Catch two touchdowns\n+200 fans", null, null, "Your statement") },
                new List<CardItem> { new CardItem("GAME STATS", null, "s"), new CardItem("CONTINUE", null, "c") }, id => { }); yield return Frame(); Shot("20_career_report");
            hud.HideMenu();
            var rows = new List<DriveRow> { new DriveRow { From = 25, To = 32, Down = "1ST & 10", Text = "Run for 7" }, new DriveRow { From = 32, To = 58, Down = "2ND & 3", Text = "Pass for 26", Big = true }, new DriveRow { From = 58, To = 100, Down = "1ST & 10", Text = "Pass for 42, TOUCHDOWN", Score = true } };
            hud.ShowDrive("YOUR OFFENSE  ·  DRIVE", "Your offense is on the field", new Color(0.05f, 0.22f, 0.36f), new Color(0.72f, 0.28f, 0.08f), rows, 3, "RIV 7  -  LIT 0", () => { }); yield return Frame(); Shot("21_drive"); hud.HideDrive();

            m.Score = new Score { H = 24, A = 17 }; Call(m, "Final", "clock");
            t = 0f; while (!hud.MenuOpen && t < 10f) { yield return Frame(); t += Time.unscaledDeltaTime; }
            yield return Wait(0.5f); Shot("22_final");
            Unrig();
            Game.Menu.MenuPages.Moving = true;
        }

        static void Press(string name)
        {
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (b.isActiveAndEnabled && b.name == name) { b.onClick.Invoke(); return; }
            Assert.Fail("no button " + name);
        }

        /// <summary>The switch on the same line as these words.</summary>
        static void Flip(string words)
        {
            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
                if (t.text == words)
                    foreach (var b in t.transform.parent.GetComponentsInChildren<Button>())
                        if (b.name == "Switch" && Mathf.Abs(((RectTransform)b.transform).anchoredPosition.y - t.rectTransform.anchoredPosition.y) < 20f) { b.onClick.Invoke(); return; }
            Assert.Fail("no switch " + words);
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

        /// <summary>Waits by the clock the menus and the big moments move on, which does not jump when a frame is slow.</summary>
        IEnumerator Moment(float seconds)
        {
            for (float t = 0f; t < seconds; t += Game.Menu.MenuMotion.Step) yield return Frame();
        }

        void Shot(string name)
        {
            Rig();
            var cam = Camera.main;
            if (cam == null) return;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_w, _h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes($"{Dir}/{_dev}_{name}.png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
