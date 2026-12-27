using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// Dec 17 design review: films every screen at an iPhone 16 Pro shape (19.5:9 with the Dynamic Island and home-bar
    /// insets) and an iPad shape (4:3), silent. The whole tour renders through one render texture of the device's size,
    /// with every canvas drawn by the main camera and scaled the way the device would scale it, so the shots show the
    /// real layout (name tags under the right players, buttons where the thumb finds them).
    /// Writes Logs/screen_tour/{iphone|ipad|iphone_se|iphone_mini}_*.png and a report_*.txt for each test.
    /// </summary>
    public class ScreenTourCaptureTests
    {
        const string Dir = "Logs/screen_tour";
        static readonly BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly StringBuilder _log = new StringBuilder();
        int _w, _h; string _dev; RenderTexture _rt;

        static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, NP).GetValue(o);
        static void Set(object o, string f, object v) => o.GetType().GetField(f, NP).SetValue(o, v);
        static object Call(object o, string m, params object[] a) => o.GetType().GetMethod(m, NP | BindingFlags.Public).Invoke(o, a);

        [UnityTest, Timeout(2400000)]
        public IEnumerator FilmEveryScreenOnPhoneAndTablet() => Film(new[]
        {
            // iPhone 16 Pro landscape: 852x393 pt, 59 pt each side for the island and corners, 21 pt home bar
            ("iphone", 1560, 720, new Rect(59f / 852, 21f / 393, 1 - 118f / 852, 1 - 21f / 393)),
            // iPad (11"): 1180x820 pt, 20 pt home bar
            ("ipad", 1180, 820, new Rect(0, 20f / 820, 1, 1 - 20f / 820)),
        });

        /// <summary>Dec 25: the two smallest shapes the game runs on: a short 16:9 screen with no insets, and a small one with a notch.</summary>
        [UnityTest, Timeout(2400000)]
        public IEnumerator FilmEveryScreenOnSmallPhones() => Film(new[]
        {
            // iPhone SE (3rd generation): 667x375 pt
            ("iphone_se", 1334, 750, new Rect(0, 0, 1, 1)),
            // iPhone 13 mini: 812x375 pt, 50 pt each side, 21 pt home bar
            ("iphone_mini", 1624, 750, new Rect(50f / 812, 21f / 375, 1 - 100f / 812, 1 - 21f / 375)),
        });

        IEnumerator Film((string dev, int w, int h, Rect safe)[] devices)
        {
            Directory.CreateDirectory(Dir);
            foreach (var d in devices) foreach (var f in Directory.GetFiles(Dir, d.dev + "_*")) if (char.IsDigit(Path.GetFileName(f)[d.dev.Length + 1])) File.Delete(f);
            Time.timeScale = 1f;
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            FootballGame.Game.Menu.MenuPages.Moving = false;   // only finished pages
            bool oldReplays = MatchRunner.ReplaysOn;
            int oldHalf = GameSetup.HalfSec;
            MatchRunner.ReplaysOn = false;
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "screen_tour_career.json");
            try
            {
                foreach (var (dev, w, h, safe) in devices) yield return Tour(dev, w, h, safe);
            }
            finally
            {
                Time.timeScale = 1f;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                MatchRunner.ReplaysOn = oldReplays; GameSetup.HalfSec = oldHalf;
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0;
                GameSetup.Started = false; GameSetup.Career = false; CareerSession.OpenHub = false;
                CareerSession.Delete(); CareerSession.PathOverride = null; ResumeStore.Clear();
                SafeFrame.Override = null; MatchControls.ScreenOverride = null;
                Unrig();
                File.WriteAllText($"{Dir}/report_{devices[0].dev}.txt", _log.ToString());
            }
        }

        IEnumerator Tour(string dev, int w, int h, Rect safe)
        {
            _dev = dev; _w = w; _h = h;
            SafeFrame.Override = safe;
            MatchControls.ScreenOverride = new Vector2(w, h);
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(w, h, 24);
            _log.AppendLine($"== {dev} {w}x{h} safe {safe}");

            // ------------------------------------------------------------ title and the screens it opens
            MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false; GameSetup.Online = false; GameSetup.Drill = false; GameSetup.Practice = -1;
            CareerSession.Delete(); ResumeStore.Clear(); FrontEnd.Opened = true;
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(1.2f);
            var front = Object.FindFirstObjectByType<FrontEnd>();
            Assert.IsNotNull(front);
            Shot("01_title");
            Call(front, "OpenAccount"); yield return Wait(0.8f);
            Shot("02_account");
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb.GetType().Name == "AccountScreen") { Call(mb, "Close"); break; }   // lives in Assembly-CSharp
            yield return Wait(0.3f);
            Call(front, "OpenOnline"); yield return Wait(0.8f);
            Shot("03_online_choose");
            var online = Object.FindFirstObjectByType<OnlineScreen>();
            Call(online, "HostLan"); yield return Wait(0.6f);
            Shot("04_online_code");
            Call(online, "Close"); yield return Wait(0.3f);
            if (Object.FindFirstObjectByType<OnlineScreen>() != null) { yield return SceneManager.LoadSceneAsync("Match"); yield return Wait(1.0f); front = Object.FindFirstObjectByType<FrontEnd>(); }
            OnlineSession.End();
            front.OpenTraining(); yield return Wait(1.2f); Shot("05_training");
            front.Back(); yield return Wait(1.2f);
            front.ShowMatchup(); yield return Wait(1.2f); Shot("05_matchup");
            front.Back(); yield return Wait(1.2f);
            front.ShowSettings(); yield return Wait(1.2f); Shot("05_settings");
            front.Back(); yield return Wait(1.2f);

            // ------------------------------------------------------------ career: position, build, every hub tab
            // rosters and ratings (Dec 18): offense, then the other unit of the next team
            Call(front, "OpenRosters"); yield return Wait(0.8f);
            Shot("05b_rosters_offense");
            var rost = Object.FindFirstObjectByType<RosterScreen>();
            if (rost != null)
            {
                rost.ShowTeam(4, true); yield return Wait(0.3f); Shot("05c_rosters_defense");
                rost.ShowTeam(4, false); yield return Wait(0.3f); Shot("05d_rosters_running_qb");
                rost.ShowPlayer(0); yield return Wait(0.3f); Shot("05e_roster_player");
                Call(rost, "Close"); yield return Wait(0.3f);
            }

            Call(front, "OpenCareer"); yield return Wait(0.8f);
            var career = Object.FindFirstObjectByType<CareerScreen>();
            Assert.IsNotNull(career);
            Shot("06_career_position");
            career.PickPosition(FootballGame.Sim.Career.CareerPos.QB); yield return Wait(0.4f);
            Shot("07_career_create");
            career.StartCareer(); yield return Wait(0.8f);
            Shot("08_hub_home");
            string[] tabs = { "home", "my_player", "schedule", "stats", "standings", "relationships" };
            for (int i = 1; i < tabs.Length; i++) { career.ShowTab(i); yield return Wait(0.4f); Shot($"09_hub_{i}_{tabs[i]}"); }
            // MY PLAYER with skill points planned on the first two ratings (the - / + / CONFIRM state)
            var cs = CareerSession.Save;
            cs.Dev.Bank = 6;
            var plan = (System.Collections.IDictionary)typeof(CareerScreen).GetField("_pending", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(career);
            var keys = FootballGame.Sim.Career.CareerRules.KeyRatings(cs.Player.Pos);
            career.ShowTab(1); plan[keys[0]] = 2; plan[keys[1]] = 1;
            Call(career, "ShowPlayer"); yield return Wait(0.4f); Shot("09_hub_1b_my_player_planned");
            plan.Clear();
            career.ShowGameLog(); yield return Wait(0.4f); Shot("10_hub_stats_game_by_game");
            Call(career, "ShowRosters"); yield return Wait(0.5f); Shot("10b_hub_rosters");
            career.ShowPracticePage(); yield return Wait(0.4f); Shot("11_hub_practice");
            career.ShowAbilities(); yield return Wait(0.4f); Shot("12_abilities");
            // the week, then a game: how it went, the story after it, home with a last game, and its box score
            career.ShowWeek(); yield return Wait(0.4f); Shot("12b_week");
            var line = new StatLine { Att = 14, Comp = 11, PassYd = 160, PassTd = 2, Car = 3, RushYd = 21 };
            var mine = new FootballGame.Sim.Career.TeamBox { Name = "Home", Comp = 11, Att = 14, PassYd = 160, PassTd = 2, Car = 12, RushYd = 64, RushTd = 1, Turnovers = 1, Sacks = 2 };
            mine.Leaders.Add("PASSING  M. Holloway  11/14, 160 YDS"); mine.Leaders.Add("RUSHING  D. Carter  9 FOR 43"); mine.Leaders.Add("RECEIVING  T. Brooks  5 FOR 81"); mine.Leaders.Add("TACKLES  J. Whitfield  6");
            var theirs = new FootballGame.Sim.Career.TeamBox { Name = "Visitors", Comp = 9, Att = 17, PassYd = 121, PassTd = 1, Car = 14, RushYd = 77, RushTd = 1, Turnovers = 2, Sacks = 1 };
            CareerSession.LastOutcome = FootballGame.Sim.Career.CareerRules.RecordGame(cs, 28, 20, line, 2, CareerSession.Today, mine, theirs);
            CareerSession.LastScore = "W 28-20 vs Brookside Bulls";
            career.Refresh(); yield return Wait(2.6f); Shot("12c_result");
            if (cs.HasStory) { career.Refresh(); yield return Wait(0.4f); Shot("12d_story"); career.AnswerStory(0); }
            career.ShowTab(0); yield return Wait(0.4f); Shot("12e_home_after_a_game");
            career.ShowBoxScore(cs.Log.Count - 1, career.Refresh); yield return Wait(0.4f); Shot("12f_box_score");
            CareerSession.Delete();

            // ------------------------------------------------------------ a short quick game: HUD, playbooks, audible, pause, final
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.HalfSec = 25;
            MatchRunner.SeedOverride = 97531;
            yield return SceneManager.LoadSceneAsync("Match");
            yield return Wait(0.3f);
            var runner = Object.FindFirstObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            var hud = Get<MatchHud>(runner, "_hud");
            var ctl = Get<MatchControls>(runner, "_ctl");
            bool offBook = false, defBook = false, offPre = false, defPre = false, aud = false, paused = false, live = false, defLive = false, final = false;
            float t0 = Time.realtimeSinceStartup, liveT = 0f, wait = 0f;
            Phase last = Phase.Final;
            while (Time.realtimeSinceStartup - t0 < 600f && !final)
            {
                yield return Frame();
                var m = Get<Match>(runner, "_m");
                if (m.Phase != last) { last = m.Phase; wait = 0f; liveT = 0f; }
                if (m.Phase == Phase.Live) liveT += Time.deltaTime;
                if (m.Phase == Phase.Final)
                {
                    if (!hud.MenuOpen) continue;
                    wait += Time.unscaledDeltaTime;
                    if (wait < 1.0f) continue;
                    Shot("20_final"); final = true; break;
                }
                if (m.NeedConvChoice) { m.ChooseConversion(false); continue; }
                if (m.NeedOffenseCall || m.NeedDefenseCall)
                {
                    if (!hud.MenuOpen) { Press(ctl, m, liveT); continue; }
                    wait += Time.unscaledDeltaTime;
                    if (wait < 0.8f) continue;
                    if (m.NeedOffenseCall)
                    {
                        if (!offBook) { Shot("13_offense_playbook"); offBook = true; }
                        Call(runner, "OnOffensePick", PassPlay());
                    }
                    else
                    {
                        if (!defBook) { Shot("15_defense_playbook"); defBook = true; }
                        Call(runner, "CallDefense", DefenseCalls.Calls[0].Id);
                        Set(runner, "_menuShown", false); hud.HideMenu();
                    }
                    continue;
                }
                if (!offPre && ctl.Mode == ControlMode.PreSnapOffense && m.PhaseT > 1.0 && !hud.MenuOpen) { Shot("14_offense_presnap"); offPre = true; }
                if (!defPre && ctl.Mode == ControlMode.PreSnapDefense && m.PhaseT > 0.8 && !hud.MenuOpen)
                {
                    Shot("16_defense_presnap_audible_and_tags"); defPre = true;
                    if (m.CanAudible)
                    {
                        Call(runner, "OpenAudible"); yield return Frame(); yield return Frame();
                        Shot("17_audible_cards"); aud = true;
                        Call(runner, "CloseAudible"); yield return Frame();
                    }
                    continue;
                }
                if (!live && m.Phase == Phase.Live && liveT > 1.2f) { Shot("18_live"); live = true; }
                // the tackle buttons with the longest message a miss can show, once it has settled from its pop
                if (!defLive && m.Phase == Phase.Live && ctl.Mode == ControlMode.Defense && liveT > 0.8f)
                {
                    hud.Toast("BROKEN TACKLE"); yield return Wait(0.3f);
                    Shot("18b_defense_live_message"); defLive = true;
                }
                if (offPre && defPre && !paused && m.Phase == Phase.PreSnap && m.PhaseT > 1.0 && !hud.MenuOpen)
                {
                    Call(runner, "Pause"); yield return Frame(); yield return Frame();
                    Shot("19a_pause");
                    Call(runner, "ShowSettingsMenu"); yield return Frame(); yield return Frame();
                    Shot("19b_settings");
                    Set(runner, "_paused", false); Time.timeScale = 1f; hud.HideMenu();
                    paused = true;
                    continue;
                }
                Press(ctl, m, liveT);
            }
            _log.AppendLine($"{dev} quick game: offBook {offBook} defBook {defBook} offPre {offPre} defPre {defPre} audible {aud} pause {paused} live {live} defense live {defLive} final {final} wall {Time.realtimeSinceStartup - t0:0}s");
            GameSetup.HalfSec = 120;
        }

        static readonly FieldInfo PField = typeof(MatchControls).GetField("_p", BindingFlags.NonPublic | BindingFlags.Instance);

        static void Press(MatchControls ctl, Match m, float liveT)
        {
            var p = (ControlPresses)PField.GetValue(ctl);
            switch (ctl.Mode)
            {
                case ControlMode.Kick: p.KickGo = true; p.KickPower = 0.85f; p.KickAim = 0; break;
                case ControlMode.PreSnapOffense: if (m.PhaseT > 1.8) p.Snap = true; break;
                case ControlMode.Quarterback: if (liveT > 1.9f) p.Pass1 = true; break;
                case ControlMode.Receiver: p.Catch = 1; break;
            }
            PField.SetValue(ctl, p);
        }

        static string PassPlay()
        {
            foreach (var p in Playbook.Plays) if (p.Type == PlayType.Pass) return p.Id;
            return Playbook.Plays[0].Id;
        }

        // ------------------------------------------------------------ device rig

        /// <summary>Every frame: the main camera draws into the device-sized texture, and every root canvas is drawn by
        /// it at the scale the device's CanvasScaler (1920x1080, Expand) would pick.</summary>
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
