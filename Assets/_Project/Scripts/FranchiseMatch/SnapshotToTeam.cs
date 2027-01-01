using System;
using FootballGame.Franchise;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.FranchiseMatch
{
    /// <summary>Turns the owner's team at kickoff into a team the match engine can play.</summary>
    public static class SnapshotToTeam
    {
        public static TeamStyle StyleOf(TeamIdentity id)
        {
            string city = (id.City ?? "").Trim(), name = (id.Name ?? "").Trim();
            if (city.Length == 0)
            {
                // "Your Team": the scoreboard shows the last word big and the rest above it
                int cut = name.LastIndexOf(' ');
                if (cut > 0) { city = name.Substring(0, cut); name = name.Substring(cut + 1); }
            }
            return new TeamStyle
            {
                City = city, Name = name, Abbr = AbbrOf(city.Length > 0 ? city : name), Mono = id.Mono, Shape = (LogoShape)id.Badge,
                Primary = (uint)id.Primary, Secondary = (uint)id.Secondary, Accent = (uint)id.Accent, Mask = (uint)id.Secondary
            };
        }

        /// <summary>The first three letters, for the scoreboard.</summary>
        static string AbbrOf(string name)
        {
            string letters = string.Concat(Array.FindAll(name.ToCharArray(), char.IsLetterOrDigit));
            return letters.Substring(0, Math.Min(3, letters.Length)).ToUpperInvariant();
        }

        /// <summary>A style leans the coach's picks through the scheme the engine already has for it.</summary>
        static OffScheme SchemeOf(OffenseStyle s) => s == OffenseStyle.PassHeavy ? OffScheme.AirRaid : s == OffenseStyle.RunHeavy ? OffScheme.Ground : OffScheme.Balanced;
        static DefScheme SchemeOf(DefenseStyle s) => s == DefenseStyle.Pressure ? DefScheme.Pressure : s == DefenseStyle.Coverage ? DefScheme.Zone : DefScheme.Balanced;

        /// <summary>A new playable team each time, always the same one. Throws FormatException when the snapshot is damaged.</summary>
        public static TeamInfo Build(RosterSnapshot s)
        {
            if (s?.Identity == null || s.Starters == null || s.Starters.Length != Lineup.Starters) throw new FormatException("The roster at kickoff is not complete.");
            var style = StyleOf(s.Identity);
            style.OffScheme = SchemeOf(s.OffenseStyle); style.DefScheme = SchemeOf(s.DefenseStyle);
            style.Overall = (int)Math.Round(s.Power, MidpointRounding.AwayFromZero);
            // the engine's own factory lays out the two units and gives each spot its usual body weight; the men are ours
            var t = RosterFactory.Make(style.City, style.Name, style.Abbr, style.Primary, style.Secondary, style.Overall, 1);
            t.Style = style;
            for (int i = 0; i < Lineup.Starters; i++)
            {
                var p = s.Starters[i];
                var spot = i < Lineup.PerSide ? t.Offense[i] : t.Defense[i - Lineup.PerSide];
                spot.Name = p.Name; spot.Number = p.Number;
                spot.Athlete.Ratings = Read(p.Ratings);
                spot.Overall = RosterFactory.PositionOverall(spot.Athlete.Ratings, spot.Group);
            }
            return t;
        }

        static PlayerRatings Read(string text)
        {
            var d = new PlayerRatings();
            foreach (var part in (text ?? "").Split(','))
            {
                var kv = part.Trim().Split(' ');
                if (kv.Length != 2 || !Enum.TryParse(kv[0], out Rating r) || !int.TryParse(kv[1], out int v)) throw new FormatException($"bad rating '{part}' at kickoff");
                d.Set(r, v);
            }
            return d;
        }
    }
}
