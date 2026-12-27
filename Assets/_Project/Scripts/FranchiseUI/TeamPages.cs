using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Players;
using UnityEngine;
using UnityEngine.UI;
using Position = FootballGame.Franchise.Position;

namespace FootballGame.FranchiseUI
{
    /// <summary>A page of My Team: the words and pieces they share.</summary>
    abstract class TeamPage : MenuPage
    {
        protected readonly MyTeamScreen Screen;
        protected TeamService Team => Screen.Team;
        protected TeamPage(MyTeamScreen screen) { Screen = screen; }
        protected override void GoBack() => Screen.ShowCards(Screen.Defense, Screen.Bench);

        protected static string JobName(PlayerInfo p) => p.Spot >= 0 ? Lineup.NameOf(p.Spot) : p.Template.Position;

        protected static CardMetal MetalOf(PlayerInfo p) => p.Template.Tier switch
        {
            Rarity.Uncommon => CardMetal.Emerald, Rarity.Rare => CardMetal.Sapphire, Rarity.Elite => CardMetal.Gold, _ => CardMetal.Steel
        };

        /// <summary>His card. A <paramref name="big"/> one says his rarity and level too; <paramref name="at"/> rates him at another job.</summary>
        protected RectTransform Card(PlayerInfo p, float x, float y, float w, float h, bool big = false, Position? at = null, bool chosen = false, Action click = null)
        {
            var t = p.Template;
            return Piece(Style.Card(Stage, x, y, w, h, new CardFace
            {
                First = t.First, Last = t.Last, Metal = MetalOf(p), Portrait = Screen.PortraitOf(p),
                Position = at == null ? JobName(p) : at.ToString(), Overall = at == null ? p.Overall : Team.OverallAt(p, at.Value) ?? p.Overall,
                Rarity = big ? t.Rarity : null, Level = big ? "Level " + p.Owned.Level : null
            }, chosen, click), PieceKind.Card);
        }

        /// <summary>COMPARE AND SWAP, or why there is nobody to compare him with.</summary>
        protected void CompareButton(RectTransform parent, PlayerInfo p, float x, float y, float w, float h, MenuTone tone)
        {
            if (Screen.Rivals(p).Count > 0) Style.Button(parent, x, y, w, h, "COMPARE AND SWAP", tone, () => Screen.ShowCompare());
            else Style.Words(parent, x, y, w, h, "Nobody else can play " + JobName(p), 25, MenuTone.Soft, TextAnchor.MiddleRight);
        }

        /// <summary>The ratings behind the overall first, then the rest as the catalog lists them.</summary>
        protected static List<string> Order(IEnumerable<string> ratings, string[] keys)
        {
            var list = new List<string>(keys);
            foreach (var r in ratings) if (!list.Contains(r)) list.Add(r);
            return list;
        }

        /// <summary>The engine's rating names in plain words. Jumping counts only when a person picks the high catch.</summary>
        protected static string RatingName(string k) => k switch
        {
            "ACC" => "Throw accuracy", "PWR" => "Throw power", "SPD" => "Speed", "ACL" => "Acceleration", "AGI" => "Agility",
            "AWR" => "Awareness", "STR" => "Strength", "CAR" => "Carrying", "BTK" => "Break tackle", "VIS" => "Vision",
            "CTH" => "Catching", "RTE" => "Routes", "REL" => "Release", "JMP" => "High catches", "RBK" => "Run block",
            "PBK" => "Pass block", "MCV" => "Man coverage", "ZCV" => "Zone coverage", "TAK" => "Tackling",
            "PRS" => "Pass rush", "BSH" => "Block shedding", "CMP" => "Composure", _ => k
        };
    }

