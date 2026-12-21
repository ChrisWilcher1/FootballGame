namespace FootballGame.Sim.Teams
{
    public enum WeatherKind { Clear, Rain, Snow }

    /// <summary>
    /// The weather a game is played in. It is only a look (sky, light, wet or white grass, what falls): nothing in the
    /// match reads it, so it never changes how a game plays. It comes from the match seed and the venue with whole-number
    /// math, so both phones in a head-to-head game show the same weather, and a resumed game keeps its own.
    /// </summary>
    public readonly struct Weather
    {
        public readonly WeatherKind Kind;
        /// <summary>How hard it comes down, 0.55 (light) .. 1 (heavy); 0 when clear.</summary>
        public readonly float Amount;

        public Weather(WeatherKind kind, float amount) { Kind = kind; Amount = kind == WeatherKind.Clear ? 0f : amount; }

        public static Weather Clear => default;
        public bool Falling => Kind != WeatherKind.Clear;
        public string Label => Kind == WeatherKind.Rain ? "RAIN" : Kind == WeatherKind.Snow ? "SNOW" : "";

        /// <summary>The weather for one game. Roofs keep it out (the retractable one is shut when it is wet, so games there are dry).</summary>
        public static Weather For(VenueStyle v, uint matchSeed)
        {
            if (v == null || v.Roof != RoofKind.Open) return Clear;
            Odds(v, out uint rain, out uint snow);
            uint h = Mix(matchSeed ^ Hash(v.Name));
            uint roll = h % 100u;
            float amount = 0.55f + 0.45f * ((h >> 8) % 101u) / 100f;
            if (roll < rain) return new Weather(WeatherKind.Rain, amount);
            if (roll < rain + snow) return new Weather(WeatherKind.Snow, amount);
            return Clear;
        }

        /// <summary>Percent of games with rain and with snow at an open-air venue: the desert stays dry, the evergreen hills are wet.</summary>
        public static void Odds(VenueStyle v, out uint rain, out uint snow)
        {
            bool south = v.Name == "Riverbend Stadium";
            if (v.Backdrop == Backdrop.Mesas) { rain = 5; snow = 0; }
            else if (south) { rain = 28; snow = 0; }
            else if (v.Backdrop == Backdrop.Water) { rain = 24; snow = 6; }
            else if (v.Name == "Timberline Field") { rain = 36; snow = 10; }
            else if (v.Backdrop == Backdrop.Hills) { rain = 14; snow = 20; }
            else { rain = 18; snow = 16; }
        }

        /// <summary>The venue as it looks in this weather: rain or snow by day needs a gray sky. The venue itself is not changed.</summary>
        public VenueStyle Dress(VenueStyle v)
        {
            if (!Falling || v.Sky == SkyKind.Night || v.Sky == SkyKind.Overcast) return v;
            return new VenueStyle
            {
                Name = v.Name, Nick = v.Nick, Capacity = v.Capacity, Roof = v.Roof, Bowl = v.Bowl, Sky = SkyKind.Overcast, Backdrop = v.Backdrop,
                Decks = v.Decks, Turf = v.Turf, Halo = v.Halo, ShadeCanopy = v.ShadeCanopy, Seats = v.Seats, Concrete = v.Concrete,
            };
        }

        static uint Hash(string s)
        {
            uint h = 2166136261u;
            foreach (char c in s ?? "") h = unchecked((h ^ c) * 16777619u);
            return h;
        }

        static uint Mix(uint h)
        {
            unchecked { h ^= h >> 16; h *= 0x85ebca6bu; h ^= h >> 13; h *= 0xc2b2ae35u; h ^= h >> 16; }
            return h;
        }
    }
}
