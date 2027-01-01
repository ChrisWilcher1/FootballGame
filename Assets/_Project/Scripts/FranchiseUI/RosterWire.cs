using System;
using System.Text;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>An owner's team on its way to the other phone, and back into a team the match can play.</summary>
    public static class RosterWire
    {
        public static byte[] Write(RosterSnapshot s) => Encoding.UTF8.GetBytes(JsonUtility.ToJson(s));

        static RosterSnapshot Roster(byte[] data)
        {
            RosterSnapshot s;
            try { s = JsonUtility.FromJson<RosterSnapshot>(Encoding.UTF8.GetString(data)); }
            catch (ArgumentException) { throw new FormatException("a roster that can't be read"); }
            if (s?.Identity == null || IdentityRules.Check(s.Identity) != null) throw new FormatException("a team name that isn't allowed");
            if (s.Starters == null || Array.Exists(s.Starters, p => p == null || string.IsNullOrEmpty(p.Name) || p.Name.Length > 40 || p.Skin < 0 || p.Skin > 6 || p.Number < 0 || p.Number > 99)) throw new FormatException("a player that can't be");
            return s;
        }

        /// <summary>A playable team from the bytes the other phone sent. Throws FormatException when anything about it is wrong.</summary>
        public static TeamInfo Read(byte[] data)
        {
            var t = SnapshotToTeam.Build(Roster(data));
            foreach (var unit in new[] { t.Offense, t.Defense })
                foreach (var spot in unit)
                    foreach (Rating r in Enum.GetValues(typeof(Rating)))
                        if (spot.Athlete.Ratings.Get(r) is double v && (v < 20 || v > 99)) throw new FormatException("a rating that can't be");
            return t;
        }

        public static RosterSnapshot HomeOf(MatchSetup s) => Roster(s.HomeTeam);
        public static RosterSnapshot AwayOf(MatchSetup s) => Roster(s.AwayTeam);

        /// <summary>The same on both phones and never used before: both seeds and both players go into it. A rematch has new seeds.</summary>
        public static string MatchId(MatchSetup s, string home, string away)
        {
            ulong a = 14695981039346656037UL, b = 1099511628211UL * 31;
            foreach (char c in $"{s.Seed}.{s.HomeSeed}.{s.AwaySeed}.{home}.{away}") { a = (a ^ c) * 1099511628211UL; b = (b + c) * 6364136223846793005UL + 1442695040888963407UL; }
            return a.ToString("x16") + b.ToString("x16");
        }
    }
}
