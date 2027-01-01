using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FootballGame.Franchise
{
    /// <summary>The way to the server. Both calls throw <see cref="ServerUnreachable"/> when there is no answer.</summary>
    public interface ITeamServer
    {
        /// <summary>Who is signed in.</summary>
        Task<string> Account();
        Task<SyncReply> Send(SyncRequest request);
    }

    /// <summary>No signal, no sign-in or no answer. The request may still have arrived.</summary>
    public sealed class ServerUnreachable : Exception
    {
        public ServerUnreachable(string why, Exception inner = null) : base(why, inner) { }
    }

    /// <summary>What this phone knows about the server's copy, kept beside the team.</summary>
    [Serializable]
    public sealed class SyncNotes
    {
        public string Account = "";
        /// <summary>The server's revision this phone's team is based on, and the phone's own revision when they were the same.</summary>
        public int ServerRevision, SavedRevision = -1;
        public string[] Unanswered = new string[0];
    }

    public interface ISyncNotesStore
    {
        SyncNotes Load();
        void Save(SyncNotes notes);
    }

    /// <summary>The online matches of this phone that the server hasn't decided yet. Kept in a file: the game may be closed before it can be told.</summary>
    [Serializable]
    public sealed class MatchList { public MatchNote[] Matches = new MatchNote[0]; }

    public interface IMatchListStore
    {
        MatchList Load();
        void Save(MatchList list);
    }

    public enum SyncState { Unknown, Working, Saved, Offline, Choose, Refused, UpdateGame }

    /// <summary>
    /// Keeps the phone's team and the server's the same. The game never waits for it: everything works on the phone's
    /// copy, and changes go up when there is a connection. When both sides changed, the owner picks one.
    /// Everything runs on the thread that calls it (Unity's main one).
    /// </summary>
    public sealed partial class TeamSync
    {
        const int MostUnanswered = 32;

        readonly Func<TeamService> _open;
        readonly ISyncNotesStore _store;
        readonly ITeamServer _server;
        readonly IMatchListStore _matches;
        bool _running, _again;

        public SyncState State { get; private set; }
        /// <summary>For Refused: which rule.</summary>
        public string Problem { get; private set; }
        /// <summary>For Choose: the server's team and its Team OVR.</summary>
        public FranchiseState Theirs { get; private set; }
        public double TheirOvr { get; private set; }

        public event Action Changed;
        /// <summary>The phone's team is now the server's: whoever shows it has to open it again.</summary>
        public event Action Replaced;

        /// <param name="open">Opens the phone's team afresh.</param>
        public TeamSync(Func<TeamService> open, ISyncNotesStore store, ITeamServer server, IMatchListStore matches = null) { _open = open; _store = store; _server = server; _matches = matches; }

        /// <summary>Bring both sides together. A call while one is running makes that one look again at the end.</summary>
        public Task Run() => Work(false);

        /// <summary>The owner's answer to Choose.</summary>
        public async Task Keep(bool mine)
        {
            if (State != SyncState.Choose || _running) return;
            if (mine) { await Work(true); return; }
            // ask again rather than take the copy that has been on the screen: it may be old by now
            await Work(false, true);
        }

        async Task Work(bool replace, bool take = false)
        {
            if (_running) { _again = true; return; }
            _running = true;
            try
            {
                bool more;
                do
                {
                    _again = false;
                    more = await Once(replace, take);
                    if (!more) await TellMatches();
                } while ((more || _again) && State != SyncState.Choose);
            }
            catch (ServerUnreachable e) { Problem = e.Message; Tell(SyncState.Offline); }
            finally { _running = false; }
        }

        /// <summary>One request and its answer. True when there is more to send.</summary>
        async Task<bool> Once(bool replace, bool take)
        {
            if (State != SyncState.Saved && State != SyncState.Choose) Tell(SyncState.Working);
            string account = await _server.Account();
            var team = _open();
            if (!team.HasTeam) { Tell(SyncState.UpdateGame); return false; }

            var notes = _store.Load();
            bool wasSaved = notes.SavedRevision == team.Revision;
            if (notes.Account != account)
            {
                // somebody else is signed in now: this phone knows nothing about his team yet
                notes = new SyncNotes { Account = account };
                if (wasSaved) take = true;   // what is on the phone is safe with the other account
            }
            else if (wasSaved && !replace) take = true;   // nothing to send; see whether another phone changed it

            bool untouched = team.Setup == SetupStep.Identity && team.Revision == 0;
            var ask = new SyncRequest { Look = take || team.Setup != SetupStep.Done, Replace = replace, BaseRevision = notes.ServerRevision, Unanswered = notes.Unanswered, Team = team.Saved() };
            if (!ask.Look)
            {
                ask.Id = Guid.NewGuid().ToString("N");
                var list = new List<string>(notes.Unanswered) { ask.Id };
                if (list.Count > MostUnanswered) list.RemoveAt(0);
                notes.Unanswered = list.ToArray();
                _store.Save(notes);   // before it goes: the answer may never come
            }
            var reply = await _server.Send(ask);

            team = _open();   // he may have changed something meanwhile
            bool changed = team.Revision != ask.Team.Revision;
            switch (reply.Result)
            {
                case SyncResult.NoTeam:
                    if (team.Setup != SetupStep.Done) { Tell(SyncState.Unknown); return false; }
                    // nothing there although this phone thought so: send it
                    _store.Save(new SyncNotes { Account = account });
                    return true;

                case SyncResult.Found:
                    if (changed) return true;
                    if (reply.Revision == notes.ServerRevision && wasSaved && notes.SavedRevision == team.Revision) { Tell(SyncState.Saved); return false; }
                    if (take || untouched) return Take(account, reply, team);
                    Tell(SyncState.Unknown);   // he is setting a team up here: he is asked once that team is ready
                    return false;

                case SyncResult.Saved:
                    if (changed)
                    {
                        _store.Save(new SyncNotes { Account = account, ServerRevision = reply.Revision });
                        return true;
                    }
                    if (!AccountRules.Same(ask.Team, reply.Team)) return Take(account, reply, team);   // the server's players win
                    _store.Save(new SyncNotes { Account = account, ServerRevision = reply.Revision, SavedRevision = team.Revision });
                    Tell(SyncState.Saved);
                    return false;

                case SyncResult.Changed: return Ask(reply);
                case SyncResult.Refused: Problem = reply.Problem; Tell(SyncState.Refused); return false;
                case SyncResult.UpdateGame: Tell(SyncState.UpdateGame); return false;
                default: throw new ServerUnreachable("the server is older than this game");
            }
        }

        bool Take(string account, SyncReply reply, TeamService team)
        {
            if (team.Check(reply.Team) != null) { Tell(SyncState.UpdateGame); return false; }   // it has something this game doesn't know
            string wrong = team.Take(reply.Team);
            if (wrong != null) { Problem = wrong; Tell(SyncState.Refused); return false; }
            _store.Save(new SyncNotes { Account = account, ServerRevision = reply.Revision, SavedRevision = team.Revision });
            Tell(SyncState.Saved);
            Replaced?.Invoke();
            return false;
        }

        bool Ask(SyncReply reply)
        {
            Theirs = reply.Team; TheirOvr = reply.TeamOvr;
            Tell(SyncState.Choose);
            return false;
        }

        void Tell(SyncState state)
        {
            if (state != SyncState.Choose) Theirs = null;
            State = state;
            Changed?.Invoke();
        }
    }
}
