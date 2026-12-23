using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Career
{
    // ------------------------------------------------------------------ save data (JsonUtility friendly)

    /// <summary>One of the people around your career (C1): they have a name, a face and they remember what you chose.</summary>
    [Serializable]
    public sealed class CastMember
    {
        public string Role;          // "coach", "poscoach", "rival", "reporter", "agent"
        public string First, Last;
        public int Skin, Hair, Shirt; // portrait look (the game draws the face)
        public int Mood;             // how they feel about you, -10..10
        public string Key;           // tier/club they belong to (the cast changes when you move clubs)
        public int Gender;           // 1 man, 2 woman; 0 = a save from before Dec 21 (the portrait goes by the first name)
        public bool Woman => Gender == 2 || (Gender == 0 && Array.IndexOf(CareerStory.WomenFirsts, First) >= 0);
        public string Name => (First + " " + Last).Trim();
    }

    [Serializable] public sealed class Award { public string Id, Name, Tier; public int Season, Week; }

    [Serializable]
    public sealed class CombineResult
    {
        public double Forty;       // seconds
        public int Drill, PosDrill; // 0-100
        public int Grade;           // 0-100 overall combine grade
        public bool Done;
    }

    [Serializable]
    public sealed class DraftResult
    {
        public int Round, Pick, Overall, Team = -1;
        public bool TradeUp;           // your pro team traded up to take you
        public List<int> Before = new List<int>();   // the teams that picked before you, in order
        public bool Done;
    }

    /// <summary>This week's game card (C3): who you face, their best player at your matchup and the story goal.</summary>
    public sealed class WeekCard
    {
        public string Kind, Opp, OppAbbr, Headline, Story, Who = "poscoach";
        public string StarName, StarPos; public int StarOvr;
        public Challenge Goal;
        public int GoalTrust, GoalFans;
        public string Reward => "+" + GoalTrust + " COACH TRUST  ·  +" + GoalFans + " FANS";
        public bool Rivalry;
    }

    /// <summary>A signature ability (C6): unlocked when a rating reaches a mark; one can be active at a time.</summary>
    public sealed class Ability
    {
        public string Id, Name, Text;
        public Rating Needs; public int At;
        public Rating[] Boosts; public int By;
    }

    // =====================================================================================================
    // The career's story layer (Dec 15 "final touches"):
    //  C1 a named cast with faces who remember your choices,   C2 one story arc per tier,
    //  C3 a game week card with a storyline goal,               C4 the combine and draft night before the pros,
    //  C5 awards that feed the Hall of Fame,                    C6 signature abilities at rating marks,
    //  C8 level-up reveals (what a point of development just unlocked).
    // Pure C#, deterministic from the save; everything stays offline.
    // =====================================================================================================
    public static class CareerStory
    {
        static int Clamp(int v, int a, int b) => Math.Max(a, Math.Min(b, v));

        static uint Hash(string s)
        {
            uint h = 2166136261u;
            foreach (char c in s ?? "") { h ^= c; h *= 16777619u; }
            return h;
        }

        // ------------------------------------------------------------------ C1 cast

        // Chris, Dec 21: women show up as the beat reporter 40% of the time, not as coaches or teammates.
        static readonly string[] MenFirsts = { "Ray", "Dwayne", "Lou", "Terrence", "Gus", "Hank", "Vince", "Curtis", "Earl", "Marv", "Sonny", "Walt",
            "Rico", "Bo", "Quinn", "Reggie", "Skip", "Toby", "Omar", "Felix", "Nico" };
        public static readonly string[] WomenFirsts = { "Dana", "Tasha", "Monique", "Jenna", "Priya", "Keisha", "Lena", "Carmen", "Renee", "Simone",
            "Nadia", "Joanna", "Maya", "Kat" };
        /// <summary>Chance in 100 that the beat reporter is a woman. Coaches, the agent and players are men.</summary>
        public const int WomanOdds = 40;
        static readonly string[] Lasts = { "Haskins", "Mabry", "Odom", "Pruitt", "Castellanos", "Whitfield", "Okafor", "Brannigan", "Delacroix", "Stokes",
            "Vang", "Kowalski", "Ferraro", "Ashby", "Pettigrew", "Lindqvist", "Mercer", "Oduya", "Rourke", "Sato", "Valdez", "Yancey", "Holloway", "Quarles" };

        // the rival is a player at your position; the others can be anyone
        static readonly string[] PlayerFirsts = { "Marcus", "Devin", "Tyler", "Jalen", "Andre", "Brandon", "Isaiah", "Kyle", "Darius", "Trey", "Malik", "Cole", "Jordan", "Nate", "Elijah", "Cam" };

        public static readonly string[] Roles = { "coach", "poscoach", "rival", "reporter", "agent" };

        public static string RoleTitle(string role, CareerSave save)
        {
            switch (role)
            {
                case "coach": return "HEAD COACH";
                case "poscoach": return PosCoachTitle(save.Player.Pos);
                case "rival": return save.TierNo == 1 ? "RIVAL STAR" : "TEAMMATE, " + save.Player.Pos;
                case "reporter": return "BEAT REPORTER";
                default: return "AGENT";
            }
        }

        static string PosCoachTitle(CareerPos p) =>
            p == CareerPos.QB ? "QUARTERBACKS COACH" : p == CareerPos.RB ? "RUNNING BACKS COACH" : p == CareerPos.WR || p == CareerPos.TE ? "RECEIVERS COACH"
            : p == CareerPos.DL ? "D-LINE COACH" : p == CareerPos.LB ? "LINEBACKERS COACH" : "SECONDARY COACH";

        static string ClubKey(CareerSave save) => save.TierNo + ":" + (save.League != null && save.League.Teams.Count > 0 ? save.League.Teams[0].Name : "");

        /// <summary>
        /// The cast for where you are now. Coaches and the rival belong to your club, the reporter to your tier,
        /// and the agent (from the National Series up) stays with you for good. Moods carry over when someone stays.
        /// </summary>
        public static List<CastMember> Cast(CareerSave save)
        {
            save.Cast = save.Cast ?? new List<CastMember>();
            string club = ClubKey(save), tier = save.TierNo.ToString();
            foreach (var role in Roles)
            {
                if (role == "agent" && save.TierNo < 2) continue;
                string key = role == "agent" ? "career" : role == "reporter" ? tier : club;
                var have = Get(save, role);
                // saves from before Dec 21 could have a woman coach or agent: give that job a new (male) name, same mood
                if (have != null && have.Gender == 0 && role != "reporter" && have.Woman)
                {
                    save.Cast.Remove(have);
                    var again = Make(save, role, have.Key); again.Mood = have.Mood;
                    save.Cast.Add(again); have = again;
                }
                if (have != null && have.Key == key) continue;
                if (have != null) save.Cast.Remove(have);
                save.Cast.Add(Make(save, role, key));
            }
            return save.Cast;
        }

        static CastMember Make(CareerSave save, string role, string key)
        {
            uint h = Hash(save.Seed + "|" + role + "|" + key);
            var m = new CastMember
            {
                Role = role, Key = key,
                Last = Lasts[(h >> 8) % (uint)Lasts.Length],
                Skin = (int)((h >> 16) % 4u), Hair = (int)((h >> 18) % 5u), Shirt = (int)((h >> 21) % 6u),
                Mood = role == "rival" ? -2 : 0,
            };
            // a separate hash for gender, so it does not line up with the name or the face
            uint g = Hash(save.Seed + "|" + role + "|" + key + "|g");
            bool woman = role == "reporter" && g % 100u < (uint)WomanOdds;
            string[] firsts = role == "rival" ? PlayerFirsts : woman ? WomenFirsts : MenFirsts;
            m.Gender = woman ? 2 : 1;
            m.First = firsts[h % (uint)firsts.Length];
            // nobody shares your last name, and the cast doesn't share names
            if (m.Last == save.Player.Last) m.Last = Lasts[((h >> 8) + 7) % (uint)Lasts.Length];
            foreach (var o in save.Cast) if (o.Last == m.Last) m.Last = Lasts[(Array.IndexOf(Lasts, m.Last) + 5) % Lasts.Length];
            // nor first names (the hash's low bits repeat for similar keys: one run had three "Bo"s on one staff)
            if (role != "rival")
                for (int tries = 0; tries < firsts.Length && save.Cast.Exists(o => o.First == m.First); tries++)
                    m.First = firsts[(Array.IndexOf(firsts, m.First) + 5) % firsts.Length];
            return m;
        }

        public static CastMember Get(CareerSave save, string role)
        {
            if (save.Cast == null) return null;
            foreach (var m in save.Cast) if (m.Role == role) return m;
            return null;
        }

        public static string Mood(CastMember m) => m == null ? "" : m.Mood >= 6 ? "RIDING WITH YOU" : m.Mood >= 2 ? "BUYING IN" : m.Mood > -2 ? "WAIT AND SEE" : m.Mood > -6 ? "NOT SOLD" : "ON THE OUTS";

        public static bool Remembers(CareerSave save, string memory) => save.Memory != null && save.Memory.Contains(memory);

        static void Remember(CareerSave save, string memory)
        {
            save.Memory = save.Memory ?? new List<string>();
            if (!save.Memory.Contains(memory)) save.Memory.Add(memory);
            if (save.Memory.Count > 60) save.Memory.RemoveAt(0);
        }

        static string N(CareerSave save, string role) { var m = Get(save, role); return m == null ? "" : m.Name; }
        static string Last(CareerSave save, string role) { var m = Get(save, role); return m == null ? "" : m.Last; }

        // ------------------------------------------------------------------ beats with a speaker

        static StoryBeat Beat(string id, string who, string text, string a, string ae, int at, int af, int ad, int am, string b, string be, int bt, int bf, int bd, int bm) =>
            new StoryBeat { Id = id, Who = who, Text = text, ALabel = a, AEffect = ae, ATrust = at, AFans = af, ADev = ad, AMood = am,
                BLabel = b, BEffect = be, BTrust = bt, BFans = bf, BDev = bd, BMood = bm };

        /// <summary>Gives a generic post-game moment a speaker from the cast, and a line of memory when they have one.</summary>
        internal static void Voice(CareerSave save, StoryBeat b)
        {
            if (b == null || !string.IsNullOrEmpty(b.Who)) return;
            switch (b.Id)
            {
                case "big_game": case "highlight": case "media_day": b.Who = "reporter"; break;
                case "good_loss": case "quiet_bus": case "loud_room": b.Who = "coach"; break;
                case "rough_day": b.Who = "poscoach"; break;
                case "rival": b.Who = "rival"; break;
            }
            if (b.Who == "coach" && Remembers(save, "good_loss:B"))
                b.Text = "Coach " + Last(save, "coach") + " hasn't forgotten you blamed the game plan. " + b.Text;
            else if (b.Who == "coach" && Remembers(save, "good_loss:A"))
                b.Text = "Coach " + Last(save, "coach") + " still talks about the time you owned a loss. " + b.Text;
            else if (b.Who == "reporter" && Remembers(save, "big_game:B"))
                b.Text = N(save, "reporter") + " leads with your \"best here\" quote again. " + b.Text;
            if (b.Id == "rough_day") b.Text = b.Text.Replace("A veteran", Last(save, "poscoach") + ", your position coach,");
            b.AMood = b.ATrust > 0 ? 1 : b.ATrust < 0 ? -2 : 0;
            b.BMood = b.BTrust > 0 ? 1 : b.BTrust < 0 ? -2 : 0;
        }

        /// <summary>After a story choice: the speaker's mood moves and the choice is remembered.</summary>
        internal static void Answered(CareerSave save, StoryBeat b, int choice)
        {
            if (choice < 0 || b == null) return;
            Remember(save, b.Id + ":" + (choice == 0 ? "A" : "B"));
            var m = Get(save, b.Who);
            if (m != null) m.Mood = Clamp(m.Mood + (choice == 0 ? b.AMood : b.BMood), -10, 10);
            if (b.Id == "arc_local_2" && choice == 0) Remember(save, "rival_friend");
            if (b.Id == "arc_nat_0") { if (choice == 0) Remember(save, "agent_signed"); }
        }

        // ------------------------------------------------------------------ C2 one arc per tier

        public static string ArcName(int tier) => tier == 0 ? "THE WALK-ON" : tier == 1 ? "THE RIVALRY" : tier == 2 ? "SCOUTS IN THE STANDS" : "ROOKIE TO CAPTAIN";

        static string ArcKey(CareerSave save) => save.TierNo + ":" + save.Season;

        /// <summary>The arc beat due after this game, if any; arc beats come before the generic moments.</summary>
        internal static StoryBeat ArcBeat(CareerSave save, GameOutcome o)
        {
            if (save.ArcKey != ArcKey(save))
            {
                save.ArcKey = ArcKey(save); save.ArcStage = 0;
                // another season in the same league: the scenes where you arrive happen once (Dec 22: the rookie dinner came back every pro season)
                bool again = false; foreach (var h in save.History) if (h.Tier == CareerRules.Tiers[save.TierNo].Id && h.Season < save.Season) again = true;
                if (again) save.ArcStage = save.TierNo == 3 ? 2 : save.TierNo == 0 && Remembers(save, "won_job") ? 3 : 1;
            }
            int game = save.Grades.Count;   // games played this season (this one included)
            string rival = N(save, "rival"), rl = Last(save, "rival"), coach = Last(save, "coach");
            switch (save.TierNo)
            {
                case 0:
                    if (save.ArcStage == 0)
                    {
                        save.ArcStage = 1;
                        return Beat("arc_local_0", "rival", $"You're the walk-on. {rival} has started here for two years and tells you not to get comfortable.",
                            "Shake his hand", "+1 TRUST", 1, 0, 0, 2, "Tell him to watch his job", "+3 FANS", 0, 3, 0, -2);
                    }
                    if (save.ArcStage == 1 && game >= 4)
                    {
                        save.ArcStage = 2;
                        int avg = Avg(save.Grades);
                        bool won = avg >= 72;
                        Remember(save, won ? "won_job" : "lost_job");
                        if (won) save.Memory.Remove("lost_job");
                        return won
                            ? Beat("arc_local_1", "coach", $"Coach {coach} posts the depth chart: your name is above {rl}'s. The job is yours.",
                                "Thank the coach", "+3 TRUST", 3, 0, 0, 2, "Tell the room you earned it", "+4 FANS", 0, 4, 0, 0)
                            : Beat("arc_local_1", "coach", $"Coach {coach} keeps {rl} as the starter for now. \"Keep stacking good days.\"",
                                "Ask what to work on", "+1 SKILL POINT, +1 TRUST", 1, 0, 1, 2, "Ask to be traded", "+2 FANS, -3 TRUST", -3, 2, 0, -3);
                    }
                    if (save.ArcStage == 2 && game >= 6)
                    {
                        save.ArcStage = 3;
                        return Beat("arc_local_2", "rival", Remembers(save, "won_job")
                                ? $"{rival} lost his job to you, but he's at the facility at 6 a.m. asking to train together."
                                : $"{rival} is still starting, and he asks if you want to watch film with him.",
                            "Train together", "+1 SKILL POINT", 0, 0, 1, 4, "Go it alone", "+2 TRUST", 2, 0, 0, -1);
                    }
                    break;
                case 1:
                    if (save.ArcStage == 0)
                    {
                        save.ArcStage = 1;
                        var (club, _) = RivalClub(save);
                        return Beat("arc_reg_0", "rival", $"{rival}, the star of the {club}, says on the radio that you were \"a local league fluke.\"",
                            "No comment", "+2 TRUST", 2, 0, 0, 0, "Circle the date", "+4 FANS", 0, 4, 0, -2);
                    }
                    if (save.ArcStage == 1 && save.RivalryPlayed)
                    {
                        save.ArcStage = 2;
                        return o.Win
                            ? Beat("arc_reg_1", "rival", $"You beat {rl}'s club. He finds you at midfield: \"See you in the playoffs.\"",
                                "Shake it off, respect", "+2 TRUST", 2, 0, 0, 3, "Remind him about \"fluke\"", "+5 FANS", 0, 5, 0, -3)
                            : Beat("arc_reg_1", "rival", $"{rl} got the better of you this time, and he's all over the highlights.",
                                "Study his tape", "+1 SKILL POINT", 0, 0, 1, 0, "Call for a rematch", "+3 FANS", 0, 3, 0, -1);
                    }
                    break;
                case 2:
                    if (save.ArcStage == 0)
                    {
                        save.ArcStage = 1;
                        return Beat("arc_nat_0", "agent", $"Pro scouts are in the stands. {N(save, "agent")}, an agent, wants to represent you.",
                            "Sign with the agent", "+4 FANS", 0, 4, 0, 3, "Stay focused on the season", "+3 TRUST", 3, 0, 0, -1);
                    }
                    if (save.ArcStage == 1 && game >= 4)
                    {
                        save.ArcStage = 2;
                        int avg = Avg(save.Grades);
                        string read = avg >= 82 ? "\"A first-round talent.\"" : avg >= 72 ? "\"A mid-round prospect with upside.\"" : "\"Not ready yet.\"";
                        return Beat("arc_nat_1", "reporter", $"{N(save, "reporter")} gets hold of a scouting report on you: {read}",
                            "Pin it in your locker", "+1 SKILL POINT", 0, 0, 1, 0, "Say you don't read reports", "+2 TRUST", 2, 0, 0, 1);
                    }
                    break;
                default:
                    if (save.ArcStage == 0)
                    {
                        save.ArcStage = 1;
                        return Beat("arc_pro_0", "rival", $"Rookie dinner. {rival} and the veterans order everything on the menu and leave you the bill.",
                            "Pay it with a smile", "+2 TRUST", 2, 0, 0, 3, "Post the receipt online", "+5 FANS", 0, 5, 0, -2);
                    }
                    if (save.ArcStage == 1 && game >= 3)
                    {
                        save.ArcStage = 2;
                        return Beat("arc_pro_1", "rival", $"{rival}, the veteran at your position, offers to show you how he studies film.",
                            "Learn from him", "+1 SKILL POINT", 0, 0, 1, 3, "You've got your own way", "+2 FANS", 0, 2, 0, -2);
                    }
                    if (save.ArcStage == 2 && save.Trust >= 80 && !Remembers(save, "captain"))
                    {
                        save.ArcStage = 3;
                        Remember(save, "captain");
                        CareerRules.Achieve(save, "captain", "Voted team captain");
                        return Beat("arc_pro_2", "coach", $"The locker room votes. Coach {coach} hands you the \"C\": you're a captain.",
                            "Speech to the team", "+3 FANS, +1 TRUST", 1, 3, 0, 2, "Keep it short", "+2 TRUST", 2, 0, 0, 1);
                    }
                    break;
            }
            return null;
        }

        static int Avg(List<int> g) { if (g == null || g.Count == 0) return 0; int s = 0; foreach (var x in g) s += x; return (int)Math.Round(s / (double)g.Count); }

        /// <summary>Regional arc: the strongest other club is the rival club; the rival (from the cast) is its star.</summary>
        public static (string name, int id) RivalClub(CareerSave save)
        {
            var L = save.League; int best = 1;
            for (int i = 1; i < L.Teams.Count; i++) if (L.Teams[i].Str > L.Teams[best].Str) best = i;
            return (L.Teams[best].Name, best);
        }

        // ------------------------------------------------------------------ C3 game week card

        static string Matchup(CareerPos p) =>
            p == CareerPos.QB ? "S" : p == CareerPos.RB ? "LB" : p == CareerPos.WR ? "CB" : p == CareerPos.TE ? "LB"
            : p == CareerPos.CB ? "WR" : p == CareerPos.S ? "QB" : p == CareerPos.LB ? "RB" : "QB";

        /// <summary>The opposing roster slot that lines up against you (their best player at your matchup).</summary>
        public static (bool defense, int slot) MatchupSlot(CareerPos p)
        {
            switch (Matchup(p))
            {
                case "S": return (true, (int)DefRole.S);
                case "LB": return (true, (int)DefRole.LB);
                case "CB": return (true, (int)DefRole.CBX);
                case "WR": return (false, (int)OffRole.X);
                case "RB": return (false, (int)OffRole.RB);
                default: return (false, (int)OffRole.QB);
            }
        }

        /// <summary>Name and rating of the opponent's star at your matchup (the same every time you meet them in a season).</summary>
        public static (string name, string pos, int ovr) OppStar(CareerSave save, int opp)
        {
            var L = save.League;
            if (save.TierNo == 1 && RivalClub(save).id == opp && Get(save, "rival") != null)
                return (N(save, "rival"), Matchup(save.Player.Pos), Math.Min(99, L.Teams[opp].Str + 10));
            uint h = Hash(save.Seed + "|star|" + L.Teams[opp].Name + "|" + save.Season);
            string nm = PlayerFirsts[h % (uint)PlayerFirsts.Length] + " " + Lasts[(h >> 9) % (uint)Lasts.Length];
            return (nm, Matchup(save.Player.Pos), Math.Min(99, L.Teams[opp].Str + 5 + (int)((h >> 20) % 5u)));
        }

        /// <summary>This week's card, or null when the season is over.</summary>
        public static WeekCard Week(CareerSave save)
        {
            var ng = CareerRules.Next(save);
            if (ng == null) return null;
            Cast(save);
            var L = save.League; var opp = L.Teams[ng.Opp];
            var (sn, sp, so) = OppStar(save, ng.Opp);
            var c = new WeekCard { Kind = ng.Kind, Opp = opp.Name, OppAbbr = opp.Abbr, StarName = sn, StarPos = sp, StarOvr = so, GoalTrust = 2, GoalFans = 3 };
            c.Headline = ng.Kind == "final" ? "CHAMPIONSHIP GAME" : ng.Kind == "semi" ? "PLAYOFF SEMIFINAL" : "WEEK " + ng.Week;
            var all = CareerRules.Challenges(save.Player.Pos);
            var basic = CareerRules.ChallengeFor(save.Player.Pos, save.Games);
            Challenge pick = all[(Array.IndexOf(all, Find(all, basic.Id)) + 1) % all.Length];
            c.Rivalry = save.TierNo == 1 && RivalClub(save).id == ng.Opp;
            if (c.Rivalry)
            {
                c.Headline = "RIVALRY WEEK"; c.Who = "rival";
                c.Story = "Everybody keeps asking me about you. This week, we settle it.";
                c.GoalTrust = 3; c.GoalFans = 6;
            }
            else if (ng.Kind != "regular")
            {
                c.Who = "coach";
                c.Story = ng.Kind == "final" ? "One more. Everything we built this year comes down to tonight." : "Win or go home. The whole town will be there. Play your game.";
                c.GoalTrust = 3; c.GoalFans = 5;
            }
            else if (save.TierNo == 0 && save.ArcStage <= 1)
                c.Story = $"{Last(save, "rival")} still has the job. Every snap you take is an audition.";
            else if (save.TierNo == 2)
            { c.Who = "reporter"; c.Story = "Pro scouts are in the press box this week. Stopwatches out."; }
            else if (save.TierNo == 3)
            {
                bool cap = Remembers(save, "captain");
                c.Who = cap ? "coach" : "poscoach";
                c.Story = cap ? "They follow you now, Captain. Set the tone early." : $"{sn} is one of the best at his spot. Show them you belong.";
            }
            else
            {
                var st = CareerRules.Standings(L);
                int rank = 0; for (int i = 0; i < st.Count; i++) if (st[i].Id == ng.Opp) rank = i + 1;
                c.Who = rank <= 2 ? "reporter" : "poscoach";
                c.Story = rank <= 2 ? $"The {opp.Name} are near the top of the standings. Big chance to make some noise." : $"Their {sp}, {sn}, is the one to watch. Win that matchup.";
            }
            c.Goal = new Challenge { Id = "week_" + pick.Id, Text = pick.Text, Stat = pick.Stat, Min = pick.Min };
            return c;
        }

        static Challenge Find(Challenge[] all, string id) { foreach (var c in all) if (c.Id == id) return c; return all[0]; }

        // ------------------------------------------------------------------ C5 awards

        /// <summary>Hall of Fame points from awards: Player of the Week 1, All-League 2 + tier, MVP 4 + 2 per tier.</summary>
        public static int AwardLegacy(CareerSave save)
        {
            int pts = 0;
            if (save.Awards == null) return 0;
            foreach (var a in save.Awards)
            {
                int tier = 0; for (int i = 0; i < CareerRules.Tiers.Length; i++) if (CareerRules.Tiers[i].Id == a.Tier) tier = i;
                pts += a.Id == "pow" ? 1 : a.Id == "all_league" ? 2 + tier : a.Id == "mvp" ? 4 + 2 * tier : 0;
            }
            return pts;
        }

        static void Give(CareerSave save, string id, string name, List<string> list)
        {
            save.Awards = save.Awards ?? new List<Award>();
            var T = CareerRules.Tiers[save.TierNo];
            save.Awards.Add(new Award { Id = id, Name = name, Tier = T.Id, Season = save.Season, Week = save.Grades.Count });
            list.Add(name.ToUpperInvariant());
        }

        // ------------------------------------------------------------------ hooks from CareerRules.RecordGame

        /// <summary>Before a game is recorded: the week card the player saw (its goal is checked after the game).</summary>
        internal static WeekCard BeforeGame(CareerSave save) => Week(save);

        /// <summary>After a game: the week goal, awards and the arc. Runs before the story moment is picked.</summary>
        internal static void AfterGame(CareerSave save, GameOutcome o, StatLine stats, WeekCard card)
        {
            if (card != null)
            {
                o.Goal = card.Goal;
                if (card.Rivalry) save.RivalryPlayed = true;
                if (card.Goal != null && CareerRules.ChallengeMet(card.Goal, stats))
                {
                    o.GoalMet = true;
                    save.Trust = Clamp(save.Trust + card.GoalTrust, 0, 100);
                    save.Fans = Clamp(save.Fans + card.GoalFans, 0, 100);
                    o.GoalReward = card.Reward;
                }
            }
            o.Awards = new List<string>();
            var T = CareerRules.Tiers[save.TierNo];
            if (o.Win && o.Grade >= 88) Give(save, "pow", T.Name + " Player of the Week", o.Awards);
            if (o.SeasonOver && save.History.Count > 0)
            {
                var h = save.History[save.History.Count - 1];
                var st = CareerRules.Standings(save.League);
                bool top2 = st.Count > 1 && (st[0].Id == 0 || st[1].Id == 0);
                if (h.Grade >= 80) Give(save, "all_league", "All-" + T.Name, o.Awards);
                if (h.Grade >= 88 && top2) Give(save, "mvp", T.Name + " MVP", o.Awards);
                // a promotion out of the National Series goes through the combine and the draft (C4)
                if (h.Promoted && CareerRules.Tiers[Math.Min(CareerRules.Tiers.Length - 1, save.TierNo + 1)].Clubs == null)
                {
                    save.CombineDue = true; save.Offers.Clear();
                    save.Combine = new CombineResult(); save.Draft = new DraftResult();
                }
            }
        }

        // ------------------------------------------------------------------ C4 combine and draft night

        /// <summary>
        /// A 40-yard dash time from speed and acceleration, the way real ones fall: a SPD 99 player runs about 4.3,
        /// a SPD 70 player about 5.0; big linemen a little slower. <paramref name="start"/> (0-1) is the get-off
        /// from the timing tap: a perfect start takes about 0.06 s off, a bad one adds as much.
        /// </summary>
        public static double FortyTime(CareerSave save, double start)
        {
            int spd = CareerRules.RatingOf(save, Rating.SPD) ?? 70, acl = CareerRules.RatingOf(save, Rating.ACL) ?? spd;
            double t = 4.30 + (99 - spd) * 0.024 - (acl - 70) * 0.002;
            if (save.Player.Pos == CareerPos.DL) t += 0.18; else if (save.Player.Pos == CareerPos.TE || save.Player.Pos == CareerPos.LB) t += 0.07;
            t += (0.5 - Math.Max(0, Math.Min(1, start))) * 0.12;
            return Math.Round(Math.Max(4.22, t), 2);
        }

        public static string DrillName(CareerPos p) =>
            p == CareerPos.QB ? "ACCURACY THROWS" : p == CareerPos.RB || p == CareerPos.WR || p == CareerPos.TE ? "ROUTE TREE" : "COVERAGE DRILL";
        public static string PosDrillName(CareerPos p) =>
            p == CareerPos.QB ? "DEEP BALL" : p == CareerPos.RB ? "BALL SECURITY" : p == CareerPos.WR ? "GAUNTLET" : p == CareerPos.TE ? "BLOCKING SLED"
            : p == CareerPos.DL ? "BAG DRILL" : p == CareerPos.LB ? "SHED AND TACKLE" : "BREAK ON THE BALL";

        /// <summary>
        /// The combine: three events. Each input is 0-1 from the timing tap (0.5 = fine). Your ratings decide most of
        /// a score, the tap the rest. The combine grade feeds where you go in the draft.
        /// </summary>
        public static CombineResult RunCombine(CareerSave save, double fortyStart, double drill, double posDrill)
        {
            var keys = CareerRules.KeyRatings(save.Player.Pos);
            int sum = 0; foreach (var k in keys) sum += CareerRules.RatingOf(save, k) ?? 70;
            double avg = sum / (double)keys.Length;
            int Score(double tap) => Clamp((int)Math.Round(40 + (avg - 70) * 1.8 + Math.Max(0, Math.Min(1, tap)) * 30), 0, 100);
            var c = new CombineResult { Forty = FortyTime(save, fortyStart), Drill = Score(drill), PosDrill = Score(posDrill) };
            double fortyScore = Math.Max(0, Math.Min(100, (5.20 - c.Forty) / 0.9 * 100));
            c.Grade = Clamp((int)Math.Round(fortyScore * 0.34 + c.Drill * 0.33 + c.PosDrill * 0.33), 0, 100);
            c.Done = true;
            save.Combine = c;
            return c;
        }

        /// <summary>
        /// Draft night: two rounds of eight; the League teams pick worst-first. Your slot comes from the combine grade,
        /// your last season and your following. If the pro team you picked at the start is strong on you and picks
        /// after your slot, it trades up to take you.
        /// </summary>
        public static DraftResult RunDraft(CareerSave save)
        {
            if (save.Combine == null || !save.Combine.Done) RunCombine(save, 0.5, 0.5, 0.5);
            int n = League.Teams.Length;
            var order = new List<int>(); for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => League.Teams[a].Overall != League.Teams[b].Overall ? League.Teams[a].Overall - League.Teams[b].Overall : a - b);
            var last = save.History.Count > 0 ? save.History[save.History.Count - 1] : null;
            double score = save.Combine.Grade * 0.55 + (last != null ? last.Grade : 70) * 0.35 + save.Fans * 0.10;
            int overall = Clamp((int)Math.Round((96 - score) / 3.2) + 1, 1, 2 * n);
            var d = new DraftResult { Overall = overall };
            int teamIdx = order[(overall - 1) % n];
            int favPos = order.IndexOf(save.ProTeam);
            if (favPos > (overall - 1) % n && save.Combine.Grade >= 75 && overall <= n) { teamIdx = save.ProTeam; d.TradeUp = true; }
            d.Team = teamIdx;
            d.Round = (overall - 1) / n + 1; d.Pick = (overall - 1) % n + 1;
            // every pick before yours, in order (your new club's own first-round pick included when you go in round 2)
            for (int i = 0; i < overall - 1; i++) d.Before.Add(order[i % n]);
            d.Done = true;
            save.Draft = d;
            save.Offers.Clear(); save.Offers.Add(teamIdx);   // NextSeason signs you there
            save.CombineDue = false;
            CareerRules.Achieve(save, "drafted", "Drafted: round " + d.Round + ", pick " + d.Pick);
            return d;
        }

        // ------------------------------------------------------------------ C6 signature abilities, C8 reveals

        static Ability A(string id, string name, string text, Rating needs, int at, int by, params Rating[] boosts) =>
            new Ability { Id = id, Name = name, Text = text, Needs = needs, At = at, By = by, Boosts = boosts };

        public static Ability[] Abilities(CareerPos p)
        {
            switch (p)
            {
                case CareerPos.QB: return new[] { A("dimes", "DIMES", "Throws land a step softer and truer", Rating.ACC, 80, 4, Rating.ACC), A("cannon", "CANNON", "Extra zip on every throw", Rating.PWR, 86, 5, Rating.PWR), A("field_general", "FIELD GENERAL", "Reads come faster", Rating.AWR, 92, 5, Rating.AWR, Rating.ACC) };
                case CareerPos.RB: return new[] { A("jump_cut", "JUMP CUT", "Sharper cuts in the open field", Rating.AGI, 80, 4, Rating.AGI), A("bruiser", "BRUISER", "Harder to bring down", Rating.BTK, 86, 5, Rating.BTK, Rating.STR), A("home_run", "HOME RUN", "An extra gear once you're through", Rating.SPD, 92, 3, Rating.SPD, Rating.ACL) };
                case CareerPos.WR: return new[] { A("route_tech", "ROUTE TECHNICIAN", "Cleaner breaks", Rating.RTE, 80, 4, Rating.RTE), A("glue_hands", "GLUE HANDS", "Catches through contact", Rating.CTH, 86, 5, Rating.CTH), A("deep_threat", "DEEP THREAT", "Separation on vertical routes", Rating.SPD, 92, 3, Rating.SPD, Rating.REL) };
                case CareerPos.TE: return new[] { A("safety_valve", "SAFETY VALVE", "Wins on short routes", Rating.RTE, 80, 4, Rating.RTE), A("mismatch", "MISMATCH", "Bullies smaller defenders", Rating.STR, 86, 4, Rating.STR, Rating.CTH), A("seam_buster", "SEAM BUSTER", "Runs away from linebackers", Rating.SPD, 92, 3, Rating.SPD) };
                case CareerPos.LB: return new[] { A("thumper", "THUMPER", "Sure tackles", Rating.TAK, 80, 4, Rating.TAK), A("green_dog", "GREEN DOG", "Gets home on the blitz", Rating.PRS, 86, 5, Rating.PRS), A("sideline_sideline", "SIDELINE TO SIDELINE", "Closes on the ball faster", Rating.SPD, 92, 3, Rating.SPD, Rating.AWR) };
                case CareerPos.CB: return new[] { A("shutdown", "SHUTDOWN", "Stickier in man coverage", Rating.MCV, 80, 4, Rating.MCV), A("ballhawk", "BALLHAWK", "Plays the ball in the air", Rating.JMP, 86, 4, Rating.JMP, Rating.ZCV), A("closing_speed", "CLOSING SPEED", "Recovers when beaten", Rating.SPD, 92, 3, Rating.SPD, Rating.ACL) };
                case CareerPos.S: return new[] { A("center_field", "CENTER FIELD", "Covers more ground deep", Rating.ZCV, 80, 4, Rating.ZCV), A("enforcer", "ENFORCER", "Big hits over the middle", Rating.TAK, 86, 4, Rating.TAK), A("film_room", "FILM ROOM", "Jumps routes", Rating.AWR, 92, 4, Rating.AWR, Rating.MCV) };
                default: return new[] { A("bull_rush", "BULL RUSH", "Drives blockers back", Rating.STR, 80, 4, Rating.STR), A("speed_rush", "SPEED RUSH", "Wins the edge", Rating.ACL, 86, 4, Rating.ACL, Rating.PRS), A("run_stuffer", "RUN STUFFER", "Sheds and stops the run", Rating.BSH, 92, 4, Rating.BSH, Rating.TAK) };
            }
        }

        public static bool Unlocked(CareerSave save, Ability a) => (CareerRules.RatingOf(save, a.Needs) ?? 0) >= a.At;

        public static Ability Active(CareerSave save)
        {
            if (string.IsNullOrEmpty(save.Ability)) return null;
            foreach (var a in Abilities(save.Player.Pos)) if (a.Id == save.Ability && Unlocked(save, a)) return a;
            return null;
        }

        /// <summary>Make an unlocked ability the active one (only one at a time). Returns false if it isn't unlocked.</summary>
        public static bool SetActive(CareerSave save, string id)
        {
            foreach (var a in Abilities(save.Player.Pos))
                if (a.Id == id && Unlocked(save, a)) { save.Ability = id; return true; }
            return false;
        }

        /// <summary>The active ability's boosts, applied to your player's ratings for a game (never past 99).</summary>
        public static void ApplyAbility(CareerSave save, PlayerRatings ratings)
        {
            var a = Active(save);
            if (a == null) return;
            foreach (var k in a.Boosts) ratings.Set(k, Math.Min(99, (ratings.Get(k) ?? 70) + a.By));
        }

        /// <summary>
        /// Level-up reveals (C8): abilities that just became unlocked and haven't been shown yet. They're marked
        /// as seen; the first one unlocked becomes active when none is.
        /// </summary>
        public static List<Ability> NewUnlocks(CareerSave save)
        {
            save.Unlocked = save.Unlocked ?? new List<string>();
            var list = new List<Ability>();
            foreach (var a in Abilities(save.Player.Pos))
                if (Unlocked(save, a) && !save.Unlocked.Contains(a.Id)) { save.Unlocked.Add(a.Id); list.Add(a); }
            if (list.Count > 0 && Active(save) == null) save.Ability = list[0].Id;
            return list;
        }

        /// <summary>The next ability mark for your position (null when all are unlocked), for the "next unlock" line.</summary>
        public static Ability NextUnlock(CareerSave save)
        {
            foreach (var a in Abilities(save.Player.Pos)) if (!Unlocked(save, a)) return a;
            return null;
        }
    }
}
