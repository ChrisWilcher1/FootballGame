using System;

namespace FootballGame.Franchise
{
    /// <summary>The owner's team as the server keeps it. Nothing but the server's rules (<see cref="AccountRules"/>) writes one.</summary>
    [Serializable]
    public sealed class AccountRecord
    {
        public const int CurrentFormat = 1;

        public int Format = CurrentFormat;
        /// <summary>Goes up by one with every accepted change, whichever phone it came from.</summary>
        public int Revision;
        /// <summary>The last time the owner's own choices came in: that request, and the revision it made. Earnings and upgrades don't touch these, so they never look like a change made on another phone.</summary>
        public string LastRequest;
        public int Chosen;
        public FranchiseState Team;
        /// <summary>The last upgrades bought (request ids), so that the same request arriving twice counts once.</summary>
        public string[] Bought = new string[0];
        /// <summary>Online matches that started and aren't decided yet (ids), and the last ones that are.</summary>
        public string[] OpenMatches = new string[0];
        public MatchPay[] Decided = new MatchPay[0];
        /// <summary>The day the two limits below count for (days since 1970, UTC).</summary>
        public int Day, PaidWins;
        public Faced[] Today = new Faced[0];

        public AccountRecord Copy()
        {
            var c = (AccountRecord)MemberwiseClone();
            c.Team = Team.Copy();
            c.Bought = (string[])Bought.Clone(); c.OpenMatches = (string[])OpenMatches.Clone(); c.Decided = (MatchPay[])Decided.Clone();
            c.Today = Array.ConvertAll(Today, f => new Faced { Player = f.Player, Times = f.Times });
            return c;
        }
    }

    /// <summary>What a phone sends: the team as it has it, and what it last heard from the server.</summary>
    [Serializable]
    public sealed class SyncRequest
    {
        public int Format = AccountRecord.CurrentFormat;
        /// <summary>The newest team save this game can read.</summary>
        public int SaveVersion = FranchiseState.CurrentVersion;
        public string Id;
        /// <summary>Only asking what is there. <see cref="Team"/> is ignored.</summary>
        public bool Look;
        /// <summary>The owner chose this phone's team over the one on the server.</summary>
        public bool Replace;
        /// <summary>The server's revision this phone's team is based on; 0 when it never had one.</summary>
        public int BaseRevision;
        /// <summary>Requests sent since then whose answers never came. One of them may have been accepted.</summary>
        public string[] Unanswered = new string[0];
        public FranchiseState Team;
        /// <summary>Raise these ratings, all or none. The rest of the request is ignored.</summary>
        public Purchase[] Buy = new Purchase[0];
        /// <summary>Something about new players (<see cref="Franchise.Collect"/>). The rest of the request is ignored.</summary>
        public CollectAsk Collect;
        public bool IsCollect;   // as with IsMatch
        /// <summary>An online match that began or ended. The rest of the request is ignored.</summary>
        public MatchNote Match;
        public bool IsMatch;   // Unity's JSON writer has no null for Match
    }

    public enum SyncResult
    {
        /// <summary>The server has what the phone sent.</summary>
        Saved,
        /// <summary>The answer to a look: this is the team.</summary>
        Found,
        NoTeam,
        /// <summary>The team was changed somewhere else since. Nothing was written; the server's team is in the answer.</summary>
        Changed,
        /// <summary>The team breaks a rule. Nothing was written.</summary>
        Refused,
        /// <summary>This game is too old for the team on the server.</summary>
        UpdateGame,
        /// <summary>This game is newer than the server.</summary>
        ServerBehind,
        /// <summary>The upgrades are paid and done.</summary>
        Bought,
        /// <summary>The answer about a match is in <see cref="SyncReply.Match"/>.</summary>
        Match
    }

    [Serializable]
    public sealed class SyncReply
    {
        public SyncResult Result;
        /// <summary>For Refused: which rule.</summary>
        public string Problem;
        public int Revision;
        /// <summary>The revision of the owner's last own choices (<see cref="AccountRecord.Chosen"/>).</summary>
        public int Chosen;
        public MatchPay Match;
        /// <summary>Who came with a pack or a trade.</summary>
        public Newcomer[] Came = new Newcomer[0];
        /// <summary>The server's team (Saved, Found, Changed, Bought, and a match that is decided).</summary>
        public FranchiseState Team;
        /// <summary>Its Team OVR as the server works it out.</summary>
        public double TeamOvr;
    }
}
