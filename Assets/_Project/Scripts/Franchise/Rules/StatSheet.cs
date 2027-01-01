using System;
using System.Globalization;
using System.Text;

namespace FootballGame.Franchise
{
    /// <summary>What goals and mastery count. The order is how a sheet is written, so new ones go at the end.</summary>
    public enum Stat
    {
        Completions, PassYards, PassTds, Thrown, RushYards, RushTds, Catches, CatchYards, CatchTds,
        Tackles, Sacks, ForLoss, Breakups, Picks, Forced,
        PassHeld, RunHeld, Opened, Pressures, Stuffs, Broken, Moves, Contested, Scrambles
    }

    /// <summary>
    /// What a team's 15 starters did in one match, as text both phones send to the server. Both play the same match, so
    /// both write the same two sheets, and the server believes a sheet only when it gets it from both.
    /// </summary>
    public static class StatSheet
    {
        public static readonly int Stats = Enum.GetValues(typeof(Stat)).Length;
        public const int Longest = 1500;

        /// <summary>A line for each starting spot (<see cref="Lineup"/>), zeros left out: "12,140,,1;..."</summary>
        public static string Write(int[][] lines)
        {
            var b = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) b.Append(';');
                int last = Array.FindLastIndex(lines[i], v => v != 0);
                for (int k = 0; k <= last; k++) { if (k > 0) b.Append(','); if (lines[i][k] != 0) b.Append(lines[i][k].ToString(CultureInfo.InvariantCulture)); }
            }
            return b.ToString();
        }

        /// <summary>Null for anything that isn't a sheet.</summary>
        public static int[][] Read(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > Longest) return null;
            var men = text.Split(';');
            if (men.Length != Lineup.Starters) return null;
            var lines = new int[men.Length][];
            for (int i = 0; i < men.Length; i++)
            {
                lines[i] = new int[Stats];
                if (men[i].Length == 0) continue;
                var parts = men[i].Split(',');
                if (parts.Length > Stats) return null;
                for (int k = 0; k < parts.Length; k++)
                    if (parts[k].Length > 0 && (!int.TryParse(parts[k], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out lines[i][k]) || Math.Abs(lines[i][k]) > 2000)) return null;
            }
            return lines;
        }

        public static int Total(int[][] sheet, Stat s) { int n = 0; foreach (var l in sheet) n += l[(int)s]; return n; }
    }
}
