namespace FootballGame.Sim.Core
{
    /// <summary>
    /// The simulation's only source of chance: a seeded 32-bit generator (mulberry32), the same
    /// algorithm as the reference engine's GameRNG, so a seed gives the same sequence in both.
    /// Never use System.Random or UnityEngine.Random inside the simulation.
    /// Looks and sound (crowd, commentary picks) use their own generator outside the simulation.
    /// </summary>
    public sealed class SimRandom
    {
        private uint _state;

        public SimRandom(uint seed) { _state = seed == 0 ? 1u : seed; }

        public uint State => _state;

        public void Seed(uint seed) { _state = seed; }

        /// <summary>Next value in [0, 1).</summary>
        public double Next()
        {
            unchecked
            {
                _state += 0x6D2B79F5u;
                uint a = _state;
                uint t = (a ^ (a >> 15)) * (1u | a);
                t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        /// <summary>True with probability p.</summary>
        public bool Chance(double p) => Next() < p;

        /// <summary>Uniform value in [a, b).</summary>
        public double Range(double a, double b) => a + (b - a) * Next();
    }
}
