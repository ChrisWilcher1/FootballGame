using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Career
{
    // =====================================================================================================
    // "Rise": the career fixes the expert panel agreed on (Dec 10).
    //  - Coach trust (0-100) is earned in games and never resets; your role on the depth chart comes from it.
    //  - Fans (0-100) follow big plays, wins and how you answer the post-game story moment.
    //  - After each game one short story moment: a line and two choices with visible effects (skippable).
    //  - A promotion brings offers from clubs a tier up that saw you play; you pick where to sign.
    //  - A Hall of Fame meter that fills from seasons, titles, promotions and achievements.
    //  - A gentle daily challenge: a small bonus once a day, nothing lost for missing a day.
    // Pure C#, deterministic from the save; the wall-clock day comes in from the caller.
    // =====================================================================================================
    public static class CareerRise
    {
        static int Clamp(int v, int a, int b) => Math.Max(a, Math.Min(b, v));

        // ------------------------------------------------------------------ coach trust and role

        public static readonly string[] Roles = { "RESERVE", "ROTATION", "STARTER", "CAPTAIN" };
        public static int RoleIndex(int trust) => trust >= 80 ? 3 : trust >= 55 ? 2 : trust >= 30 ? 1 : 0;
        public static string Role(int trust) => Roles[RoleIndex(trust)];
        /// <summary>Trust needed for the next role (-1 at the top).</summary>
        public static int NextRoleAt(int trust) => trust < 30 ? 30 : trust < 55 ? 55 : trust < 80 ? 80 : -1;

        /// <summary>How many featured plays the coach draws up for you: one as a reserve, two in the rotation, three as a starter.</summary>
        public static int FeaturedCount(CareerSave save) => Math.Min(3, RoleIndex(save.Trust) + 1);

        /// <summary>Trust from one game: mostly your grade, a little for the win, the challenge and big plays.</summary>
        public static int TrustDelta(int grade, bool win, bool met, int bigPlays) =>
            Clamp((int)Math.Round((grade - 70) / 3.0, MidpointRounding.AwayFromZero) + (win ? 1 : 0) + (met ? 1 : 0) + Math.Min(2, Math.Max(0, bigPlays)), -6, 8);

        /// <summary>Fans from one game: big plays and big games bring them; wins keep them.</summary>
        public static int FansDelta(int grade, bool win, int bigPlays) => Math.Max(0, bigPlays) * 2 + (win ? 1 : 0) + (grade >= 90 ? 2 : 0);

        /// <summary>Everything the Rise layer adds after one of your games (called by CareerRules.RecordGame).</summary>
        internal static void AfterGame(CareerSave save, GameOutcome o, StatLine stats, int today, SimRandom r)
        {
            int before = RoleIndex(save.Trust);
            o.TrustDelta = TrustDelta(o.Grade, o.Win, o.Met, o.BigPlays);
            save.Trust = Clamp(save.Trust + o.TrustDelta, 0, 100);
            o.Trust = save.Trust;
            int after = RoleIndex(save.Trust);
            o.Role = Roles[after]; o.RoleUp = after > before; o.RoleDown = after < before;
            o.FansDelta = FansDelta(o.Grade, o.Win, o.BigPlays);
            // the daily challenge: once a day, a point and a few fans, nothing lost for missing it
            if (today > 0)
            {
                o.Daily = DailyFor(today, save.Player.Pos);
                if (save.DailyDone != today && CareerRules.ChallengeMet(o.Daily, stats))
                {
                    o.DailyMet = true; save.DailyDone = today; save.Dailies++;
                    o.DevPoints += 1; save.Dev.Bank += 1; save.Dev.Earned += 1; o.FansDelta += 2;
                }
            }
            save.Fans = Clamp(save.Fans + o.FansDelta, 0, 100);
            if (Legacy(save) >= HallOfFame) CareerRules.Achieve(save, "hall_of_fame", "Hall of Fame");
            save.Story = PickStory(save, o, r);
            save.HasStory = save.Story != null;
            if (save.Story == null) save.Story = new StoryBeat();
        }

        // ------------------------------------------------------------------ daily challenge

        /// <summary>Today's daily challenge (from the date, yyyymmdd): one of your position's game goals, a little easier.</summary>
        public static Challenge DailyFor(int day, CareerPos pos)
        {
            var all = CareerRules.Challenges(pos);
            uint h = 2166136261u; foreach (char c in day.ToString()) h = (h ^ c) * 16777619u;
            var b = all[(int)(h % (uint)all.Length)];
            int min = Math.Max(1, (int)Math.Ceiling(b.Min * 0.6));
            string text = min == b.Min ? b.Text : b.Text.Replace(b.Min.ToString(), min.ToString());
            return new Challenge { Id = "daily_" + day, Text = text, Stat = b.Stat, Min = min };
        }

        public static bool DailyDoneToday(CareerSave save, int today) => today > 0 && save.DailyDone == today;

        // ------------------------------------------------------------------ story moments

        static StoryBeat Beat(string id, string text, string a, string ae, int at, int af, int ad, string b, string be, int bt, int bf, int bd) =>
            new StoryBeat { Id = id, Text = text, ALabel = a, AEffect = ae, ATrust = at, AFans = af, ADev = ad, BLabel = b, BEffect = be, BTrust = bt, BFans = bf, BDev = bd };

        /// <summary>One story moment for the game just played, picked from what happened. Null when the season just ended (the season card is the moment).</summary>
        public static StoryBeat PickStory(CareerSave save, GameOutcome o, SimRandom r)
        {
            if (o.SeasonOver) return null;
            CareerStory.Cast(save);
            var arc = CareerStory.ArcBeat(save, o);
            if (arc != null) return arc;
            var pool = new List<StoryBeat>();
            var ng = CareerRules.Next(save);
            if (ng != null && ng.Kind != "regular")
                pool.Add(Beat("media_day", "Playoff week. The media room is packed and they want you.",
                    "Embrace the spotlight", "+6 FANS", 0, 6, 0, "Skip it and study film", "+3 TRUST", 3, 0, 0));
            if (o.Win && o.Grade >= 85)
                pool.Add(Beat("big_game", "Reporters crowd your locker after a big game.",
                    "Credit your teammates", "+3 TRUST", 3, 0, 0, "Tell them you're the best here", "+6 FANS, -1 TRUST", -1, 6, 0));
            if (!o.Win && o.Grade >= 75)
                pool.Add(Beat("good_loss", "You played well, but it was a loss. Coach asks what went wrong.",
                    "Own your part", "+3 TRUST", 3, 0, 0, "Blame the game plan", "+4 FANS, -3 TRUST", -3, 4, 0));
            if (o.Grade < 65)
                pool.Add(Beat("rough_day", "A rough day. A veteran offers to stay late and work with you.",
                    "Stay late", "+1 SKILL POINT, +1 TRUST", 1, 0, 1, "Post a confident message to fans", "+3 FANS", 0, 3, 0));
            if (o.Met)
                pool.Add(Beat("highlight", "Your highlight is all over the local sports shows.",
                    "Thank the fans", "+4 FANS", 0, 4, 0, "Back to work tomorrow", "+1 SKILL POINT", 0, 0, 1));
            if (ng != null)
            {
                var st = CareerRules.Standings(save.League);
                if (st.Count > 0 && st[0].Id == ng.Opp)
                    pool.Add(Beat("rival", "Next week's opponent, top of the table, says you're overrated.",
                        "Let your play talk", "+2 TRUST", 2, 0, 0, "Fire back online", "+6 FANS, -2 TRUST", -2, 6, 0));
            }
            if (o.Win)
                pool.Add(Beat("loud_room", "The locker room is loud after the win.",
                    "Lead the celebration", "+3 FANS, +1 TRUST", 1, 3, 0, "Keep it calm, next week matters", "+3 TRUST", 3, 0, 0));
            else
                pool.Add(Beat("quiet_bus", "A quiet ride home after the loss.",
                    "Speak up to the team", "+2 TRUST", 2, 0, 0, "Put in extra film work", "+1 SKILL POINT", 0, 0, 1));
            // the most specific moments come first; a little variety between the top two
            int pick = pool.Count > 1 && r.Next() < 0.35 ? 1 : 0;
            CareerStory.Voice(save, pool[pick]);
            return pool[pick];
        }

        /// <summary>Answer the waiting story moment: 0 or 1 for a choice, -1 to skip it. Returns the effect text.</summary>
        public static string ApplyStory(CareerSave save, int choice)
        {
            if (!save.HasStory) return null;
            var b = save.Story;
            save.HasStory = false;
            if (choice < 0) return "SKIPPED";
            CareerStory.Answered(save, b, choice);
            int t = choice == 0 ? b.ATrust : b.BTrust, f = choice == 0 ? b.AFans : b.BFans, d = choice == 0 ? b.ADev : b.BDev;
            save.Trust = Clamp(save.Trust + t, 0, 100);
            save.Fans = Clamp(save.Fans + f, 0, 100);
            if (d > 0) { save.Dev.Bank += d; save.Dev.Earned += d; }
            return choice == 0 ? b.AEffect : b.BEffect;
        }

        // ------------------------------------------------------------------ promotion offers

        /// <summary>
        /// A promotion brings offers from clubs a tier up: one, plus one for a strong season grade, one for a title
        /// and one for a big following (at most three). In the pro tier the offers are League teams.
        /// </summary>
        internal static void MakeOffers(CareerSave save, int seasonGrade, bool champ)
        {
            int up = Math.Min(CareerRules.Tiers.Length - 1, save.TierNo + 1);
            var T = CareerRules.Tiers[save.TierNo];
            int n = 1 + (seasonGrade >= T.MinGrade + 8 ? 1 : 0) + (champ ? 1 : 0) + (save.Fans >= 40 ? 1 : 0);
            n = Math.Min(3, n);
            int count = CareerRules.Tiers[up].Clubs != null ? CareerRules.Tiers[up].Clubs.Length : League.Teams.Length;
            var r = new SimRandom(unchecked(save.Seed * 131u + (uint)save.Season * 17u + (uint)up));
            var ids = new List<int>(); for (int i = 0; i < count; i++) ids.Add(i);
            // the pro team picked at the start is always among the pro offers
            if (CareerRules.Tiers[up].Clubs == null) { ids.Remove(save.ProTeam); save.Offers.Add(save.ProTeam); }
            while (save.Offers.Count < n && ids.Count > 0)
            {
                int k = (int)Math.Floor(r.Next() * ids.Count);
                save.Offers.Add(ids[k]); ids.RemoveAt(k);
            }
        }

        /// <summary>The club an offer is from: its name, and the League team index for pro offers (-1 otherwise).</summary>
        public static (string name, int leagueTeam) OfferClub(CareerSave save, int offer)
        {
            int up = Math.Min(CareerRules.Tiers.Length - 1, save.TierNo + 1);
            var clubs = CareerRules.Tiers[up].Clubs;
            if (clubs != null) return (clubs[offer], -1);
            var t = League.Teams[offer];
            return (t.City + " " + t.Name, offer);
        }

        /// <summary>Pick an offer: it moves to the front, and you sign there when the next season starts.</summary>
        public static bool ChooseOffer(CareerSave save, int offer)
        {
            int i = save.Offers.IndexOf(offer);
            if (i < 0) return false;
            save.Offers.RemoveAt(i); save.Offers.Insert(0, offer);
            return true;
        }

        internal static void Sign(CareerSave save, int offer)
        {
            if (CareerRules.Tiers[save.TierNo].Clubs == null) { save.ProTeam = offer; save.Club = 0; }
            else save.Club = offer;
        }

        // ------------------------------------------------------------------ Hall of Fame

        public const int HallOfFame = 100;

        /// <summary>
        /// Legacy points toward the Hall of Fame (100): good seasons, titles (worth more each tier up),
        /// promotions, pro seasons and achievements.
        /// </summary>
        public static int Legacy(CareerSave save)
        {
            int pts = 0;
            foreach (var h in save.History)
            {
                int tier = 0; for (int i = 0; i < CareerRules.Tiers.Length; i++) if (CareerRules.Tiers[i].Id == h.Tier) tier = i;
                pts += Math.Max(0, h.Grade - 65) / 3;
                if (h.Champion) pts += new[] { 3, 5, 8, 15 }[tier];
                if (h.Promoted) pts += 4;
                if (tier == CareerRules.Tiers.Length - 1) pts += 3;
            }
            pts += save.Achievements.Count;
            pts += CareerStory.AwardLegacy(save);
            return Math.Min(HallOfFame, pts);
        }
    }
}
