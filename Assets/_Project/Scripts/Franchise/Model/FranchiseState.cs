using System;

namespace FootballGame.Franchise
{
    /// <summary>One rating of a player that has been raised.</summary>
    [Serializable]
    public sealed class RatingUp
    {
        public string Rating;
        /// <summary>Upgrades bought, one Skill Point each, and what they added (the last one before a ceiling can add 1).</summary>
        public int Times, Added;
    }

    /// <summary>This owner's copy of a player. Two owners can develop the same template differently. Upgrades are for good.</summary>
    [Serializable]
    public sealed class OwnedPlayer
    {
        public string OwnedId, TemplateId;
        public int Level = 1;
        /// <summary>Earned since this level began.</summary>
        public int Xp;
        /// <summary>Skill Points given on top of the ones his levels bring.</summary>
        public int Extra;
        /// <summary>Points from doing his job (<see cref="MasteryRules"/>).</summary>
        public int Mastery;
        /// <summary>Skill Points bought with Fragments. They are in <see cref="Extra"/> too.</summary>
        public int Bought;
        public RatingUp[] Ups = new RatingUp[0];

        public OwnedPlayer Copy()
        {
            var c = (OwnedPlayer)MemberwiseClone();
            c.Ups = Array.ConvertAll(Ups, u => new RatingUp { Rating = u.Rating, Times = u.Times, Added = u.Added });
            return c;
        }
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
    /// Everything the owner's team is, as saved. No calculated numbers are kept here (ratings, overalls and Team OVR
    /// are worked out from the catalog), so a balance change reaches every team.
    /// </summary>
    [Serializable]
    public sealed class FranchiseState
    {
        public const int CurrentVersion = 4;   // 3: Coins, XP and upgrades. 4: a tight end

        public int Version = CurrentVersion;
        /// <summary>Goes up by one with every accepted change.</summary>
        public int Revision;
        public TeamIdentity Identity = new TeamIdentity();
        public OwnedPlayer[] Players = new OwnedPlayer[0];
        /// <summary>OwnedId in each of the 15 starting spots (<see cref="Lineup"/>). Everybody else is a reserve.</summary>
        public string[] Starters = new string[0];
        public OffenseStyle OffenseStyle;
        public DefenseStyle DefenseStyle;
        public SetupStep Setup;
        public SeasonState Season = new SeasonState();

        // earned in online matches and kept by the server (Account/AccountRules): the phone only shows its copy
        public int Coins;
        /// <summary>The team's own XP, which makes its Team Level.</summary>
        public int Xp;
        /// <summary>Upgrades that cost nothing: a new owner has one.</summary>
        public int FreeUpgrades;
        /// <summary>Online matches that counted.</summary>
        public int Matches, Wins;
        /// <summary>Milestones he has had (<see cref="Franchise.Milestones"/>).</summary>
        public int Milestones;
        /// <summary>From copies, weekly goals and mastery; they buy players and Skill Points (<see cref="PackRules"/>).</summary>
        public int Fragments;
        public GoalState Goals = new GoalState();
        public CollectionState Collection = new CollectionState();

        /// <summary>What every owner starts with. A team from before there were Coins starts with it too.</summary>
        public void GiveStart() { Coins = UpgradeRules.StartCoins; FreeUpgrades = 1; }

        /// <summary>Brings an older save up to date. What it lacks reads as zero. <see cref="Catalog.BringUpToDate"/> does this and finds the players it lacks.</summary>
        internal void BringUpToDate()
        {
            if (Version < 3) GiveStart();
            if (Goals == null || !Goals.Whole) Goals = new GoalState();   // from before there were goals
            if (Collection == null || !Collection.Whole) Collection = new CollectionState();   // from before there were packs
            if (Players != null) foreach (var p in Players) if (p != null && p.Ups == null) p.Ups = new RatingUp[0];
            Version = CurrentVersion;
        }

        public FranchiseState Copy()
        {
            var c = (FranchiseState)MemberwiseClone();
            c.Identity = Identity.Copy();
            c.Players = Array.ConvertAll(Players, p => p.Copy());
            c.Starters = (string[])Starters.Clone();
            c.Season = Season.Copy();
            c.Goals = Goals.Copy();
            c.Collection = Collection.Copy();
            return c;
        }
    }
}
