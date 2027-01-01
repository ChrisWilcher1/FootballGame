using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.Game;
using FootballGame.Game.Menu;

namespace FootballGame.FranchiseUI
{
    /// <summary>New players: packs, the choice of one of three, trades for Fragments, the collection book and letting somebody go.</summary>
    public sealed partial class MyTeamScreen
    {
        /// <summary>Who came last, for the page that shows them.</summary>
        public Newcomer[] Came { get; private set; } = new Newcomer[0];
        /// <summary>Everything that can be opened now.</summary>
        public int PacksWaiting => CanUpgrade ? Team.FirstPacks + Team.RecruitPacks + Team.ScoutPicks + (Team.Choice.Length > 0 ? 1 : 0) : 0;
        public int Today => GoalRules.DayOf(Now);

        public void ShowRecruit() { Note = null; FilmToo(Team.OfferOn(Today)?.Id); _pages.Turn(new RecruitPage(this), 1); }
        public void ShowTrade() { Note = null; _pages.Turn(new TradePage(this), 1); }
        public void ShowWaiting() { Note = null; _pages.Turn(new WaitingPage(this), 1); }
        public void ShowRelease() { Note = null; _pages.Turn(new ReleasePage(this), 1); }
        public void ShowChoice() { Note = null; Picked = null; foreach (var id in Team.Choice) FilmToo(id); _pages.Turn(new ChoicePage(this), 1); }
        void OpenChoice() { Note = null; Picked = null; foreach (var id in Team.Choice) FilmToo(id); Reveal(new ChoicePage(this, true)); }

        /// <summary>The pack that is being opened, in big letters, or null when a card comes without one.</summary>
        public string Opening { get; private set; }
        void Reveal(NewPlayersPage page) { _pages.Put(page); if (MenuPages.Moving) _pages.Play(page.Reveal.Play()); else page.Landed(); }
        /// <summary>Something on the page is still moving (captures wait for it).</summary>
        public bool Moving => _pages.Busy;
        /// <summary>A tap while cards are turning over: all of them at once.</summary>
        public void Skip() => _pages.FinishMove();
        /// <summary>What a card's metal feels like in the hand.</summary>
        public static void Feel(CardMetal m) { if (m == CardMetal.Gold) Haptics.Heavy(); else if (m >= CardMetal.Emerald) Haptics.Medium(); else Haptics.Light(); }

        void Ask(Collect what, string who, Action done) => Order(() => _online.Collect(new CollectAsk { What = what, Who = who }, c => Came = c), () => { Film(); done(); });

        /// <summary>Opens the pack that waits, the first one before the others.</summary>
        public void OpenPack() { Opening = Team.FirstPacks > 0 ? "First pack" : "Recruit pack"; Ask(Team.FirstPacks > 0 ? Collect.OpenFirst : Collect.OpenRecruit, "", ShowCame); }
        public void BuyPack() { Opening = "Recruit pack"; Ask(Collect.BuyRecruit, "", ShowCame); }
        public void BuyOffer() { Opening = null; Ask(Collect.BuyOffer, Team.OfferOn(Today).Id, ShowCame); }

        void ShowCame() { Note = null; foreach (var c in Came) FilmToo(c.TemplateId); Reveal(new CamePage(this)); }

        // ------------------------------------------------------------------ one of three

        /// <summary>The one of the three that is marked.</summary>
        public string Picked { get; private set; }
        public void OpenScout() { if (Team.Choice.Length > 0) ShowChoice(); else { Opening = "Scout pick"; Ask(Collect.OpenPick, "", OpenChoice); } }
        public void BuyChoice(Rarity r) { Opening = r + " trade"; Ask(Collect.BuyChoice, r.ToString(), OpenChoice); }
        public void Mark(string template) { if (Buying) return; Picked = template; Note = null; _pages.Put(new ChoicePage(this)); }
        public void KeepPicked() { Opening = null; Ask(Collect.Keep, Picked, ShowCame); }

