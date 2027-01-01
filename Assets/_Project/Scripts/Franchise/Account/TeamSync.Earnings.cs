using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FootballGame.Franchise
{
    /// <summary>
    /// The part of the team that only the server can change: upgrades are asked for here, and online matches are reported
    /// until the server has decided them.
    /// </summary>
    public sealed partial class TeamSync
    {
        /// <summary>A match was decided, and what it brought is in the team now.</summary>
        public event Action<MatchPay> Decided;
        /// <summary>Coins, XP or upgrades arrived from the server: whoever holds the team opens it again before changing it.</summary>
        public event Action Brought;

        /// <summary>Waits for a turn: one conversation with the server at a time.</summary>
        async Task Turn(Func<Task> work)
        {
            while (_running) await Task.Yield();
            _running = true;
            try { await work(); }
            finally { _running = false; }
            if (_again) await Run();
        }

        /// <summary>
        /// Buys upgrades: all of them or none. Null when the server has done it and the team here shows it; otherwise why
        /// not, in words for the screen. Nothing is sent twice by itself: when the answer gets lost, the next
        /// <see cref="Run"/> brings whatever the server did.
        /// </summary>
        public Task<string> Buy(Purchase[] list) => Order(new SyncRequest { Buy = list }, "upgrade players", "Upgrades need", null);

        /// <summary>Opens a pack, trades or lets somebody go, in the same way. <paramref name="came"/> gets the new players.</summary>
        public Task<string> Collect(CollectAsk ask, Action<Newcomer[]> came) => Order(new SyncRequest { IsCollect = true, Collect = ask }, "get new players", "New players need", came);

        async Task<string> Order(SyncRequest order, string toDo, string needs, Action<Newcomer[]> came)
        {
            string problem = null;
            await Turn(async () =>
            {
                try
                {
                    string account = await _server.Account();
                    var notes = _store.Load();
                    if (notes.Account != account || notes.ServerRevision == 0) { problem = "Your team isn't saved online yet. Try again in a moment."; _again = true; return; }
                    var reply = await _server.Send(Numbered(order));
                    switch (reply.Result)
                    {
                        case SyncResult.Bought: problem = Bring(reply); if (problem == null) came?.Invoke(reply.Came ?? new Newcomer[0]); break;
                        case SyncResult.Refused: problem = reply.Problem; if (reply.Team != null && reply.Team.Players.Length > 0) Bring(reply); break;
                        case SyncResult.UpdateGame: problem = $"Update the game to {toDo}."; break;
                        case SyncResult.NoTeam: problem = "Your team isn't saved online yet. Try again in a moment."; _again = true; break;
                        default: problem = "That isn't open yet. Try again later."; break;
                    }
                }
                catch (ServerUnreachable e)
                {
                    Problem = e.Message; Tell(SyncState.Offline);
                    problem = $"No connection. {needs} the internet, so please try again when you're online." + (order.IsCollect ? " If it went through, you'll see it then." : "");
                }
            });
            return problem;
        }

        static SyncRequest Numbered(SyncRequest r) { r.Id = Guid.NewGuid().ToString("N"); return r; }

        /// <summary>Puts the server's Coins, XP, levels and upgrades into the team here. Null when that worked.</summary>
        string Bring(SyncReply reply)
        {
            var team = _open();
            var notes = _store.Load();
            bool wasSaved = notes.SavedRevision == team.Revision;
            string wrong = team.TakeEarnings(reply.Team);
            if (wrong != null) return wrong;
            // the owner's own choices may have changed on another phone: then the next Run brings or asks about them
            if (reply.Chosen <= notes.ServerRevision) notes.ServerRevision = Math.Max(notes.ServerRevision, reply.Revision);
            if (wasSaved) notes.SavedRevision = team.Revision;
            _store.Save(notes);
            Brought?.Invoke();
            return null;
        }

        // ------------------------------------------------------------------ online matches

        /// <summary>Writes a match down, at its start and again at its end, and tells the server as soon as it can.</summary>
        public Task Report(MatchNote note)
        {
            WriteDown(note);
            return Run();
        }

        /// <summary>The same without the server: what a phone does when it is being closed.</summary>
        public void WriteDown(MatchNote note)
        {
            var all = new List<MatchNote>(_matches.Load().Matches);
            int at = all.FindIndex(m => m.Id == note.Id);
            if (at >= 0) { if (all[at].Over) return; all[at] = note; } else all.Add(note);
            _matches.Save(new MatchList { Matches = all.ToArray() });
        }

        /// <summary>Matches the server hasn't decided.</summary>
        public MatchNote[] Undecided => _matches == null ? new MatchNote[0] : _matches.Load().Matches;

        /// <summary>A match that never ended here (the game was closed in the middle) was left by this player.</summary>
        public void CloseLeftMatches(string playing = null)
        {
            foreach (var m in Undecided)
                if (!m.Over && m.Id != playing) { m.Over = true; m.How = MatchEnd.Left; m.Result = -1; Replace(m); }
        }

        void Replace(MatchNote note)
        {
            var all = _matches.Load().Matches;
            _matches.Save(new MatchList { Matches = Array.ConvertAll(all, m => m.Id == note.Id ? note : m) });
        }

        /// <summary>Tells the server about every match it hasn't decided. One that waits for the other phone stays on the list.</summary>
        async Task TellMatches()
        {
            if (Undecided.Length == 0) return;
            string account = await _server.Account();
            foreach (var m in Undecided)
            {
                if (m.Account != account) continue;
                var reply = await _server.Send(new SyncRequest { Id = m.Id, IsMatch = true, Match = m });
                if (reply.Result == SyncResult.Match && reply.Match.State == MatchState.Waiting) continue;
                if (reply.Result != SyncResult.Match && reply.Result != SyncResult.Refused) return;   // no team there yet, or one of the two needs an update: later
                // the note may have gained its ending while this was under way; then it is told again
                var now = Array.Find(_matches.Load().Matches, x => x.Id == m.Id);
                if (now != null && now.Over && !m.Over) { _again = true; continue; }
                _matches.Save(new MatchList { Matches = Array.FindAll(_matches.Load().Matches, x => x.Id != m.Id) });
                if (reply.Result == SyncResult.Refused) continue;
                if (Bring(reply) == null) Decided?.Invoke(reply.Match);
            }
        }
    }
}
