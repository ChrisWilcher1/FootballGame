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

        protected static string Count(int n, string one, string many = null) => $"{n:n0} {(n == 1 ? one : many ?? one + "s")}";

        protected static string JobName(PlayerInfo p) => p.Spot >= 0 ? Lineup.NameOf(p.Spot) : p.Template.Position;

        protected static CardMetal MetalOf(PlayerInfo p) => MetalOf(p.Template.Tier);
        protected static CardMetal MetalOf(Rarity r) => r switch
        {
            Rarity.Uncommon => CardMetal.Emerald, Rarity.Rare => CardMetal.Sapphire, Rarity.Elite => CardMetal.Gold, _ => CardMetal.Steel
        };

        /// <summary>His card. A <paramref name="big"/> one says his rarity and level too; <paramref name="at"/> rates him at another job.</summary>
        /// <summary>The numbers on this page that just went up, or null.</summary>
        public MenuRise Rise { get; protected set; }
        public override void Landed() => Rise?.Done();

        protected RectTransform Card(PlayerInfo p, float x, float y, float w, float h, bool big = false, Position? at = null, bool chosen = false, Action click = null)
        {
            var t = p.Template;
            return Piece(Style.Card(Stage, x, y, w, h, new CardFace
            {
                First = t.First, Last = t.Last, Metal = MetalOf(p), Portrait = Screen.PortraitOf(p),
                Position = at == null ? JobName(p) : at.ToString(), Overall = at == null ? p.Overall : Team.OverallAt(p, at.Value) ?? p.Overall,
                Rarity = big ? t.Rarity : null, Level = big ? (MasteryRules.TierOf(p.Owned.Mastery) is int m && m > 0 ? $"Level {p.Owned.Level}, {MasteryRules.Names[m - 1]}" : "Level " + p.Owned.Level) : null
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
        internal static string RatingName(string k) => k switch
        {
            "ACC" => "Throw accuracy", "PWR" => "Throw power", "SPD" => "Speed", "ACL" => "Acceleration", "AGI" => "Agility",
            "AWR" => "Awareness", "STR" => "Strength", "CAR" => "Carrying", "BTK" => "Break tackle", "VIS" => "Vision",
            "CTH" => "Catching", "RTE" => "Routes", "REL" => "Release", "JMP" => "High catches", "RBK" => "Run block",
            "PBK" => "Pass block", "MCV" => "Man coverage", "ZCV" => "Zone coverage", "TAK" => "Tackling",
            "PRS" => "Pass rush", "BSH" => "Block shedding", "CMP" => "Composure", "STA" => "Stamina",
            "SAC" => "Short accuracy", "MAC" => "Medium accuracy", "DAC" => "Deep accuracy", "TOR" => "Throw on the run", "CIT" => "Catch in traffic", _ => k
        };
    }

    /// <summary>The team: seven starters a side or the six reserves, and a strip about the chosen one.</summary>
    sealed class CardsPage : TeamPage
    {
        public override string Name => "Team";
        public RectTransform ChosenCard { get; private set; }
        Text _online;
        public CardsPage(MyTeamScreen screen) : base(screen) { }

        protected override void Build()
        {
            Behind();
            var id = Team.Identity;
            var logo = At(UiKit.Img(Stage, "Badge", LogoPainter.Sprite(SnapshotToTeam.StyleOf(id), 256), Color.white), 0, 24, 84, 84);
            logo.GetComponent<Image>().preserveAspect = true; Piece(logo);
            Piece(Style.Title(Stage, 100, 20, 330, id.Name, 54));
            Piece(Style.Words(Stage, 101, 72, 330, 32, Team.Setup != SetupStep.Done ? Screen.StepLine : $"Team OVR {Team.Power:0.0}, {Team.Coins:n0} Coins", 26, MenuTone.Soft));
            Tab(0, "OFFENSE", !Screen.Bench && !Screen.Defense, false, false);
            Tab(1, "DEFENSE", !Screen.Bench && Screen.Defense, true, false);
            Tab(2, "RESERVES", Screen.Bench, Screen.Defense, true);
            bool setup = Team.Setup != SetupStep.Done;
            if (setup) Piece(Style.Button(Stage, 942, 24, 236, 84, "NEXT", MenuTone.Main, Screen.NextStep));
            else Piece(Style.Button(Stage, 942, 24, 236, 84, "PLAY A MATCH", MenuTone.Main, Screen.ShowPlay));
            Piece(Style.Button(Stage, Width - 150, 24, 150, 84, "BACK", MenuTone.Plain, setup ? Screen.PreviousStep : (Action)Screen.Close));

            var players = Screen.OnPage();
            var me = Screen.Chosen;
            const float gap = 8.666f, y = 136, h = 326;
            int more = Screen.Bench ? Screen.Reserves().Count : 0; bool pages = more > players.Count; int places = pages ? Lineup.PerSide : players.Count;
            float w = places > Lineup.PerSide ? 159.9f : 184f;   // the offense has the tight end too
            float left = (Width - places * w - (places - 1) * gap) * 0.5f;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                float x = left + i * (w + gap);
                if (p.Id == me.Id) ChosenCard = Card(p, x, y - 12, w, h + 24, chosen: true, click: Screen.ShowDetails);
                else Card(p, x, y, w, h, click: () => Screen.Choose(p.Id));
            }
            ChosenCard.SetAsLastSibling();
            if (pages)
            {
                float x = left + (places - 1) * (w + gap);
                Piece(Style.Button(Stage, x, y + 90, w, 110, "MORE", MenuTone.Plain, Screen.MoreReserves, 38));
                Piece(Style.Words(Stage, x, y + 212, w, 34, $"{Screen.BenchFrom + 1} to {Screen.BenchFrom + players.Count} of {more}", 24, MenuTone.Soft, TextAnchor.MiddleCenter));
            }

            var strip = Piece(Style.Panel(Stage, 0, 488, Width, 184));
            Style.Name(strip, 34, 14, 530, me.Template.Name, 50);
            Style.Tint(Style.Words(strip, 35, 62, 530, 32, $"{me.Template.Rarity}, level {me.Owned.Level}. Style: {me.Template.Archetype}", 26), MetalOf(me));
            var keys = Team.KeyRatings(me.Job);
            for (int i = 0; i < keys.Length && i < 5; i++)   // the five that count most; DETAILS has them all
            {
                Style.Name(strip, 34 + i * 158, 102, 150, me.Ratings[keys[i]].ToString(), 38);
                Style.Words(strip, 35 + i * 158, 137, 150, 28, RatingName(keys[i]), 23, MenuTone.Soft);
            }
            if (!setup && Screen.CanUpgrade) Style.Button(strip, 572, 20, 190, 84, "UPGRADE", Screen.FreeOne || me.Points > 0 ? MenuTone.Chosen : MenuTone.Plain, Screen.ShowUpgrade);
            Style.Button(strip, 774, 20, 190, 84, "DETAILS", MenuTone.Plain, Screen.ShowDetails);
            CompareButton(strip, me, 976, 20, 330, 84, MenuTone.Plain);
            if (Screen.Note != null) Style.Words(strip, 836, 120, 470, 44, Screen.Note, 28, Screen.NoteTone, TextAnchor.MiddleRight, true);
            else if (setup) Style.Words(strip, 836, 126, 470, 36, "These are your players. You can change who starts any time.", 24, MenuTone.Soft, TextAnchor.MiddleRight);
            else _online = Style.Words(strip, 836, 126, 470, 36, OnlineLine, 24, MenuTone.Soft, TextAnchor.MiddleRight);
        }

        /// <summary>What there is to spend comes first; a team that isn't saved says so instead.</summary>
        string OnlineLine => !Screen.SavedOnline ? Screen.OnlineLine ?? "Saved on this device"
            : Screen.FreeOne ? "You have a free upgrade. Pick a player and tap UPGRADE." : Screen.PacksWaiting > 0 ? "New players are waiting under PLAY A MATCH" : Screen.Points > 0 ? Count(Screen.Points, "Skill Point") + " to spend" : Screen.OnlineLine;
        /// <summary>Whether the team is saved online changes while the page is showing.</summary>
        public void ShowOnlineLine() { if (_online != null && _online.text != OnlineLine) _online.text = OnlineLine; }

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
            var foot = Piece(MenuPage.At(NewRect(Stage, "Swap"), 990, 532, 350, 140));
            CompareButton(foot, p, 0, 0, 350, 66, MenuTone.Main);
            bool free = Screen.CanUpgrade && Team.CantRelease(p) == null;
            Style.Button(foot, 0, 74, free ? 171 : 350, 66, "MASTERY", MenuTone.Plain, Screen.ShowMastery);
            if (free) Style.Button(foot, 179, 74, 171, 66, "RELEASE", MenuTone.Plain, Screen.ShowRelease);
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
                // under his name when there is room, beside it in a long list
                if (step >= 44) Style.Bar(box, x, y + step - 11, w, 6, (v - 35) / 64f);
                else Style.Bar(box, x + 190, y + (step - 12) * 0.5f - 3, 150, 6, (v - 35) / 64f);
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
                Piece(Style.Words(Stage, 2, 620, 560, 36, $"If they swap, Team OVR {change} {swap.PowerAfter:0.0}.", 27, Math.Abs(d) < 0.05 ? MenuTone.Soft : d > 0 ? MenuTone.Good : MenuTone.Bad));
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
