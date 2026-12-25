using FootballGame.Sim.Players;

namespace FootballGame.Sim.Movement
{
    /// <summary>Movement limits cached from ratings at the snap (refresh when fatigue changes).</summary>
    public struct BodyCaps
    {
        public double Top, Accel, Decel, TurnLow, CutKeep, Pedal, Lateral, HipTime;
    }

    /// <summary>
    /// One player's physical state on the field. Plain data: systems read and write it each tick.
    /// Positions in yards, velocities in yards/sec, angles in radians (0 = facing +z, down the field).
    /// </summary>
    public sealed class Body
    {
        public int Id;
        public int Team;            // 0 or 1
        public Athlete Athlete;

        public double X, Z, Vx, Vz;
        public double Face;
        public double? FaceAt;      // set when he must face a point (backpedal toward the QB)

        public BodyCaps Caps;

        // ---- state flags (more arrive with contact, blocking and the ball in Phase 2) ----
        public bool Carrying;       // has the ball
        public bool Down;           // on the ground
        public bool Low;            // sliding feet first: others step round him, nobody shoves him along
        public bool InContact;      // engaged in a block, wrapped up or mid-move: blended steering instead of free steering
        public double AccelScale = 1;

        // ---- backpedal ----
        public bool Pedal;          // coverage defender facing the QB
        public bool HipsOpen;
        public double HipTimer;

        // ---- arcade feel ----
        public double TurboEnergy = 1;  // 1 = full bar
        public bool TurboOn;
        public bool TurboGassed;        // Dec 21: emptied the bar; no turbo until it refills to TurboTuning.GassedRestart
        public double TurboRun;         // seconds of the current burst
        public bool Breakaway;          // carrier in the open field with every opponent behind him

        // ---- outputs for presentation ----
        public double Cut;              // last step's plant amount (0..2)
        public double Gait;             // 0 standing .. 1 running, smoothed (drives animation blend)
        public double Distance;         // yards run this play
        public double CarryDist;        // Dec 18: yards run with the ball this play (fatigue)
        public bool FreeStep;           // last step used free steering

        public double Speed => System.Math.Sqrt(Vx * Vx + Vz * Vz);
    }
}
