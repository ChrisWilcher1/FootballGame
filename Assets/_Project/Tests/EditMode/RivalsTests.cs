using FootballGame.Game;
using NUnit.Framework;
using UnityEngine;

namespace FootballGame.Tests
{
    /// <summary>The records kept online: rivals, streaks, names and the place two rivals meet. The phone's own book is put back afterwards.</summary>
    public class RivalsTests
    {
        const string ListKey = "fg.online.rivals";
        string _was;

        [SetUp] public void Empty() { _was = PlayerPrefs.GetString(ListKey, ""); PlayerPrefs.SetString(ListKey, ""); Rivals.Reload(); }
        [TearDown] public void PutBack() { PlayerPrefs.SetString(ListKey, _was); PlayerPrefs.Save(); Rivals.Reload(); }

        [Test]
        public void ARivalryAddsUpAndSurvivesARestart()
        {
            Rivals.Record(7, "dave", 1, 21, 14); Rivals.Record(7, "dave", 1, 14, 7); Rivals.Record(7, "Dave!", -1, 0, 6);
            Rivals.Record(9, "", -1, 3, 10);
            Rivals.RecordQuick(1, 7, 0);
            Rivals.Reload();
            var d = Rivals.Find(7);
            Assert.AreEqual("DAVE", d.Name); Assert.AreEqual(2, d.W); Assert.AreEqual(1, d.L); Assert.AreEqual(-1, d.Streak);
            Assert.AreEqual(0, d.LastMine); Assert.AreEqual(6, d.LastTheirs);
            Assert.AreEqual("YOU LEAD 2 - 1", Rivals.Standing(d));
            Assert.AreEqual("FRIEND LEADS 1 - 0", Rivals.Standing(Rivals.Find(9)));
            Assert.AreEqual("9", Rivals.All.List[0].Id, "the last one played comes first");
            Assert.AreEqual(1, Rivals.All.Quick.W);
            Rivals.Record(7, "DAVE", -1, 0, 6);
            Assert.AreEqual("TIED 2 - 2", Rivals.Standing(d = Rivals.Find(7)));
            Assert.AreEqual("YOU'VE LOST 2 IN A ROW", Rivals.StreakLine(d));
            Rivals.Record(0, "nobody", 1, 1, 0);
            Assert.AreEqual(2, Rivals.All.List.Count, "a stranger never becomes a rival");
        }

        [Test]
        public void NamesAreSafeToShow()
        {
            Assert.AreEqual("BIG DAVE", Rivals.CleanName("  big   dave "));
            Assert.AreEqual("SIZE300BIG", Rivals.CleanName("<size=300>big"));
            Assert.AreEqual(Rivals.NameMax, Rivals.CleanName("abcdefghijklmnopqrstuvwxyz").Length);
            Assert.AreEqual("", Rivals.CleanName(null));
        }

        [Test]
        public void BothRivalsGoToTheSamePlace()
        {
            Assert.AreEqual(Rivals.MeetKey(5, 900), Rivals.MeetKey(900, 5));
            Assert.AreNotEqual(Rivals.MeetKey(5, 900), Rivals.MeetKey(5, 901));
        }
    }
}
