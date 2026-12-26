using FootballGame.Sim.Players;

namespace FootballGame.Sim.Matches
{
    /// <summary>A thrown ball's flight: a straight line on the ground plus a parabola, as in the reference ball.js.</summary>
    public sealed class Flight
    {
        public double Sx, Sz, Sy, Ex, Ez, Ix, Iz, T, t, H, T0;
        public double Wind; // seconds the throwing motion took before the ball left
        public double Pressure; // how much the rush bothered the throw, 0..1
        public Player Tgt;
        public AttributeModel.ThrowType Type;
        public bool Away; // thrown away out of bounds
        public bool Snap; // a long snap to the punter or the holder
        public bool Kick; // a kicked ball (kickoff, punt, field goal): tumbles end over end
    }

    public sealed class BallState
    {
        public Player Holder;
        public Flight Fl;
        public bool Loose;
        public double LooseT;
        public double X, Y, Z, Vx, Vy, Vz;
        public double RotX, RotY, RotZ, Spin;

        public void Reset(double x, double z)
        {
            Holder = null; Fl = null; Loose = false; LooseT = 0;
            X = x; Z = z; Y = 0.3; Vx = Vy = Vz = 0; RotX = RotY = RotZ = Spin = 0;
        }
    }

    public sealed class PendingThrow
    {
        public Player To;
        public AttributeModel.ThrowType Type;
        public double LeadX, LeadZ;
        public bool HasLead;
        public bool HasAim;             // a placed touch pass: AimX/AimZ in yards from the auto spot
        public double AimX, AimZ;
        public double Delay, Wound;
    }
}
