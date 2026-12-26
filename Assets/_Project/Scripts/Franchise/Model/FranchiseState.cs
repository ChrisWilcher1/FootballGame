using System;

namespace FootballGame.Franchise
{
    /// <summary>This owner's copy of a player. Two owners can develop the same template differently.</summary>
    [Serializable]
    public sealed class OwnedPlayer
    {
        public string OwnedId, TemplateId;
        public int Level = 1;
    }

    [Serializable]
    public sealed class TeamIdentity
    {
        public string Name = "Your Team";
        public string Mono = "Y";
        /// <summary>0xRRGGBB. Signed, because Unity's JSON writer handles int everywhere.</summary>
        public int Primary = 0x12294D, Secondary = 0xFFC93C, Accent = 0xFFFFFF;
    }

    /// <summary>
    /// Everything the owner's team is, as saved. No calculated numbers are kept here (ratings, overalls and Team Power
    /// are worked out from the catalog), so a balance change reaches every team.
    /// </summary>
    [Serializable]
    public sealed class FranchiseState
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        /// <summary>Goes up by one with every accepted change.</summary>
        public int Revision;
        public TeamIdentity Identity = new TeamIdentity();
        public OwnedPlayer[] Players = new OwnedPlayer[0];
        /// <summary>OwnedId in each of the 14 starting spots (<see cref="Lineup"/>). Everybody else is a reserve.</summary>
        public string[] Starters = new string[0];

        public FranchiseState Copy()
        {
            var c = (FranchiseState)MemberwiseClone();
            c.Identity = new TeamIdentity { Name = Identity.Name, Mono = Identity.Mono, Primary = Identity.Primary, Secondary = Identity.Secondary, Accent = Identity.Accent };
            c.Players = Array.ConvertAll(Players, p => new OwnedPlayer { OwnedId = p.OwnedId, TemplateId = p.TemplateId, Level = p.Level });
            c.Starters = (string[])Starters.Clone();
            return c;
        }
    }
}
