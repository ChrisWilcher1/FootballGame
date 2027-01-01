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
                    p.Start = UpgradeRules.StartOf(p.Pos, p.Base);
                    var special = UpgradeRules.SpecialtiesOf(p);
                    if (special == null) throw new FormatException($"'{p.Archetype}' is not a kind of {p.Pos}.");
                    foreach (var k in special) if (!p.Start.ContainsKey(k)) throw new FormatException($"no {k}, the specialty of a {p.Archetype}.");
                }
                catch (FormatException e) { throw new FormatException($"{p.Id} {p.Name}: {e.Message}"); }
                foreach (var a in p.Also)
                    if (a == p.Pos || Lineup.IsDefense(a) != Lineup.IsDefense(p.Pos)) throw new FormatException($"{p.Id} {p.Name}: can't also play {a}.");
                CheckKeys(p, p.Pos, book);
                foreach (var a in p.Also) CheckKeys(p, a, book);
                _byId[p.Id] = p;
            }
            foreach (OffenseStyle o in Enum.GetValues(typeof(OffenseStyle))) if (Find(First(file.Offense, o.ToString()).TightEnd)?.Pos != Position.TE) throw new FormatException($"The first players for {o} need a tight end.");
            foreach (DefenseStyle d in Enum.GetValues(typeof(DefenseStyle))) First(file.Defense, d.ToString());
        }

        /// <summary>A new owner's team, at the first step of setting it up.</summary>
        public FranchiseState NewTeam()
        {
            var s = new FranchiseState { Setup = SetupStep.Identity, OffenseStyle = OffenseStyle.Balanced, DefenseStyle = DefenseStyle.Balanced };
            s.GiveStart();
            DrawRoster(s);
            return s;
        }

        /// <summary>Gives the team the first players of its two styles, in place of the ones it has.</summary>
        public void DrawRoster(FranchiseState s)
        {
            var o = First(_file.Offense, s.OffenseStyle.ToString()); var d = First(_file.Defense, s.DefenseStyle.ToString());
            var ids = new List<string>(Lineup.Roster);
            ids.AddRange(o.Starters); ids.AddRange(d.Starters); ids.AddRange(o.Reserves); ids.AddRange(d.Reserves);
            s.Players = new OwnedPlayer[ids.Count]; s.Starters = new string[Lineup.TightEnd];
            for (int i = 0; i < ids.Count; i++)
            {
                s.Players[i] = new OwnedPlayer { OwnedId = "o" + (i + 1), TemplateId = ids[i] };
                if (i < s.Starters.Length) s.Starters[i] = s.Players[i].OwnedId;
            }
            AddTightEnd(s, o);
        }

        /// <summary>The first tight end's place on every team, so the phone and the server give an older team the same man.</summary>
        internal const string TightEndId = "te1";

        static void AddTightEnd(FranchiseState s, FirstPlayers offense)
        {
            Array.Resize(ref s.Players, s.Players.Length + 1); Array.Resize(ref s.Starters, Lineup.Starters);
            s.Players[s.Players.Length - 1] = new OwnedPlayer { OwnedId = TightEndId, TemplateId = offense.TightEnd };
            s.Starters[Lineup.TightEnd] = TightEndId;
        }

        /// <summary>Brings an older team up to date. One from before there were tight ends gets the one of the offense it began with.</summary>
        public void BringUpToDate(FranchiseState s)
        {
            s.BringUpToDate();
            if (s.Players == null || s.Starters?.Length != Lineup.TightEnd) return;
            var center = Array.Find(s.Players, p => p?.OwnedId == "o1");
            AddTightEnd(s, Array.Find(_file.Offense, f => f.Starters[0] == center?.TemplateId) ?? _file.Offense[0]);
        }

        static FirstPlayers First(FirstPlayers[] side, string style)
        {
            var f = side == null ? null : Array.Find(side, x => x.Style == style);
            if (f?.Starters?.Length != Lineup.PerSide || f.Reserves?.Length != FirstPlayers.ReservesPerSide) throw new FormatException($"The first players for {style} need {Lineup.PerSide} starters and {FirstPlayers.ReservesPerSide} reserves.");
            return f;
        }

        static void CheckKeys(PlayerTemplate p, Position job, IRatingBook book)
        {
            foreach (var k in book.KeyRatings(job)) if (!p.Start.ContainsKey(k)) throw new FormatException($"{p.Id} {p.Name}: no {k}, which counts at {job}.");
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
                if (kv.Length != 2 || !book.Knows(kv[0]) || !int.TryParse(kv[1], out int v) || v < 25 || v > 99 || r.ContainsKey(kv[0]))
                    throw new FormatException($"bad rating '{part.Trim()}' (a known name once, 25 to 99).");
                r[kv[0]] = v;
            }
            return r;
        }
    }
}
