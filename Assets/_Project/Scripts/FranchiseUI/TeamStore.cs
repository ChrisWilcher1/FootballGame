using System;
using System.IO;
using FootballGame.Franchise;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// The team on this phone: one JSON file and the save before it as a backup, apart from the career's. A save from a
    /// newer version of the game is left exactly as it is.
    /// </summary>
    public sealed class TeamStore : ITeamStore
    {
        readonly string _path;
        string Backup => _path + ".bak";

        public TeamStore(string path) { _path = path; }

        public LoadResult Load(Func<FranchiseState, bool> valid, out FranchiseState state)
        {
            state = null;
            bool found = false;
            foreach (var path in new[] { _path, Backup })
            {
                if (!File.Exists(path)) continue;
                found = true;
                try
                {
                    var s = JsonUtility.FromJson<FranchiseState>(File.ReadAllText(path));
                    if (s == null) continue;
                    if (s.Version > FranchiseState.CurrentVersion) return LoadResult.NewerVersion;
                    if (s.Version < 1 || !valid(s)) { Debug.LogWarning("Team save is not usable: " + path); continue; }
                    state = s;
                    return LoadResult.Ok;
                }
                catch (Exception e) when (e is ArgumentException || e is IOException) { Debug.LogWarning("Team save could not be read: " + e.Message); }
            }
            return found ? LoadResult.Damaged : LoadResult.Missing;
        }

        public void Save(FranchiseState state)
        {
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(state));
            if (File.Exists(_path)) { if (File.Exists(Backup)) File.Delete(Backup); File.Move(_path, Backup); }
            File.Move(tmp, _path);
        }

        public void SetAside()
        {
            foreach (var path in new[] { _path, Backup })
            {
                if (!File.Exists(path)) continue;
                var aside = path + ".damaged";
                if (File.Exists(aside)) File.Delete(aside);
                File.Move(path, aside);
            }
        }
    }

    /// <summary>What this phone knows about the team online, in a small file beside the team. Losing it only means asking the server again.</summary>
    public sealed class SyncNotesFile : ISyncNotesStore
    {
        readonly string _path;
        public SyncNotesFile(string path) { _path = path; }

        public SyncNotes Load()
        {
            try { if (File.Exists(_path)) return JsonUtility.FromJson<SyncNotes>(File.ReadAllText(_path)) ?? new SyncNotes(); }
            catch (Exception e) when (e is ArgumentException || e is IOException) { Debug.LogWarning("Team online notes could not be read: " + e.Message); }
            return new SyncNotes();
        }

        public void Save(SyncNotes notes) => File.WriteAllText(_path, JsonUtility.ToJson(notes));
    }
}
