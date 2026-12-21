using System;
using System.Collections.Generic;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Recorded sound and commentary, loaded from Resources/Audio/bank.json (generated from the audio
    /// manifest): each entry names a clip under Resources by key. Sound effects are grouped by key
    /// (hit_tackle, crowd_td_roar, ...); commentary lines by voice and event (pbp/SNAP, color/TOUCHDOWN!).
    /// When the bank is missing everything falls back to the synthesized sounds.
    /// </summary>
    public sealed class AudioBank
    {
        [Serializable] public class LineEntry { public string voice, @event, clip, text; }
        [Serializable] public class SfxEntry { public string key, clip; }
        [Serializable] public class Root { public LineEntry[] lines; public SfxEntry[] sfx; }

        readonly Dictionary<string, List<AudioClip>> _sfx = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, List<(AudioClip clip, string text)>> _lines = new Dictionary<string, List<(AudioClip, string)>>();
        readonly Dictionary<string, int> _last = new Dictionary<string, int>();
        readonly System.Random _rng = new System.Random();

        public bool HasCommentary => _lines.Count > 0;

        public static AudioBank Load()
        {
            var bank = new AudioBank();
            bank.Add("Audio/bank");
            bank.Add("Audio/players");     // players' touchdown lines (voice player_<name>, event = celebration)
            bank.Add("Audio/kicks");       // kickoff, punt, field goal and return calls
            bank.Add("Audio/mercy");       // Dec 21: the mercy rule ends the game (pbp, color, PA)
            Debug.Log($"[FootballGame] audio bank: {bank._sfx.Count} sound groups, {bank._lines.Count} commentary events");
            return bank;
        }

        void Add(string resource)
        {
            var bank = this;
            var ta = Resources.Load<TextAsset>(resource);
            if (ta == null) return;
            Root root;
            try { root = JsonUtility.FromJson<Root>(ta.text); }
            catch (Exception e) { Debug.LogWarning("[FootballGame] audio bank unreadable: " + e.Message); return; }
            if (root.sfx != null)
                foreach (var s in root.sfx)
                {
                    var clip = Resources.Load<AudioClip>(s.clip);
                    if (clip == null) continue;
                    if (!bank._sfx.TryGetValue(s.key, out var list)) bank._sfx[s.key] = list = new List<AudioClip>();
                    list.Add(clip);
                }
            if (root.lines != null)
                foreach (var l in root.lines)
                {
                    var key = l.voice + "/" + l.@event;
                    if (!bank._lines.TryGetValue(key, out var list)) bank._lines[key] = list = new List<(AudioClip, string)>();
                    list.Add((null, l.clip + "\n" + l.text));   // clips load lazily
                }
        }

        public bool HasSfx(string key) => _sfx.ContainsKey(key);
        public bool HasLine(string voice, string ev) => _lines.ContainsKey(voice + "/" + ev);

        /// <summary>A random take for a sound group, never the same one twice in a row.</summary>
        public AudioClip Sfx(string key)
        {
            if (!_sfx.TryGetValue(key, out var list) || list.Count == 0) return null;
            return list[Pick(key, list.Count)];
        }

        /// <summary>A commentary line for voice/event (loaded on first use), avoiding the last one picked.</summary>
        public AudioClip Line(string voice, string ev, out string text)
        {
            text = null;
            var key = voice + "/" + ev;
            if (!_lines.TryGetValue(key, out var list) || list.Count == 0) return null;
            int i = Pick(key, list.Count);
            var (clip, packed) = list[i];
            var parts = packed.Split('\n');
            text = parts.Length > 1 ? parts[1] : null;
            if (clip == null)
            {
                clip = Resources.Load<AudioClip>(parts[0]);
                list[i] = (clip, packed);
            }
            return clip;
        }

        int Pick(string key, int n)
        {
            if (n == 1) return 0;
            _last.TryGetValue(key, out int last);
            int i = _rng.Next(n - 1);
            if (i >= last) i++;
            _last[key] = i;
            return i;
        }
    }
}
