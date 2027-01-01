using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.FranchiseUI;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using NUnit.Framework;
using UnityEngine;
using Position = FootballGame.Franchise.Position;

namespace FootballGame.Tests
{
    /// <summary>
    /// Packs, copies, trades and the collection book (My Team step 8): the printed odds are the real ones, nothing is
    /// given or paid twice, no trade gains value, and a team is always legal.
    /// </summary>
    public class TeamCollectionTests : TeamServerBench
    {
        const string Ann = "ann";
        Phone _a;
        void Set(Action<AccountRecord> how) { _server.Change(Ann, how); _a.Run(); }
        TeamService Team => _a.Open();
        [SetUp] public void Start() { _a = Owner(Ann); var r = new System.Random(5); _server.Rules.Roll = r.Next; }
        void Ready(int coins = 5000, int fragments = 0) => Set(r => { r.Team.Xp = UpgradeRules.XpPerTeamLevel; r.Team.Coins = coins; r.Team.Fragments = fragments; });
        static PlayerTemplate[] Of(Rarity r) => TeamSession.LoadCatalog().Players.Where(p => p.Tier == r).ToArray();

        [Test]
        public void TheOddsAreThePrintedOnes()
        {
            Assert.AreEqual(100, PackRules.Odds.Sum());
            var rnd = new System.Random(1); var n = new int[4]; const int all = 1_000_000;
            for (int i = 0; i < all; i++) n[(int)PackRules.RollRarity(rnd.Next)]++;
            for (int r = 0; r < 4; r++) Assert.AreEqual(PackRules.Odds[r] / 100.0, n[r] / (double)all, 0.002, ((Rarity)r).ToString());
            // the same through real packs, both places in one
            var rec = _server.Of(Ann); rec.Team.Xp = 300; rec.Team.Goals.Days = 40_000; n = new int[4]; var catalog = TeamSession.LoadCatalog();
            for (int i = 0; i < 20_000; i++)
            {
                rec.Team.Collection.Recruits = i;
                var a = _server.Rules.Handle(rec, new SyncRequest { Id = "p" + i, IsCollect = true, Collect = new CollectAsk { What = Collect.OpenRecruit } }, out _, _server.Now);
                Assert.AreEqual(2, a.Came.Length); Assert.AreNotEqual(a.Came[0].TemplateId, a.Came[1].TemplateId);
                foreach (var c in a.Came) { var t = catalog.Find(c.TemplateId); n[(int)t.Tier]++; Assert.IsTrue(PackRules.InPacks(t), t.Name); }
            }
            for (int r = 0; r < 4; r++) Assert.AreEqual(PackRules.Odds[r] / 100.0, n[r] / 40_000.0, 0.01, ((Rarity)r).ToString());
        }

        [Test]
        public void ThereAre128PlayersAndNoStyleStartsAhead()
        {
            var catalog = TeamSession.LoadCatalog(); var book = new SimRatingBook();
            Assert.AreEqual(new[] { 52, 41, 24, 11 }, Enum.GetValues(typeof(Rarity)).Cast<Rarity>().Select(r => Of(r).Length).ToArray());
            Assert.AreEqual(128, catalog.Players.Select(p => p.Name).Distinct().Count());
            double Average(Rarity r) => Of(r).Average(p => book.Overall(p.Start, p.Pos));
            Assert.Less(Average(Rarity.Common), Average(Rarity.Rare)); Assert.AreEqual(64.3, Average(Rarity.Rare), 0.7); Assert.AreEqual(65.7, Average(Rarity.Elite), 0.7);
            foreach (Rarity r in Enum.GetValues(typeof(Rarity))) Assert.Greater(PackRules.PoolOf(catalog, r).Count, PackRules.Shown);
            foreach (OffenseStyle o in Enum.GetValues(typeof(OffenseStyle))) foreach (DefenseStyle d in Enum.GetValues(typeof(DefenseStyle)))
                {
                    var s = new FranchiseState { OffenseStyle = o, DefenseStyle = d }; catalog.DrawRoster(s);
                    Assert.AreEqual(6, s.Players.Count(p => catalog.Find(p.TemplateId).Tier == Rarity.Uncommon), $"{o} {d}"); Assert.IsTrue(s.Players.All(p => catalog.Find(p.TemplateId).Tier <= Rarity.Uncommon));
                }
        }

