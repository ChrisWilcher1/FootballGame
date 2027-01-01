using System.Collections;
using System.Linq;
using FootballGame.Franchise;
using FootballGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FootballGame.Tests
{
    /// <summary>
    /// A new owner's first evening, through the real buttons: name and colors, styles, players, a lesson, the first match,
    /// then the season with a home and an away game, up to the title. Writes Logs/team_season/*.png.
    /// </summary>
    public class TeamSeasonCaptureTests : TeamCapture
    {
        protected override string Dir => "Logs/team_season";

        [UnityTest, Timeout(900000)]
        public IEnumerator ANewTeamPlaysItsFirstSeason()
        {
            var done = Enumerable.Range(Tutorial.Lessons.Length, Tutorial.TeamLessons.Length).ToDictionary(i => "fg.tutorial.done." + i, i => Tutorial.IsDone(i));
            foreach (var k in done.Keys) PlayerPrefs.DeleteKey(k);
            try { foreach (var d in Devices) { yield return Title(d, false); yield return Evening(d.Name == "iphone"); } }
            finally { foreach (var k in done) if (k.Value) PlayerPrefs.SetInt(k.Key, 1); else PlayerPrefs.DeleteKey(k.Key); PlayerPrefs.Save(); }
        }

        static bool Says(string text) => Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text == text);
        static void Type(string field, string text) => Object.FindObjectsByType<InputField>(FindObjectsSortMode.None).Single(f => f.name.StartsWith("Field " + field)).text = text;
        IEnumerator Next(string shot) { Press("Btn NEXT"); yield return Wait(0.9f); Shot(shot); }

        IEnumerator Evening(bool all)
        {
            Press("MyTeam"); yield return Wait(0.9f); Shot("01_name");
            Type("City", "Red Bluff"); Type("Team name", "Foxes");
            Press(Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == "Pair" && b.transform.parent.name == "Colors 1")); yield return Wait(0.2f);
            Press("Badge 3"); yield return Wait(0.3f); Shot("02_named");
            Assert.IsTrue(Says("Red Bluff"), "the city shows on the team's card");
            yield return Next("03_offense");
            Press("Style Run heavy"); yield return Wait(0.5f); Shot("04_run_heavy");
            yield return Next("05_defense");
            Press("Style Pressure"); yield return Wait(0.5f);
            Press("Btn NEXT"); yield return Portraits(); Shot("06_players");
            Assert.AreEqual("Boldin", Screen.Team.Players()[4].Template.Last, "the run-heavy back");
            Press("Btn DEFENSE"); yield return Wait(0.9f); Shot("07_players_defense");
            yield return Next("08_controls");

            if (all)
            {
                yield return Reload(() => Press("TeamLesson0"));
                yield return Wait(2.5f); Shot("09_lesson");
                Assert.IsTrue(Says("Lesson 1 of 3. Next: snap the ball."), "the playbook says what the coach card under it says");
                Assert.AreEqual("Foxes", Game.Teams[0].Style.Name); Assert.AreEqual("Miles Farraday", Game.Teams[0].Offense[3].Name);
                yield return Reload(() => Call(Runner, "Leave", "team"));
                yield return Wait(0.9f);
                Assert.AreEqual(SetupStep.Controls, Screen.Team.Setup, "back at the same step");
            }
            Press("Btn I KNOW THE CONTROLS"); yield return Wait(0.9f); Shot("10_first_match");
            MatchRunner.SeedOverride = 20261227;
            yield return Reload(() => Press("Btn PLAY YOUR FIRST MATCH"));
            MatchRunner.SeedOverride = 0;
            yield return Wait(1.6f); Shot("11_matchup");
            Assert.AreEqual("Badgers", Game.Teams[1].Style.Name);
            Assert.AreEqual(60.0, Game.Clock, 1.0, "one-minute halves"); Assert.AreEqual(120, GameSetup.HalfSec, "the usual setting is left alone");
            yield return Whistle(14, 7); Shot("12_first_final");
            yield return Reload(() => Press("Btn CONTINUE"));
            yield return Portraits(); Shot("13_season");
            Assert.IsTrue(Says("You beat the Fernwick Badgers 14 to 7."));
            Assert.AreEqual(1, Screen.Team.Season.Number);

            // week 1 at home, week 2 away
            yield return Reload(() => Press("Btn PLAY GAME"));
            yield return Wait(1.6f);
            Assert.AreEqual(0, Game.Human);
            yield return Whistle(21, 14);
            yield return Reload(() => Press("Btn CONTINUE"));
            yield return Portraits(); Shot("14_week_2");
            // the first draw decides who receives: a seed where you kick, so KICK is in the picture on every device
            uint seed = 1; while (new FootballGame.Sim.Core.SimRandom(seed).Next() >= 0.5) seed++;
            MatchRunner.SeedOverride = seed;
            yield return Reload(() => Press("Btn PLAY GAME"));
            MatchRunner.SeedOverride = 0;
            yield return Wait(1.6f); Shot("15_away_matchup");
            Assert.AreEqual(1, Game.Human, "you are the visitor"); Assert.AreEqual("Foxes", Game.Teams[1].Style.Name);
            float t0 = Time.realtimeSinceStartup;
            while (Game.TickNo < 60) { Rig(); yield return null; Assert.Less(Time.realtimeSinceStartup - t0, 60f, "the game starts"); }
            yield return Wait(3f); Shot("16_away_play");
            yield return Whistle(7, 10); Shot("17_away_final");
            yield return Reload(() => Press("Btn CONTINUE"));
            yield return Portraits();
            Assert.IsTrue(Says("You beat the Fernwick Badgers 10 to 7."));
            Press("Btn SCHEDULE"); yield return Wait(0.9f); Shot("18_schedule");
            Press("Btn BACK"); yield return Wait(0.9f);
            Press("Btn NAME AND COLORS"); yield return Wait(0.9f); Shot("19_name_later");
            Press("Btn BACK"); yield return Wait(0.9f);
            Press("Btn STYLES"); yield return Wait(0.9f);
            Press("Btn DEFENSE"); yield return Wait(0.5f); Shot("20_styles_later");
            Press("Btn BACK"); yield return Wait(0.9f);

            // the rest of the season without playing it
            var team = Screen.Team;
            for (var g = SeasonRules.Next(team.Season); g != null; g = SeasonRules.Next(team.Season)) Assert.IsNull(team.RecordGame(1, g.Round, 24, 10));
            Screen.ShowSeason(); yield return Wait(0.9f); Shot("21_champions");
            Assert.AreEqual(0, SeasonRules.Champion(team.Season));
            Press("Btn SCHEDULE"); yield return Wait(0.9f); Shot("22_playoffs");
            Press("Btn BACK"); yield return Wait(0.9f);
            Press("Btn PLAY ANOTHER SEASON"); yield return Wait(0.5f);
            Assert.AreEqual(2, team.Season.Number);
        }
    }
}
