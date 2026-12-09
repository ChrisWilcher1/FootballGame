using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The broadcast booth: a play-by-play voice that calls the action, an analyst who adds color after the
    /// bigger moments, and the stadium PA. Lines never talk over each other: a bigger moment cuts off a smaller
    /// call, a smaller one waits (or is dropped if it goes stale), routine calls have a cooldown, and the analyst
    /// only follows up when the play-by-play line has finished. Clips come from <see cref="AudioBank"/>.
    /// </summary>
    public sealed class Commentary : MonoBehaviour
    {
        AudioBank _bank;
        AudioSource _booth, _pa;
        int _curPrio = -1;
        float _routineCd, _colorCd;
        // one pending line
        string _qVoice, _qEvent; int _qPrio = -1; float _qAge;
        string _followEvent; float _followDelay = -1;

        public bool Speaking => _booth != null && _booth.isPlaying;
        /// <summary>Subtitle of the line being spoken (for a captions option later).</summary>
        public string Caption { get; private set; }

        public void Init(AudioBank bank)
        {
            _bank = bank;
            _booth = gameObject.AddComponent<AudioSource>();
            _booth.playOnAwake = false; _booth.volume = 1f; _booth.priority = 0;
            _pa = gameObject.AddComponent<AudioSource>();
            _pa.playOnAwake = false; _pa.volume = 0.7f;
            // the PA is in the stadium: a touch of "room" via a slightly lower pitch and level
            _pa.pitch = 0.98f;
        }

        /// <summary>
        /// Call an event. prio: 0 routine (snap), 1 normal, 2 notable, 3 big, 4 huge, 5 game-changing.
        /// color: chance the analyst follows up. chance: chance the play-by-play speaks at all.
        /// </summary>
        public void Call(string ev, int prio, float color = 0f, float chance = 1f)
        {
            if (_bank == null || !_bank.HasCommentary) return;
            if (Random.value > chance) return;
            if (prio == 0 && _routineCd > 0) return;
            if (!_bank.HasLine("pbp", ev))
            {
                if (_bank.HasLine("color", ev)) Enqueue("color", ev, prio);
                return;
            }
            if (Speaking)
            {
                if (prio >= _curPrio + 2 || (prio >= 4 && prio > _curPrio)) { _booth.Stop(); Play("pbp", ev, prio); }
                else if (prio > _qPrio) Enqueue("pbp", ev, prio);
            }
            else Play("pbp", ev, prio);
            if (color > 0f && Random.value < color && _bank.HasLine("color", ev)) { _followEvent = ev; _followDelay = 0.45f; }
            else if (prio >= 3) { _followEvent = null; }
        }

        /// <summary>The analyst alone (a situational thought between plays).</summary>
        public void Color(string ev, float chance = 1f)
        {
            if (_bank == null || _colorCd > 0 || Random.value > chance || !_bank.HasLine("color", ev)) return;
            if (Speaking) { Enqueue("color", ev, 1); return; }
            Play("color", ev, 1);
            _colorCd = 8f;
        }

        /// <summary>The stadium announcer (independent of the booth).</summary>
        public void PA(string ev, float chance = 1f)
        {
            if (_bank == null || Random.value > chance || _pa.isPlaying) return;
            var clip = _bank.Line("pa", ev, out _);
            if (clip != null) _pa.PlayOneShot(clip);
        }

        void Enqueue(string voice, string ev, int prio) { _qVoice = voice; _qEvent = ev; _qPrio = prio; _qAge = 0f; }

        void Play(string voice, string ev, int prio)
        {
            var clip = _bank.Line(voice, ev, out var text);
            if (clip == null) return;
            _booth.clip = clip;
            _booth.Play();
            _curPrio = prio;
            Caption = text;
            if (prio == 0) _routineCd = 7f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _routineCd -= dt; _colorCd -= dt;
            if (Speaking) return;
            _curPrio = -1;
            if (_followEvent != null)
            {
                _followDelay -= dt;
                if (_followDelay <= 0f) { Play("color", _followEvent, 2); _followEvent = null; _colorCd = 6f; return; }
            }
            if (_qPrio >= 0)
            {
                _qAge += dt;
                // stale routine calls are dropped; big moments are always heard
                if (_qAge < (_qPrio >= 3 ? 4f : 1.2f)) Play(_qVoice, _qEvent, _qPrio);
                _qPrio = -1;
            }
        }
    }
}
