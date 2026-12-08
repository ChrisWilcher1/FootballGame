using System;

namespace FootballGame.Sim.Players
{
    /// <summary>
    /// The ratings a player actually carries. A rating that is not set is missing, and the attribute
    /// model supplies a stand-in for it (for example, linemen carry no Speed rating).
    /// </summary>
    [Serializable]
    public sealed class PlayerRatings
    {
        private static readonly int Count = Enum.GetValues(typeof(Rating)).Length;

        private readonly double[] _values = new double[Count];
        private readonly bool[] _has = new bool[Count];

        public bool Has(Rating r) => _has[(int)r];

        /// <summary>The rating's value, or null when the player doesn't carry it.</summary>
        public double? Get(Rating r) => _has[(int)r] ? _values[(int)r] : (double?)null;

        public PlayerRatings Set(Rating r, double v)
        {
            _values[(int)r] = v;
            _has[(int)r] = true;
            return this;
        }

        public PlayerRatings Clear(Rating r)
        {
            _has[(int)r] = false;
            _values[(int)r] = 0;
            return this;
        }

        public PlayerRatings Clone()
        {
            var c = new PlayerRatings();
            Array.Copy(_values, c._values, Count);
            Array.Copy(_has, c._has, Count);
            return c;
        }
    }

    /// <summary>
    /// A player as the attribute model sees him: ratings, traits and his current condition.
    /// Fatigue runs from 1 (fresh) to 0 (fully gassed).
    /// </summary>
    [Serializable]
    public sealed class Athlete
    {
        public PlayerRatings Ratings = new PlayerRatings();
        public Traits Traits;
        public double Fatigue = 1;
        public bool Injured;

        /// <summary>Body weight relative to an average player (1 = average).</summary>
        public double Weight = 1;

        public bool HasTrait(Traits t) => (Traits & t) == t && t != Traits.None;
    }
}
