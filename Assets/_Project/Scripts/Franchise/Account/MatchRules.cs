using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>How an online match ended, as one phone saw it. New ones go at the end.</summary>
    public enum MatchEnd
    {
        /// <summary>To the final whistle.</summary>
        Played,
        /// <summary>The final whistle came early because one side stopped playing.</summary>
        Forfeit,
        /// <summary>Somebody left: this phone's player when Result is -1, the other when it is 1.</summary>
        Left,
        /// <summary>The line went dead, and this phone can't tell why.</summary>
        LostLine,
        /// <summary>The two phones saw different games.</summary>
        OutOfStep
    }

    /// <summary>What a phone tells the server about one of its online matches: once when it starts, and again when it is over.</summary>
    [Serializable]
    public sealed class MatchNote
    {
        /// <summary>The same on both phones.</summary>
        public string Id;
        /// <summary>The account that played it here, and the one on the other phone.</summary>
        public string Account, Opponent;
        /// <summary>The team this phone was told it is playing (<see cref="AccountRules.RosterCode"/>).</summary>
        public string TheirRoster;
        public bool Over;
        public MatchEnd How;
        /// <summary>1 won, 0 tied, -1 lost.</summary>
        public int Result, Us, Them;
        /// <summary>The fingerprint of the final state, equal on both phones.</summary>
        public string Game;
        /// <summary>What this team and the other one did (<see cref="StatSheet"/>). Empty from a game that doesn't send it.</summary>
        public string Sheet = "", TheirSheet = "";
    }

    /// <summary>Something reached in a match and what it brought, in words for the screen.</summary>
    [Serializable]
    public sealed class Extra { public string What, Brings; }

    /// <summary>One side of a match as the server keeps it. Each player's own calls write only his own side.</summary>
    [Serializable]
    public sealed class MatchSide
    {
        public string Player, Opponent;
        /// <summary>The team he really has, worked out by the server when the match began, and the one he was told he is playing.</summary>
        public string Roster, TheirRoster;
        public string[] Starters = new string[0];
        /// <summary>Seconds since 1970 by the server's clock.</summary>
        public long Began, Ended;
        public bool Over;
        public MatchEnd How;
        public int Result, Us, Them;
        public string Game;
        public string Sheet = "", TheirSheet = "";

        public MatchSide Copy() => (MatchSide)MemberwiseClone();
    }

    public enum MatchState { Waiting, Counted, NoGame }

    /// <summary>What a match brought.</summary>
    [Serializable]
    public sealed class MatchPay
    {
        public string Id;
        public MatchState State;
        public int Result, Us, Them, Coins, Xp;
        /// <summary>One sentence for the screen when it paid less than usual, or nothing.</summary>
        public string Why = "";
        /// <summary>The players who reached a new level.</summary>
        public string[] LevelUps = new string[0];
        public int TeamLevelBefore, TeamLevel;
        /// <summary>From goals, milestones and mastery, on top of <see cref="Coins"/> and <see cref="Xp"/>.</summary>
        public int ExtraCoins, Fragments, ExtraXp;
        /// <summary>Goals, milestones and mastery tiers reached, a line each for the screen.</summary>
        public Extra[] Extras = new Extra[0];
        /// <summary>Mastery points by starting spot; empty when it didn't count for mastery.</summary>
        public int[] Mastery = new int[0];
    }

    /// <summary>How often this opponent was met today.</summary>
    [Serializable]
    public sealed class Faced { public string Player; public int Times; }

    /// <summary>
    /// Online matches, on the server. Coins and XP come only from here. Both phones report a match, and it counts when
    /// the two reports agree and each side really had the team it showed. Somebody who leaves loses and earns nothing;
    /// the one who stayed is paid even if the other phone is never heard from again.
    /// </summary>
    public sealed partial class AccountRules
    {
        public const int WinCoins = 100, PaidWinsADay = 10, GamesAgainstOneADay = 3, WinXp = 100, LossXp = 60;
        /// <summary>How long the other phone has to report before the one that stayed is believed, and before a match is given up.</summary>
        public const int WaitForThem = 10 * 60, GiveUp = 2 * 24 * 3600;

        /// <summary>A short code for the players, ratings and styles of a team at kickoff: equal codes, equal teams.</summary>
        public static string RosterCode(RosterSnapshot s)
        {
            ulong h = 14695981039346656037UL;
            void Put(string t) { foreach (char c in t ?? "") h = (h ^ c) * 1099511628211UL; h = (h ^ '|') * 1099511628211UL; }
            Put(((int)s.OffenseStyle).ToString()); Put(((int)s.DefenseStyle).ToString());
            foreach (var p in s.Starters) { Put(p.OwnedId); Put(p.Name); Put(p.Ratings); }
            return h.ToString("x16");
        }

        /// <param name="me">Who is calling, as the server knows him.</param>
        /// <param name="mine">His side of this match as it is kept, or null; <paramref name="theirs"/> the other player's.</param>
        /// <param name="store">The account to keep, or null. It is written before <paramref name="side"/>.</param>
        /// <param name="side">His side to keep, or null.</param>
        public SyncReply HandleMatch(AccountRecord now, SyncRequest ask, string me, MatchSide mine, MatchSide theirs, long utc, out AccountRecord store, out MatchSide side)
        {
            store = null; side = null;
            if (now != null) _catalog.BringUpToDate(now.Team);
            if (now != null && now.Chosen == 0) now.Chosen = now.Revision;
            var n = ask.Match;
            if (now == null) return new SyncReply { Result = SyncResult.NoTeam };
            if (ask.SaveVersion > FranchiseState.CurrentVersion) return new SyncReply { Result = SyncResult.ServerBehind };
            if (ask.SaveVersion < now.Team.Version) return new SyncReply { Result = SyncResult.UpdateGame };
            if (!GoodId(n?.Id) || !GoodId(n.Opponent) || n.Opponent == me || n.TheirRoster == null || n.TheirRoster.Length > 32 || n.Game?.Length > 32 || n.Sheet?.Length > StatSheet.Longest || n.TheirSheet?.Length > StatSheet.Longest)
                return new SyncReply { Result = SyncResult.Refused, Problem = "a match that can't be" };
            var done = Array.Find(now.Decided, d => d.Id == n.Id);
            if (done != null) return Reply(now, done);   // it came twice

            bool open = Array.IndexOf(now.OpenMatches, n.Id) >= 0;
            if (mine == null)
            {
                if (!open) { store = now.Copy(); store.OpenMatches = Add(store.OpenMatches, n.Id, Remembered); }
                var team = _rules.SnapshotOf(now.Team);
                mine = side = new MatchSide
                {
                    Player = me, Opponent = n.Opponent, Roster = RosterCode(team), TheirRoster = n.TheirRoster, Began = utc,
                    Starters = Array.ConvertAll(team.Starters, p => p.OwnedId)
                };
            }
            else if (!open) return Reply(now, new MatchPay { Id = n.Id, State = MatchState.NoGame, Why = "That match was counted before." });

            if (n.Over && !mine.Over)
            {
                mine = side = mine.Copy();
                mine.Over = true; mine.Ended = utc; mine.How = n.How; mine.Result = Math.Sign(n.Result); mine.Us = n.Us; mine.Them = n.Them; mine.Game = n.Game; mine.Sheet = n.Sheet; mine.TheirSheet = n.TheirSheet;
            }

            var verdict = Judge(mine, theirs, utc, out int result, out bool quit, out string why);
            var pay = new MatchPay { Id = n.Id, State = verdict, Result = result, Us = mine.Us, Them = mine.Them, Why = why };
            if (verdict == MatchState.Waiting) return Reply(store ?? now, pay);

            store = store ?? now.Copy();
            store.OpenMatches = Array.FindAll(store.OpenMatches, id => id != n.Id);
            if (verdict == MatchState.Counted) { Pay(store, mine, AgreedSheet(mine, theirs), pay, quit, utc); Up(store); }
            store.Decided = Add(store.Decided, pay, Remembered);
            return Reply(store, pay);
        }

        SyncReply Reply(AccountRecord r, MatchPay pay) { var a = Answer(SyncResult.Match, r); a.Match = pay; return a; }

        /// <summary>Letters, digits, - and _ only: it becomes part of where the match is kept.</summary>
        public static bool GoodId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 48) return false;
            foreach (char c in id) if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_')) return false;
            return true;
        }

        /// <summary>Did it count, and who won? <paramref name="quit"/>: this player gave it up.</summary>
        public static MatchState Judge(MatchSide me, MatchSide them, long utc, out int result, out bool quit, out string why)
        {
            result = 0; quit = false; why = "";
            if (!me.Over) return MatchState.Waiting;
            if (me.How == MatchEnd.Left && me.Result < 0) { result = -1; quit = true; why = "You left the match."; return MatchState.Counted; }
            if (me.How == MatchEnd.OutOfStep) { why = "The two phones fell out of step, so it doesn't count."; return MatchState.NoGame; }
            if (them == null)
            {
                if (utc - me.Began < GiveUp) return MatchState.Waiting;
                why = "The other phone never reported the match."; return MatchState.NoGame;
            }
            if (them.Player != me.Opponent || them.Opponent != me.Player || me.TheirRoster != them.Roster || them.TheirRoster != me.Roster)
            { why = "The teams didn't match what the server has."; return MatchState.NoGame; }

            bool whole = me.How == MatchEnd.Played || me.How == MatchEnd.Forfeit;
            if (!them.Over)
            {
                if (!(whole && me.Result < 0) && utc - me.Ended < WaitForThem) return MatchState.Waiting;   // nobody claims a loss he didn't have
                result = whole ? me.Result : 1;
                quit = me.How == MatchEnd.Forfeit && result < 0;
                return MatchState.Counted;
            }
            if (them.How == MatchEnd.Left && them.Result < 0) { result = 1; return MatchState.Counted; }
            if (whole && them.How == me.How && them.Result == -me.Result && them.Us == me.Them && them.Them == me.Us && them.Game == me.Game)
            {
                result = me.Result; quit = me.How == MatchEnd.Forfeit && result < 0;
                return MatchState.Counted;
            }
            why = me.How == MatchEnd.LostLine || them.How == MatchEnd.LostLine ? "The connection was lost, so it doesn't count." : "The two phones reported different results.";
            return MatchState.NoGame;
        }

        void Pay(AccountRecord r, MatchSide mine, int[][] sheet, MatchPay pay, bool quit, long utc)
        {
            int day = (int)(utc / 86400);
            if (r.Day != day) { r.Day = day; r.PaidWins = 0; r.Today = new Faced[0]; }
            var met = Array.Find(r.Today, f => f.Player == mine.Opponent);
            if (met == null) r.Today = Add(r.Today, met = new Faced { Player = mine.Opponent }, 200);
            met.Times++;

            var t = r.Team;
            t.Matches++; if (pay.Result > 0) t.Wins++;
            pay.TeamLevelBefore = pay.TeamLevel = UpgradeRules.TeamLevel(t);
            if (quit) return;
            if (met.Times > GamesAgainstOneADay) { pay.Why = $"Only the first {GamesAgainstOneADay} matches a day against the same opponent pay."; return; }
            pay.Xp = pay.Result > 0 ? WinXp : LossXp;
            if (pay.Result > 0)
            {
                if (r.PaidWins < PaidWinsADay) { r.PaidWins++; pay.Coins = WinCoins; }
                else pay.Why = $"{PaidWinsADay} wins a day pay Coins. Tomorrow they pay again.";
            }
            t.Coins += pay.Coins; t.Xp += pay.Xp;
            pay.TeamLevel = UpgradeRules.TeamLevel(t);
            int more = PayExtras(t, mine, sheet, pay, utc);
            var up = new List<string>();
            foreach (var p in t.Players) if (Array.IndexOf(mine.Starters, p.OwnedId) >= 0 && UpgradeRules.AddXp(p, pay.Xp + more) > 0) up.Add(p.OwnedId);
            pay.LevelUps = up.ToArray();
        }
    }
}
