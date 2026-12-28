using System.Collections;
using System.IO;
using System.Reflection;
using FootballGame.Game;
using FootballGame.Sim.Matches;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FootballGame.Tests
{
    /// <summary>
    /// Walks career mode through the real scenes and films each step (Logs/career/*.png): the create-a-player
    /// screen, the season hub, the career game at the club's home ground, the final card after the game (the result
    /// recorded and saved), and the hub again with the last game on it. Uses a throwaway save file. Runs silent.
    /// </summary>
    public class CareerCaptureTests
    {
        const int W = 960, H = 540;

        [UnityTest, Timeout(900000)]
        public IEnumerator WalkThroughACareerGame()
        {
            Directory.CreateDirectory("Logs/career");
            float oldVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            FootballGame.Game.Menu.MenuPages.Moving = false;   // only finished pages
            CareerSession.PathOverride = Path.Combine(Application.temporaryCachePath, "career_capture_test.json");
            CareerSession.Delete(); ResumeStore.Clear();   // a game left over from an earlier run would turn PLAY into RESUME
            var log = new System.Text.StringBuilder();
            try
            {
                // 1. title → career: no save yet, so the create-a-player page
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Career = false;
                MatchRunner.SeedOverride = 4321;
                CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var screen = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(screen, "the career screen opens from the title");
                Shot("0_position");
                screen.PickPosition(FootballGame.Sim.Career.CareerPos.QB);
                screen.SetName("Marcus", "Holloway");
                screen.ShowCreate_ForTests();
                yield return Wait(0.6f);
                Shot("1_create");
                // Dec 21: body type, starting skills, then the rookie card (the 3D model turns on each card)
                screen.PickBody(0);
                yield return Wait(0.6f);
                Shot("1b_body");
                screen.ShowSkills();
                yield return Wait(0.4f);
                Shot("1c_skills");
                screen.ShowCard();
                yield return Wait(0.8f);
                Shot("1d_rookie_card");

                // 2. start the career → the season hub
                screen.StartCareer();
                Assert.IsNotNull(CareerSession.Save);
                Assert.AreEqual("Holloway", CareerSession.Save.Player.Last);
                Assert.AreEqual("POCKET", CareerSession.Save.Player.Build);
                Assert.AreEqual(73, FootballGame.Sim.Career.CareerRules.RatingOf(CareerSession.Save, FootballGame.Sim.Players.Rating.PWR) ?? 0, 3, "body +3 and some starting points");
                Assert.IsTrue(File.Exists(CareerSession.PathOverride), "a new career is saved straight away");
                yield return Wait(0.3f);
                Shot("2_hub");

                // 2b. the weekly drill on the real field (the CPU runs the reps), then back to the hub
                Assert.IsTrue(FootballGame.Sim.Career.CareerRules.CanTrain(CareerSession.Save));
                MatchRunner.Autoplay = true;
                screen.PlayDrill();
                yield return null;
                yield return Wait(6.0f);
                var drillRunner = Object.FindFirstObjectByType<MatchRunner>();
                NoTape(drillRunner);
                var dm = (Match)typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(drillRunner);
                Assert.IsNotNull(dm.Drill, "the drill scene runs a drill");
                Shot("2b_drill");
                for (int i = 0; i < 60 * 60 * 10 && dm.Phase != Phase.Final; i++) { dm.Tick(default, 1.0 / 60); dm.Events.Clear(); }
                Assert.AreEqual(Phase.Final, dm.Phase);
                yield return Wait(1.0f);
                Assert.IsFalse(FootballGame.Sim.Career.CareerRules.CanTrain(CareerSession.Save), "the drill counted for this week");
                Assert.IsNotNull(CareerSession.LastDrill);
                log.AppendLine($"drill: {dm.Drill.Name} {dm.Drill.Good}/{dm.Drill.Reps} -> {CareerSession.LastDrill}");
                Shot("2c_drill_done");
                MatchRunner.Autoplay = false; GameSetup.Started = false; GameSetup.Drill = false; CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                screen = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(screen);
                Shot("2d_hub_after_drill");

                // 2e. a game you play: the play-call cards lead with the plays built around your player, and the
                // gold ring and name tag ride on him at the line (this game is left unfinished)
                MatchRunner.Autoplay = false;
                screen.PlayGame();
                yield return null;
                yield return Wait(6.0f);
                var liveRunner = Object.FindFirstObjectByType<MatchRunner>();
                NoTape(liveRunner);
                var lm = (Match)typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(liveRunner);
                var pos = CareerSession.Save.Player.Pos;
                bool def = FootballGame.Sim.Career.CareerRules.IsDefense(pos);
                var kick = new MatchInput { KickGo = true };
                for (int i = 0; i < 60 * 60 * 20 && !(def ? lm.NeedDefenseCall : lm.NeedOffenseCall); i++) { lm.Tick(kick, 1.0 / 60); lm.Events.Clear(); }
                Assert.IsTrue(def ? lm.NeedDefenseCall : lm.NeedOffenseCall, "your unit gets to call a play");
                yield return Wait(0.8f);
                Shot("2e_featured_plays");
                var feat = FootballGame.Sim.Career.CareerStar.For(pos)[0].Id;
                if (def) lm.ChooseDefense(feat); else lm.ChooseOffense(feat);
                for (int i = 0; i < 600 && lm.Phase != Phase.PreSnap; i++) { lm.Tick(default, 1.0 / 60); lm.Events.Clear(); }
                yield return Wait(1.0f);
                Shot("2f_star_at_the_line");
                log.AppendLine($"featured: {pos} -> {feat}, phase {lm.Phase}");
                MatchRunner.Autoplay = false; GameSetup.Started = false; CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                screen = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(screen);

                // 3. play the week-one game (the CPU plays it for us). The 2e game was left mid-way and saved for
                // resume; PLAY would pick it up (paused, WELCOME BACK), so drop it: this step wants a fresh game.
                ResumeStore.Clear();
                MatchRunner.Autoplay = true;
                screen.PlayGame();
                yield return null;
                yield return Wait(6.0f);
                var runner = Object.FindFirstObjectByType<MatchRunner>();
                Assert.IsNotNull(runner);
                log.AppendLine("venue: " + runner.Venue.Name + " (" + runner.Venue.Roof + ", " + runner.Venue.Sky + ", " + runner.Venue.Backdrop + ")");
                StringAssert.Contains("Field", runner.Venue.Name, "a local-league game is at a local ground");
                Shot("3_game");

                // 4. run the game to the end in the sim, then let the runner show the final card and record it
                NoTape(runner);
                // the fast-forward below would cross the late-game clutch offer, which pauses the game for an answer
                typeof(MatchRunner).GetField("_clutchOffered", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(runner, true);
                var m = (Match)typeof(MatchRunner).GetField("_m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runner);
                Assert.IsNotNull(m);
                for (int i = 0; i < 60 * 60 * 30 && m.Phase != Phase.Final; i++) { m.Tick(default, 1.0 / 60); m.Events.Clear(); }
                Assert.AreEqual(Phase.Final, m.Phase);
                // the test jumped the sim past a play call the runner had a menu up for: let it show the final card
                typeof(MatchRunner).GetField("_menuShown", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(runner, false);
                // a drive-tracker cut-away that was on when the game ended plays out its rows first
                for (float w = 0; w < 30f && CareerSession.Save.Games == 0; w += Time.unscaledDeltaTime) yield return null;
                yield return Wait(1.0f);
                if (CareerSession.Save.Games != 1)
                {
                    var f = BindingFlags.NonPublic | BindingFlags.Instance;
                    string St(string n) { var fi = typeof(MatchRunner).GetField(n, f); return n + "=" + (fi != null ? fi.GetValue(runner) : "?"); }
                    log.AppendLine("NOT RECORDED: " + string.Join(" ", St("_paused"), St("_menuShown"), St("_cutting"), St("_cutRunning"), St("_rep"), St("_flyT"), St("_onlineOver"), St("_attract")) + $" ts={Time.timeScale} phase={m.Phase} runnerM={(typeof(MatchRunner).GetField("_m", f).GetValue(runner) == m)}");
                }
                Assert.AreEqual(1, CareerSession.Save.Games, "the game went into the career");
                Assert.IsNotNull(CareerSession.LastOutcome);
                var saved = JsonUtility.FromJson<FootballGame.Sim.Career.CareerSave>(File.ReadAllText(CareerSession.PathOverride));
                Assert.AreEqual(1, saved.Games, "and was saved");
                log.AppendLine($"final {m.Score.H}-{m.Score.A}: {CareerSession.LastScore}, grade {CareerSession.LastOutcome.Letter}, dev +{CareerSession.LastOutcome.DevPoints}");
                Shot("4_final");

                // 5. CONTINUE → back to the hub, with the last game shown
                MatchRunner.Autoplay = false; GameSetup.Started = false; CareerSession.OpenHub = true;
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(1.0f);
                var hub = Object.FindFirstObjectByType<CareerScreen>();
                Assert.IsNotNull(hub, "the hub opens again after the game");
                Assert.IsTrue(CareerSession.Save.HasStory, "a story moment waits after the game");
                Shot("5_hub_story");
                yield return Wait(1.2f); Shot("5a_level_up_settled");   // the reveal's big number counts up and pops in
                log.AppendLine($"story: {CareerSession.Save.Story.Text} [{CareerSession.Save.Story.ALabel} / {CareerSession.Save.Story.BLabel}]");
                hub.Refresh(); yield return Wait(0.3f); Shot("5c_story");
                hub.AnswerStory(0);
                yield return Wait(0.3f);
                Assert.IsFalse(CareerSession.Save.HasStory);
                Shot("5b_hub_after");
                hub.ShowStats();
                yield return Wait(0.3f);
                Shot("6_stats");
                // Dec 17 hub redesign: every tab, the game log and a box score
                hub.ShowTab(0); yield return Wait(0.3f); Shot("6a_home");
                hub.ShowTab(1); yield return Wait(0.3f); Shot("6b_my_player");
                hub.ShowTab(2); yield return Wait(0.3f); Shot("6c_schedule");
                hub.ShowGameLog(); yield return Wait(0.3f); Shot("6d_game_by_game");
                hub.ShowBoxScore(CareerSession.Save.Log.Count - 1, hub.Refresh); yield return Wait(0.3f); Shot("6e_box_score");
                hub.ShowTab(4); yield return Wait(0.3f); Shot("6f_standings");
                hub.ShowPracticePage(); yield return Wait(0.3f); Shot("6g_practice");
                Assert.AreEqual(1, CareerSession.Save.Log.Count, "the game is in the game log");
                Assert.IsNotNull(CareerSession.Save.Log[0].UsBox, "with a box score");
                log.AppendLine("box: " + string.Join(" | ", CareerSession.Save.Log[0].UsBox.Leaders) + " || " + string.Join(" | ", CareerSession.Save.Log[0].ThemBox.Leaders));
                hub.ShowTab(0);

                // 7. play out the season with big games: promotion brings offers, and you pick where to sign
                var save = CareerSession.Save;
                var great = new StatLine { Tgt = 8, Rec = 7, RecYd = 120, RecTd = 2, Car = 12, RushYd = 90, RushTd = 1, Att = 14, Comp = 11, PassYd = 160, PassTd = 2, Tkl = 7, Sack = 2, DefInt = 1, Pbu = 2 };
                while (FootballGame.Sim.Career.CareerRules.Next(save) != null) FootballGame.Sim.Career.CareerRules.RecordGame(save, 35, 7, great, 3);
                save.HasStory = false;
                CareerSession.Write();
                hub.Refresh();
                yield return Wait(0.3f);
                log.AppendLine($"season: promoted {save.History[save.History.Count - 1].Promoted}, offers {save.Offers.Count}, trust {save.Trust}, fans {save.Fans}, legacy {FootballGame.Sim.Career.CareerRise.Legacy(save)}");
                Shot("7_offers");
                if (save.Offers.Count > 1) FootballGame.Sim.Career.CareerRise.ChooseOffer(save, save.Offers[save.Offers.Count - 1]);
                FootballGame.Sim.Career.CareerRules.NextSeason(save);
                CareerSession.LastOutcome = null; CareerSession.Write();
                hub.Refresh();
                yield return Wait(0.3f);
                log.AppendLine($"new club: {save.League.Teams[0].Name} ({FootballGame.Sim.Career.CareerRules.Tiers[save.TierNo].Name})");
                Shot("8_new_club");

                // 9-15. the story layer (Dec 15): week card, the people, abilities, the combine and draft night
                hub.ShowWeek(); yield return Wait(0.3f); Shot("9_week_card");
                hub.ShowPeople(); yield return Wait(0.3f); Shot("10_people");
                hub.ShowAbilities(); yield return Wait(0.3f); Shot("11_abilities");
                save.TierNo = 2; save.League = FootballGame.Sim.Career.CareerRules.NewLeague(2, save.Season, save.Seed, save.ProTeam);
                FootballGame.Sim.Career.CareerStory.Cast(save);
                while (FootballGame.Sim.Career.CareerRules.Next(save) != null) FootballGame.Sim.Career.CareerRules.RecordGame(save, 35, 7, great, 3);
                save.HasStory = false; CareerSession.LastOutcome = null; CareerSession.Write();
                Assert.IsTrue(save.CombineDue, "promotion out of the National Series goes to the combine");
                hub.Refresh(); yield return Wait(0.3f); Shot("12_combine_invite");
                hub.ShowCombine(); yield return Wait(0.7f); Shot("13_combine");
                for (int e = 0; e < 3; e++) { hub.CombineTapNow(); yield return Wait(e == 0 ? 0.4f : 0.1f); if (e == 0) Shot("13b_forty"); yield return Wait(1.6f); }
                yield return Wait(0.8f);   // the three results pop in one after another
                Shot("14_combine_results");
                Assert.IsTrue(save.Combine.Done);
                hub.ShowDraft(); yield return Wait(7f); Shot("15_draft_night");
                log.AppendLine($"combine: 40 {save.Combine.Forty:0.00}, grade {save.Combine.Grade}; draft round {save.Draft.Round} pick {save.Draft.Pick} -> {FootballGame.Sim.Teams.League.Teams[save.Draft.Team].Name}{(save.Draft.TradeUp ? " (trade up)" : "")}");
                log.AppendLine($"awards: {save.Awards.Count}, cast: {string.Join(", ", save.Cast.ConvertAll(c => c.Role + " " + c.Name + " " + c.Mood))}");
            }
            finally
            {
                MatchRunner.Autoplay = false; MatchRunner.SeedOverride = 0; Time.timeScale = 1f;
                GameSetup.Started = false; GameSetup.Career = false; GameSetup.Drill = false; CareerSession.OpenHub = false;
                CareerSession.Delete(); ResumeStore.Clear();
                CareerSession.PathOverride = null;
                AudioListener.volume = oldVolume; FootballGame.Game.Menu.MenuPages.Moving = true;
                File.WriteAllText("Logs/career/career_report.txt", log.ToString());
            }
        }

        /// <summary>
        /// This test ticks the match itself (fast-forwarding), which the runner's tape (replays, resume) can't record:
        /// drop the tape so the runner doesn't throw "tape and match out of step".
        /// </summary>
        static void NoTape(MatchRunner r) => typeof(MatchRunner).GetField("_tape", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(r, null);

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += FootballGame.Game.Menu.MenuMotion.Step; }
        }

        /// <summary>Renders the main camera with every overlay canvas drawn into it (overlay UI isn't part of a camera render).</summary>
        static void Shot(string name)
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam);
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                if (!canvases[i].isRootCanvas || modes[i] != RenderMode.ScreenSpaceOverlay) continue;
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = cam;
                canvases[i].planeDistance = cam.nearClipPlane + 0.1f;   // in front of the whole scene; canvases still sort by order
            }
            var rt = RenderTexture.GetTemporary(W, H, 24);
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.aspect = W / (float)H;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = old; cam.ResetAspect();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i].isRootCanvas && modes[i] == RenderMode.ScreenSpaceOverlay) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = null; }
            File.WriteAllBytes("Logs/career/" + name + ".png", tex.EncodeToPNG());
        }
    }
}
