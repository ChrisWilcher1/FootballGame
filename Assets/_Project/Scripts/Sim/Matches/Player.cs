using System.Collections.Generic;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    public enum Act { None, Stance, Throw, Catch, Juke, Spin, Tackle, Dive, Block, Stumble, Celebrate, Fake, Pitch, StiffArm, Kick, Hold }

    /// <summary>One man on the field for the current play: a movement body plus his assignment and play state.</summary>
    public sealed class Player
    {
        public readonly Body B;
        public readonly bool Offense;       // on the offensive unit this play
        public readonly int Slot;           // OffRole or DefRole index
        public RosterSpot Spot;
        public int TeamIdx;                 // 0 home, 1 away
        public Athlete A => B.Athlete;
        public OffRole ORole => (OffRole)Slot;
        public DefRole DRole => (DefRole)Slot;
        public PositionGroup Group => Spot.Group;

        // route running
        public readonly List<(double X, double Z)> Route = new List<(double, double)>();
        public int Ri;
        public RouteEnd End;
        public double BrkT, BrkK = 1, Wobble, JamT;
        public int BreakN;                  // how many sharp breaks he has made on this route (coverage reads them)
        public double BreakDa;              // how sharp the last break was (radians)
        public double SpeedMul = 1;

        // blocking (offense) / engagement (defense)
        public Player BlockOn;              // offense: assigned man; defense: null
        public Player Eng;                  // the man he is locked up with
        public double EngT, Shed;

        // defense
        public Job Job;
        public double SeenVx, SeenVz;       // receiver velocity as this defender perceives it (reaction lag)
        public double NoiseX, NoiseZ;
        public double FlightId = -1;
        public int SeenBreakN;              // the last break of his man he has reacted to
        public double BeatT, BeatAntT;      // lost a step: still running the old way / not yet anticipating again
        public double BeatVx, BeatVz;       // the way he was running when the receiver broke
        public Player ZoneTgt;              // the receiver a zone defender is on
        public double ZoneSwT = -99;        // when he picked that receiver up
        public double Stun;
        public double TackleCd;
        public bool Lunge;                  // in a wrap/dive lunge
        public bool Diving;

        // carrier
        public double Imm;                  // immune to tackles for a moment after breaking one
        public double MoveCd;

        // action / animation state
        public Act Act;
        public double ActT, ActDur;
        public int ActDir;

        public Player(int id, bool offense, int slot)
        {
            B = new Body { Id = id, Athlete = new Athlete() };
            Offense = offense;
            Slot = slot;
        }

        public bool IsAct(Act a) => Act == a && ActT > 0;

        public void SetAct(Act a, double dur, int dir = 0)
        {
            Act = a; ActDur = dur; ActT = dur; ActDir = dir;
        }

        public string Label => Offense ? Roles.ShortName(ORole) : Roles.ShortName(DRole);
    }
}
