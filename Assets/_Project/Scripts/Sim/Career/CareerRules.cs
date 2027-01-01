using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Career
{
    // =====================================================================================================
    // Offline career, ported from the JS game's career rules (career.js) and adapted to this league:
    // one created player climbs four tiers of 7-on-7 football. Each season is an eight-team league
    // (a seven-week round robin, then the top four play a semifinal and a final). Game grades,
    // a challenge per game and a weekly drill earn development points; points raise ratings up to the
    // tier's cap. A good season (playoffs + the tier's season grade) moves you up. The top tier is the
    // pro league: the eight League teams, in their own stadiums.
    // Pure C#: no Unity types, deterministic from the save's seed. The save is plain [Serializable]
    // classes with public fields and lists, so Unity's JsonUtility can write and read it as is.
    // =====================================================================================================

    public enum CareerPos { QB, RB, WR, TE, LB, CB, S, DL }

    public sealed class Tier
    {
        public string Id, Name;
        public int Cap;        // the highest any rating can be raised to in this tier
        public int Str;        // the league's average team strength (ratings scale)
        public int MinGrade;   // season grade needed to move up; -1 at the top
        public string[] Clubs; // eight club names (slot 0 is the one you join); null = the League teams
    }

    [Serializable]
    public sealed class CreatedPlayer
    {
        public string First = "Player", Last = ""; public int Number = 12; public CareerPos Pos; public int Skin = 1;
        public string Build = "STD";                  // body type id (CareerBody); "STD" in saves from before body types
        public int Height, Weight;                    // inches, pounds (0 in older saves: the position's usual build)
        public string Hometown = "";
    }
    [Serializable] public sealed class RatingPoints { public Rating Rating; public int Pts; }
    [Serializable] public sealed class Club { public int Id; public string Name, Abbr; public int Str; public bool Me; public int LeagueTeam = -1; }
    [Serializable] public sealed class Pairing { public int A, B; }
    [Serializable] public sealed class Week { public List<Pairing> Games = new List<Pairing>(); }
    [Serializable] public sealed class Result { public string Kind; public int A, B, Sa, Sb; }
    [Serializable] public sealed class PlayoffGame { public int Round, A, B, Sa, Sb; public bool Played; }
    [Serializable] public sealed class Playoff { public List<int> Seeds = new List<int>(); public int Round; public List<PlayoffGame> Games = new List<PlayoffGame>(); public int Champion = -1; }
    [Serializable] public sealed class Standing { public int Id, W, L, Pf, Pa; }
    [Serializable] public sealed class Achievement { public string Id, Text, Tier; public int Season; }
    [Serializable] public sealed class StatRecord { public string Key, Tier; public int Value, Season; }
    [Serializable] public sealed class SeasonSummary { public int Season, W, L, Grade; public string Tier; public bool Playoffs, Champion, Promoted; }
    [Serializable] public sealed class Dev { public int Bank, Earned, Spent; }

    /// <summary>Dec 17: one team's side of a box score (team totals and its leaders, as short lines).</summary>
    [Serializable]
    public sealed class TeamBox
    {
        public string Name, Abbr;
        public int Comp, Att, PassYd, PassTd, Car, RushYd, RushTd, Turnovers, Sacks, Tkl;
        public List<string> Leaders = new List<string>();
    }

    /// <summary>Dec 17: a game you played, for the schedule (tap a result for its box score) and the game log.</summary>
    [Serializable]
    public sealed class GameLog
    {
        public int Season, Week; public string Tier, Kind;
        public int Opp; public string OppName; public bool Home;
        public int Us, Them, Grade;
        public StatLine Mine = new StatLine();
        public TeamBox UsBox, ThemBox;   // null when the game was recorded without one
    }

    /// <summary>A short post-game story moment: one line, two choices, each with a visible effect.</summary>
    [Serializable]
    public sealed class StoryBeat
    {
        public string Id, Text;
        public string ALabel, AEffect, BLabel, BEffect;
        public int ATrust, AFans, ADev, BTrust, BFans, BDev;
        public string Who;          // the cast member speaking (C1): "coach", "poscoach", "rival", "reporter", "agent"
        public int AMood, BMood;    // how each choice moves their mood
    }

    [Serializable]
    public sealed class LeagueSeason
    {
        public int Tier, Season;
        public uint Seed;
        public List<Club> Teams = new List<Club>();
        public List<Week> Weeks = new List<Week>();
        public int WeekNo;
        public List<Result> Results = new List<Result>();
        public bool HasPlayoff;
        public Playoff Playoff = new Playoff();
        public bool Over;
        public int Trained = -1;   // the week (and playoff round) whose drill was done
    }

    [Serializable]
    public sealed class CareerSave
    {
        public int V = CareerRules.Version;
        public uint Seed;
        public CreatedPlayer Player = new CreatedPlayer();
        public List<RatingPoints> Pts = new List<RatingPoints>();
        public int ProTeam;                   // the League team you join when you reach the pro tier
        public int TierNo, Season = 1;
        public Dev Dev = new Dev();
        public LeagueSeason League = new LeagueSeason();
        public int Games;
        public StatLine SeasonStats = new StatLine(), CareerStats = new StatLine();
        public List<int> Grades = new List<int>();
        public List<StatRecord> Records = new List<StatRecord>();
        public List<Achievement> Achievements = new List<Achievement>();
        public List<SeasonSummary> History = new List<SeasonSummary>();
        // v2, "Rise": none of this resets between seasons
        public int Trust = 40;                // coach trust 0-100: your role on the depth chart comes from it
        public int Fans;                      // your following 0-100: story choices and big plays move it
        public int Club;                      // your club in the current tier (index into the tier's club list)
        public bool HasStory;                 // a post-game story moment is waiting
        public StoryBeat Story = new StoryBeat();
        public List<int> Offers = new List<int>();   // after a promotion: clubs a tier up that want you (pro tier: League teams)
        public int DailyDone;                 // the last day (yyyymmdd) whose daily challenge was met
        public int Dailies;
        // v3 (Dec 15 final touches): the story layer, see CareerStory
        public List<CastMember> Cast = new List<CastMember>();
        public List<string> Memory = new List<string>();
        public string ArcKey = ""; public int ArcStage; public bool RivalryPlayed;
        public List<Award> Awards = new List<Award>();
        public bool CombineDue;
        public CombineResult Combine = new CombineResult();
        public DraftResult Draft = new DraftResult();
        public string Ability = "";
        public List<string> Unlocked = new List<string>();
        public List<GameLog> Log = new List<GameLog>();   // Dec 17: every game you played, newest last
    }

    /// <summary>Your next game.</summary>
    public sealed class NextGame { public string Kind; public int Week, Opp; public bool Home; }

    /// <summary>What one of your games did to the career.</summary>
    public sealed class GameOutcome
    {
        public bool Win;
        public int Grade; public string Letter;
        public Challenge Challenge; public bool Met;
        public int DevPoints;
        public int BigPlays;   // big-play development already counted in DevPoints
        public string Kind;
        public bool MadePlayoffs, SeasonOver, Playoffs, Champion, Promoted;
        public int SeasonGrade; public string Record;
        public int TrustDelta, Trust, FansDelta;
        public string Role; public bool RoleUp, RoleDown;
        public Challenge Daily; public bool DailyMet;
        public Challenge Goal; public bool GoalMet; public string GoalReward;   // the week card's story goal (C3)
        public List<string> Awards = new List<string>();                       // awards won with this game (C5)
    }

    public sealed class Challenge { public string Id, Text, Stat; public int Min; }

    public static class CareerRules
    {
        public const int Version = 3;   // 2: coach trust, fans, club choice, story moments, daily challenge; 3: cast, arcs, awards, combine/draft, abilities

        public static readonly Tier[] Tiers =
        {
            new Tier { Id = "LOCAL", Name = "Local League", Cap = 78, Str = 64, MinGrade = 65,
                Clubs = new[] { "Riverside Rams", "Oak Hill Owls", "Mill Town Miners", "Lakeview Loons", "Pine Ridge Pumas", "Cedar Falls Comets", "Harbor Hawks", "Brookside Bulls" } },
            new Tier { Id = "REGIONAL", Name = "Regional Circuit", Cap = 84, Str = 71, MinGrade = 68,
                Clubs = new[] { "Capital City Kings", "Bay Area Breakers", "Mountain State Moose", "Delta Dragons", "Gulf Coast Gators", "Prairie Thunder", "Iron Valley Titans", "Sunbelt Suns" } },
            new Tier { Id = "NATIONAL", Name = "National Series", Cap = 91, Str = 78, MinGrade = 72,
                Clubs = new[] { "Atlantic Admirals", "Pacific Pilots", "Midwest Mustangs", "Southern Storm", "Northern Pines", "Desert Coyotes", "Coastal Cyclones", "Heartland Hammers" } },
            new Tier { Id = "PRO", Name = "Pro League", Cap = 99, Str = 80, MinGrade = -1, Clubs = null },
        };

        /// <summary>The ratings each career position carries and can develop (everything starts at 70).</summary>
        public static Rating[] KeyRatings(CareerPos p)
        {
            switch (p)
            {
                case CareerPos.QB: return new[] { Rating.ACC, Rating.PWR, Rating.AWR, Rating.SPD, Rating.AGI };
                case CareerPos.RB: return new[] { Rating.SPD, Rating.ACL, Rating.AGI, Rating.STR, Rating.CAR, Rating.BTK, Rating.VIS, Rating.AWR };
                case CareerPos.WR: return new[] { Rating.SPD, Rating.ACL, Rating.AGI, Rating.CTH, Rating.RTE, Rating.REL, Rating.JMP };
                case CareerPos.TE: return new[] { Rating.SPD, Rating.STR, Rating.CTH, Rating.RTE, Rating.RBK, Rating.JMP };
                case CareerPos.LB: return new[] { Rating.SPD, Rating.STR, Rating.TAK, Rating.BSH, Rating.ZCV, Rating.PRS, Rating.AWR };
                case CareerPos.CB: return new[] { Rating.SPD, Rating.ACL, Rating.AGI, Rating.MCV, Rating.ZCV, Rating.JMP, Rating.TAK };
                case CareerPos.S: return new[] { Rating.SPD, Rating.ZCV, Rating.MCV, Rating.TAK, Rating.AWR, Rating.JMP };
                default: return new[] { Rating.STR, Rating.PRS, Rating.BSH, Rating.TAK, Rating.SPD, Rating.ACL };
            }
        }

        /// <summary>Where a career position lines up on the field: offense slot or defense slot.</summary>
        public static bool IsDefense(CareerPos p) => p >= CareerPos.LB;
        public static int Slot(CareerPos p)
        {
            switch (p)
            {
                case CareerPos.QB: return (int)OffRole.QB;
                case CareerPos.RB: return (int)OffRole.RB;
                case CareerPos.WR: return (int)OffRole.X;
                case CareerPos.TE: return (int)OffRole.Z;
                case CareerPos.LB: return (int)DefRole.LB;
                case CareerPos.CB: return (int)DefRole.CBX;
                case CareerPos.S: return (int)DefRole.S;
                default: return (int)DefRole.DL;
            }
        }

        static double Clamp(double v, double a, double b) => Math.Max(a, Math.Min(b, v));
        static string Abbr(string name)
        {
            // "Riverside Rams" -> RIV (the place, like a scoreboard would), "Oak Hill Owls" -> OHO (initials)
            var words = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "CLB";
            if (words.Length <= 2 && words[0].Length >= 3) return words[0].Substring(0, 3).ToUpperInvariant();
            var sb = new System.Text.StringBuilder();
            foreach (var w in words) if (sb.Length < 3) sb.Append(char.ToUpperInvariant(w[0]));
            for (int i = 1; sb.Length < 3 && i < words[0].Length; i++) sb.Append(char.ToUpperInvariant(words[0][i]));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ league and schedule

        public static LeagueSeason NewLeague(int tier, int season, uint seed, int proTeam = 0, int myClub = 0)
        {
            var T = Tiers[tier];
            var r = new SimRandom(unchecked(seed * 31u + (uint)tier * 7u + (uint)season));
            var L = new LeagueSeason { Tier = tier, Season = season, Seed = seed };
            if (T.Clubs != null)
            {
                // your club takes slot 0; the others keep their order
                var names = new List<string>(T.Clubs);
                myClub = Math.Max(0, Math.Min(names.Count - 1, myClub));
                if (myClub > 0) { var mine = names[myClub]; names.RemoveAt(myClub); names.Insert(0, mine); }
                for (int i = 0; i < 8; i++)
                {
                    var c = new Club { Id = i, Name = names[i], Me = i == 0, Str = i == 0 ? T.Str : (int)Math.Round(T.Str + (r.Next() - 0.5) * 10) };
                    c.Abbr = Abbr(c.Name);
                    L.Teams.Add(c);
                }
            }
            else
            {
                // the pro tier: the League's own teams, yours in slot 0, strength from their overall rating
                var order = new List<int> { proTeam };
                for (int i = 0; i < League.Teams.Length; i++) if (i != proTeam) order.Add(i);
                for (int i = 0; i < 8; i++)
                {
                    var s = League.Teams[order[i]];
                    L.Teams.Add(new Club { Id = i, Name = s.City + " " + s.Name, Abbr = s.Abbr, Str = s.Overall, Me = i == 0, LeagueTeam = order[i] });
                }
            }
            // round robin (circle method): 8 teams, 7 weeks, everyone plays once
            var ids = new List<int>(); for (int i = 0; i < 8; i++) ids.Add(i);
            for (int w = 0; w < 7; w++)
            {
                var wk = new Week();
                for (int i = 0; i < 4; i++) wk.Games.Add(new Pairing { A = ids[i], B = ids[7 - i] });
                L.Weeks.Add(wk);
                int last = ids[7]; ids.RemoveAt(7); ids.Insert(1, last);
            }
            return L;
        }

        public static List<Standing> Standings(LeagueSeason L)
        {
            var s = new List<Standing>();
            foreach (var t in L.Teams) s.Add(new Standing { Id = t.Id });
            foreach (var g in L.Results)
            {
                if (g.Kind != "regular") continue;
                var a = s[g.A]; var b = s[g.B];
                a.Pf += g.Sa; a.Pa += g.Sb; b.Pf += g.Sb; b.Pa += g.Sa;
                if (g.Sa > g.Sb) { a.W++; b.L++; } else { b.W++; a.L++; }
            }
            s.Sort((x, y) => y.W != x.W ? y.W - x.W : (y.Pf - y.Pa) != (x.Pf - x.Pa) ? (y.Pf - y.Pa) - (x.Pf - x.Pa) : y.Pf != x.Pf ? y.Pf - x.Pf : x.Id - y.Id);
            return s;
        }

        /// <summary>A game between two other teams: the stronger side usually wins; scores look like 7-on-7 games, no ties.</summary>
        public static (int, int) SimScore(int strA, int strB, SimRandom r)
        {
            double edge = (strA - strB) / 12.0, pa = 0.5 + Clamp(edge, -0.35, 0.35) * 0.9;
            bool aWins = r.Next() < pa;
            int Td() => 6 + (r.Next() < 0.65 ? 1 : r.Next() < 0.5 ? 2 : 0);
            int lose = (int)Math.Floor(r.Next() * 4) * Td() + (r.Next() < 0.3 ? 2 : 0);
            int win = lose + 1 + (int)Math.Floor(r.Next() * 3) * 7 + (int)Math.Floor(r.Next() * 2) * 6;
            return aWins ? (win, lose) : (lose, win);
        }

        /// <summary>Your next game, or null when your season is over.</summary>
        public static NextGame Next(CareerSave save)
        {
            var L = save.League;
            if (L.Over) return null;
            if (!L.HasPlayoff)
            {
                foreach (var p in L.Weeks[L.WeekNo].Games)
                    if (p.A == 0 || p.B == 0) return new NextGame { Kind = "regular", Week = L.WeekNo + 1, Opp = p.A == 0 ? p.B : p.A, Home = L.WeekNo % 2 == 0 };
                return null;
            }
            var P = L.Playoff;
            var mine = MyPlayoffGame(P);
            if (mine == null) return null;
            int opp = mine.A == 0 ? mine.B : mine.A;
            return new NextGame { Kind = P.Round == 1 ? "semi" : "final", Opp = opp, Home = P.Seeds.IndexOf(0) < P.Seeds.IndexOf(opp) };
        }

        static PlayoffGame MyPlayoffGame(Playoff P)
        {
            foreach (var g in P.Games) if (g.Round == P.Round && (g.A == 0 || g.B == 0) && !g.Played) return g;
            return null;
        }

        // ------------------------------------------------------------------ your player

        /// <summary>
        /// The highest a rating can go now: the league's cap, plus <see cref="CaptainBonus"/> once the coach makes you
        /// captain (Dec 17, Chris: made captain and the cap didn't move). Moving up a league raises it for real.
        /// </summary>
        public static int Cap(CareerSave save) => Math.Min(99, Tiers[save.TierNo].Cap + (CareerRise.RoleIndex(save.Trust) >= 3 ? CaptainBonus : 0));
        public const int CaptainBonus = 3;

        /// <summary>Dec 21: can any banked point be spent now (false when every rating is at the cap)?</summary>
        public static bool CanSpendAny(CareerSave save)
        {
            if (save.Dev.Bank <= 0) return false;
            int cap = Cap(save);
            foreach (var p in save.Pts) if (70 + p.Pts < cap) return true;
            return false;
        }

        /// <summary>The cap after the next promotion (same captain bonus), or 0 at the top tier.</summary>
        public static int NextCap(CareerSave save) =>
            save.TierNo + 1 >= Tiers.Length ? 0 : Math.Min(99, Tiers[save.TierNo + 1].Cap + (CareerRise.RoleIndex(save.Trust) >= 3 ? CaptainBonus : 0));

        static RatingPoints Find(CareerSave save, Rating k)
        {
            foreach (var p in save.Pts) if (p.Rating == k) return p;
            return null;
        }

        /// <summary>Your rating: 70 plus the points put into it (null when your position doesn't carry it).</summary>
        public static int? RatingOf(CareerSave save, Rating k) { var p = Find(save, k); return p == null ? (int?)null : 70 + p.Pts; }

        public static bool CanRaise(CareerSave save, Rating k) { var p = Find(save, k); return save.Dev.Bank > 0 && p != null && 70 + p.Pts < Cap(save); }

        /// <summary>Development: one point raises one rating by 1, never past the tier's cap.</summary>
        public static bool Raise(CareerSave save, Rating k)
        {
            if (!CanRaise(save, k)) return false;
            Find(save, k).Pts++; save.Dev.Bank--; save.Dev.Spent++;
            return true;
        }

        // ------------------------------------------------------------------ grades: 0-100 for your role's job in one game

        public static int Grade(CareerPos pos, StatLine s)
        {
            s = s ?? new StatLine();
            double g; int plays;
            if (pos == CareerPos.QB)
            {
                plays = s.Att + s.Car + s.Sacked;
                double pct = s.Att > 0 ? (double)s.Comp / s.Att : 0.6;
                g = 55 + (pct - 0.6) * 60 + s.PassYd / 9.0 + s.PassTd * 7 - s.Int * 12 - s.Sacked * 3 + s.RushYd / 12.0 + s.RushTd * 6;
            }
            else if (pos == CareerPos.RB)
            {
                plays = s.Car + s.Tgt;
                double ypc = s.Car > 0 ? (double)s.RushYd / s.Car : 4;
                g = 52 + (ypc - 4) * 4 + s.RushYd / 6.0 + s.RecYd / 6.0 + (s.RushTd + s.RecTd) * 8 - s.Fum * 15;
            }
            else if (pos == CareerPos.WR || pos == CareerPos.TE)
            {
                plays = s.Tgt + s.Car;
                double ctch = s.Tgt > 0 ? (double)s.Rec / s.Tgt : 0.6;
                g = 52 + (ctch - 0.6) * 35 + s.RecYd / 4.0 + s.RecTd * 9 - s.Drop * 8 - s.Fum * 15;
            }
            else
            {
                plays = s.Tkl + s.Miss + s.Targeted + s.Sack;
                g = 58 + s.Tkl * 4 - s.Miss * 5 + s.Sack * 9 + s.Tfl * 4 + s.DefInt * 14 + s.Pbu * 6 + s.FF * 9 + s.DefTd * 8
                    - s.Allowed / (pos == CareerPos.CB || pos == CareerPos.S ? 5.0 : 8.0);
            }
            int gi = (int)Math.Round(Clamp(g, 20, 100), MidpointRounding.AwayFromZero);
            if (plays < 2) gi = (int)Math.Round((gi + 70) / 2.0, MidpointRounding.AwayFromZero);   // barely involved: pulled toward average
            return gi;
        }

        public static string Letter(int g) => g >= 95 ? "A+" : g >= 90 ? "A" : g >= 85 ? "B+" : g >= 80 ? "B" : g >= 75 ? "C+" : g >= 70 ? "C" : g >= 60 ? "D" : "F";

        // ------------------------------------------------------------------ challenges, development, training

        static Challenge C(string id, string text, string stat, int min) => new Challenge { Id = id, Text = text, Stat = stat, Min = min };
        public static Challenge[] Challenges(CareerPos p)
        {
            switch (p)
            {
                case CareerPos.QB: return new[] { C("q1", "Throw for 120 yards", "pyd", 120), C("q2", "Throw 2 touchdown passes", "ptd", 2), C("q3", "Complete 8 passes", "comp", 8) };
                case CareerPos.RB: return new[] { C("r1", "Run for 60 yards", "ryd", 60), C("r2", "Score a touchdown", "tds", 1), C("r3", "80 yards from scrimmage", "scrim", 80) };
                case CareerPos.WR: return new[] { C("w1", "Catch 4 passes", "rec", 4), C("w2", "70 receiving yards", "recyd", 70), C("w3", "Catch a touchdown", "rectd", 1) };
                case CareerPos.TE: return new[] { C("t1", "Catch 3 passes", "rec", 3), C("t2", "50 receiving yards", "recyd", 50), C("t3", "Catch a touchdown", "rectd", 1) };
                case CareerPos.LB: return new[] { C("l1", "Make 5 tackles", "tkl", 5), C("l2", "Record a sack or a tackle for loss", "disrupt", 1), C("l3", "Force a turnover", "take", 1) };
                case CareerPos.CB: return new[] { C("c1", "Break up 2 passes", "pbu", 2), C("c2", "Intercept a pass", "dint", 1), C("c3", "Make 3 tackles", "tkl", 3) };
                case CareerPos.S: return new[] { C("s1", "Make 4 tackles", "tkl", 4), C("s2", "Force a turnover", "take", 1), C("s3", "Break up a pass", "pbu", 1) };
                default: return new[] { C("d1", "Record a sack", "sack", 1), C("d2", "Make 3 tackles", "tkl", 3), C("d3", "2 sacks or tackles for loss", "disrupt", 2) };
            }
        }

        public static Challenge ChallengeFor(CareerPos p, int gameNo) { var c = Challenges(p); return c[gameNo % c.Length]; }
        public static bool ChallengeMet(Challenge ch, StatLine s) => (s ?? new StatLine()).Get(ch.Stat) >= ch.Min;

        /// <summary>
        /// Development points for a game, mostly from your own play: grade A 4, B 3, C 2, D 1, F 0 (the grade is
        /// your stat line), +1 per big play by you (up to <see cref="CareerStar.BigPlayCap"/>), +2 for the
        /// challenge, and a smaller +1 for a team win.
        /// </summary>
        public static int DevForGame(int grade, bool win, bool met, int bigPlays = 0) =>
            (grade >= 90 ? 4 : grade >= 80 ? 3 : grade >= 70 ? 2 : grade >= 60 ? 1 : 0) + Math.Max(0, Math.Min(CareerStar.BigPlayCap, bigPlays)) + (win ? 1 : 0) + (met ? 2 : 0);

        public enum Drill { Routes, Tackling, Pocket, Running }
        public static Drill DrillFor(CareerPos p) => p == CareerPos.QB ? Drill.Pocket : IsDefense(p) ? Drill.Tackling : p == CareerPos.RB ? Drill.Running : Drill.Routes;
        public static string DrillName(Drill d) => d == Drill.Routes ? "Route timing" : d == Drill.Tackling ? "Tackling" : d == Drill.Running ? "Ball carrying" : "Pocket presence";
        /// <summary>The on-field drill that trains it: passing reps for QBs and receivers, running reps for backs, tackling for defenders.</summary>
        public static DrillKind FieldDrill(Drill d) => d == Drill.Tackling ? DrillKind.Tackle : d == Drill.Running ? DrillKind.Run : DrillKind.Pass;
        /// <summary>This week's drill hasn't been done yet (and the season is still on).</summary>
        public static bool CanTrain(CareerSave save) => !save.League.Over && save.League.Trained != TrainKey(save.League);

        static int TrainKey(LeagueSeason L) => L.WeekNo + (L.HasPlayoff ? 100 * L.Playoff.Round : 0);

        /// <summary>Training is an optional bonus: one drill a week; 2-3 good reps give 1 point, 4-5 give 2.</summary>
        public static int Train(CareerSave save, int reps)
        {
            var L = save.League;
            if (L.Over || L.Trained == TrainKey(L)) return 0;
            L.Trained = TrainKey(L);
            int pts = reps >= 4 ? 2 : reps >= 2 ? 1 : 0;
            save.Dev.Bank += pts; save.Dev.Earned += pts;
            return pts;
        }

        // ------------------------------------------------------------------ a career

        public static CareerSave NewCareer(CreatedPlayer player, IDictionary<Rating, int> startPts, uint seed, int proTeam = 0)
        {
            seed = seed == 0 ? 1u : seed;
            var save = new CareerSave { Seed = seed, Player = player ?? new CreatedPlayer(), ProTeam = proTeam };
            foreach (var k in KeyRatings(save.Player.Pos))
                save.Pts.Add(new RatingPoints { Rating = k, Pts = startPts != null && startPts.TryGetValue(k, out var v) ? v : 0 });
            save.League = NewLeague(0, 1, seed, proTeam);
            CareerStory.Cast(save);
            return save;
        }

        internal static void Achieve(CareerSave save, string id, string text)
        {
            foreach (var a in save.Achievements) if (a.Id == id) return;
            save.Achievements.Add(new Achievement { Id = id, Text = text, Season = save.Season, Tier = Tiers[save.TierNo].Id });
        }

        /// <summary>Record your game (score, your stats); plays the rest of the week; returns what happened.</summary>
        public static GameOutcome RecordGame(CareerSave save, int us, int them, StatLine stats, int bigPlays = 0, int today = 0, TeamBox usBox = null, TeamBox themBox = null)
        {
            var L = save.League;
            var ng = Next(save);
            if (ng == null) throw new InvalidOperationException("season is over");
            stats = stats ?? new StatLine();
            bool win = us > them;
            var card = CareerStory.BeforeGame(save);
            var r = new SimRandom(unchecked(save.Seed * 97u + (uint)L.Season * 13u + (uint)L.WeekNo * 3u + (L.HasPlayoff ? (uint)L.Playoff.Round * 101u : 0u)));
            int g = Grade(save.Player.Pos, stats);
            var ch = ChallengeFor(save.Player.Pos, save.Games);
            bool met = ChallengeMet(ch, stats);
            bigPlays = Math.Max(0, Math.Min(CareerStar.BigPlayCap, bigPlays));
            int dev = DevForGame(g, win, met, bigPlays);
            save.Dev.Bank += dev; save.Dev.Earned += dev; save.Games++;
            save.SeasonStats.Add(stats); save.CareerStats.Add(stats); save.Grades.Add(g);
            foreach (var key in StatLine.RecordKeys)
            {
                int v = stats.Get(key);
                if (v <= 0) continue;
                StatRecord rec = null;
                foreach (var x in save.Records) if (x.Key == key) rec = x;
                if (rec == null) save.Records.Add(new StatRecord { Key = key, Value = v, Season = save.Season, Tier = Tiers[save.TierNo].Id });
                else if (v > rec.Value) { rec.Value = v; rec.Season = save.Season; rec.Tier = Tiers[save.TierNo].Id; }
            }
            if (win) Achieve(save, "first_win", "First win");
            if (g >= 95) Achieve(save, "a_plus", "A+ game");
            if (stats.RushTd + stats.RecTd + stats.PassTd + stats.DefTd > 0) Achieve(save, "first_td", "First touchdown");

            save.Log = save.Log ?? new List<GameLog>();
            save.Log.Add(new GameLog
            {
                Season = save.Season, Week = ng.Week, Tier = Tiers[save.TierNo].Id, Kind = ng.Kind, Opp = ng.Opp,
                OppName = ng.Opp >= 0 && ng.Opp < L.Teams.Count ? L.Teams[ng.Opp].Name : "", Home = ng.Home,
                Us = us, Them = them, Grade = g, Mine = stats.Clone(), UsBox = usBox, ThemBox = themBox,
            });
            if (save.Log.Count > 200) save.Log.RemoveAt(0);
            var o = new GameOutcome { Win = win, Grade = g, Letter = Letter(g), Challenge = ch, Met = met, DevPoints = dev, BigPlays = bigPlays, Kind = ng.Kind };
            if (ng.Kind == "regular")
            {
                L.Results.Add(new Result { Kind = "regular", A = 0, B = ng.Opp, Sa = us, Sb = them });
                foreach (var p in L.Weeks[L.WeekNo].Games)
                    if (p.A != 0 && p.B != 0) { var (sa, sb) = SimScore(L.Teams[p.A].Str, L.Teams[p.B].Str, r); L.Results.Add(new Result { Kind = "regular", A = p.A, B = p.B, Sa = sa, Sb = sb }); }
                L.WeekNo++;
                if (L.WeekNo >= L.Weeks.Count)
                {
                    // regular season over: the top four into the playoffs
                    var st = Standings(L);
                    var P = new Playoff { Round = 1 };
                    for (int i = 0; i < 4; i++) P.Seeds.Add(st[i].Id);
                    P.Games.Add(new PlayoffGame { Round = 1, A = P.Seeds[0], B = P.Seeds[3] });
                    P.Games.Add(new PlayoffGame { Round = 1, A = P.Seeds[1], B = P.Seeds[2] });
                    L.Playoff = P; L.HasPlayoff = true;
                    o.MadePlayoffs = P.Seeds.Contains(0);
                    if (!o.MadePlayoffs) { PlayOutPlayoffs(L, r); FinishSeason(save, o); }
                }
            }
            else
            {
                var P = L.Playoff;
                var mine = MyPlayoffGame(P);
                if (mine.A == 0) { mine.Sa = us; mine.Sb = them; } else { mine.Sa = them; mine.Sb = us; }
                mine.Played = true;
                if (!win) { PlayOutPlayoffs(L, r); FinishSeason(save, o); }
                else if (P.Round == 1) { SimRound(L, r); P.Games.Add(new PlayoffGame { Round = 2, A = Winner(P.Games[0]), B = Winner(P.Games[1]) }); P.Round = 2; }
                else { P.Champion = 0; FinishSeason(save, o); }
            }
            CareerStory.AfterGame(save, o, stats, card);
            CareerRise.AfterGame(save, o, stats, today, r);
            return o;
        }

        static int Winner(PlayoffGame g) => g.Sa > g.Sb ? g.A : g.B;

        static void SimRound(LeagueSeason L, SimRandom r)
        {
            foreach (var g in L.Playoff.Games)
                if (g.Round == L.Playoff.Round && !g.Played) { var (sa, sb) = SimScore(L.Teams[g.A].Str, L.Teams[g.B].Str, r); g.Sa = sa; g.Sb = sb; g.Played = true; }
        }

        static void PlayOutPlayoffs(LeagueSeason L, SimRandom r)
        {
            var P = L.Playoff;
            while (true)
            {
                SimRound(L, r);
                if (P.Round == 1) { P.Games.Add(new PlayoffGame { Round = 2, A = Winner(P.Games[0]), B = Winner(P.Games[1]) }); P.Round = 2; }
                else { foreach (var g in P.Games) if (g.Round == 2) P.Champion = Winner(g); break; }
            }
        }

        /// <summary>Season over: moving up needs a season grade of at least the tier's minimum AND a playoff spot.</summary>
        static void FinishSeason(CareerSave save, GameOutcome o)
        {
            var L = save.League; var T = Tiers[save.TierNo];
            Standing me = null; foreach (var s in Standings(L)) if (s.Id == 0) me = s;
            int sum = 0; foreach (var g in save.Grades) sum += g;
            int sg = save.Grades.Count > 0 ? (int)Math.Round(sum / (double)save.Grades.Count, MidpointRounding.AwayFromZero) : 0;
            bool playoffs = L.Playoff.Seeds.Contains(0), champ = L.Playoff.Champion == 0;
            bool promoted = T.MinGrade >= 0 && sg >= T.MinGrade && playoffs;
            if (champ) Achieve(save, "champ_" + T.Id, T.Name + " champions");
            if (promoted) Achieve(save, "up_" + T.Id, "Moved up from the " + T.Name);
            save.History.Add(new SeasonSummary { Season = save.Season, Tier = T.Id, W = me.W, L = me.L, Playoffs = playoffs, Champion = champ, Grade = sg, Promoted = promoted });
            save.Offers.Clear();
            if (promoted) CareerRise.MakeOffers(save, sg, champ);
            L.Over = true;
            o.SeasonOver = true; o.SeasonGrade = sg; o.Playoffs = playoffs; o.Champion = champ; o.Promoted = promoted; o.Record = me.W + "-" + me.L;
        }

        /// <summary>Start the next season, a tier up if you were promoted.</summary>
        /// <summary>The games you played this season (oldest first).</summary>
        public static List<GameLog> SeasonLog(CareerSave save)
        {
            var list = new List<GameLog>();
            if (save.Log == null) return list;
            foreach (var g in save.Log) if (g.Season == save.Season && g.Tier == Tiers[save.TierNo].Id) list.Add(g);
            return list;
        }

        /// <summary>A team's box score from a finished match: totals over its players and its leaders.</summary>
        public static TeamBox BoxFor(TeamInfo team, MatchStats stats, string name)
        {
            var b = new TeamBox { Name = name, Abbr = team.Abbr };
            RosterSpot passer = null, rusher = null, catcher = null, tackler = null; StatLine ps = null, rs = null, cs = null, ts = null;
            var extra = team.TightEnd != null && Array.IndexOf(team.Offense, team.TightEnd) < 0 ? new[] { team.TightEnd } : new RosterSpot[0];
            foreach (var unit in new[] { team.Offense, extra, team.Defense })
                foreach (var spot in unit)
                {
                    if (spot == null) continue;
                    var l = stats.For(spot);
                    b.Comp += l.Comp; b.Att += l.Att; b.PassYd += l.PassYd; b.PassTd += l.PassTd; b.Car += l.Car; b.RushYd += l.RushYd; b.RushTd += l.RushTd;
                    b.Turnovers += l.Int + l.Fum; b.Sacks += l.Sack; b.Tkl += l.Tkl;
                    if (l.Att > 0 && (ps == null || l.PassYd > ps.PassYd)) { passer = spot; ps = l; }
                    if (l.Car > 0 && (rs == null || l.RushYd > rs.RushYd)) { rusher = spot; rs = l; }
                    if (l.Rec > 0 && (cs == null || l.RecYd > cs.RecYd)) { catcher = spot; cs = l; }
                    if (l.Tkl > 0 && (ts == null || l.Tkl > ts.Tkl)) { tackler = spot; ts = l; }
                }
            if (passer != null) b.Leaders.Add($"PASSING  {passer.Name}  {ps.Comp}/{ps.Att}, {ps.PassYd} YDS" + (ps.PassTd > 0 ? $", {ps.PassTd} TD" : "") + (ps.Int > 0 ? $", {ps.Int} INT" : ""));
            if (rusher != null) b.Leaders.Add($"RUSHING  {rusher.Name}  {rs.Car} FOR {rs.RushYd}" + (rs.RushTd > 0 ? $", {rs.RushTd} TD" : ""));
            if (catcher != null) b.Leaders.Add($"RECEIVING  {catcher.Name}  {cs.Rec} FOR {cs.RecYd}" + (cs.RecTd > 0 ? $", {cs.RecTd} TD" : ""));
            if (tackler != null) b.Leaders.Add($"TACKLES  {tackler.Name}  {ts.Tkl}" + (ts.Sack > 0 ? $", {ts.Sack} SACK" : "") + (ts.DefInt > 0 ? $", {ts.DefInt} INT" : ""));
            return b;
        }

        public static void NextSeason(CareerSave save)
        {
            if (!save.League.Over) throw new InvalidOperationException("season still running");
            var last = save.History.Count > 0 ? save.History[save.History.Count - 1] : null;
            if (save.CombineDue) CareerStory.RunDraft(save);   // the pros come through draft night (C4)
            if (last != null && last.Promoted)
            {
                save.TierNo = Math.Min(Tiers.Length - 1, save.TierNo + 1);
                // you join the club you picked from the offers (the first offer if you didn't pick)
                if (save.Offers.Count > 0) CareerRise.Sign(save, save.Offers[0]);
            }
            save.Offers.Clear();
            save.Season++; save.Grades.Clear(); save.SeasonStats = new StatLine();
            save.League = NewLeague(save.TierNo, save.Season, save.Seed, save.ProTeam, save.Club);
            save.RivalryPlayed = false;
            CareerStory.Cast(save);
        }

        /// <summary>A loaded save: a newer version is never touched (returns false); older ones get missing parts filled in.</summary>
        public static bool Upgrade(CareerSave s)
        {
            if (s == null || s.V > Version) return false;
            s.Player = s.Player ?? new CreatedPlayer();
            s.Pts = s.Pts ?? new List<RatingPoints>();
            s.Dev = s.Dev ?? new Dev();
            s.SeasonStats = s.SeasonStats ?? new StatLine(); s.CareerStats = s.CareerStats ?? new StatLine();
            s.Grades = s.Grades ?? new List<int>(); s.Records = s.Records ?? new List<StatRecord>();
            s.Achievements = s.Achievements ?? new List<Achievement>(); s.History = s.History ?? new List<SeasonSummary>();
            s.Story = s.Story ?? new StoryBeat(); s.Offers = s.Offers ?? new List<int>();
            if (s.V < 2) { s.Trust = 40; s.Fans = 0; s.Club = 0; s.HasStory = false; s.Offers.Clear(); s.DailyDone = 0; s.Dailies = 0; }
            if (s.League == null || s.League.Teams == null || s.League.Teams.Count != 8) s.League = NewLeague(s.TierNo, s.Season, s.Seed, s.ProTeam, s.Club);
            s.Cast = s.Cast ?? new List<CastMember>(); s.Memory = s.Memory ?? new List<string>(); s.Awards = s.Awards ?? new List<Award>();
            s.Combine = s.Combine ?? new CombineResult(); s.Draft = s.Draft ?? new DraftResult(); s.Unlocked = s.Unlocked ?? new List<string>();
            s.ArcKey = s.ArcKey ?? ""; s.Ability = s.Ability ?? "";
            if (s.V < 3)
            {
                // the story starts now; abilities you already qualify for are unlocked quietly (no reveal for old progress)
                s.ArcKey = s.TierNo + ":" + s.Season; s.ArcStage = 1;
                foreach (var a in CareerStory.Abilities(s.Player.Pos)) if (CareerStory.Unlocked(s, a)) s.Unlocked.Add(a.Id);
                if (s.Unlocked.Count > 0) s.Ability = s.Unlocked[0];
            }
            CareerStory.Cast(s);
            s.V = Version;
            return true;
        }
    }
}
