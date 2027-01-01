using System.Collections;
using System.Linq;
using System.Reflection;
using FootballGame.FranchiseUI;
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
    /// Plays one match with the owner's team, through the real buttons: a swap on My Team, a club to play, the kickoff, a
    /// game closed and picked back up, the final whistle and the way back to My Team. Then films some plays with the
    /// computer playing both sides. Writes Logs/team_game/*.png.
    /// </summary>
    public class TeamGameCaptureTests : TeamCapture
    {
        protected override string Dir => "Logs/team_game";

        [UnityTest, Timeout(900000)]
        public IEnumerator YourTeamPlaysAMatch()
        {
            foreach (var d in Devices) { yield return Title(d, true); yield return Tour(d.Name == "iphone"); }
        }

        IEnumerator Tour(bool all)
        {
            Press("MyTeam"); yield return Portraits();
            Press("Btn RESERVES"); yield return Wait(0.9f);
            Press("Card Rafe Colley"); yield return Wait(0.9f);
            Press("Btn COMPARE AND SWAP"); yield return Wait(0.9f);
            Press("Btn SWAP THESE TWO"); yield return Wait(0.9f); Shot("1_my_team");
            Press("Btn PLAY A MATCH"); yield return Wait(0.9f);
            Shot("1b_play"); Press("Btn PICK A CLUB"); yield return Wait(0.9f); Shot("2_opponents");

            // kickoff
            MatchRunner.SeedOverride = 20261227;
            yield return Reload(() => Press("Btn PLAY THE HERONS"));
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
                Assert.IsTrue(ResumeStore.Arm(), "there is a game to pick up");
                yield return SceneManager.LoadSceneAsync("Match");
                yield return Wait(0.5f); Shot("5_picked_up");
                Assert.AreEqual(text, GameSetup.TeamGame); Assert.GreaterOrEqual(Game.TickNo, tick, "where it left off");
                CheckTeams();
                Time.timeScale = 1f;
                Runner.GetType().GetField("_paused", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(Runner, false);
            }

            // the final whistle, and back to My Team with the result
            yield return Whistle(21, 14); Shot("6_final");
            yield return Reload(() => Call(Runner, "Leave", "team"));
            yield return Portraits(); Shot("7_back");
            Assert.IsNull(GameSetup.TeamGame);
            Assert.IsTrue(Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text == "You beat the Copper Bay Herons 21 to 14."), "My Team says how it went");

            if (!all) yield break;
            // some plays, with the computer on both sides
            TeamGames.ArmFriendly(Screen.Team, FranchiseMatch.Opponents.Find("copperbay"));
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
    }
}
