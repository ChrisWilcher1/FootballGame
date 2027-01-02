using System;
using System.Linq;
using FootballGame.Franchise;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.FranchiseUI
{
    /// <summary>What the pages about new players share.</summary>
    abstract class NewPlayersPage : TeamPage
    {
        protected NewPlayersPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowRecruit();
        /// <summary>The cards on this page turn over when it opens, or null.</summary>
        public MenuReveal Reveal { get; protected set; }
        public override void Landed() { base.Landed(); Reveal?.Done(); }
        public override void Tick(float dt) => Reveal?.Tick(dt);
        protected Sprite Logo => LogoPainter.Sprite(Screen.MyStyle, 256);
        protected string Purse => $"{Team.Coins:n0} Coins and {Count(Team.Fragments, "Fragment")}";

        /// <summary>A button, or that something is on its way.</summary>
        protected void Act(RectTransform box, float x, float y, float w, float h, string label, MenuTone tone, Action click, int size = 36)
        {
            if (Screen.Buying) Style.Words(box, x, y, w, h, "One moment", 28, MenuTone.Soft, TextAnchor.MiddleCenter, true);
            else Style.Button(box, x, y, w, h, label, tone, click, size);
        }

        protected void Said(float y = 628) { if (Screen.Note != null) Piece(Style.Words(Stage, 2, y, 1336, 44, Screen.Note, 27, Screen.NoteTone, TextAnchor.MiddleLeft, true)); }
    }

    /// <summary>Every way to new players: the pack with its odds, the player of the day, the Scout Pick, trading and the book.</summary>
    sealed class RecruitPage : NewPlayersPage
    {
        public override string Name => "Recruit";
        public override int Depth => 3;
        public RecruitPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowPlay();

        protected override void Build()
        {
            Behind();
            Head("New players", Purse);
            bool open = Team.PacksOpen && Screen.CanUpgrade, bought = Team.BoughtOn(Screen.Today);
            string closed = !Screen.CanUpgrade ? "Needs a team saved online" : $"Opens at Team Level {PackRules.OpensAtLevel}";

            var pack = Piece(Style.Panel(Stage, 0, 124, 430, 490));
            int packs = Team.FirstPacks + Team.RecruitPacks; bool first = Team.FirstPacks > 0;
            Style.Name(pack, 30, 20, 370, first ? "Your first pack" : "Recruit Pack", 44);
            Style.Words(pack, 31, 66, 370, 34, packs > 1 ? $"{packs} are waiting" : first ? "Two players, one at least Uncommon" : "Two players", 25, packs > 0 ? MenuTone.Star : MenuTone.Soft);
            Style.Words(pack, 30, 112, 370, 32, "The odds for each player", 23, MenuTone.Soft);
            for (int r = 0; r < PackRules.Odds.Length; r++)
            {
                Style.Tint(Style.Words(pack, 30, 146 + r * 42, 240, 40, ((Rarity)r).ToString(), 27, MenuTone.Plain, TextAnchor.MiddleLeft, true), MetalOf((Rarity)r));
                Style.Words(pack, 270, 146 + r * 42, 130, 40, PackRules.Odds[r] + "%", 27, MenuTone.Plain, TextAnchor.MiddleRight, true);
            }
            Style.Words(pack, 30, 318, 370, 56, "A player you have already becomes Fragments.", 23, MenuTone.Soft, TextAnchor.UpperLeft);
            if (!open) Style.Words(pack, 30, 384, 370, 84, closed, 27, MenuTone.Soft, TextAnchor.MiddleCenter, true);
            else if (packs > 0) Act(pack, 30, 384, 370, 84, "OPEN", MenuTone.Main, Screen.OpenPack, 46);
            else if (bought) Style.Words(pack, 30, 384, 370, 84, "You've bought one today", 27, MenuTone.Soft, TextAnchor.MiddleCenter, true);
            else if (Team.Coins < PackRules.PackCoins) Style.Words(pack, 30, 384, 370, 84, $"Costs {PackRules.PackCoins} Coins", 27, MenuTone.Soft, TextAnchor.MiddleCenter, true);
            else Act(pack, 30, 384, 370, 84, $"BUY FOR {PackRules.PackCoins} COINS", MenuTone.Plain, Screen.BuyPack, 34);

            var day = Piece(Style.Panel(Stage, 450, 124, 430, 490)); var offer = Team.OfferOn(Screen.Today);
            Style.Name(day, 30, 20, 370, "Player of the day", 44);
            if (offer == null) Style.Words(day, 30, 180, 370, 100, "You've found everybody who could be here.", 27, MenuTone.Soft, TextAnchor.MiddleCenter);
            else
            {
                int price = PackRules.OfferCoins(offer.Tier);
                Card(Team.CardOf(offer.Id), 450 + 110, 124 + 78, 210, 290);
                if (!open) Style.Words(day, 30, 384, 370, 84, closed, 27, MenuTone.Soft, TextAnchor.MiddleCenter, true);
                else if (bought) Style.Words(day, 30, 384, 370, 84, "You've bought one today", 27, MenuTone.Soft, TextAnchor.MiddleCenter, true);
                else if (Team.Coins < price) Style.Words(day, 30, 384, 370, 84, $"{offer.Tier}, {price:n0} Coins", 27, MenuTone.Soft, TextAnchor.MiddleCenter, true);
                else Act(day, 30, 384, 370, 84, $"BUY FOR {price:n0} COINS", MenuTone.Plain, Screen.BuyOffer, 34);
            }

            int wait = Team.Waiting.Length;
            bool choose = Team.Choice.Length > 0;
            Way(0, "Scout Pick", choose ? "Three players are waiting" : Team.ScoutPicks > 0 ? "Three players, keep one" : "From a week of finished goals", choose ? "CHOOSE" : Team.ScoutPicks > 0 ? "OPEN" : "GOALS", choose || Team.ScoutPicks > 0 ? Screen.OpenScout : (Action)Screen.ShowGoals, choose || Team.ScoutPicks > 0);
            Way(1, "Trade", "Fragments for new players", "TRADE", Screen.ShowTrade, false);
            Way(2, "The book", $"{Team.BookCount()} of {Team.Everybody.Count} players found", "OPEN BOOK", () => Screen.ShowBook(), false);
            if (wait > 0) Way(3, "No room yet", Count(wait, "player waits", "players wait"), "SEE WHO", Screen.ShowWaiting, false);
            else Piece(Style.Words(Stage, 902, 124 + 3 * 124, 436, 118, $"A team has room for {PackRules.MostPlayers} players. You have {Team.Players().Count}.", 25, MenuTone.Soft));
            Said();
        }

        void Way(int i, string title, string line, string label, Action click, bool main)
        {
            var box = Piece(Style.Panel(Stage, 900, 124 + i * 124, 440, 118));
            Style.Name(box, 24, 20, 230, title, 36);
            Style.Words(box, 24, 54, 222, 56, line, 22, MenuTone.Soft, TextAnchor.UpperLeft);
            Act(box, 252, 22, 170, 74, label, main ? MenuTone.Main : MenuTone.Chosen, click, 30);
        }
    }

    /// <summary>The players who just came.</summary>
    sealed class CamePage : NewPlayersPage
    {
        public override string Name => "Came";
        public override int Depth => 5;
        public CamePage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            var all = Screen.Came; int fresh = all.Count(c => c.Fragments == 0);
            Reveal = new MenuReveal(Style, Stage);
            const float w = 300, gap = 60; float left = (Width - all.Length * w - (all.Length - 1) * gap) * 0.5f;
            for (int i = 0; i < all.Length; i++) Reveal.Light(left + i * (w + gap), 124, w, 400, MetalOf(Team.Template(all[i].TemplateId).Tier));
            Head(fresh == 0 ? "You had them already" : fresh == 1 ? "A new player" : "Two new players", Purse);
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i]; var p = Team.CardOf(c.TemplateId); float x = left + i * (w + gap);
                var card = Card(p, x, 124, w, 400, true);
                var says = Piece(Style.Panel(Stage, x, 530, w, 44));   // a plate of its own: the light behind the card is as bright as the words
                Style.Words(says, 0, 0, w, 44, c.Fragments > 0 ? $"A copy: {c.Fragments} Fragments" : c.Waits ? "New, but there's no room yet" : "New on your team", 27, c.Fragments > 0 ? MenuTone.Star : c.Waits ? MenuTone.Plain : MenuTone.Good, TextAnchor.MiddleCenter, true);
                Reveal.Card(i, card, says);
            }
            foreach (var head in Pieces.FindAll(q => q.Kind == PieceKind.Panel && q.Home.y > -120f)) Reveal.After(head.Rect);
            bool more = Team.FirstPacks + Team.RecruitPacks > 0, reserve = all.Any(c => c.Fragments == 0 && !c.Waits);
            if (more) Reveal.After(Piece(Style.Button(Stage, 245, 584, 410, 88, "NEXT PACK", MenuTone.Main, Screen.ShowRecruit, 40)));
            else Reveal.After(Piece(Style.Button(Stage, 245, 584, 410, 88, "MORE PLAYERS", MenuTone.Plain, Screen.ShowRecruit, 38)));
            Reveal.After(Piece(Style.Button(Stage, 685, 584, 410, 88, reserve ? "SEE MY RESERVES" : "MY TEAM", more ? MenuTone.Plain : MenuTone.Main, () => Screen.ShowCards(false, reserve), 38)));
            Reveal.Close(Root, Logo, Screen.Opening, Screen.Skip, MyTeamScreen.Feel);
        }
    }

    /// <summary>Three players: one stays.</summary>
    sealed class ChoicePage : NewPlayersPage
    {
        public override string Name => "Choice";
        public override int Depth => 4;
        readonly bool _turn;
        /// <summary>With <paramref name="turn"/> the three turn over first.</summary>
        public ChoicePage(MyTeamScreen screen, bool turn = false) : base(screen) { _turn = turn; }

        protected override void Build()
        {
            Behind();
            var three = Team.Choice; const float w = 290, gap = 50; float left = (Width - 3 * w - 2 * gap) * 0.5f;
            if (_turn) { Reveal = new MenuReveal(Style, Stage); for (int i = 0; i < three.Length; i++) Reveal.Light(left + i * (w + gap), 124, w, 390, MetalOf(Team.Template(three[i]).Tier)); }
            Head("Choose one", "He stays on your team. The other two go.");
            for (int i = 0; i < three.Length; i++)
            {
                string id = three[i]; var p = Team.CardOf(id); float x = left + i * (w + gap);
                var card = Card(p, x, 124, w, 390, true, chosen: id == Screen.Picked, click: () => Screen.Mark(id));
                bool copy = Team.OwnerOf(id) != null || Array.IndexOf(Team.Waiting, id) >= 0;
                var says = Piece(Style.Words(Stage, x - 20, 522, w + 40, 34, copy ? $"A copy: {PackRules.CopyValue(p.Template.Tier)} Fragments" : p.Template.Archetype, 26, copy ? MenuTone.Star : MenuTone.Soft, TextAnchor.MiddleCenter));
                Reveal?.Card(i, card, says);
            }
            if (Screen.Note != null) Piece(Style.Words(Stage, 0, 584, 440, 88, Screen.Note, 26, Screen.NoteTone));
            if (Screen.Buying) Piece(Style.Words(Stage, 445, 584, 450, 88, "One moment", 34, MenuTone.Soft, TextAnchor.MiddleCenter, true));
            else if (Screen.Picked == null) Piece(Style.Words(Stage, 445, 584, 450, 88, "Tap a card", 32, MenuTone.Plain, TextAnchor.MiddleCenter, true));
            else Piece(Style.Button(Stage, 445, 584, 450, 88, "KEEP " + Team.Template(Screen.Picked).Last.ToUpperInvariant(), MenuTone.Main, Screen.KeepPicked, 38));
            if (_turn) foreach (var q in Pieces.FindAll(q => q.Kind == PieceKind.Panel && (q.Home.y > -120f || q.Home.y < -580f))) Reveal.After(q.Rect);
            Reveal?.Close(Root, Logo, Screen.Opening, Screen.Skip, MyTeamScreen.Feel);
        }
    }

    /// <summary>Fragments for a choice of three players, and what copies are worth.</summary>
    sealed class TradePage : NewPlayersPage
    {
        public override string Name => "Trade";
        public override int Depth => 4;
        public TradePage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            Head("Trade", $"You have {Count(Team.Fragments, "Fragment")}");
            for (int i = 0; i < 3; i++)
            {
                var r = (Rarity)(i + 1); int price = PackRules.ChoicePrice(r);
                var box = Piece(Style.Panel(Stage, i * 453, 124, 434, 300));
                Style.Tint(Style.Name(box, 30, 26, 374, r.ToString(), 54), MetalOf(r));
                Style.Words(box, 30, 84, 374, 66, "Three players you don't have. Choose one.", 26, MenuTone.Plain, TextAnchor.UpperLeft);
                Style.Words(box, 30, 154, 374, 36, price + " Fragments", 29, MenuTone.Star, TextAnchor.MiddleLeft, true);
                if (Team.Choice.Length > 0) Act(box, 30, 200, 374, 78, "CHOOSE FIRST", MenuTone.Plain, Screen.ShowChoice);
                else if (Team.Fragments >= price) Act(box, 30, 200, 374, 78, "TRADE", MenuTone.Main, () => Screen.BuyChoice(r), 40);
                else Style.Words(box, 30, 200, 374, 78, $"{price - Team.Fragments} more needed", 26, MenuTone.Soft, TextAnchor.MiddleLeft);
            }
            var how = Piece(Style.Panel(Stage, 0, 444, 1340, 168));
            Style.Words(how, 30, 16, 640, 36, "What a copy or a released player gives", 27, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            for (int r = 0; r < 4; r++)
            {
                Style.Words(how, 30 + r * 165, 62, 160, 32, ((Rarity)r).ToString(), 24, MenuTone.Soft);
                Style.Name(how, 30 + r * 165, 100, 160, PackRules.CopyValue((Rarity)r).ToString(), 42);
            }
            Style.Words(how, 720, 16, 590, 60, "Want somebody by name? Pick him in the book.", 25, MenuTone.Soft, TextAnchor.UpperLeft);
            Style.Button(how, 720, 74, 300, 74, "OPEN BOOK", MenuTone.Plain, () => Screen.ShowBook());
            Said();
        }
    }

    /// <summary>All players there are, by position: who is on the team, who was, and who is still out there.</summary>
    sealed class BookPage : NewPlayersPage
    {
        public override string Name => "Book";
        public override int Depth => 4;
        public BookPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            var next = PackRules.NextBook(Team.BookPaid); int have = Team.BookCount();
            Head("The book", $"{have} of {Team.Everybody.Count} players found" + (next is (int Players, int Coins) b ? $". At {b.Players} you get {b.Coins:n0} Coins." : ""));
            for (int i = 0; i < MyTeamScreen.BookPages.Length; i++)
            {
                int k = i;
                Piece(Style.Button(Stage, i * 149.8f, 124, 141, 60, MyTeamScreen.BookPages[i].Name, i == Screen.BookAt ? MenuTone.Chosen : MenuTone.Plain, () => Screen.ShowBook(k), 30));
            }
            var list = Screen.OnBookPage(Screen.BookAt);
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i]; bool mine = Team.OwnerOf(t.Id) != null, found = Team.InBook(t.Id);
                float x = 3 + i % 10 * 133.9f, y = 198 + i / 10 * 180;
                var card = Style.Card(Stage, x, y, 128, 172, new CardFace
                {
                    First = t.First, Last = t.Last, Metal = MetalOf(t.Tier), Portrait = Screen.PortraitOf(t, false), Position = t.Position, Overall = Team.CardOf(t.Id).Overall, Hidden = !found, Faded = found && !mine
                }, t.Id == Screen.BookChosen, () => Screen.ChooseInBook(t.Id));
                if (mine) Style.Tick(card, 10, 62, 24);
                Piece(card, PieceKind.Card);
            }

            var who = Team.CardOf(Screen.BookChosen); var tt = who.Template; bool own = who.Id.Length > 0, waits = Array.IndexOf(Team.Waiting, tt.Id) >= 0; int price = PackRules.NamedPrice(tt.Tier);
            var strip = Piece(Style.Panel(Stage, 0, 560, Width, 112));
            Style.Name(strip, 28, 16, 500, tt.Name, 42);
            Style.Words(strip, 29, 60, 500, 34, $"{tt.Position}, {tt.Archetype}. Overall {who.Overall}" + (own ? "" : " to start"), 25, MenuTone.Soft);
            string said = Screen.Note ?? (own || waits ? "" : Team.Fragments < price ? $"{price} Fragments. You have {Team.Fragments}." : $"You have {Team.Fragments:n0} Fragments.");
            bool button = own || waits || Team.Fragments >= price && Screen.CanUpgrade;
            Style.Words(strip, 540, 14, button ? 400 : 772, 84, said, 25, Screen.Note != null ? Screen.NoteTone : MenuTone.Soft, TextAnchor.MiddleRight);
            if (own) Style.Button(strip, 970, 16, 342, 80, "SEE HIS CARD", MenuTone.Plain, Screen.SeeChosen);
            else if (waits) Style.Button(strip, 970, 16, 342, 80, "WAITS FOR ROOM", MenuTone.Plain, Screen.ShowWaiting, 32);
            else if (Team.Fragments >= price && Screen.CanUpgrade) Act(strip, 970, 16, 342, 80, $"{price} FRAGMENTS", MenuTone.Main, Screen.TradeForChosen);
        }
    }

    /// <summary>Players the team has no room for yet.</summary>
    sealed class WaitingPage : NewPlayersPage
    {
        const int Rows = 7;
        public override string Name => "Waiting";
        public override int Depth => 4;
        public WaitingPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            Head("No room yet", "They join by themselves as soon as you release somebody");
            var box = Piece(Style.Panel(Stage, 0, 124, Width, 490)); var list = Team.Waiting;
            if (list.Length == 0) Style.Words(box, 40, 180, 1260, 100, "Nobody is waiting. Everybody has a place on your team.", 30, MenuTone.Soft, TextAnchor.MiddleCenter);
            for (int i = 0; i < list.Length && i < Rows; i++)
            {
                string id = list[i]; var p = Team.CardOf(id); float y = 12 + i * 67;
                if (i > 0) Style.Line(box, 24, y, 1292);
                Style.Name(box, 30, y + 16, 60, p.Overall.ToString(), 38);
                Style.Words(box, 100, y, 330, 66, p.Template.Name, 28, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                Style.Tint(Style.Words(box, 430, y, 200, 66, $"{p.Template.Position}, {p.Template.Rarity}", 24), MetalOf(p));
                Style.Words(box, 630, y, 410, 66, Team.NoRoom(p.Template) ?? "", 22, MenuTone.Soft);
                var place = Style.Button(box, 1060, y + 6, 252, 55, $"TAKE {PackRules.CopyValue(p.Template.Tier)} FRAGMENTS", MenuTone.Plain, () => Screen.LetGo(id), 24); place.name = "Btn LET GO " + i;
                if (Screen.Buying) place.interactable = false;
            }
            if (list.Length > Rows) Piece(Style.Words(Stage, 700, 628, 638, 44, $"and {list.Length - Rows} more", 25, MenuTone.Soft, TextAnchor.MiddleRight));
            Said();
        }
    }

    /// <summary>Letting a player go, for good.</summary>
    sealed class ReleasePage : NewPlayersPage
    {
        public override string Name => "Release";
        public override int Depth => 3;
        public ReleasePage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.ShowDetails();

        protected override void Build()
        {
            Behind();
            var p = Screen.Chosen; int ups = p.Owned.Ups.Sum(u => u.Times);
            Head("Release " + p.Template.Last, "He leaves your team for good");
            Card(p, 0, 124, 376, 548, true);
            var box = Piece(Style.Panel(Stage, 400, 124, 940, 548));
            Style.Words(box, 40, 30, 860, 36, "You get", 27, MenuTone.Soft);
            Style.Name(box, 40, 68, 860, PackRules.CopyValue(p.Template.Tier) + " Fragments", 64);
            Style.Words(box, 40, 160, 860, 36, "What goes with him", 27, MenuTone.Soft);
            Style.Words(box, 40, 198, 860, 110, $"Level {p.Owned.Level}, {Count(ups, "upgrade")} and {p.Owned.Mastery:n0} mastery points. The Coins you spent on him don't come back. He stays in the book.", 29, MenuTone.Plain, TextAnchor.UpperLeft);
            if (Screen.Note != null) Style.Words(box, 40, 320, 860, 70, Screen.Note, 27, Screen.NoteTone);
            Style.Button(box, 40, 420, 410, 92, "KEEP HIM", MenuTone.Chosen, Screen.ShowDetails, 40);
            Act(box, 490, 420, 410, 92, "RELEASE HIM", MenuTone.Plain, Screen.Release, 40);
        }
    }
}
