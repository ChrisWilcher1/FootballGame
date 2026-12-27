using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>The clubs a season is played against (FranchiseMatch has them; these rules never see the engine).</summary>
    public interface IClubBook
    {
        /// <summary>Seven clubs, in the order the owner's team meets them.</summary>
        string[] FirstSeason { get; }
        /// <summary>The club's Team Power, or null for a club this version doesn't have.</summary>
        double? Power(string club);
    }

    /// <summary>One team's line in the table.</summary>
    public sealed class Standing
    {
        public int Team, Won, Lost, Tied, For, Against;
        public int Played => Won + Lost + Tied;
        /// <summary>Two for a win and one for a tie, which orders teams the way a winning percentage does.</summary>
        public int Points => 2 * Won + Tied;
        public int Difference => For - Against;
    }

    /// <summary>
    /// A season: eight teams meet once each, the best four go on to two semifinals and a final. In a playoff game that
    /// ends in a tie the home side goes on, which is the one that finished higher.
    /// </summary>
    public static class SeasonRules
    {
        public const int Teams = 8, Rounds = Teams - 1, Semifinals = Rounds + 1, Final = Rounds + 2, PlayoffTeams = 4;

        public static SeasonState Start(int number, int seed, string[] clubs)
        {
            if (clubs.Length != Teams - 1) throw new ArgumentException($"{clubs.Length} clubs");
            var games = new List<SeasonGame>();
            for (int round = 1; round <= Rounds; round++)
            {
                // the owner stays put and the clubs move round one place each week, so everybody meets once and the owner
                // meets them in the order they are listed
                int At(int place) => 1 + (place + round - 1) % Rounds;
                bool home = round % 2 == 1;
                games.Add(new SeasonGame { Round = round, Home = home ? 0 : At(0), Away = home ? At(0) : 0 });
                for (int i = 1; i < Teams / 2; i++)
                {
                    int a = At(i), b = At(Rounds - i);
                    games.Add(i % 2 == 1 ? new SeasonGame { Round = round, Home = a, Away = b } : new SeasonGame { Round = round, Home = b, Away = a });
                }
            }
            return new SeasonState { Number = number, Seed = seed, Clubs = (string[])clubs.Clone(), Games = games.ToArray() };
        }

        // ------------------------------------------------------------------ reading

        /// <summary>The regular season's table, best team first.</summary>
        public static List<Standing> Table(SeasonState s)
        {
            var t = new Standing[Teams];
            for (int i = 0; i < Teams; i++) t[i] = new Standing { Team = i };
            foreach (var g in s.Games)
            {
                if (!g.Played || g.Round > Rounds) continue;
                Add(t[g.Home], g.HomeScore, g.AwayScore); Add(t[g.Away], g.AwayScore, g.HomeScore);
            }
            var list = new List<Standing>(t);
            // everybody has played the same number of games; equal records go by points scored less points allowed, then
            // points scored, then the order they are listed in
            list.Sort((a, b) => a.Points != b.Points ? b.Points.CompareTo(a.Points)
                : a.Difference != b.Difference ? b.Difference.CompareTo(a.Difference) : a.For != b.For ? b.For.CompareTo(a.For) : a.Team.CompareTo(b.Team));
            return list;
        }

        static void Add(Standing t, int us, int them)
        {
            t.For += us; t.Against += them;
            if (us > them) t.Won++; else if (us < them) t.Lost++; else t.Tied++;
        }

        /// <summary>A team's next game that hasn't been played, or null.</summary>
        public static SeasonGame Next(SeasonState s, int team = 0) => Array.Find(s.Games, g => !g.Played && g.Has(team));

        /// <summary>Who goes on from a playoff game.</summary>
        public static int Through(SeasonGame g) => g.AwayScore > g.HomeScore ? g.Away : g.Home;

        /// <summary>The champion, or -1 while the season is on.</summary>
        public static int Champion(SeasonState s)
        {
            var f = Array.Find(s.Games, g => g.Round == Final && g.Played);
            return f == null ? -1 : Through(f);
        }

        public static string RoundName(int round) => round == Final ? "Final" : round == Semifinals ? "Semifinal" : "Week " + round;

        /// <summary>Null when a saved season is whole; otherwise the first thing wrong with it.</summary>
        public static string Check(SeasonState s, IClubBook book)
        {
            if (s?.Clubs == null || s.Games == null) return "the season is missing";
            if (s.Number == 0) return s.Games.Length == 0 && s.Clubs.Length == 0 ? null : "a season without a number";
            if (s.Clubs.Length != Teams - 1 || new HashSet<string>(s.Clubs).Count != s.Clubs.Length) return "the season's clubs";
            foreach (var c in s.Clubs) if (book.Power(c) == null) return $"unknown club '{c}'";
            var count = new int[Final + 1];
            foreach (var g in s.Games)
            {
                if (g == null || g.Round < 1 || g.Round > Final || g.Home == g.Away || g.Home < 0 || g.Away < 0 || g.Home >= Teams || g.Away >= Teams || g.HomeScore < 0 || g.AwayScore < 0) return "a game on the schedule";
                count[g.Round]++;
            }
            for (int r = 1; r <= Rounds; r++) if (count[r] != Teams / 2) return $"week {r} has {count[r]} games";
            if (count[Semifinals] != 0 && count[Semifinals] != 2 || count[Final] > 1 || count[Final] == 1 && count[Semifinals] == 0) return "the playoffs";
            return null;
        }

        // ------------------------------------------------------------------ playing

        /// <summary>
        /// Puts in the owner's score, then plays everything that doesn't wait for the owner: the rest of the week, and
        /// the playoffs they didn't reach. <paramref name="power"/> has a Team Power for every team.
        /// </summary>
        public static void Record(SeasonState s, SeasonGame game, int us, int them, double[] power)
        {
            bool home = game.Home == 0;
            game.HomeScore = home ? us : them; game.AwayScore = home ? them : us; game.Played = true;
            for (int round = game.Round; round <= Final; round++)
            {
                if (round == Semifinals && !Exists(s, round)) DrawSemifinals(s);
                if (round == Final && !Exists(s, round)) DrawFinal(s);
                foreach (var g in s.Games) if (g.Round == round && !g.Played && !g.Has(0)) Play(s, g, power);
                if (Array.Exists(s.Games, g => g.Round == round && !g.Played)) return;   // the owner's own game is next
                if (round < Rounds) return;   // each week waits for the owner's game
            }
        }

        static bool Exists(SeasonState s, int round) => Array.Exists(s.Games, g => g.Round == round);
        static void Add(SeasonState s, params SeasonGame[] games) { var l = new List<SeasonGame>(s.Games); l.AddRange(games); s.Games = l.ToArray(); }

        static void DrawSemifinals(SeasonState s)
        {
            var t = Table(s);
            Add(s, new SeasonGame { Round = Semifinals, Home = t[0].Team, Away = t[3].Team }, new SeasonGame { Round = Semifinals, Home = t[1].Team, Away = t[2].Team });
        }

        static void DrawFinal(SeasonState s)
        {
            var semis = Array.FindAll(s.Games, g => g.Round == Semifinals);
            int a = Through(semis[0]), b = Through(semis[1]);
            var t = Table(s);
            bool first = t.FindIndex(x => x.Team == a) < t.FindIndex(x => x.Team == b);
            Add(s, new SeasonGame { Round = Final, Home = first ? a : b, Away = first ? b : a });
        }

        /// <summary>
        /// A likely score for a game nobody plays: about 15 points between them, as in the engine's own games. The stronger
        /// side wins about 58% of the time when its Team Power is 2 above, 65% at 4 and 73% at 6 (a tie counts half).
        /// </summary>
        static void Play(SeasonState s, SeasonGame g, double[] power)
        {
            var dice = new Dice((uint)s.Seed * 2654435761u ^ (uint)(s.Number * 7919 + g.Round * 131 + g.Home * 17 + g.Away));
            double edge = 0.5 * (power[g.Home] - power[g.Away]);
            do { g.HomeScore = Score(dice, 7.3 + edge); g.AwayScore = Score(dice, 7.3 - edge); }
            while (g.Round > Rounds && g.HomeScore == g.AwayScore);
            g.Played = true;
        }

        static int Score(Dice dice, double points) => 7 * dice.Count(Math.Max(0.15, (points - 1.2) / 7)) + 3 * dice.Count(0.4);

        sealed class Dice
        {
            uint _x;
            public Dice(uint seed) { _x = seed == 0 ? 1u : seed; for (int i = 0; i < 8; i++) Next(); }
            double Next() { _x ^= _x << 13; _x ^= _x >> 17; _x ^= _x << 5; return _x / 4294967296.0; }
            /// <summary>How many times something happens that happens <paramref name="mean"/> times on average (Poisson).</summary>
            public int Count(double mean)
            {
                double floor = Math.Exp(-mean), p = Next(); int n = 0;
                while (p > floor && n < 9) { p *= Next(); n++; }
                return n;
            }
        }
    }
}
