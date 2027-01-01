using System;
using System.Text;

namespace FootballGame.Franchise
{
    /// <summary>What a team may be called and how it may look.</summary>
    public static class IdentityRules
    {
        public const int LongestCity = 14, LongestName = 12, Badges = 5;

        /// <summary>As typed, without spaces at the ends or two in a row.</summary>
        public static string Tidy(string text)
        {
            var b = new StringBuilder();
            foreach (char c in (text ?? "").Trim())
                if (!char.IsWhiteSpace(c)) b.Append(c);
                else if (b[b.Length - 1] != ' ') b.Append(' ');
            return b.ToString();
        }

        /// <summary>Null when this can be a team; otherwise what to change, in words for the screen.</summary>
        public static string Check(TeamIdentity id)
        {
            if (id.Name.Length < 2) return "Give your team a name of at least two letters.";
            if (id.Name.Length > LongestName) return $"The team name can have up to {LongestName} letters.";
            if (id.City.Length > LongestCity) return $"The city can have up to {LongestCity} letters.";
            if (!Plain(id.Name) || !Plain(id.City)) return "Use letters, numbers, spaces, hyphens and apostrophes.";
            if (!char.IsLetterOrDigit(id.Name[0])) return "Start the team name with a letter.";
            if (id.Badge < 0 || id.Badge >= Badges) return "Pick a badge.";
            if (!IsColor(id.Primary) || !IsColor(id.Secondary) || !IsColor(id.Accent)) return "Pick your colors.";
            return null;
        }

        static bool IsColor(int c) => c >= 0 && c <= 0xFFFFFF;
        /// <summary>Letters every font in the game has.</summary>
        static bool Plain(string s) => Array.TrueForAll(s.ToCharArray(), c => c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == ' ' || c == '-' || c == '\'');
    }
}
