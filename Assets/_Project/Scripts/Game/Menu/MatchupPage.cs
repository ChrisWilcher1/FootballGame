using FootballGame.Game.Art;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>After PLAY: the two teams, how good the opponent is, how long a half lasts, and KICK OFF.</summary>
    public sealed class MatchupPage : MenuPage
    {
        public override string Name => "Matchup";
        public override int Depth => 2;

        static readonly string[] Levels = { "ROOKIE", "PRO", "ALL-PRO" };
        static readonly int[] Halves = { 120, 180, 300 };

        sealed class Side { public RectTransform Panel; public Image Logo; public Text City, Name, Grades; }
        readonly Side[] _sides = new Side[2];
        readonly Button[] _levels = new Button[3];
        Button _half;

        protected override void Build()
        {
            Behind();
            Piece(Style.Button(Stage, 0, 24, 200, 84, "ROSTERS", MenuTone.Plain, Menu.OpenRosters)).name = "Rosters";
            Piece(Style.Title(Stage, 520, 32, 300, "VS", 78, TextAnchor.MiddleCenter));
            Piece(Style.Button(Stage, Width - 150, 24, 150, 84, "BACK", MenuTone.Plain, Menu.Back)).name = "Back";
            for (int i = 0; i < 2; i++) _sides[i] = Team(i);

            Piece(Style.Words(Stage, 2, 494, 400, 36, "Opponent level", 26, MenuTone.Soft));
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                _levels[i] = Piece(Style.Button(Stage, i * 178, 540, 170, 84, Levels[i], MenuTone.Plain, () => { GameSetup.Difficulty = (Difficulty)k; Refresh(); }));
            }
            Piece(Style.Words(Stage, 570, 494, 220, 36, "Each half", 26, MenuTone.Soft));
            _half = Piece(Style.Button(Stage, 568, 540, 216, 84, "", MenuTone.Plain, NextHalf)); _half.name = "Half";
            Piece(Style.Button(Stage, 860, 508, 480, 124, "KICK OFF", MenuTone.Main, Menu.KickOff, 80)).name = "KickOff";
        }

        Side Team(int i)
        {
            const float w = 650, h = 360;
            var p = Piece(Style.Panel(Stage, i * 690, 120, w, h), PieceKind.Card);
            var s = new Side { Panel = p };
            s.Logo = At(UiKit.Img(p, "Logo", null, Color.white), 215, 8, 220, 220).GetComponent<Image>(); s.Logo.preserveAspect = true;
            s.City = Style.Words(p, 20, 224, w - 40, 32, "", 26, MenuTone.Plain, TextAnchor.MiddleCenter);
            s.Name = Style.Name(p, 20, 258, w - 40, "", 60, TextAnchor.MiddleCenter);
            s.Grades = Style.Words(p, 20, 316, w - 40, 32, "", 24, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Arrow(p, 24, 78, 92, -1, () => Cycle(i, -1));
            Style.Arrow(p, w - 116, 78, 92, 1, () => Cycle(i, 1));
            Style.Words(p, 24, 24, 160, 32, i == 0 ? "You" : "Opponent", 24, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            return s;
        }

        /// <summary>The next team for one side, skipping the one on the other side.</summary>
        void Cycle(int side, int dir)
        {
            int n = League.Teams.Length, other = side == 0 ? GameSetup.Away : GameSetup.Home, t = side == 0 ? GameSetup.Home : GameSetup.Away;
            do t = (t + dir + n) % n; while (t == other);
            if (side == 0) GameSetup.Home = t; else GameSetup.Away = t;
            Refresh();
        }

        void NextHalf()
        {
            GameSetup.HalfSec = Halves[(System.Array.IndexOf(Halves, GameSetup.HalfSec) + 1) % Halves.Length];
            PlayerPrefs.SetInt("fg.halfsec", GameSetup.HalfSec);
            Refresh();
        }

        public override void Refresh()
        {
            for (int i = 0; i < 2; i++)
            {
                int t = i == 0 ? GameSetup.Home : GameSetup.Away;
                var team = League.Teams[t]; var g = League.Grades(t); var s = _sides[i];
                Style.Paint(s.Panel, LogoPainter.C(team.Primary), LogoPainter.C(team.Secondary));
                s.Logo.sprite = LogoPainter.Sprite(team, 256);
                s.City.text = team.City; s.Name.text = team.Name.ToUpperInvariant();
                s.Grades.text = $"Overall {g.Ovr}     Offense {g.Off}     Defense {g.Def}";
            }
            for (int i = 0; i < 3; i++) Style.Set(_levels[i], (int)GameSetup.Difficulty == i ? MenuTone.Chosen : MenuTone.Plain);
            Style.Set(_half, MenuTone.Plain, GameSetup.HalfSec / 60 + " MINUTES");
        }
    }
}
