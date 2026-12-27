using System.Text;

namespace FootballGame.Game.Menu
{
    /// <summary>
    /// The game's rules, connections and accounts report in capitals ("BALL SECURITY", "CONNECTED · CHECKING THE LINE").
    /// The menus write lines in ordinary sentences and keep capitals for names and buttons, so those go through here.
    /// </summary>
    public static class MenuWords
    {
        // written their own way wherever they turn up; several words before the single ones
        static readonly string[] Own =
        {
            "Wi-Fi", "iPhone", "iPad", "Game Center", "Apple", "Google", "Facebook", "Unity", "TDs", "TD", "QB", "RB", "WR", "TE", "LB", "CB", "DL", "MVP", "INT", "ID", "I",
            "OVR", "Hall of Fame",
        };

        /// <summary>One or more sentences from a line in capitals; a line that has small letters already keeps them.</summary>
        public static string Plain(string line)
        {
            if (string.IsNullOrEmpty(line)) return "";
            line = line.Replace("  ·  ", ". ").Replace(" · ", ". ");
            foreach (char c in line) if (char.IsLower(c)) return line;
            var s = new StringBuilder(line.ToLowerInvariant());
            bool start = true;
            for (int i = 0; i < s.Length; i++)
            {
                if (start && char.IsLetterOrDigit(s[i])) { s[i] = char.ToUpperInvariant(s[i]); start = false; }
                else if ((s[i] == '.' || s[i] == '!' || s[i] == '?' || s[i] == '\n') && (i + 1 == s.Length || char.IsWhiteSpace(s[i + 1]) || s[i] == '\n')) start = true;
            }
            string low = s.ToString();
            foreach (var word in Own)
            {
                string find = word.ToLowerInvariant();
                for (int at = Find(low, find, 0); at >= 0; at = Find(low, find, at + find.Length))
                    for (int i = 0; i < word.Length; i++) s[at + i] = word[i];
            }
            return s.ToString();
        }

        /// <summary>The same, to go on in the middle of a sentence.</summary>
        public static string Inside(string line)
        {
            string s = Plain(line);
            // "TD passes" keeps its capitals, "Speed" does not
            return s.Length > 1 && char.IsUpper(s[0]) && char.IsLower(s[1]) ? char.ToLowerInvariant(s[0]) + s.Substring(1) : s;
        }

        /// <summary>A player's numbers from a box score: "6, 2 SACK" is "6, 2 sacks", "20/31, 180 YDS" has its yards written out.</summary>
        public static string Numbers(string line)
        {
            string s = Plain(line).Replace(" yds", " yards");
            return System.Text.RegularExpressions.Regex.Replace(s, @"\b(\d+) sack\b", m => m.Groups[1].Value == "1" ? m.Value : m.Value + "s");
        }

        static int Find(string text, string word, int from)
        {
            for (int at = text.IndexOf(word, from, System.StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(word, at + 1, System.StringComparison.OrdinalIgnoreCase))
                if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (at + word.Length == text.Length || !char.IsLetterOrDigit(text[at + word.Length]))) return at;
            return -1;
        }
    }
}
