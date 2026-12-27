using System.Collections;
using System.Linq;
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
    public class MyTeamCaptureTests : TeamCapture
    {
        protected override string Dir => "Logs/my_team";

        [UnityTest, Timeout(600000)]
        public IEnumerator MyTeamWorksFromTheTitleScreen()
        {
            foreach (var d in Devices) { yield return Title(d, true); yield return Tour(d.Name); }
        }

        IEnumerator Tour(string dev)
        {
            Shot("0_title");
            Press("MyTeam"); yield return Wait(1.2f);
            var screen = Screen;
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
            Assert.IsNull(Screen, "BACK closes it");
            Assert.IsNotNull(Find("MyTeam"), "and the title screen is back");
            // open it again: the lineup is still there
            Press("MyTeam"); yield return Wait(1.2f);
            screen = Screen;
            Assert.AreEqual(4, screen.Team.Players().Single(p => p.Template.Last == "Colley").Spot);
            screen.Close(); yield return Wait(0.2f);
        }
    }
}
