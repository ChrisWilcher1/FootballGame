using System;
using System.Collections.Generic;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>One game's box score for one player. Field names are what the grade and challenges read.</summary>
    [Serializable]
    public sealed class StatLine
    {
        // passing
        public int Att, Comp, PassYd, PassTd, Int, Sacked;
        // rushing and receiving
        public int Car, RushYd, RushTd, Tgt, Rec, RecYd, RecTd, Drop, Fum;
        // defense
        public int Tkl, Miss, Sack, Tfl, Pbu, DefInt, FF, DefTd, Allowed, Targeted;

        public void Add(StatLine s)
        {
            if (s == null) return;
            Att += s.Att; Comp += s.Comp; PassYd += s.PassYd; PassTd += s.PassTd; Int += s.Int; Sacked += s.Sacked;
            Car += s.Car; RushYd += s.RushYd; RushTd += s.RushTd; Tgt += s.Tgt; Rec += s.Rec; RecYd += s.RecYd; RecTd += s.RecTd; Drop += s.Drop; Fum += s.Fum;
            Tkl += s.Tkl; Miss += s.Miss; Sack += s.Sack; Tfl += s.Tfl; Pbu += s.Pbu; DefInt += s.DefInt; FF += s.FF; DefTd += s.DefTd; Allowed += s.Allowed; Targeted += s.Targeted;
        }

        public StatLine Clone() { var c = new StatLine(); c.Add(this); return c; }

        // derived totals the challenges use
        public int Tds => RushTd + RecTd;
        public int Scrimmage => RushYd + RecYd;
        public int Disrupt => Sack + Tfl;
        public int Takeaways => DefInt + FF;

        /// <summary>A stat by its key (the names challenges and records use).</summary>
        public int Get(string key)
        {
            switch (key)
            {
                case "att": return Att; case "comp": return Comp; case "pyd": return PassYd; case "ptd": return PassTd; case "int": return Int; case "sacked": return Sacked;
                case "car": return Car; case "ryd": return RushYd; case "rtd": return RushTd; case "tgt": return Tgt; case "rec": return Rec; case "recyd": return RecYd;
                case "rectd": return RecTd; case "drop": return Drop; case "fum": return Fum;
                case "tkl": return Tkl; case "miss": return Miss; case "sack": return Sack; case "tfl": return Tfl; case "pbu": return Pbu; case "dint": return DefInt;
                case "ff": return FF; case "dtd": return DefTd;
                case "tds": return Tds; case "scrim": return Scrimmage; case "disrupt": return Disrupt; case "take": return Takeaways;
                default: return 0;
            }
        }

        public static readonly string[] RecordKeys = { "pyd", "ptd", "comp", "ryd", "rtd", "rec", "recyd", "rectd", "tkl", "sack", "tfl", "pbu", "dint", "ff" };
    }

    /// <summary>
    /// Dec 18: one team's game-level numbers for the final stats screen: points by period (1st half, 2nd half,
    /// overtime), first downs, 3rd and 4th down tries, offensive plays and time of possession (game-clock seconds
    /// while it had the ball). Kick plays and tries are left out, as in the player lines.
    /// </summary>
    public sealed class TeamTotals
    {
        public readonly int[] Pts = new int[3];
        public int FirstDowns, ThirdAtt, ThirdConv, FourthAtt, FourthConv, Plays;
        public double Top;
    }

    /// <summary>
    /// The match's box score: one <see cref="StatLine"/> per roster spot, filled in as plays happen (passing,
    /// rushing, receiving, tackles, sacks, takeaways). Kick plays and tries are left out. Career mode reads the
    /// created player's line from here after the game.
    /// </summary>
    public sealed class MatchStats
    {
        readonly Dictionary<RosterSpot, StatLine> _lines = new Dictionary<RosterSpot, StatLine>();

        public StatLine For(RosterSpot s)
        {
            if (s == null) return new StatLine();
            if (!_lines.TryGetValue(s, out var l)) { l = new StatLine(); _lines[s] = l; }
            return l;
        }

        public IEnumerable<KeyValuePair<RosterSpot, StatLine>> All => _lines;

        readonly Dictionary<RosterSpot, WorkLine> _work = new Dictionary<RosterSpot, WorkLine>();

        /// <summary>His blocks, pressures and the rest that the box score leaves out.</summary>
        public WorkLine WorkOf(RosterSpot s)
        {
            if (s == null) return new WorkLine();
            if (!_work.TryGetValue(s, out var w)) { w = new WorkLine(); _work[s] = w; }
            return w;
        }
    }
}