        // ------------------------------------------------------------------ the book

        /// <summary>The positions of the book's pages.</summary>
        public static readonly (string Name, Position[] Jobs)[] BookPages =
        {
            ("QB", new[] { Position.QB }), ("RB", new[] { Position.RB }), ("WR", new[] { Position.WR }), ("TE", new[] { Position.TE }), ("LINE", new[] { Position.C, Position.G }),
            ("DT", new[] { Position.DT }), ("LB", new[] { Position.OLB, Position.MLB }), ("CB", new[] { Position.CB }), ("S", new[] { Position.S })
        };
        public int BookAt { get; private set; }
        public string BookChosen { get; private set; }

        public List<PlayerTemplate> OnBookPage(int page)
        {
            var l = new List<PlayerTemplate>();
            foreach (var t in Team.Everybody) if (Array.IndexOf(BookPages[page].Jobs, t.Pos) >= 0) l.Add(t);
            l.Sort((a, b) => a.Tier != b.Tier ? b.Tier - a.Tier : string.CompareOrdinal(a.Id, b.Id));
            return l;
        }

        public void ShowBook(int page = 0) { bool here = _pages.Page is BookPage; BookAt = page; BookChosen = OnBookPage(page)[0].Id; Note = null; foreach (var t in OnBookPage(page)) FilmToo(t.Id, true); if (here) { _pages.Put(new BookPage(this)); _pages.Play(_pages.Style.Motion.Deal(_pages.Page, 1)); } else _pages.Turn(new BookPage(this), 1); }
        public void ChooseInBook(string template) { if (Buying) return; BookChosen = template; Note = null; _pages.Put(new BookPage(this)); }
        public void TradeForChosen() { Opening = null; Ask(Collect.BuyNamed, BookChosen, ShowCame); }
        public void SeeChosen() { _chosen = Team.OwnerOf(BookChosen).Id; var p = Chosen; Bench = p.Spot < 0; Defense = Lineup.UnitOf(p.Spot) == 1; BenchFrom = 0; if (Bench) BenchFrom = Math.Max(0, Reserves().FindIndex(x => x.Id == p.Id)) / BenchAtOnce * BenchAtOnce; ShowDetails(); }

        // ------------------------------------------------------------------ letting go

        public void Release()
        {
            var p = Chosen; int f = PackRules.CopyValue(p.Template.Tier);
            Ask(Collect.Release, p.Id, () =>
            {
                Bench = true; BenchFrom = 0; _chosen = OnPage()[0].Id;
                _pages.Turn(new CardsPage(this), -1);
                Note = $"{p.Template.Name} was released for {f} Fragments."; NoteTone = MenuTone.Good; _pages.Put(new CardsPage(this));
            });
        }

        public void LetGo(string template) { var t = Team.Template(template); Ask(Collect.LetGo, template, () => Note = $"{t.Name} became {PackRules.CopyValue(t.Tier)} Fragments."); }

        // ------------------------------------------------------------------ a Skill Point for Fragments

        public bool PointForFragments(PlayerInfo p) => p.Points == 0 && !FreeOne && Team.Fragments >= PackRules.PointFragments && p.Owned.Bought < PackRules.MostBoughtPoints;
        public void BuyPoint() { var p = Chosen; Ask(Collect.BuyPoint, p.Id, () => Note = $"{p.Template.Last} has a Skill Point."); }

        /// <summary>Draws the page again when it is one of these.</summary>
        bool RedoPlayers()
        {
            var now = _pages.Page;
            TeamPage again = now is RecruitPage ? new RecruitPage(this) : now is TradePage ? new TradePage(this) : now is WaitingPage ? new WaitingPage(this) : now is ReleasePage && Chosen != null ? new ReleasePage(this)
                : now is ChoicePage && Team.Choice.Length > 0 ? new ChoicePage(this) : now is BookPage ? new BookPage(this) : (TeamPage)null;
            if (again != null) _pages.Put(again);
            return again != null;
        }
    }
}