    /// <summary>The team: seven starters a side or the six reserves, and a strip about the chosen one.</summary>
    sealed class CardsPage : TeamPage
    {
        public override string Name => "Team";
        public RectTransform ChosenCard { get; private set; }
        public CardsPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            var id = Team.Identity;
            var logo = At(UiKit.Img(Stage, "Badge", LogoPainter.Sprite(SnapshotToTeam.StyleOf(id), 256), Color.white), 0, 24, 84, 84);
            logo.GetComponent<Image>().preserveAspect = true; Piece(logo);
            Piece(Style.Title(Stage, 100, 20, 330, id.Name, 54));
            Piece(Style.Words(Stage, 101, 72, 330, 32, $"Team Power {Team.Power:0.0}", 26, MenuTone.Soft));
            Tab(0, "OFFENSE", !Screen.Bench && !Screen.Defense, false, false);
            Tab(1, "DEFENSE", !Screen.Bench && Screen.Defense, true, false);
            Tab(2, "RESERVES", Screen.Bench, Screen.Defense, true);
            Piece(Style.Button(Stage, 942, 24, 236, 84, "PLAY A MATCH", MenuTone.Main, Screen.ShowOpponents));
            Piece(Style.Button(Stage, Width - 150, 24, 150, 84, "BACK", MenuTone.Plain, Screen.Close));

            var players = Screen.OnPage();
            var me = Screen.Chosen;
            const float w = 184, gap = 8.666f, y = 136, h = 326;
            float left = (Width - players.Count * w - (players.Count - 1) * gap) * 0.5f;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                float x = left + i * (w + gap);
                if (p.Id == me.Id) ChosenCard = Card(p, x, y - 12, w, h + 24, chosen: true, click: Screen.ShowDetails);
                else Card(p, x, y, w, h, click: () => Screen.Choose(p.Id));
            }
            ChosenCard.SetAsLastSibling();

