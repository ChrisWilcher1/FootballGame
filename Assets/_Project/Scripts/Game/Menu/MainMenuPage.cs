using System;
using FootballGame.Game.Art;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>The first thing a freshly opened game shows. It moves on by itself, or sooner with a tap.</summary>
    public sealed class OpeningPage : MenuPage
    {
        /// <summary>Seconds before it moves on by itself.</summary>
        public const float Stay = 2.4f;
        public override string Name => "Opening";
        public override int Depth => 0;
        float _t;
        Text _tap;

        protected override void Build()
        {
            var tap = UiKit.Fill(UiKit.Img(Root, "Tap", null, Color.clear));
            tap.SetAsFirstSibling();
            tap.GetComponent<Image>().raycastTarget = true;
            tap.gameObject.AddComponent<Button>().onClick.AddListener(Menu.ShowMain);
            Behind();
            Piece(Style.Hero(Stage, Name), PieceKind.Hero);
            Piece(Style.Floor(Root, Stage), PieceKind.Backdrop);
            Piece(Style.Title(Stage, -6, 176, 900, "7 ON 7", 270));
            Piece(Style.Name(Stage, 8, 432, 700, "ARCADE FOOTBALL", 58));
            _tap = Piece(Style.Words(Stage, 8, 556, 500, 44, "Tap to play", 34, MenuTone.Plain, TextAnchor.MiddleLeft, true));
        }

        public override void Tick(float dt)
        {
            _t += dt;
            var c = _tap.color; c.a = 0.65f + 0.35f * Mathf.Cos(_t * 4f); _tap.color = c;
            if (_t >= Stay) Menu.ShowMain();
        }
    }

    /// <summary>The main menu: PLAY, and the other ways to play under it.</summary>
    public sealed class MainMenuPage : MenuPage
    {
        public override string Name => "Main";
        Image _home, _away;

        protected override void Build()
        {
            Behind();
            Piece(Style.Hero(Stage, Name), PieceKind.Hero);
            Piece(Style.Floor(Root, Stage), PieceKind.Backdrop);
            Piece(Style.Title(Stage, 0, 34, 500, "7 ON 7", 84));

            // small things, top right
            float x = Width;
            Button Small(Button b) { var rt = (RectTransform)b.transform; float w = rt.sizeDelta.x; x -= w; At(rt, x, 26, w, 80); x -= 12; return Piece(b); }
            Small(Style.Icon(Stage, 0, 0, 80, MenuIcon.Settings, Menu.ShowSettings)).name = "Settings";
            if (Accounts.Open != null) Small(Style.Icon(Stage, 0, 0, 80, MenuIcon.Profile, Menu.OpenAccount)).name = "Account";
            Small(Style.Button(Stage, 0, 0, 200, 80, "TRAINING", MenuTone.Plain, Menu.OpenTraining)).name = "Training";

            var play = Piece(Style.Row(Stage, 0, 142, 720, 196, "PLAY", null, MenuTone.Main, Menu.ShowMatchup, 172)); play.name = "Play";
            var info = ResumeStore.Has ? ResumeStore.Peek() : null;
            if (info != null && !info.Career)
            {
                // a quick game the app closed in the middle of
                var res = Style.Button((RectTransform)play.transform, 392, 36, 292, 88, "RESUME GAME", MenuTone.Chosen, Menu.ResumeGame, 32); res.name = "Resume";
                Style.Words((RectTransform)play.transform, 352, 130, 332, 36, info.Line ?? "", 22, MenuTone.Plain, TextAnchor.MiddleRight, true);
            }
            else
            {
                _home = Logo((RectTransform)play.transform, 426); _away = Logo((RectTransform)play.transform, 560);
            }

            float y = 354;
            void Row(string id, string label, string line, Action click) { Piece(Style.Row(Stage, 0, y, 720, 94, label, line, MenuTone.Plain, click)).name = id; y += 104; }
            if (TeamMode.Open != null) Row("MyTeam", "MY TEAM", TeamMode.Status?.Invoke() ?? "Build your team", Menu.OpenTeam);
            Row("Career", "CAREER", CareerSession.HasSave ? "Pick up where you left off" : "Start your rise", Menu.OpenCareer);
            Row("Online", "HEAD-TO-HEAD", "Play a friend", Menu.OpenOnline);
        }

        static Image Logo(RectTransform parent, float x)
        {
            var img = At(UiKit.Img(parent, "Logo", null, Color.white), x, 39, 118, 118).GetComponent<Image>();
            img.preserveAspect = true;
            return img;
        }

        public override void Refresh()
        {
            if (_home == null) return;
            _home.sprite = LogoPainter.Sprite(League.Teams[GameSetup.Home], 256);
            _away.sprite = LogoPainter.Sprite(League.Teams[GameSetup.Away], 256);
        }
    }
}
