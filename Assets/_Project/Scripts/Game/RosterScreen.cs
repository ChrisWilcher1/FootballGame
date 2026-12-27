using System;
using FootballGame.Game.Menu;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The league's rosters outside a game (Dec 18, Chris: "be able to view the roster's ratings"), opened from the matchup
    /// page. The career turns to the same pages itself (<see cref="RosterPage"/>); the in-game pause menu keeps its shorter
    /// TEAM RATINGS page.
    /// </summary>
    public sealed class RosterScreen : MonoBehaviour
    {
        /// <summary>Builds team i (0..Count-1).</summary>
        public Func<int, TeamInfo> Build;
        public int Count;
        public int Index;
        public Action OnClose;

        RosterBook _book;
        MenuPages _pages;

        void Start()
        {
            _pages = MenuPages.Open(transform, "RosterCanvas", 110);
            _book = new RosterBook { Build = Build, Count = Count, Index = Index };
            _pages.Put(new RosterPage(_book, _pages, Close));
        }

        /// <summary>Flip to a team and unit (tests and captures).</summary>
        public void ShowTeam(int index, bool defense) { _book.Index = index; _book.Defense = defense; _pages.Go(new RosterPage(_book, _pages, Close)); }

        /// <summary>One player's ratings (tests and captures).</summary>
        public void ShowPlayer(int slot) => _pages.Go(new RosterPlayerPage(_book, slot, _pages, Close, 1));

        void Close()
        {
            OnClose?.Invoke();
            Destroy(_pages.gameObject);
            Destroy(this);
        }
    }
}
