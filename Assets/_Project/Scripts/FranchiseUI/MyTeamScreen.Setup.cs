using System;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Menu;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// Setting a new team up, one page a step; the team remembers the step, so closing the game comes back to it. The
    /// name and style pages serve again later, from the season page.
    /// </summary>
    public sealed partial class MyTeamScreen
    {
        /// <summary>The name, colors and badge being chosen; the team takes them when the owner goes on.</summary>
        public TeamIdentity Draft { get; private set; }

        public bool SettingUp => Team.Setup != SetupStep.Done;
        public string StepLine => $"Step {(int)Team.Setup} of {(int)SetupStep.FirstMatch}";

        void ShowStep(SetupStep step, int dir)
        {
            TeamPage page;
            switch (step)
            {
                case SetupStep.Identity: Draft = Team.Identity.Copy(); page = new IdentityPage(this); break;
                case SetupStep.Offense: page = new StylePage(this, false); break;
                case SetupStep.Defense: page = new StylePage(this, true); break;
                case SetupStep.Roster: Film(); Defense = Bench = false; _chosen = OnPage()[0].Id; page = new CardsPage(this); break;
                case SetupStep.Controls: page = new ControlsPage(this); break;
                default: page = new FirstMatchPage(this); break;
            }
            if (_pages.Page == null) _pages.Put(page); else _pages.Turn(page, dir);
        }

        public void NextStep() => MoveTo(Team.Setup + 1, 1);
        /// <summary>BACK on the first step leaves My Team; the step is kept.</summary>
        public void PreviousStep() { if (Team.Setup == SetupStep.Identity) Close(); else MoveTo(Team.Setup - 1, -1); }

        void MoveTo(SetupStep step, int dir)
        {
            Note = Team.GoToStep(step); NoteTone = MenuTone.Bad;
            ShowStep(Team.Setup, dir);
        }

        // ------------------------------------------------------------------ name, colors and badge

        /// <summary>A color or a badge was picked: the page shows it at once.</summary>
        public void Redraw() { Note = null; _pages.Put(new IdentityPage(this)); }

        public void AcceptIdentity()
        {
            Note = Team.SetIdentity(Draft); NoteTone = MenuTone.Bad;
            if (Note != null) { _pages.Put(new IdentityPage(this)); return; }
            if (SettingUp) { NextStep(); return; }
            Film();
            ShowSeason(true);
        }

        public void ShowIdentity() { Note = null; Draft = Team.Identity.Copy(); _pages.Turn(new IdentityPage(this), 1); }

        // ------------------------------------------------------------------ playing styles

        public void ShowStyles(bool defense)
        {
            Note = null;
            var page = new StylePage(this, defense);
            if (_pages.Page is StylePage) _pages.Put(page); else _pages.Turn(page, 1);
        }

        public void PickStyle(OffenseStyle offense, DefenseStyle defense, bool onDefense)
        {
            Note = Team.SetStyles(offense, defense); NoteTone = MenuTone.Bad;
            var page = new StylePage(this, onDefense);
            _pages.Put(page);
            _pages.Pop(page.ChosenCard);
        }

        // ------------------------------------------------------------------ controls and the first match

        public void BeginLesson(int lesson)
        {
            _pages.FinishMove();
            _pages.Block();
            TeamGames.BeginLesson(Team, lesson);
        }

        public void PlayFirstMatch() => KickOff(Opponents.First, false, () => { TeamGames.ArmFirst(Team); return true; });

        /// <summary>Straight to the season, without the first match.</summary>
        public void SkipFirstMatch()
        {
            Note = Team.GoToStep(SetupStep.Done); NoteTone = MenuTone.Bad;
            if (Note != null) { _pages.Put(new FirstMatchPage(this)); return; }
            Film();
            ShowSeason();
        }

        // ------------------------------------------------------------------ the season

        /// <summary>The season's page. The first visit starts the first season.</summary>
        public void ShowSeason(bool keepNote = false)
        {
            if (!keepNote) Note = null;
            if (_chosen == null || Team.Find(_chosen) == null) _chosen = OnPage()[0].Id;
            string problem = Team.Season.Number == 0 ? Team.StartSeason(Environment.TickCount) : null;
            if (problem != null) { Note = problem; NoteTone = MenuTone.Bad; }
            var page = Team.Season.Number == 0 ? (TeamPage)new CardsPage(this) : new SeasonPage(this);
            if (_pages.Page == null) _pages.Put(page); else _pages.Go(page);
        }

        public void ShowSchedule() { Note = null; _pages.Turn(new SchedulePage(this), 1); }

        public void PlaySeasonGame()
        {
            var g = SeasonRules.Next(Team.Season);
            bool away = g.Home != 0;
            var club = ClubOf(away ? g.Home : g.Away);
            if (TeamGames.CanResume(Team)) KickOff(club, away, ResumeStore.Arm);
            else KickOff(club, away, () => { TeamGames.ArmSeason(Team); return true; });
        }

        public void NextSeason()
        {
            Note = Team.StartSeason(Environment.TickCount); NoteTone = MenuTone.Bad;
            _pages.Put(new SeasonPage(this));
        }

        public Opponent ClubOf(int team) => Opponents.Find(Team.Season.Clubs[team - 1]);
        public Sim.Teams.TeamStyle StyleOf(int team) => team == 0 ? SnapshotToTeam.StyleOf(Team.Identity) : ClubOf(team).Style;
    }
}
