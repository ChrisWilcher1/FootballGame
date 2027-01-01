using System;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Career
{
    /// <summary>
    /// Turns a career league's clubs into playable teams: the pro tier uses the League's own teams and stadiums;
    /// the lower tiers get original club identities (colors and logo shape picked from the club's name, so they
    /// stay the same every season) and their own home grounds. Your created player is put into your club's
    /// lineup at his position, with his name, number and current ratings.
    /// </summary>
    public static class CareerTeams
    {
        // original two-color sets for the lower-tier clubs (primary, secondary, accent)
        static readonly uint[,] Palette =
        {
            { 0x1D3B6E, 0xD9A21B, 0xFFFFFF }, { 0x7A1F1F, 0xE6E6E6, 0x1A1A1A }, { 0x235E3A, 0xF2C94C, 0xFFFFFF },
            { 0x2B2B2F, 0xE5602A, 0xFFFFFF }, { 0x4A2C82, 0x9FD3E8, 0xFFFFFF }, { 0x0F5C73, 0xF08A24, 0xFFFFFF },
            { 0x8C2F39, 0x1F2A44, 0xF4E9D8 }, { 0x3C4B5C, 0xC5D86D, 0x111111 }, { 0x14213D, 0xFCA311, 0xE5E5E5 },
            { 0x5B3A29, 0xE8C07D, 0xFFFFFF }, { 0x006D5B, 0x101820, 0xFFFFFF }, { 0xB23A48, 0xF6F4F3, 0x2E2E2E },
            { 0x1B4965, 0x62B6CB, 0xFFFFFF }, { 0x6A040F, 0xFFBA08, 0xFFFFFF }, { 0x283618, 0xDDA15E, 0xFEFAE0 },
            { 0x3D348B, 0xF7B801, 0xFFFFFF },
        };

        static uint Hash(string s)
        {
            uint h = 2166136261u;
            foreach (char c in s ?? "") { h ^= c; h *= 16777619u; }
            return h;
        }

        /// <summary>"Capital City Kings" → ("Capital City", "Kings").</summary>
        public static (string City, string Name) Split(string club)
        {
            club = (club ?? "").Trim();
            int i = club.LastIndexOf(' ');
            return i <= 0 ? (club, club) : (club.Substring(0, i), club.Substring(i + 1));
        }

        public static TeamStyle StyleFor(LeagueSeason L, int clubId)
        {
            var c = L.Teams[clubId];
            if (c.LeagueTeam >= 0) return League.Teams[c.LeagueTeam];
            var (city, name) = Split(c.Name);
            uint h = Hash(c.Name);
            int k = (int)(h % (uint)Palette.GetLength(0));
            return new TeamStyle
            {
                City = city, Name = name, Abbr = c.Abbr, Mono = name.Substring(0, 1).ToUpperInvariant(),
                Primary = Palette[k, 0], Secondary = Palette[k, 1], Accent = Palette[k, 2],
                Shape = (LogoShape)((h >> 8) % 5u), DarkPants = ((h >> 12) & 3u) == 0, Mask = Palette[k, 1],
                Overall = c.Str,
                OffScheme = (OffScheme)((h >> 16) % 5u), DefScheme = (DefScheme)((h >> 19) % 4u),
            };
        }

        /// <summary>The club's home ground. Pro clubs play in their real (original) League stadiums.</summary>
        public static VenueStyle VenueFor(LeagueSeason L, int clubId)
        {
            var c = L.Teams[clubId];
            if (c.LeagueTeam >= 0) return Venues.ForTeam(c.LeagueTeam);
            var (city, _) = Split(c.Name);
            uint h = Hash(c.Name + "#venue");
            var st = StyleFor(L, clubId);
            int tier = L.Tier;
            var skies = new[] { SkyKind.Day, SkyKind.Night, SkyKind.Overcast, SkyKind.Dusk };
            var backs = new[] { Backdrop.Hills, Backdrop.Skyline, Backdrop.Hills, Backdrop.Water, Backdrop.Mesas };
            bool dome = tier >= 2 && ((h >> 4) % 4u) == 0;
            return new VenueStyle
            {
                Name = tier == 0 ? city + " Community Field" : tier == 1 ? city + " Stadium" : city + (dome ? " Dome" : " Coliseum"),
                Nick = tier == 0 ? city + " Field" : city,
                Capacity = tier == 0 ? 6000 + (int)(h % 6000u) : tier == 1 ? 18000 + (int)(h % 14000u) : 40000 + (int)(h % 20000u),
                Roof = dome ? RoofKind.Dome : RoofKind.Open,
                Bowl = ((h >> 9) & 1u) == 0 ? BowlKind.Bowl : BowlKind.Horseshoe,
                Sky = dome ? SkyKind.Night : skies[(h >> 2) % (uint)skies.Length],
                Backdrop = dome ? Backdrop.None : backs[(h >> 6) % (uint)backs.Length],
                Decks = tier == 0 ? 1 : tier == 1 ? (((h >> 11) & 1u) == 1 ? 2 : 1) : ((h >> 11) & 1u) == 1 ? 3 : 2,
                Turf = dome || tier == 0 && ((h >> 3) & 1u) == 1,
                Halo = dome,
                Seats = st.Primary, Concrete = 0x8C9097,
            };
        }

        /// <summary>A playable team for this club; yours carries your player at his position. seed is kept for callers and no
        /// longer changes the roster.</summary>
        public static TeamInfo Build(CareerSave save, int clubId, uint seed)
        {
            var L = save.League;
            var s = StyleFor(L, clubId);
            int ovr = L.Teams[clubId].LeagueTeam >= 0 ? s.Overall : L.Teams[clubId].Str;
            // the same players all season (Dec 18): the roster comes from the season and the club, not the game's seed,
            // so the ratings on the rosters page are the team you face
            uint rosterSeed = unchecked(L.Seed * 2654435761u + (uint)clubId * 40503u + (uint)save.TierNo * 7919u + 17u);
            var t = RosterFactory.Make(s.City, s.Name, s.Abbr, s.Primary, s.Secondary, ovr, rosterSeed);
            t.Style = s;
            if (L.Teams[clubId].Me) PutPlayer(save, t);
            else
            {
                // the week card's star at your matchup is really on the field (C3)
                var (star, _, _) = CareerStory.OppStar(save, clubId);
                var (def, slot) = CareerStory.MatchupSlot(save.Player.Pos);
                var spot = def ? t.Defense[slot] : t.Offense[slot];
                spot.Name = star;
            }
            return t;
        }

        /// <summary>Your roster spot in a team built by <see cref="Build"/>.</summary>
        public static RosterSpot MySpot(CareerSave save, TeamInfo t)
        {
            int slot = CareerRules.Slot(save.Player.Pos);
            return CareerRules.IsDefense(save.Player.Pos) ? t.Defense[slot] : t.Offense[slot];
        }

        static void PutPlayer(CareerSave save, TeamInfo t)
        {
            var p = save.Player;
            var spot = MySpot(save, t);
            spot.Name = (p.First + " " + p.Last).Trim();
            spot.Number = p.Number;
            if (p.Weight > 0) spot.Athlete.Weight = CareerBody.Mass(p);   // Dec 21: your build (older saves keep the slot's usual weight)
            foreach (var k in CareerRules.KeyRatings(p.Pos))
            {
                int? v = CareerRules.RatingOf(save, k);
                if (v.HasValue) spot.Athlete.Ratings.Set(k, v.Value);
            }
            CareerStory.ApplyAbility(save, spot.Athlete.Ratings);   // your signature ability (C6)
            if (p.Pos == CareerPos.TE) t.TightEnd = spot;   // you are the tight end, so nobody comes in for you
            // nobody else on the team wears your number
            if (t.TightEnd != null && t.TightEnd != spot && t.TightEnd.Number == p.Number) t.TightEnd.Number = 87;
            foreach (var other in t.Offense) if (other != spot && other.Number == p.Number) other.Number = other.Number == 99 ? 98 : other.Number + 1;
            foreach (var other in t.Defense) if (other != spot && other.Number == p.Number) other.Number = other.Number == 99 ? 98 : other.Number + 1;
        }

        /// <summary>The created player's display name, e.g. "J. CARTER #12".</summary>
        public static string Tag(CreatedPlayer p) =>
            ((string.IsNullOrEmpty(p.First) ? "" : p.First.Substring(0, 1) + ". ") + p.Last).ToUpperInvariant() + "  #" + p.Number;
    }
}
