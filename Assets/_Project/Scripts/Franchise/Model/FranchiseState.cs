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
        /// <summary>Where the team is from. Empty when the whole name is in <see cref="Name"/>.</summary>
        public string City = "";
        public string Name = "Your Team";
        /// <summary>The letter on the badge.</summary>
        public string Mono = "Y";
        /// <summary>The badge's outline, 0 to <see cref="IdentityRules.Badges"/> - 1.</summary>
        public int Badge;
        /// <summary>0xRRGGBB. Signed, because Unity's JSON writer handles int everywhere.</summary>
        public int Primary = 0x12294D, Secondary = 0xFFC93C, Accent = 0xFFFFFF;

        public string FullName => string.IsNullOrEmpty(City) ? Name : City + " " + Name;
        public TeamIdentity Copy() => (TeamIdentity)MemberwiseClone();
    }

    /// <summary>How the offense likes to play. It decides the first players and which plays are suggested, nothing else. New ones go at the end.</summary>
    public enum OffenseStyle { Balanced, PassHeavy, RunHeavy }
    /// <summary>How the defense likes to play (see <see cref="OffenseStyle"/>).</summary>
    public enum DefenseStyle { Balanced, Pressure, Coverage, Physical }

    /// <summary>
    /// How far a new owner is with setting up the team. Closing the game comes back to the same step. A team saved
    /// before there was any setup has no step in its file, which reads as Done.
    /// </summary>
    public enum SetupStep { Done, Identity, Offense, Defense, Roster, Controls, FirstMatch }

    /// <summary>
    /// Everything the owner's team is, as saved. No calculated numbers are kept here (ratings, overalls and Team Power
    /// are worked out from the catalog), so a balance change reaches every team.
    /// </summary>
    [Serializable]
    public sealed class FranchiseState
    {
        public const int CurrentVersion = 2;

        public int Version = CurrentVersion;
        /// <summary>Goes up by one with every accepted change.</summary>
        public int Revision;
        public TeamIdentity Identity = new TeamIdentity();
        public OwnedPlayer[] Players = new OwnedPlayer[0];
        /// <summary>OwnedId in each of the 14 starting spots (<see cref="Lineup"/>). Everybody else is a reserve.</summary>
        public string[] Starters = new string[0];
        public OffenseStyle OffenseStyle;
        public DefenseStyle DefenseStyle;
        public SetupStep Setup;
        public SeasonState Season = new SeasonState();

        public FranchiseState Copy()
        {
            var c = (FranchiseState)MemberwiseClone();
            c.Identity = Identity.Copy();
            c.Players = Array.ConvertAll(Players, p => new OwnedPlayer { OwnedId = p.OwnedId, TemplateId = p.TemplateId, Level = p.Level });
            c.Starters = (string[])Starters.Clone();
            c.Season = Season.Copy();
            return c;
        }
    }
}