        [Test]
        public void TheFirstPackComesAtTeamLevelTwoAndOnlyOnce()
        {
            Assert.IsNotNull(_a.Collect(Collect.OpenFirst)); Assert.AreEqual(0, Team.FirstPacks); Assert.IsNotNull(_a.Collect(Collect.BuyRecruit)); Assert.AreEqual(1000, Team.Coins);
            Ready(); Assert.AreEqual(1, Team.FirstPacks);
            Assert.IsNull(_a.Collect(Collect.OpenFirst)); Assert.AreEqual(2, _a.Came.Length); Assert.GreaterOrEqual((int)Team.Template(_a.Came[0].TemplateId).Tier, (int)Rarity.Uncommon);
            Assert.AreEqual(0, Team.FirstPacks); Assert.IsNotNull(_a.Collect(Collect.OpenFirst)); Assert.AreEqual(Lineup.Roster + _a_new(), Team.Players().Count);
            int _a_new() => Team.BookCount() - Lineup.Roster;
        }

        [Test]
        public void GoalsBringPacksAndALostAnswerLosesNothing()
        {
            Ready(); Set(r => { r.Team.Goals.Days = 5; r.Team.Goals.Weeks = 1; });
            Assert.AreEqual(2, Team.RecruitPacks); Assert.AreEqual(1, Team.DaysToward); Assert.AreEqual(1, Team.ScoutPicks);
            _a.LoseAnswer = true; Assert.IsNotNull(_a.Collect(Collect.OpenRecruit)); _a.Run();
            Assert.AreEqual(1, Team.RecruitPacks, "the pack was opened, and its players are here"); Assert.Greater(Team.BookCount() * 100 + Team.Fragments, 2000);
            Assert.IsNull(_a.Collect(Collect.OpenRecruit)); Assert.IsNotNull(_a.Collect(Collect.OpenRecruit)); Assert.AreEqual(SyncState.Saved, _a.Sync.State);
            // the same request twice
            var ask = new SyncRequest { Id = "twice", IsCollect = true, Collect = new CollectAsk { What = Collect.BuyRecruit } }; string json = JsonUtility.ToJson(ask);
            _server.Answer(Ann, json); int coins = _server.Of(Ann).Team.Coins; var again = JsonUtility.FromJson<SyncReply>(_server.Answer(Ann, json)); Assert.AreEqual(SyncResult.Bought, again.Result); Assert.AreEqual(coins, _server.Of(Ann).Team.Coins);
        }

        [Test]
        public void ANewPlayerJoinsTwoLevelsBehindTheBestWithHisSkillPoints()
        {
            Ready(5000, 1000); Set(r => r.Team.Players[2].Level = 12);
            var who = Of(Rarity.Rare).First(p => p.Pos == Position.QB); double power = Team.Power; var card = Team.CardOf(who.Id); Assert.AreEqual("", card.Id);
            Assert.IsNull(_a.Collect(Collect.BuyNamed, who.Id)); Assert.AreEqual(card.Owned.Level, Team.CardOf(who.Id).Owned.Level, "the card shown before was right"); Assert.AreEqual(card.Overall, Team.CardOf(who.Id).Overall); Assert.AreEqual(1000 - 180, Team.Fragments);
            var p = Team.OwnerOf(who.Id); Assert.AreEqual(10, p.Owned.Level); Assert.AreEqual(9, p.Points); Assert.AreEqual(-1, p.Spot); Assert.AreEqual(power, Team.Power, "he waits on the bench");
            var t = Team; Assert.IsNull(t.Swap(p.Id, At(t, Position.QB).Id)); _a.Run(); Assert.AreEqual(3, Team.OwnerOf(who.Id).Spot); Assert.AreEqual(SyncState.Saved, _a.Sync.State, _a.Sync.Problem);
            Assert.IsNotNull(_a.Collect(Collect.BuyNamed, who.Id), "once is enough");
        }

        [Test]
        public void ACopyBecomesFragmentsAndNoTradeGainsValue()
        {
            foreach (Rarity r in Enum.GetValues(typeof(Rarity))) { Assert.Less(PackRules.CopyValue(r), PackRules.NamedPrice(r)); if (r > Rarity.Common) { Assert.Less(PackRules.CopyValue(r), PackRules.ChoicePrice(r)); Assert.Less(PackRules.ChoicePrice(r), PackRules.NamedPrice(r)); } }
            Assert.AreEqual(4 * PackRules.CopyValue(Rarity.Uncommon), PackRules.ChoicePrice(Rarity.Rare)); Assert.AreEqual(4 * PackRules.CopyValue(Rarity.Rare), PackRules.ChoicePrice(Rarity.Elite));
            // everybody is in the book already: a pack can only bring copies or players who were let go
            Ready(); Set(r => { r.Team.Collection.Waiting = TeamSession.LoadCatalog().Players.Select(p => p.Id).Where(id => !r.Team.Players.Any(p => p.TemplateId == id)).ToArray(); r.Team.Collection.BookPaid = 5; });
            Assert.IsNull(_a.Collect(Collect.BuyRecruit)); Assert.AreEqual(Lineup.Roster, Team.Players().Count); Assert.AreEqual(_a.Came.Sum(c => c.Fragments), Team.Fragments);
            foreach (var c in _a.Came) Assert.AreEqual(PackRules.CopyValue(Team.Template(c.TemplateId).Tier), c.Fragments);
        }

