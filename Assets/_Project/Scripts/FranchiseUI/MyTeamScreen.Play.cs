using System;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Art;
using FootballGame.Sim.Players;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FootballGame.FranchiseUI
{
    /// <summary>The page that picks who your team plays.</summary>
    public sealed partial class MyTeamScreen
    {
        public void ShowOpponents() { _show = Page.Opponents; Draw(); }

        /// <summary>Kicks it off: the scene reloads into the game with the starters as they are now.</summary>
        public void Play(Opponent club)
        {
            TeamGames.Arm(Team, club);
            SceneManager.LoadScene(gameObject.scene.name);
        }

        void DrawOpponents()
        {
            PageHead("Play a match", $"Your 14 starters take the field, Team Power {Team.Power:0.0}");
            const float gap = 24, top = 130, h = 740;
            float w = (W - 2 * gap) / 3;
            for (int i = 0; i < Opponents.All.Length; i++)
            {
                var club = Opponents.All[i];
                var card = At(Img(_page, "Club " + club.Style.Name, _round, Card), i * (w + gap), top, w, h);
                At(Img(card, "Stripe", null, LogoPainter.C(club.Style.Secondary)), 0, 24, 8, 60);
                Text(card, 32, 24, w - 64, 60, 34, club.Level, Soft);
                var logo = At(Img(card, "Logo", LogoPainter.Sprite(club.Style, 256), Color.white), (w - 230) / 2, 96, 230, 230);
                logo.GetComponent<Image>().preserveAspect = true;
                Text(card, 24, 344, w - 48, 40, 30, club.Style.City, Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
                Text(card, 24, 384, w - 48, 66, 52, club.Style.Name.ToUpperInvariant(), Color.white, TextAnchor.MiddleCenter);
                Text(card, 24, 466, w - 48, 58, 46, club.Power.ToString("0.0"), Gold, TextAnchor.MiddleCenter);
                double d = Math.Round(club.Power, 1) - Math.Round(Team.Power, 1);
                Text(card, 24, 524, w - 48, 40, 26, "Team Power, " + (Math.Abs(d) < 0.05 ? "the same as yours" : $"{Math.Abs(d):0.0} {(d > 0 ? "above" : "below")} yours"), Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
                Button(card, 32, h - 136, w - 64, 104, "PLAY THE " + club.Style.Name.ToUpperInvariant(), Gold, () => Play(club), Back);
            }
            string level = GameSetup.Difficulty == Difficulty.AllPro ? "All-Pro" : GameSetup.Difficulty.ToString();
            Text(_page, 0, 894, W, 60, 26, $"{level} difficulty, {GameSetup.HalfSec / 60} minute halves. You can change both on the title screen.", Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
        }
    }
}
