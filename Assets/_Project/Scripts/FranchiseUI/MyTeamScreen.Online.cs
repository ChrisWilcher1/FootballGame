using FootballGame.Franchise;
using FootballGame.Game.Menu;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// The team online, as the screen shows it: a quiet line on the team page, and one question when two phones changed
    /// the same team. Nothing on the screen waits for the server.
    /// </summary>
    public sealed partial class MyTeamScreen
    {
        /// <summary>A few changes in a row go up together.</summary>
        const float Settle = 1.5f;
        /// <summary>With no signal, how long until the next try while the screen is open.</summary>
        const float Retry = 30f;

        TeamSync _online;
        int _sentRevision;
        float _sendAt, _retryAt;
        bool _reopen, _asked;

        public bool SavedOnline => _online != null && _online.State == SyncState.Saved && Team.Revision == _sentRevision;

        /// <summary>Whether the team is saved online, in a sentence; null when this build has no server.</summary>
        public string OnlineLine
        {
            get
            {
                if (_online == null) return null;
                if (Team.Revision != _sentRevision) return "Saving online";
                switch (_online.State)
                {
                    case SyncState.Working: return "Saving online";
                    case SyncState.Saved: return "Saved online";
                    case SyncState.Offline: return "Saved on this device, not online yet";
                    case SyncState.UpdateGame: return "Update the game to save your team online";
                    case SyncState.Choose: return "Not saved online until you pick a team";
                    case SyncState.Refused: return "Saved on this device only";
                    default: return null;
                }
            }
        }

        void GoOnline()
        {
            _online = TeamSession.Sync;
            if (_online == null) return;
            _online.Changed += OnlineChanged; _online.Replaced += OnlineReplaced; _online.Brought += OnlineBrought; _online.Decided += MatchDecided;
            _online.CloseLeftMatches();   // the game was closed in the middle of one
            Send();
        }

        void LeaveOnline()
        {
            if (_online == null) return;
            _online.Changed -= OnlineChanged; _online.Replaced -= OnlineReplaced; _online.Brought -= OnlineBrought; _online.Decided -= MatchDecided;
            StopLooking(); _closing?.Dispose(); _closing = null;
            if (Team.HasTeam && Team.Revision != _sentRevision) TeamSession.SaveOnline();   // the last change doesn't wait for the next visit
            _online = null;
        }

        void Send() { _sentRevision = Team.Revision; _sendAt = 0; _retryAt = Time.unscaledTime + Retry; TeamSession.SaveOnline(); }

        void Update()
        {
            if (_online == null) return;
            TickMatch();
            if (_looking) return;   // looking for an opponent takes care of saving
            if (_reopen) { _reopen = false; ShowReplaced(); return; }
            if (_refresh && !Buying && !_pages.Busy) { _refresh = false; Refresh(); }
            float now = Time.unscaledTime;
            if (Team.Revision != _sentRevision) { if (_sendAt == 0) _sendAt = now + Settle; else if (now >= _sendAt) Send(); }
            else if ((_online.State == SyncState.Offline || _online.Undecided.Length > 0) && now >= _retryAt) Send();
            if (!(_pages.Page is CardsPage page)) return;
            page.ShowOnlineLine();
            // one question for each visit, and never in the middle of something else
            if (_online.State == SyncState.Choose && !_asked && Team.Setup == SetupStep.Done) { _asked = true; ShowWhichTeam(); }
        }

        /// <summary>The page showing draws what arrived from the server.</summary>
        void Refresh()
        {
            if (_pages.Page is CardsPage) _pages.Put(new CardsPage(this));
            else if (_pages.Page is PlayPage) _pages.Put(new PlayPage(this));
            else if (_pages.Page is RewardsPage) _pages.Put(new RewardsPage(this));
            else if (_pages.Page is DetailsPage) _pages.Put(new DetailsPage(this));
            else if (_pages.Page is GoalsPage) _pages.Put(new GoalsPage(this));
            else Redo();
        }

        void OnlineChanged()
        {
            if (_online.State == SyncState.Refused) Debug.LogWarning("Team online: refused, " + _online.Problem);
        }

        void OnlineReplaced() => _reopen = true;   // on the next frame, when nothing is in the middle of using the old team

        void ShowReplaced()
        {
            Team = TeamSession.Open(); _sentRevision = Team.Revision; _refresh = false;
            _chosen = OnPage()[0].Id; _other = null; Draft = null;
            Film();
            Note = "This is your team as it was saved online."; NoteTone = MenuTone.Good;
            _pages.Turn(new CardsPage(this), 1);
        }

        // ------------------------------------------------------------------ two teams

        public FranchiseState TheirTeam => _online?.Theirs;
        public double TheirOvr => _online?.TheirOvr ?? 0;

        public void ShowWhichTeam() { Note = null; _pages.Turn(new WhichTeamPage(this), 1); }

        /// <summary>Keep this device's team, or take the one saved online.</summary>
        public void KeepTeam(bool mine)
        {
            _asked = false;   // if the online team changes again before this arrives, he is asked again
            Note = mine ? "Your team stays as it is on this device." : null; NoteTone = MenuTone.Good;
            TeamSession.KeepTeam(mine);
            _pages.Turn(new CardsPage(this), -1);
        }
    }
}
