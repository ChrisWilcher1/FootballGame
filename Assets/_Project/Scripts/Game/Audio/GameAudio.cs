using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Stadium sound made at load from synthesis (no audio files yet): a crowd bed that swells on big plays,
    /// the referee's whistle, pad-on-pad hits scaled by power, a catch thump and the snap. Placeholder until
    /// recorded crowd, commentary and foley arrive.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        const int Rate = 22050;
        AudioSource _crowd, _sfx;
        AudioClip _whistle, _hit, _bigHit, _catch, _snap;
        float _excite, _base = 0.32f;
        uint _seed = 987654321;

        float Rnd() { _seed = _seed * 1664525u + 1013904223u; return (_seed >> 8) / 8388608f - 1f; }

        void Awake()
        {
            _crowd = gameObject.AddComponent<AudioSource>();
            _crowd.clip = Crowd();
            _crowd.loop = true;
            _crowd.volume = _base;
            _crowd.Play();
            _sfx = gameObject.AddComponent<AudioSource>();
            _whistle = Whistle();
            _hit = Hit(0.22f, 0.7f);
            _bigHit = Hit(0.38f, 1f);
            _catch = Thump(0.09f, 140f, 0.5f);
            _snap = Thump(0.07f, 110f, 0.35f);
        }

        void Update()
        {
            _excite = Mathf.MoveTowards(_excite, 0f, Time.deltaTime * 0.25f);
            _crowd.volume = Mathf.Clamp01(_base + _excite * 0.6f);
            _crowd.pitch = 1f + _excite * 0.08f;
        }

        /// <summary>Crowd reaction 0..1 (a first down is small, a touchdown or a pick is 1).</summary>
        public void Roar(float amount) { _excite = Mathf.Max(_excite, Mathf.Clamp01(amount)); }
        public void PlayWhistle() => _sfx.PlayOneShot(_whistle, 0.55f);
        public void PlayHit(float power) => _sfx.PlayOneShot(power > 0.9f ? _bigHit : _hit, Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(power)));
        public void PlayCatch() => _sfx.PlayOneShot(_catch, 0.7f);
        public void PlaySnap() => _sfx.PlayOneShot(_snap, 0.6f);

        // ------------------------------------------------------------ synthesis

        AudioClip Crowd()
        {
            int n = Rate * 6;
            var d = new float[n];
            float b1 = 0, b2 = 0, b3 = 0, slow = 0;
            for (int i = 0; i < n; i++)
            {
                float w = Rnd();
                b1 = 0.99f * b1 + w * 0.05f; b2 = 0.96f * b2 + w * 0.12f; b3 = 0.6f * b3 + w * 0.2f; // pinkish noise
                slow = 0.9995f * slow + Rnd() * 0.0006f;
                float murmur = Mathf.Sin(i * 0.0021f) * 0.08f + Mathf.Sin(i * 0.00057f) * 0.1f;
                d[i] = (b1 + b2 + b3) * (0.55f + murmur + slow * 20f) * 0.5f;
            }
            // crossfade the ends so the loop is seamless
            int fade = Rate / 2;
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * k + d[n - fade + i] * (1 - k); }
            var c = AudioClip.Create("Crowd", n - fade, 1, Rate, false);
            var trimmed = new float[n - fade];
            System.Array.Copy(d, trimmed, n - fade);
            c.SetData(trimmed, 0);
            return c;
        }

        AudioClip Whistle()
        {
            int n = (int)(Rate * 0.55f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.55f - t) / 0.08f);
                float trill = 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 32f * t);
                float f = 2950f + 60f * Mathf.Sin(2 * Mathf.PI * 32f * t);
                d[i] = (Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * f * 2.01f * t) * 0.15f + Rnd() * 0.08f) * env * trill * 0.6f;
            }
            var c = AudioClip.Create("Whistle", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        AudioClip Hit(float len, float weight)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * (18f / weight));
                lp += (Rnd() - lp) * 0.35f;
                float thump = Mathf.Sin(2 * Mathf.PI * (75f - 30f * t) * t) * Mathf.Exp(-t * 14f);
                d[i] = (lp * 0.9f * env + thump * 0.9f * weight) * 0.8f;
            }
            var c = AudioClip.Create("Hit", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        AudioClip Thump(float len, float freq, float noise)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 40f);
                d[i] = (Mathf.Sin(2 * Mathf.PI * freq * t) + Rnd() * noise) * env * 0.7f;
            }
            var c = AudioClip.Create("Thump", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