        [Test]
        public void AFullPositionWaitsUntilSomebodyIsLetGo()
        {
            Ready(5000, 2000); var qbs = TeamSession.LoadCatalog().Players.Where(p => p.Pos == Position.QB && Team.OwnerOf(p.Id) == null).Take(4).ToArray();
            foreach (var q in qbs) Assert.IsNull(_a.Collect(Collect.BuyNamed, q.Id));
            Assert.AreEqual(3, Team.Players().Count(p => p.Template.Pos == Position.QB)); CollectionAssert.AreEqual(new[] { qbs[2].Id, qbs[3].Id }, Team.Waiting); StringAssert.Contains("quarterbacks", Team.NoRoom(qbs[2]));
            Assert.IsNotNull(_a.Collect(Collect.Release, At(Team, Position.QB).Id), "a starter stays");
            int f = Team.Fragments; var go = Team.OwnerOf(qbs[0].Id); Assert.IsNull(Team.CantRelease(go)); Assert.IsNull(_a.Collect(Collect.Release, go.Id));
            Assert.AreEqual(f + PackRules.CopyValue(go.Template.Tier), Team.Fragments); Assert.IsNotNull(Team.OwnerOf(qbs[2].Id), "the one who waited longest moves in"); Assert.IsNull(Team.OwnerOf(go.Template.Id)); Assert.IsTrue(Team.InBook(go.Template.Id), "he stays in the book");
            Assert.IsNull(_a.Collect(Collect.LetGo, qbs[3].Id)); Assert.IsEmpty(Team.Waiting); Assert.IsTrue(Team.InBook(qbs[3].Id));
            Assert.AreEqual(Team.Players().Count, Team.Players().Select(p => p.Id).Distinct().Count());
        }

        [Test]
        public void ThreeAreShownAndOneIsKept()
        {
            Ready(0, 200); Assert.IsNotNull(_a.Collect(Collect.BuyChoice, "Common")); Assert.IsNotNull(_a.Collect(Collect.BuyChoice, "7")); Assert.IsNotNull(_a.Collect(Collect.BuyChoice, "Elite"));
            Assert.IsNull(_a.Collect(Collect.BuyChoice, "Rare")); Assert.AreEqual(80, Team.Fragments); var three = Team.Choice; Assert.AreEqual(3, three.Distinct().Count()); Assert.IsTrue(three.All(id => Team.Template(id).Tier == Rarity.Rare && !Team.InBook(id)));
            Assert.IsNotNull(_a.Collect(Collect.BuyChoice, "Uncommon"), "first this one"); Assert.AreEqual(80, Team.Fragments);
            Assert.IsNotNull(_a.Collect(Collect.Keep, Of(Rarity.Elite)[0].Id)); _a.Restart(); CollectionAssert.AreEqual(three, Team.Choice, "it waits, also when the game is closed");
            Assert.IsNull(_a.Collect(Collect.Keep, three[1])); Assert.IsEmpty(Team.Choice); Assert.IsNotNull(Team.OwnerOf(three[1])); Assert.IsNull(Team.OwnerOf(three[0])); Assert.IsNotNull(_a.Collect(Collect.Keep, three[0]));
            Set(r => r.Team.Goals.Weeks = 1); Assert.IsNull(_a.Collect(Collect.OpenPick)); Assert.GreaterOrEqual((int)Team.Template(Team.Choice[0]).Tier, (int)Rarity.Rare);
        }

