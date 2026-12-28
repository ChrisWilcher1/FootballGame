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
        public bool Placed; // a person moved it off the auto spot, by OffX/OffZ yards
        public double OffX, OffZ;
        public bool ByHand; // a person threw it (see Match.Placement)
        public bool InStride; // it leads the receiver: he catches it on the run
        public double Power;            // a person's bullet: 0 firm .. 1 as hard as he can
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
        public bool HasAim;             // the thumb slid: AimX/AimZ in yards from the auto spot
        public double AimX, AimZ;
        public bool ByHand;
        public double Power;            // a person's bullet: 0 firm .. 1 as hard as he can
        public double Delay, Wound;
    }
}
