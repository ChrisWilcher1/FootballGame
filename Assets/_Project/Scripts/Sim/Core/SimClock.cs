namespace FootballGame.Sim.Core
{
    /// <summary>
    /// Fixed-rate simulation clock. The match always advances in steps of exactly 1/60 s, whatever the
    /// device's frame rate, so play is identical at 30, 60 or 120 fps and every match can be replayed
    /// from its inputs. The presentation layer draws between ticks using <see cref="Alpha"/>.
    /// </summary>
    public sealed class SimClock
    {
        public const int TicksPerSecond = 60;
        public const double Dt = 1.0 / TicksPerSecond;

        /// <summary>Longest real time one frame may feed in, so a hitch can't cause a spiral of catch-up ticks.</summary>
        public const double MaxFrameTime = 0.25;

        private double _accumulator;

        /// <summary>Ticks simulated since the start.</summary>
        public long Tick { get; private set; }

        /// <summary>Simulated seconds since the start.</summary>
        public double Time => Tick * Dt;

        /// <summary>How far (0..1) the current frame sits between the last tick and the next one.</summary>
        public double Alpha => _accumulator / Dt;

        /// <summary>Adds real frame time and returns how many ticks should run now.</summary>
        public int Accumulate(double frameSeconds)
        {
            if (frameSeconds < 0) frameSeconds = 0;
            if (frameSeconds > MaxFrameTime) frameSeconds = MaxFrameTime;
            _accumulator += frameSeconds;
            int n = 0;
            while (_accumulator >= Dt)
            {
                _accumulator -= Dt;
                n++;
            }
            return n;
        }

        /// <summary>Records that one tick was simulated.</summary>
        public void Advance() { Tick++; }

        public void Reset() { Tick = 0; _accumulator = 0; }
    }
}
