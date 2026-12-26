using System;
using System.Collections.Generic;

namespace FootballGame.Franchise
{
    /// <summary>The checked player catalog. A mistake in the file stops here with a message that names the player.</summary>
    public sealed class Catalog
    {
        readonly Dictionary<string, PlayerTemplate> _byId = new Dictionary<string, PlayerTemplate>();
        readonly CatalogFile _file;

        public IReadOnlyList<PlayerTemplate> Players => _file.Players;
        public PlayerTemplate Find(string id) => id != null && _byId.TryGetValue(id, out var t) ? t : null;

        public Catalog(CatalogFile file, IRatingBook book)
        {
            _file = file ?? throw new ArgumentNullException(nameof(file));
            if (file.Players == null) throw new FormatException("The catalog has no players.");
            foreach (var p in file.Players)
            {
                if (string.IsNullOrEmpty(p.Id) || _byId.ContainsKey(p.Id)) throw new FormatException($"Player '{p.Id}' {p.Name}: missing or repeated id.");
                try
                {
                    p.Pos = Parse<Position>(p.Position);
                    p.Tier = Parse<Rarity>(p.Rarity);
                    p.Also = string.IsNullOrWhiteSpace(p.AlsoPlays) ? new Position[0] : Array.ConvertAll(p.AlsoPlays.Split(','), Parse<Position>);
                    p.Base = ParseRatings(p.Ratings, book);
                }
                catch (FormatException e) { throw new FormatException($"{p.Id} {p.Name}: {e.Message}"); }
                foreach (var a in p.Also)
                    if (a == p.Pos || Lineup.IsDefense(a) != Lineup.IsDefense(p.Pos)) throw new FormatException($"{p.Id} {p.Name}: can't also play {a}.");
                CheckKeys(p, p.Pos, book);
                foreach (var a in p.Also) CheckKeys(p, a, book);
                _byId[p.Id] = p;
            }
            if (file.Starters?.Length != Lineup.Starters || file.Reserves?.Length != Lineup.Reserves) throw new FormatException("The first team needs 14 starters and 6 reserves.");
        }

        /// <summary>A new owner's team.</summary>
        public FranchiseState NewTeam()
        {
            var s = new FranchiseState { Players = new OwnedPlayer[Lineup.Roster], Starters = new string[Lineup.Starters] };
            for (int i = 0; i < Lineup.Roster; i++)
            {
                string t = i < Lineup.Starters ? _file.Starters[i] : _file.Reserves[i - Lineup.Starters];
                s.Players[i] = new OwnedPlayer { OwnedId = "o" + (i + 1), TemplateId = t };
                if (i < Lineup.Starters) s.Starters[i] = s.Players[i].OwnedId;
            }
            return s;
        }

        static void CheckKeys(PlayerTemplate p, Position job, IRatingBook book)
        {
            foreach (var k in book.KeyRatings(job)) if (!p.Base.ContainsKey(k)) throw new FormatException($"{p.Id} {p.Name}: no {k}, which counts at {job}.");
        }

        static T Parse<T>(string s) where T : struct
        {
            s = (s ?? "").Trim();
            if (Enum.IsDefined(typeof(T), s)) return (T)Enum.Parse(typeof(T), s);
            throw new FormatException($"'{s}' is not a {typeof(T).Name}.");
        }

        static Dictionary<string, int> ParseRatings(string text, IRatingBook book)
        {
            var r = new Dictionary<string, int>();
            foreach (var part in (text ?? "").Split(','))
            {
                var kv = part.Trim().Split(' ');
                if (kv.Length != 2 || !book.Knows(kv[0]) || !int.TryParse(kv[1], out int v) || v < 40 || v > 99 || r.ContainsKey(kv[0]))
                    throw new FormatException($"bad rating '{part.Trim()}' (a known name once, 40 to 99).");
                r[kv[0]] = v;
            }
            return r;
        }
    }
}
