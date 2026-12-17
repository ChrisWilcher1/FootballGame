using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using Unity.Services.CloudSave;
using UnityEngine;

namespace FootballGame.Online
{
    /// <summary>
    /// REPORT A PROBLEM, for real players (Dec 17, Chris: it has to work once the game is out). The report folder
    /// (screenshot, the game's tape, a note) is zipped and saved to Unity Cloud Save as a file on the player
    /// (free tier, the project's existing Unity Cloud link and the anonymous sign-in online play already uses).
    /// Reports that couldn't go (no signal) stay on the phone and go with the next report;
    /// a sent one is marked with "sent.txt". Developers read them in the Unity Cloud dashboard
    /// (Cloud Save > Player files) or with Tools/fetch_reports.sh.
    /// </summary>
    public static class ReportUploader
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => FootballGame.Game.OnlineSession.SendReport = Send;

        public static string Root => Path.Combine(Application.persistentDataPath, "Reports");

        /// <summary>Sends this report and any older unsent ones. True if this one went.</summary>
        public static async Task<bool> Send(string folder)
        {
            bool ok = await SendOne(folder);
            await SendPending();
            return ok;
        }

        /// <summary>Unsent reports from earlier (call on launch).</summary>
        public static async Task SendPending()
        {
            try
            {
                if (!Directory.Exists(Root)) return;
                foreach (var d in Directory.GetDirectories(Root))
                    if (!File.Exists(Path.Combine(d, "sent.txt"))) await SendOne(d);
            }
            catch (Exception e) { Debug.LogWarning("Report upload: " + e.Message); }
        }

        static async Task<bool> SendOne(string folder)
        {
            try
            {
                if (folder == null || !Directory.Exists(folder) || File.Exists(Path.Combine(folder, "sent.txt"))) return false;
                if (Application.internetReachability == NetworkReachability.NotReachable) return false;
                await AccountService.EnsureSignedIn();
                byte[] zip;
                using (var ms = new MemoryStream())
                {
                    using (var za = new ZipArchive(ms, ZipArchiveMode.Create, true))
                        foreach (var f in Directory.GetFiles(folder))
                        {
                            var e = za.CreateEntry(Path.GetFileName(f), System.IO.Compression.CompressionLevel.Optimal);
                            using (var s = e.Open()) { var b = File.ReadAllBytes(f); s.Write(b, 0, b.Length); }
                        }
                    zip = ms.ToArray();
                }
                string key = Path.GetFileName(folder).Replace('.', '_');   // report_yyyyMMdd_HHmmss
                await CloudSaveService.Instance.Files.Player.SaveAsync(key, zip);
                File.WriteAllText(Path.Combine(folder, "sent.txt"), DateTime.UtcNow.ToString("o") + "\n" + AccountService.PlayerId);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("Report upload failed: " + e.Message); return false; }
        }
    }
}
