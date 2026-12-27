using System;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.FranchiseUI
{
    /// <summary>Name, colors and badge, with the result shown large beside them.</summary>
    sealed class IdentityPage : TeamPage
    {
        /// <summary>Main color, second color; the letters are white.</summary>
        static readonly (int Deep, int Bright)[] Colors =
        {
            (0x12294D, 0xFFC93C), (0x7A1420, 0xE9E4DA), (0x0F4C3A, 0xF0A52B), (0x101418, 0xD8232F), (0x1D4FA8, 0xF2F4F6),
            (0x4A1F7A, 0xC7CCD4), (0x0B5E6B, 0xFF8A3D), (0x5B3A1E, 0x7FC4E8), (0x9C3B12, 0x14213D), (0x2B3038, 0x7BD63F),
        };

        Text _city, _name, _letter;
        public override string Name => "Identity";
        public override int Depth => 3;
        public IdentityPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() { if (Screen.SettingUp) Screen.PreviousStep(); else Screen.ShowSeason(); }

        protected override void Build()
        {
            Behind();
            var d = Screen.Draft;
            Head(Screen.SettingUp ? "Name your team" : "Name and colors", Screen.SettingUp ? Screen.StepLine : "Your uniform and field change with them");

            var show = Piece(Style.Panel(Stage, 0, 124, 460, 548), PieceKind.Card);
            Style.Paint(show, LogoPainter.C((uint)d.Primary), LogoPainter.C((uint)d.Secondary));
            var look = SnapshotToTeam.StyleOf(d); look.Mono = "";   // the letter is written over the badge, so it follows the typing
            Style.Image(show, 70, 50, 320, 320, LogoPainter.Sprite(look, 256));
            _letter = Style.Name(show, 70, 130, 320, "", 150, TextAnchor.MiddleCenter);
            _city = Style.Words(show, 20, 396, 420, 40, "", 32, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            _name = Style.Name(show, 20, 440, 420, "", 78, TextAnchor.MiddleCenter);
            Typed();

            Field(490, "City (you can leave it empty)", d.City, IdentityRules.LongestCity, v => d.City = v);
            Field(920, "Team name", d.Name, IdentityRules.LongestName, v => d.Name = v);

            Piece(Style.Words(Stage, 492, 262, 600, 30, "Colors", 24, MenuTone.Soft));
            const float w = 77, step = 85.9f;
            for (int i = 0; i < Colors.Length; i++)
            {
                var c = Colors[i];
                var at = Piece(At(NewRect(Stage, "Colors " + i), 490 + i * step, 296, w, 84));
                Style.Pair(at, 0, 0, w, 84, LogoPainter.C((uint)c.Deep), LogoPainter.C((uint)c.Bright), d.Primary == c.Deep && d.Secondary == c.Bright,
                    () => { d.Primary = c.Deep; d.Secondary = c.Bright; Screen.Redraw(); });
            }

            Piece(Style.Words(Stage, 492, 400, 600, 30, "Badge", 24, MenuTone.Soft));
            for (int i = 0; i < IdentityRules.Badges; i++)
            {
                int k = i;
                var one = d.Copy(); one.Badge = i;
                var style = SnapshotToTeam.StyleOf(one); style.Mono = "";
                var box = Piece(Style.Option(Stage, 490 + i * 172, 434, 162, 126, d.Badge == i, () => { d.Badge = k; Screen.Redraw(); }));
                box.name = "Badge " + i;
                Style.Image(box, 31, 13, 100, 100, LogoPainter.Sprite(style, 128));
            }

            if (Screen.Note != null) Piece(Style.Words(Stage, 492, 588, 560, 76, Screen.Note, 27, Screen.NoteTone));
            Piece(Style.Button(Stage, Width - 270, 580, 270, 92, Screen.SettingUp ? "NEXT" : "SAVE", MenuTone.Main, Screen.AcceptIdentity, 42));
        }

        void Field(float x, string label, string value, int most, Action<string> changed)
        {
            Piece(Style.Words(Stage, x + 2, 124, 420, 30, label, 24, MenuTone.Soft));
            var f = Piece(Style.Field(Stage, x, 158, 420, 80, value, "Tap to type", 40, most));
            f.name = "Field " + label;
            f.onValueChanged.AddListener(v => { changed(v); Typed(); });
        }

        void Typed()
        {
            var d = Screen.Draft;
            string name = IdentityRules.Tidy(d.Name);
            _city.text = IdentityRules.Tidy(d.City); _name.text = name.ToUpperInvariant();
            _letter.text = name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "";
        }
    }

    /// <summary>How one side of the ball likes to play: a play to look at, what it is good at, and what it gives up.</summary>
    sealed class StylePage : TeamPage
    {
        sealed class Choice
        {
            public string Name, Strong, Weak, Plays, Picture;
            public bool On;
            public Action Pick;
        }

        readonly bool _defense;
        public RectTransform ChosenCard { get; private set; }
        public override string Name => "Styles";
        public override int Depth => 3;
        public StylePage(MyTeamScreen screen, bool defense) : base(screen) { _defense = defense; }
        protected override void GoBack() { if (Screen.SettingUp) Screen.PreviousStep(); else Screen.ShowSeason(); }

        protected override void Build()
        {
            Behind();
            bool setup = Screen.SettingUp;
            Head(_defense ? "Defense style" : "Offense style", setup ? Screen.StepLine + ". It picks your first players. No style is better than another." : "It decides which plays are suggested. Your players stay as they are.");
            var all = _defense ? Defenses() : Offenses();
            const float gap = 16, y = 124, h = 444;
            float w = (Width - (all.Length - 1) * gap) / all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i];
                var card = Piece(Style.Option(Stage, i * (w + gap), y, w, h, c.On, c.Pick), PieceKind.Card);
                card.name = "Style " + c.Name;
                if (c.On) { ChosenCard = card; Style.Tick(card, w - 56, 22, 34); }
                Style.Name(card, 24, 20, w - 90, c.Name, 42);
                var pic = At(UiKit.Raw(card, "Play", Picture(c.Picture)).rectTransform, (w - 200) * 0.5f, 66, 200, 200);
                pic.GetComponent<RawImage>().raycastTarget = false;
                Fact(card, 272, w, setup ? "Strong at the start" : "Suits teams with strong", c.Strong, MenuTone.Good);
                Fact(card, 328, w, setup ? "Weaker at the start" : "Leans less on", c.Weak, MenuTone.Plain);
                Fact(card, 384, w, "Suggested plays", c.Plays, MenuTone.Plain);
            }
            if (Screen.Note != null) Piece(Style.Words(Stage, 2, 588, 900, 76, Screen.Note, 27, Screen.NoteTone));
            if (setup) Piece(Style.Button(Stage, Width - 270, 584, 270, 88, "NEXT", MenuTone.Main, Screen.NextStep, 42));
            else
            {
                Piece(Style.Button(Stage, 0, 584, 220, 88, "OFFENSE", _defense ? MenuTone.Plain : MenuTone.Chosen, () => Screen.ShowStyles(false)));
                Piece(Style.Button(Stage, 232, 584, 220, 88, "DEFENSE", _defense ? MenuTone.Chosen : MenuTone.Plain, () => Screen.ShowStyles(true)));
            }
        }

        void Fact(RectTransform card, float y, float w, string what, string value, MenuTone tone)
        {
            Style.Words(card, 24, y, w - 48, 24, what, 20, MenuTone.Soft);
            Style.Words(card, 24, y + 22, w - 48, 30, value, 25, tone, TextAnchor.MiddleLeft, true);
        }

        Texture Picture(string id) => _defense ? PlayArt.Defense(Array.Find(DefenseCalls.Calls, c => c.Id == id)) : PlayArt.Offense(Array.Find(Playbook.Plays, p => p.Id == id));

        Choice[] Offenses()
        {
            Choice Of(OffenseStyle s, string name, string strong, string weak, string plays, string picture) =>
                new Choice { Name = name, Strong = strong, Weak = weak, Plays = plays, Picture = picture, On = Team.OffenseStyle == s, Pick = () => Screen.PickStyle(s, Team.DefenseStyle, false) };
            return new[]
            {
                Of(OffenseStyle.PassHeavy, "Pass heavy", "Quarterback and receivers", "Running back and line", "Deep and short passes", "verts"),
                Of(OffenseStyle.Balanced, "Balanced", "A bit of everything", "Nothing in particular", "An even mix", "pa"),
                Of(OffenseStyle.RunHeavy, "Run heavy", "Running back and line", "Quarterback and receivers", "Runs and fakes off the run", "power"),
            };
        }

        Choice[] Defenses()
        {
            Choice Of(DefenseStyle s, string name, string strong, string weak, string plays, string picture) =>
                new Choice { Name = name, Strong = strong, Weak = weak, Plays = plays, Picture = picture, On = Team.DefenseStyle == s, Pick = () => Screen.PickStyle(Team.OffenseStyle, s, true) };
            return new[]
            {
                Of(DefenseStyle.Pressure, "Pressure", "Defensive line", "Corners and safety", "More blitzes", "overload"),
                Of(DefenseStyle.Coverage, "Coverage", "Corners and safety", "Defensive line", "More zone coverage", "cover2"),
                Of(DefenseStyle.Balanced, "Balanced", "A bit of everything", "Nothing in particular", "An even mix", "cover1"),
                Of(DefenseStyle.Physical, "Physical", "Linebackers and line", "Corners and safety", "An even mix", "goal"),
            };
        }
    }

    /// <summary>Three short lessons with the new team, which can be skipped.</summary>
    sealed class ControlsPage : TeamPage
    {
        public override string Name => "Controls";
        public override int Depth => 3;
        public ControlsPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.PreviousStep();

        protected override void Build()
        {
            Behind();
            Head("Learn the controls", Screen.StepLine + ". Three short lessons with your own players, about two minutes in all.");
            int n = Tutorial.TeamLessons.Length, first = Tutorial.Lessons.Length, next = -1;
            for (int i = n - 1; i >= 0; i--) if (!Tutorial.IsDone(first + i)) next = i;
            const float gap = 20, y = 150, h = 390;
            float w = (Width - (n - 1) * gap) / n;
            for (int i = 0; i < n; i++)
            {
                int lesson = first + i; bool done = Tutorial.IsDone(lesson);
                var l = Tutorial.TeamLessons[i];
                var p = Piece(Style.Panel(Stage, i * (w + gap), y, w, h), PieceKind.Card);
                Style.Name(p, 30, 28, w - 60, l.Name, 60);
                Style.Words(p, 30, 88, w - 60, 40, l.Blurb, 26, MenuTone.Soft);
                for (int k = 0; k < l.Steps.Length; k++) Style.Words(p, 30, 138 + k * 34, w - 60, 32, MenuWords.Plain(l.Steps[k].Head), 26, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                if (done) { Style.Tick(p, w - 70, 30, 40); }
                Style.Button(p, 28, h - 104, w - 56, 80, done ? "AGAIN" : "START", i == next ? MenuTone.Main : MenuTone.Plain, () => Screen.BeginLesson(lesson)).name = "TeamLesson" + i;
            }
            Piece(Style.Words(Stage, 2, 584, 900, 88, next < 0 ? "That's all of them. Your first match is next." : "All the lessons, with kicking and the special throws, are under TRAINING on the main menu.", 26, MenuTone.Soft));
            Piece(Style.Button(Stage, Width - 380, 584, 380, 88, next < 0 ? "NEXT" : "I KNOW THE CONTROLS", next < 0 ? MenuTone.Main : MenuTone.Plain, Screen.NextStep));
        }
    }

    /// <summary>The first match: short halves against a club a new team can beat.</summary>
    sealed class FirstMatchPage : TeamPage
    {
        public override string Name => "FirstMatch";
        public override int Depth => 3;
        public FirstMatchPage(MyTeamScreen screen) : base(screen) { }
        protected override void GoBack() => Screen.PreviousStep();

        protected override void Build()
        {
            Behind();
            Head("Your first match", Screen.StepLine + ". A warm-up at home with one-minute halves. It doesn't count in the season.");
            var club = Opponents.First;
            Side(0, SnapshotToTeam.StyleOf(Team.Identity), $"Team Power {Team.Power:0.0}");
            Side(720, club.Style, $"Team Power {club.Power:0.0}");
            Piece(Style.Title(Stage, 620, 306, 100, "VS", 72, TextAnchor.MiddleCenter));
            if (Screen.Note != null) Piece(Style.Words(Stage, 2, 588, 400, 76, Screen.Note, 27, Screen.NoteTone));
            Piece(Style.Button(Stage, 420, 576, 500, 96, "PLAY YOUR FIRST MATCH", MenuTone.Main, Screen.PlayFirstMatch, 42));
            Piece(Style.Button(Stage, Width - 300, 584, 300, 84, "SKIP TO THE SEASON", MenuTone.Plain, Screen.SkipFirstMatch, 30));
        }

        void Side(float x, TeamStyle s, string line)
        {
            const float w = 620;
            var p = Piece(Style.Panel(Stage, x, 124, w, 432), PieceKind.Card);
            Style.Paint(p, LogoPainter.C(s.Primary), LogoPainter.C(s.Secondary));
            Style.Image(p, (w - 230) / 2, 26, 230, 230, LogoPainter.Sprite(s, 256));
            Style.Words(p, 20, 268, w - 40, 38, s.City, 30, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Name(p, 20, 308, w - 40, s.Name, 66, TextAnchor.MiddleCenter);
            Style.Words(p, 20, 376, w - 40, 36, line, 27, MenuTone.Plain, TextAnchor.MiddleCenter, true);
        }
    }
}
