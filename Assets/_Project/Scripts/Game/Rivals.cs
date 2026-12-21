using System;
using System.Collections.Generic;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Who this player is online (a name friends see, a private id that keeps the records straight when someone
    /// changes their name) and how they've done: a lifetime record against every friend they've played with a code,
    /// and one record for quick matches against strangers. Kept on this phone.
    /// </summary>
    public static class Rivals
    {
        public const int NameMax = 12, Keep = 50;
        const string NameKey = "fg.online.name", IdKey = "fg.online.id", ListKey = "fg.online.rivals";

        [Serializable]
        public sealed class Rival
        {
            public string Id = "", Name = "";
            public int W, L, T;
            /// <summary>Wins in a row (positive) or losses in a row (negative).</summary>
            public int Streak;
            /// <summary>The last game: this phone's points, then theirs.</summary>
            public int LastMine, LastTheirs;
            public int Games => W + L + T;

            public void Add(int result, int mine, int theirs)
            {
                if (result > 0) { W++; Streak = Streak > 0 ? Streak + 1 : 1; }
                else if (result < 0) { L++; Streak = Streak < 0 ? Streak - 1 : -1; }
                else { T++; Streak = 0; }
                LastMine = mine; LastTheirs = theirs;
            }
        }

        [Serializable]
        public sealed class Book
        {
            public List<Rival> List = new List<Rival>();   // the last one played comes first
            public Rival Quick = new Rival();
        }

        static Book _book;
        public static Book All
        {
            get
            {
                if (_book != null) return _book;
                try { _book = JsonUtility.FromJson<Book>(PlayerPrefs.GetString(ListKey, "")); } catch { }
                _book = _book ?? new Book();
                _book.List = _book.List ?? new List<Rival>(); _book.Quick = _book.Quick ?? new Rival();
                return _book;
            }
        }

        static void Save() { PlayerPrefs.SetString(ListKey, JsonUtility.ToJson(All)); PlayerPrefs.Save(); }

        /// <summary>Read the saved book again (tests).</summary>
        public static void Reload() => _book = null;

        /// <summary>The name friends see; empty until the player types one.</summary>
        public static string MyName
        {
            get => CleanName(PlayerPrefs.GetString(NameKey, ""));
            set { PlayerPrefs.SetString(NameKey, CleanName(value)); PlayerPrefs.Save(); }
        }

        public static ulong MyId
        {
            get
            {
                if (ulong.TryParse(PlayerPrefs.GetString(IdKey, ""), out var id) && id != 0) return id;
                id = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0) | 1;
                PlayerPrefs.SetString(IdKey, id.ToString()); PlayerPrefs.Save();
                return id;
            }
        }

        /// <summary>Capital letters, digits and single spaces, at most <see cref="NameMax"/>: what the name labels can show. Names from other phones go through it too.</summary>
        public static string CleanName(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in s ?? "")
            {
                if (sb.Length == NameMax) break;
                char c = char.ToUpperInvariant(ch);
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(c);
            }
            return sb.ToString().TrimEnd();
        }

        public static Rival Find(ulong id)
        {
            string k = id.ToString();
            return id == 0 ? null : All.List.Find(r => r.Id == k);
        }

        /// <summary>A finished game against a friend: result 1 won, -1 lost, 0 tied.</summary>
        public static void Record(ulong id, string name, int result, int mine, int theirs)
        {
            if (id == 0) return;
            var r = Find(id) ?? new Rival { Id = id.ToString() };
            name = CleanName(name);
            if (name.Length > 0 || r.Name.Length == 0) r.Name = name.Length > 0 ? name : "FRIEND";
            r.Add(result, mine, theirs);
            All.List.Remove(r); All.List.Insert(0, r);
            if (All.List.Count > Keep) All.List.RemoveRange(Keep, All.List.Count - Keep);
            Save();
        }

        public static void RecordQuick(int result, int mine, int theirs) { All.Quick.Add(result, mine, theirs); Save(); }

        /// <summary>"YOU LEAD 5 - 3", "DAVE LEADS 3 - 5", "TIED 2 - 2".</summary>
        public static string Standing(Rival r)
        {
            string ties = r.T > 0 ? $" - {r.T}" : "";
            return r.W > r.L ? $"YOU LEAD {r.W} - {r.L}{ties}" : r.W < r.L ? $"{r.Name} LEADS {r.L} - {r.W}{ties}" : $"TIED {r.W} - {r.L}{ties}";
        }

        public static string StreakLine(Rival r) => r.Streak > 1 ? $"YOU'VE WON {r.Streak} IN A ROW" : r.Streak < -1 ? $"YOU'VE LOST {-r.Streak} IN A ROW" : null;

        /// <summary>The place two rivals meet without a code: the same on both phones, whoever taps first.</summary>
        public static string MeetKey(ulong a, ulong b)
        {
            ulong lo = Math.Min(a, b), hi = Math.Max(a, b), h = 14695981039346656037UL;
            unchecked
            {
                for (int i = 0; i < 8; i++) h = (h ^ (lo >> (i * 8) & 0xFF)) * 1099511628211UL;
                for (int i = 0; i < 8; i++) h = (h ^ (hi >> (i * 8) & 0xFF)) * 1099511628211UL;
            }
            return "rival-" + h.ToString("x16");
        }
    }
}