        [Test]
        public void OnePurchaseADayAndTheOfferIsSomebodyNew()
        {
            Ready(10_000); int day = GoalRules.DayOf(_server.Now); var offer = Team.OfferOn(day); int price = PackRules.OfferCoins(offer.Tier);
            Assert.IsNull(_a.Collect(Collect.BuyOffer, offer.Id)); Assert.AreEqual(10_000 - price, Team.Coins); Assert.IsNotNull(Team.OwnerOf(offer.Id)); Assert.IsTrue(Team.BoughtOn(day));
            Assert.IsNotNull(_a.Collect(Collect.BuyRecruit)); Assert.IsNotNull(_a.Collect(Collect.BuyOffer, Team.OfferOn(day).Id)); Assert.AreEqual(10_000 - price, Team.Coins);
            _server.Now += 86400; Assert.IsNull(_a.Collect(Collect.BuyRecruit)); Assert.IsNotNull(_a.Collect(Collect.BuyRecruit));
            var n = new int[4]; for (int d = day; d < day + 2000; d++) { var o = Team.OfferOn(d); n[(int)o.Tier]++; Assert.IsFalse(Team.InBook(o.Id)); } Assert.AreEqual(0, n[3]); Assert.Greater(n[2], 200); Assert.Greater(n[0], n[2]);
            Set(r => r.Team.Coins = 100); _server.Now += 86400; Assert.IsNotNull(_a.Collect(Collect.BuyRecruit)); Assert.AreEqual(100, Team.Coins);
        }

        [Test]
        public void FragmentsBuyThreeSkillPointsAPlayerAndTheBookPays()
        {
            Ready(0, 1000); var p = Team.Players()[3];
            for (int i = 0; i < 3; i++) Assert.IsNull(_a.Collect(Collect.BuyPoint, p.Id)); Assert.IsNotNull(_a.Collect(Collect.BuyPoint, p.Id)); Assert.AreEqual(820, Team.Fragments); Assert.AreEqual(3, Team.Find(p.Id).Points);
            foreach (var t in Of(Rarity.Common).Where(t => Team.OwnerOf(t.Id) == null).Take(25 - Lineup.Roster)) Assert.IsNull(_a.Collect(Collect.BuyNamed, t.Id));
            Assert.AreEqual(25, Team.BookCount()); Assert.AreEqual(250, Team.Coins); Assert.AreEqual(1, Team.BookPaid);
        }

        [Test]
        public void APhoneCannotGiveItselfPlayersAndAThousandRequestsKeepTheTeamLegal()
        {
            Ready(20_000, 3000); var cheat = Team.Saved(); cheat.Players = cheat.Players.Append(new OwnedPlayer { OwnedId = "n9", TemplateId = Of(Rarity.Elite)[0].Id, Level = 60 }).ToArray(); cheat.Fragments = 99_999; cheat.Collection.First = -1;
            var a = JsonUtility.FromJson<SyncReply>(_server.Answer(Ann, JsonUtility.ToJson(new SyncRequest { Id = "c", Replace = true, Team = cheat }))); Assert.AreEqual(Lineup.Roster, a.Team.Players.Length); Assert.AreEqual(3000, a.Team.Fragments); _a.Run();
            var rnd = new System.Random(3); var everybody = TeamSession.LoadCatalog().Players; int done = 0;
            for (int i = 0; i < 1000; i++)
            {
                if (i % 50 == 0) Set(r => { r.Team.Goals.Days++; r.Team.Goals.Weeks += i % 100 == 0 ? 1 : 0; r.Team.Coins += 500; r.Team.Fragments += 200; }); if (i % 20 == 0) _server.Now += 86400;
                var t = Team; var men = t.Players(); var what = (Collect)rnd.Next(0, 12);
                string who = what == Collect.Keep && t.Choice.Length > 0 ? t.Choice[rnd.Next(3)] : what == Collect.BuyChoice ? ((Rarity)rnd.Next(4)).ToString() : what == Collect.Release || what == Collect.BuyPoint ? men[rnd.Next(men.Count)].Id
                    : what == Collect.BuyOffer ? t.OfferOn(GoalRules.DayOf(_server.Now))?.Id ?? "" : what == Collect.LetGo && t.Waiting.Length > 0 ? t.Waiting[0] : everybody[rnd.Next(everybody.Count)].Id;
                if (_a.Collect(what, who) == null) done++;
                t = Team; Assert.IsNull(t.Check(t.Saved()), what.ToString()); Assert.LessOrEqual(t.Players().Count, PackRules.MostPlayers); Assert.IsTrue(AccountRules.SameEarnings(t.Saved(), _server.Of(Ann).Team), what.ToString());
            }
            Assert.Greater(done, 150); TestContext.WriteLine($"{done} requests done, {Team.Players().Count} players, {Team.BookCount()} in the book, {Team.Waiting.Length} waiting");
        }
    }
}
