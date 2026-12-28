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
        /// <summary>The last accepted request, so that the same one arriving twice counts once.</summary>
        public string LastRequest;
        public FranchiseState Team;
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
        ServerBehind
    }

    [Serializable]
    public sealed class SyncReply
    {
        public SyncResult Result;
        /// <summary>For Refused: which rule.</summary>
        public string Problem;
        public int Revision;
        /// <summary>The server's team (Saved, Found, Changed).</summary>
        public FranchiseState Team;
        /// <summary>Its Team OVR as the server works it out.</summary>
        public double TeamOvr;
    }
}
