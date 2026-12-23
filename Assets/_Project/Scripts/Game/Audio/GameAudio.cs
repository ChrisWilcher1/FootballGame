using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Stadium sound: a crowd bed that swells on big plays and dips under the commentators, crowd reactions,
    /// the referee's whistle, pad-on-pad hits scaled by power, catches, the snap count and cuts. Uses the
    /// recorded bank (Resources/Audio) when it is bundled and falls back to synthesis for anything missing.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        const int Rate = 22050;
        AudioSource _crowd, _sfx;
        AudioClip _whistle, _hit, _bigHit, _catch, _snap;
        float _excite, _base = 0.32f;
        uint _seed = 987654321;

        float Rnd() { _seed = _seed * 1664525u + 1013904223u; return (_seed >> 8) / 8388608f - 1f; }

        /// <summary>Recorded sounds and commentary (empty when none are bundled).</summary>
        public AudioBank Bank { get; private set; }
        public Commentary Booth { get; private set; }
        AudioSource _crowdFx;
        readonly AudioSource[] _steps = new AudioSource[3];   // at most three footsteps at once
        float _sfxDuck = 1f;

        void Awake()
        {
            Bank = AudioBank.Load();
            Booth = gameObject.AddComponent<Commentary>();
            Booth.Init(Bank);
            _crowd = gameObject.AddComponent<AudioSource>();
            _crowd.clip = Bank.HasSfx("crowd_bed") ? Bank.Sfx("crowd_bed") : Crowd();
            _crowd.loop = true;
            _crowd.volume = _base;
            _crowd.Play();
            _sfx = gameObject.AddComponent<AudioSource>();
            _crowdFx = gameObject.AddComponent<AudioSource>();
            _crowdFx.volume = 0.8f;
            for (int i = 0; i < _steps.Length; i++) { _steps[i] = gameObject.AddComponent<AudioSource>(); _steps[i].playOnAwake = false; }
            _whistle = Whistle();
            _hit = Hit(0.22f, 0.7f);
            _bigHit = Hit(0.38f, 1f);
            _catch = Thump(0.09f, 140f, 0.5f);
            _snap = Thump(0.07f, 110f, 0.35f);
        }

        void Update()
        {
            _excite = Mathf.MoveTowards(_excite, 0f, Time.deltaTime * 0.25f);
            float duck = Booth != null && Booth.Speaking ? 0.7f : 1f;   // the crowd dips under the booth
            _crowd.volume = Mathf.Clamp01(_base + _excite * 0.6f) * duck;
            _crowd.pitch = 1f + _excite * 0.08f;
            // field sounds dip 3 dB while the booth talks
            _sfxDuck = Mathf.MoveTowards(_sfxDuck, duck < 1f ? 0.71f : 1f, Time.deltaTime * 4f);
            _sfx.volume = _sfxDuck;
            foreach (var s in _steps) s.volume = _sfxDuck;
        }

        /// <summary>Crowd reaction 0..1 (a first down is small, a touchdown or a pick is 1).</summary>
        /// <summary>The crowd bed that fits the venue: a dome's enclosed roar, a night game's louder crowd with
        /// clapping, or an open-air day crowd (the generic bed when those aren't bundled). Starts at a random point.</summary>
        public void SetVenue(FootballGame.Sim.Teams.VenueStyle v)
        {
            if (v == null || Bank == null) return;
            bool roofed = v.Roof == FootballGame.Sim.Teams.RoofKind.Dome || v.Roof == FootballGame.Sim.Teams.RoofKind.Translucent;
            bool night = v.Sky == FootballGame.Sim.Teams.SkyKind.Night || v.Sky == FootballGame.Sim.Teams.SkyKind.Dusk;
            string key = roofed ? "crowd_bed_dome" : night ? "crowd_bed_night" : "crowd_bed_open";
            if (!Bank.HasSfx(key)) key = "crowd_bed";
            if (!Bank.HasSfx(key)) return;
            var clip = Bank.Sfx(key);
            if (clip == null) return;
            _crowd.clip = clip;
            _crowd.time = Random.Range(0f, clip.length * 0.95f);
            _crowd.Play();
        }

        /// <summary>Rain on the stadium: a soft steady hiss under the crowd. Snow is quiet.</summary>
        public void SetWeather(FootballGame.Sim.Teams.Weather w)
        {
            if (w.Kind != FootballGame.Sim.Teams.WeatherKind.Rain) return;
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = Bank != null && Bank.HasSfx("rain_bed") ? Bank.Sfx("rain_bed") : Rain();
            src.loop = true;
            src.volume = 0.1f + 0.08f * w.Amount;
            src.Play();
        }

        public void Roar(float amount) { _excite = Mathf.Max(_excite, Mathf.Clamp01(amount)); }
        public void PlayWhistle() { if (!Key("whistle", 0.8f, 0.03f)) _sfx.PlayOneShot(_whistle, 0.55f); }
        public void PlayHit(float power, bool gang = false)
        {
            if (gang && Key("gang_tackle", 0.85f * Vary(), 0.06f)) return;
            // ordinary tackles are the light set (with an occasional pad pop); big hits the heavy one
            power = Mathf.Clamp01(power);
            string k = power > 0.85f || (power > 0.5f && Rnd() > 0.3f) ? "hit_tackle" : "tackle_light";
            if (Key(k, 0.8f * Mathf.Lerp(0.8f, 1f, power) * Vary(), 0.06f) || Key("hit_tackle", 0.7f * Vary(), 0.06f)) return;
            _sfx.PlayOneShot(power > 0.9f ? _bigHit : _hit, Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(power)));
        }
        /// <summary>Bodies landing on the turf after a tackle: quiet, under the hit itself, and never a drum roll.</summary>
        public void PlayLanding(float power)
        {
            if (power < 0.35f || Time.unscaledTime - _landed < 0.35f) return;
            _landed = Time.unscaledTime;
            Key("tackle_light", 0.3f * Mathf.Lerp(0.6f, 1f, power) * Vary(), 0.06f);
        }
        float _landed = -9f;
        public void PlayCatch(bool hard = false)
        {
            string k = hard || Rnd() > 0.4f ? "catch" : "catch_soft";
            if (!Key(k, 0.7f * Vary(), 0.06f) && !Key("catch", 0.7f, 0.06f)) _sfx.PlayOneShot(_catch, 0.6f);
        }

        /// <summary>One foot plant (from the run animation): the ball carrier a little louder than the chaser.</summary>
        public void PlayFootstep(bool carrier)
        {
            var clip = Bank.Sfx("footstep");
            if (clip == null) return;
            AudioSource src = null;
            foreach (var s in _steps) if (!s.isPlaying) { src = s; break; }
            if (src == null) return;                     // three already sounding: skip this one
            src.pitch = 1f + Rnd() * 0.06f;
            src.PlayOneShot(clip, (carrier ? 0.45f : 0.3f) * Vary());
        }

        float Vary() => 0.925f + Rnd() * 0.075f;   // 0.85..1.0
        public void PlaySnap() { if (!Key("snap_cadence", 0.7f, 0.02f)) _sfx.PlayOneShot(_snap, 0.6f); }
        public void PlayCut() => Key("juke_cut", 0.8f, 0.08f);
        public void PlayThrow() => Key("throw_whoosh", 0.7f, 0.08f);
        public void PlayKick() => Key("kick", 0.85f, 0.06f);
        public void PlayUi(string key) => Key(key, 0.5f, 0f);

        /// <summary>
        /// A recorded crowd reaction on top of the bed: td (touchdown roar), ooh (near miss), groan (home team
        /// hurt), boo, int (turnover roar), defense (third-down chant). Swells the bed as well.
        /// </summary>
        /// <returns>true if a reaction clip started (false if there is none for that kind).</returns>
        public bool Crowd(string kind, float amount)
        {
            Roar(amount);
            var clip = Bank.Sfx("crowd_" + kind);
            if (clip == null) return false;
            _crowdFx.pitch = 1f + Rnd() * 0.03f;
            _crowdFx.PlayOneShot(clip, Mathf.Lerp(0.5f, 1f, amount));
            return true;
        }

        bool Key(string key, float vol, float pitchVar)
        {
            var clip = Bank.Sfx(key);
            if (clip == null) return false;
            _sfx.pitch = 1f + Rnd() * pitchVar;
            _sfx.PlayOneShot(clip, vol);
            return true;
        }

        // ------------------------------------------------------------ synthesis

        AudioClip Rain()
        {
            int n = Rate * 5, fade = Rate / 2;
            var d = new float[n + fade];
            float low = 0f, soft = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float w = Rnd();
                low = 0.97f * low + w * 0.03f; soft = 0.55f * soft + w * 0.45f;
                d[i] = (soft - low) * 0.32f + low * 0.9f;
            }
            // the tail is blended into the start so the loop has no seam
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * Mathf.Sqrt(k) + d[n + i] * Mathf.Sqrt(1f - k); }
            System.Array.Resize(ref d, n);
            var c = AudioClip.Create("rain", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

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