            var strip = Piece(Style.Panel(Stage, 0, 488, Width, 184));
            Style.Name(strip, 34, 14, 720, me.Template.Name, 50);
            Style.Tint(Style.Words(strip, 35, 62, 720, 32, $"{me.Template.Rarity} {me.Template.Archetype.ToLowerInvariant()}, level {me.Owned.Level}", 26), MetalOf(me));
            var keys = Team.KeyRatings(me.Job);
            for (int i = 0; i < keys.Length; i++)
            {
                Style.Name(strip, 34 + i * 158, 102, 150, me.Ratings[keys[i]].ToString(), 38);
                Style.Words(strip, 35 + i * 158, 137, 150, 28, RatingName(keys[i]), 23, MenuTone.Soft);
            }
            Style.Button(strip, 774, 20, 190, 84, "DETAILS", MenuTone.Plain, Screen.ShowDetails);
            CompareButton(strip, me, 976, 20, 330, 84, MenuTone.Plain);
            if (Screen.Note != null) Style.Words(strip, 836, 120, 470, 44, Screen.Note, 28, Screen.NoteTone, TextAnchor.MiddleRight, true);
            else Style.Words(strip, 986, 132, 320, 32, "Upgrades come later", 23, MenuTone.Dim, TextAnchor.MiddleRight);
        }

        void Tab(int i, string label, bool on, bool defense, bool bench) =>
            Piece(Style.Button(Stage, 446 + i * 162, 24, 154, 84, label, on ? MenuTone.Chosen : MenuTone.Plain, () => Screen.ShowCards(defense, bench), 32));
    }

    /// <summary>One player: his card, every rating, and his size and jobs.</summary>
    sealed class DetailsPage : TeamPage
    {
        public override string Name => "Details";
        public override int Depth => 2;
        public DetailsPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            var p = Screen.Chosen; var t = p.Template;
            Head(t.Archetype, $"{t.Name}, number {t.Number}");
            Card(p, 0, 124, 376, 548, true);

            var box = Piece(Style.Panel(Stage, 400, 124, 940, 392));
            var keys = Team.KeyRatings(p.Job);
            var all = Order(p.Ratings.Keys, keys);
            Column(box, 32, $"What his {p.Overall} is made of", p, all.GetRange(0, keys.Length), MenuTone.Plain);
            Column(box, 488, "Everything else", p, all.GetRange(keys.Length, all.Count - keys.Length), MenuTone.Soft);

            Fact(0, 200, "Plays", (p.Spot >= 0 ? "Starting " : "Reserve ") + JobName(p));
            Fact(214, 210, "Also trained at", t.Also.Length == 0 ? "Nothing else" : string.Join(", ", t.Also));
            Fact(0, 200, "Height", $"{t.HeightIn / 12} ft {t.HeightIn % 12} in", 66);
            Fact(214, 210, "Weight", t.WeightLb + " lb", 66);
            var foot = Piece(MenuPage.At(NewRect(Stage, "Swap"), 990, 560, 350, 92));
            CompareButton(foot, p, 0, 0, 350, 92, MenuTone.Main);
        }

        void Column(RectTransform box, float x, string title, PlayerInfo p, List<string> ratings, MenuTone tone)
        {
            const float w = 420, top = 60;
            Style.Words(box, x, 16, w, 34, title, 26, MenuTone.Soft);
            float step = Mathf.Min(64f, 322f / Mathf.Max(1, ratings.Count));
            for (int i = 0; i < ratings.Count; i++)
            {
                float y = top + i * step; int v = p.Ratings[ratings[i]];
                Style.Words(box, x, y, w - 70, step - 12, RatingName(ratings[i]), 27, tone, strong: tone == MenuTone.Plain);
                Style.Name(box, x + w - 80, y + (step - 12 - 30) * 0.5f, 80, v.ToString(), 34, TextAnchor.MiddleRight);
                // 40 is the lowest rating there is, so a bar starts just below it
                Style.Bar(box, x, y + step - 11, w, 6, (v - 35) / 64f);
            }
        }

        void Fact(float x, float w, string name, string value, float down = 0)
        {
            Piece(Style.Words(Stage, 402 + x, 532 + down, w, 28, name, 22, MenuTone.Soft));
            Piece(Style.Words(Stage, 402 + x, 560 + down, w, 32, value, 28, MenuTone.Plain, TextAnchor.MiddleLeft, true));
        }
    }

    /// <summary>Two players side by side, and what swapping them would do.</summary>
    sealed class ComparePage : TeamPage
    {
        public override string Name => "Compare";
        public override int Depth => 3;
        public RectTransform OtherCard { get; private set; }
        public ComparePage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            var me = Screen.Chosen; var other = Screen.Other;
            var with = Screen.Rivals(me); int at = with.FindIndex(p => p.Id == other.Id);
            var job = MyTeamScreen.JobFor(me, other);
            Head("Compare and swap", with.Count > 1 ? $"Both rated at {job}. Player {at + 1} of {with.Count} to compare with." : $"Both rated at {job}");
            Card(me, 0, 124, 310, 432, true, job);
            OtherCard = Card(other, Width - 310, 124, 310, 432, true, job);

            var box = Piece(Style.Panel(Stage, 334, 124, 672, 432));
            var keys = Team.KeyRatings(job);
            var all = Order(me.Ratings.Keys, keys);
            all.RemoveAll(k => !other.Ratings.ContainsKey(k));
            float step = Mathf.Min(72f, 408f / all.Count);
            int size = Mathf.RoundToInt(Mathf.Clamp(step * 0.82f, 26f, 44f));
            for (int i = 0; i < all.Count; i++)
            {
                float y = 12 + i * step;
                int a = me.Ratings[all[i]], b = other.Ratings[all[i]];
                bool key = Array.IndexOf(keys, all[i]) >= 0;
                if (i > 0) Style.Line(box, 28, y, 616);
                Style.Words(box, 130, y, 412, step, RatingName(all[i]), Mathf.Min(28, size), key ? MenuTone.Plain : MenuTone.Soft, TextAnchor.MiddleCenter, key);
                Value(box, 30, y, step, a, b, size, TextAnchor.MiddleLeft); Value(box, 542, y, step, b, a, size, TextAnchor.MiddleRight);
            }

            var swap = Team.PreviewSwap(me.Id, other.Id);
            if (swap.Allowed && Screen.Note == null)
            {
                double d = Math.Round(swap.PowerAfter, 1) - Math.Round(swap.PowerBefore, 1);
                string change = Math.Abs(d) < 0.05 ? "stays" : d > 0 ? "goes up to" : "drops to";
                Piece(Style.Words(Stage, 2, 584, 560, 36, Standing(me) + " " + Standing(other), 27, MenuTone.Plain, TextAnchor.MiddleLeft, true));
                Piece(Style.Words(Stage, 2, 620, 560, 36, $"If they swap, Team Power {change} {swap.PowerAfter:0.0}.", 27, Math.Abs(d) < 0.05 ? MenuTone.Soft : d > 0 ? MenuTone.Good : MenuTone.Bad));
            }
            else Piece(Style.Words(Stage, 2, 578, 560, 84, Screen.Note ?? swap.Problem, 27, MenuTone.Bad));
            if (with.Count > 1)
            {
                Piece(Style.Button(Stage, 584, 580, 186, 84, "PREVIOUS", MenuTone.Plain, () => Screen.ShowCompare(with[(at + with.Count - 1) % with.Count].Id)));
                Piece(Style.Button(Stage, 780, 580, 150, 84, "NEXT", MenuTone.Plain, () => Screen.ShowCompare(with[(at + 1) % with.Count].Id)));
            }
            if (swap.Allowed) Piece(Style.Button(Stage, 960, 576, 380, 92, "SWAP THESE TWO", MenuTone.Main, Screen.ConfirmSwap, 38));
        }

        static string Standing(PlayerInfo p) => p.Template.Last + (p.Spot >= 0 ? " starts." : " is a reserve.");

        void Value(RectTransform box, float x, float y, float h, int v, int against, int size, TextAnchor side) =>
            Style.Words(box, x, y, 100, h, v.ToString(), size, v > against ? MenuTone.Good : v == against ? MenuTone.Plain : MenuTone.Dim, side, true);
    }

    /// <summary>Who your team plays.</summary>
    sealed class OpponentsPage : TeamPage
    {
        public override string Name => "Opponents";
        public override int Depth => 2;
        public OpponentsPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            Head("Play a match", $"Your 14 starters take the field. Your Team Power is {Team.Power:0.0}.");
            const float gap = 20, y = 124, h = 484;
            float w = (Width - (Opponents.All.Length - 1) * gap) / Opponents.All.Length;
            for (int i = 0; i < Opponents.All.Length; i++)
            {
                var club = Opponents.All[i]; var s = club.Style;
                var card = Piece(Style.Panel(Stage, i * (w + gap), y, w, h), PieceKind.Card); card.name = "Club " + s.Name;
                Style.Paint(card, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
                Style.Words(card, 30, 20, 200, 36, club.Level.Substring(0, 1) + club.Level.Substring(1).ToLowerInvariant(), 27, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                var logo = At(UiKit.Img(card, "Logo", LogoPainter.Sprite(s, 256), Color.white), (w - 190) / 2, 36, 190, 190);
                logo.GetComponent<Image>().preserveAspect = true;
                Style.Words(card, 20, 232, w - 40, 32, s.City, 26, MenuTone.Plain, TextAnchor.MiddleCenter);
                Style.Name(card, 20, 264, w - 40, s.Name, 58, TextAnchor.MiddleCenter);
                double d = Math.Round(club.Power, 1) - Math.Round(Team.Power, 1);
                string than = Math.Abs(d) < 0.05 ? "the same as yours" : $"{Math.Abs(d):0.0} {(d > 0 ? "above" : "below")} yours";
                Style.Words(card, 20, 322, w - 40, 34, $"Team Power {club.Power:0.0}, {than}", 26, MenuTone.Plain, TextAnchor.MiddleCenter, true);
                Style.Button(card, 30, h - 112, w - 60, 84, "PLAY THE " + s.Name.ToUpperInvariant(), MenuTone.Chosen, () => Screen.Play(club));
            }
            string level = GameSetup.Difficulty == Difficulty.AllPro ? "All-Pro" : GameSetup.Difficulty.ToString();
            Piece(Style.Words(Stage, 0, 624, Width, 36, $"{level} level, {GameSetup.HalfSec / 60} minute halves. You can change both under PLAY on the main menu.", 25, MenuTone.Soft, TextAnchor.MiddleCenter));
        }
    }

    /// <summary>The team was saved by a newer version of the game: nothing to show, nothing changed.</summary>
    sealed class NewerSavePage : TeamPage
    {
        public override string Name => "NewerSave";
        public NewerSavePage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.Close();

        protected override void Build()
        {
            Behind();
            Head("My team");
            var box = Piece(Style.Panel(Stage, 220, 220, 900, 220));
            Style.Words(box, 40, 50, 820, 50, "This team was saved by a newer version of the game", 36, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Words(box, 40, 112, 820, 44, "Update the game to open it. Nothing has been changed.", 28, MenuTone.Soft, TextAnchor.MiddleCenter);
        }
    }
}
