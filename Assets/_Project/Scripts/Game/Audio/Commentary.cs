using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The broadcast booth and the stadium PA, paced like a real telecast: only one voice is ever heard at a
    /// time (play-by-play, analyst or PA, never over each other), lines leave breathing room after them,
    /// routine plays mostly go uncalled, at most one call per play unless something big happens, the analyst
    /// only follows the big moments, and the PA speaks rarely and only into silence.
    /// A bigger moment can cut off a smaller line; a smaller one waits briefly or is dropped.
    /// Clips come from <see cref="AudioBank"/>.
    /// </summary>
    public sealed class Commentary : MonoBehaviour
    {
        AudioBank _bank;
        AudioSource _booth, _pa, _field;
        int _curPrio = -1;
        float _now, _lastEnd = -99f, _quietUntil, _colorCd, _paCd;
        int _playLines;            // booth lines since the last snap
        bool _wasTalking;
        // one pending booth line
        string _qVoice, _qEvent; int _qPrio = -1; float _qAge;
        string _followEvent; float _followDelay = -1;
        // one pending PA line (waits for silence)
        string _paEvent; float _paAge;
        // the scorer's line: right after the touchdown call, before the analyst
        string _plVoice, _plEvent; float _plAge; bool _plWaitCall;

        /// <summary>Any voice (booth or PA) is talking: the crowd and field sounds dip under it.</summary>
        public bool Speaking => (_booth != null && _booth.isPlaying) || (_pa != null && _pa.isPlaying) || (_field != null && _field.isPlaying);
        public string Caption { get; private set; }

        public void Init(AudioBank bank)
        {
            _bank = bank;
            _booth = gameObject.AddComponent<AudioSource>();
            _booth.playOnAwake = false; _booth.volume = 1f; _booth.priority = 0;
            _pa = gameObject.AddComponent<AudioSource>();
            _pa.playOnAwake = false; _pa.volume = 0.6f; _pa.pitch = 0.98f;
            _field = gameObject.AddComponent<AudioSource>();
            _field.playOnAwake = false; _field.volume = 0.95f;
        }

        /// <summary>The scorer shouts his line once the touchdown call has finished, and before the analyst follows up.</summary>
        public void PlayerLine(string voice, string ev)
        {
            if (_bank == null || !_bank.HasLine(voice, ev)) return;
            _plVoice = voice; _plEvent = ev; _plAge = 0f;
            // only once the touchdown call has been heard (it may already be playing: it was called this same frame)
            _plWaitCall = !(_booth != null && _booth.isPlaying && _curPrio >= 5);
        }

        /// <summary>The bank has a line for this event in this voice (so a specific call can fall back to a general one).</summary>
        public bool Has(string voice, string ev) => _bank != null && _bank.HasLine(voice, ev);

        /// <summary>A new snap: the per-play line budget resets.</summary>
        public void NewPlay() { _playLines = 0; _followEvent = null; }

        /// <summary>
        /// Call an event. prio: 0 routine (snap), 1 normal, 2 notable, 3 big, 4 huge, 5 game-changing.
        /// color: chance the analyst follows up (big moments only). chance: chance the play-by-play speaks at all.
        /// </summary>
        public void Call(string ev, int prio, float color = 0f, float chance = 1f)
        {
            if (_bank == null || !_bank.HasCommentary) return;
            // the scorer's line is next: nothing else from the booth until he has said it
            if (_plEvent != null && !(_plWaitCall && prio >= 5)) return;
            if (Random.value > chance) return;
            if (!_bank.HasLine("pbp", ev)) { if (prio >= 2 && _bank.HasLine("color", ev)) Color(ev); return; }
            // small stuff stays quiet: one call per play, and room after the last line
            if (prio < 3)
            {
                if (_playLines >= 1) return;
                if (_now < _quietUntil) return;
                if (prio <= 1 && _now - _lastEnd < 6f) return;
            }
            if (_pa.isPlaying) { if (prio >= 4) _pa.Stop(); else { if (prio >= 2) Enqueue("pbp", ev, prio); return; } }
            if (_booth.isPlaying)
            {
                if (prio >= _curPrio + 2 || (prio >= 4 && prio > _curPrio)) { _booth.Stop(); GameplayLog.Note("cut:booth", Vector3.zero); Play("pbp", ev, prio); }
                else if (prio >= 2 && prio > _qPrio) Enqueue("pbp", ev, prio);
            }
            else Play("pbp", ev, prio);
            if (prio >= 3 && color > 0f && _colorCd <= 0f && Random.value < color && _bank.HasLine("color", ev)) { _followEvent = ev; _followDelay = 0.5f; }
        }

        /// <summary>The analyst alone (a situational thought between plays), only into a quiet moment.</summary>
        public void Color(string ev, float chance = 1f)
        {
            if (_bank == null || _colorCd > 0 || Random.value > chance || !_bank.HasLine("color", ev)) return;
            if (Speaking || _now < _quietUntil) return;
            Play("color", ev, 1);
            _colorCd = 25f;
        }

        /// <summary>The stadium announcer: rare, and only once the booth has finished.</summary>
        public void PA(string ev, float chance = 1f)
        {
            if (_bank == null || _paCd > 0 || Random.value > chance || !_bank.HasLine("pa", ev)) return;
            _paEvent = ev; _paAge = 0f;
        }

        void Enqueue(string voice, string ev, int prio) { _qVoice = voice; _qEvent = ev; _qPrio = prio; _qAge = 0f; }

        void Play(string voice, string ev, int prio)
        {
            var clip = _bank.Line(voice, ev, out var text);
            if (clip == null) return;
            _booth.clip = clip;
            _booth.Play();
            GameplayLog.Note("say:" + voice + ":" + ev, Vector3.zero);
            _curPrio = prio;
            Caption = text;
            if (voice == "pbp") _playLines++;
            if (voice == "pbp" && prio >= 5) _plWaitCall = false;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _now += dt; _colorCd -= dt; _paCd -= dt;
            bool talking = Speaking;
            if (_wasTalking && !talking)
            {
                // breathing room after a line: longer after small talk than after a big call (the follow-up is part of the moment)
                _lastEnd = _now;
                _quietUntil = _now + (_curPrio >= 3 ? 1.2f : 3.5f);
            }
            _wasTalking = talking;
            if (talking) return;
            if (_qPrio >= 0)
            {
                _qAge += dt;
                if (_qAge >= (_qPrio >= 3 ? 4f : 1.5f)) _qPrio = -1;            // stale: drop it
                else if (_now >= _lastEnd + 0.35f) { Play(_qVoice, _qEvent, _qPrio); _qPrio = -1; return; }
            }
            if (_plEvent != null)
            {
                _plAge += dt;
                if (_plAge > 8f) _plEvent = null;
                else if (!_plWaitCall && _now >= _lastEnd + 0.25f)
                {
                    string said = _plVoice + ":" + _plEvent;
                    var clip = _bank.Line(_plVoice, _plEvent, out var text);
                    _plEvent = null;
                    if (clip != null) { _field.clip = clip; _field.Play(); Caption = text; GameplayLog.Note("say:" + said, Vector3.zero); if (_followEvent != null) _followDelay = 0.4f; return; }
                }
                return;
            }
            if (_followEvent != null)
            {
                _followDelay -= dt;
                if (_followDelay <= 0f) { Play("color", _followEvent, 2); _followEvent = null; _colorCd = 20f; return; }
                return;
            }
            if (_paEvent != null)
            {
                _paAge += dt;
                if (_paAge > (_paEvent == "PA_DEFENSE" ? 2.5f : 8f)) _paEvent = null;   // the defense call only while the chant is still going
                else if (_now - _lastEnd > 1.0f)
                {
                    var clip = _bank.Line("pa", _paEvent, out _);
                    _paEvent = null;
                    if (clip != null) { _pa.clip = clip; _pa.Play(); _paCd = 30f; _curPrio = 1; }
                }
            }
        }
    }
}
