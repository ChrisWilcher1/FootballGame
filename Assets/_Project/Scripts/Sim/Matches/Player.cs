using System.Collections.Generic;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    public enum Act { None, Stance, Throw, Catch, Juke, Spin, Tackle, Dive, Block, Stumble, Celebrate, Fake, Pitch, StiffArm, Kick, Hold, Slide, Jam, Wrap, Kneel, CarrierDive }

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
        public FrontJob Front;              // offense: what the called play asks of him before (or instead of) the nearest threat
        public bool Left, JobDone, Ran;     // offense: left his first block for his job / is where the job is / has had his turn with the ball
        public bool BlitzRead, TrickRolled, TrickBit;              // defense: the line has read before the snap that he is coming
        public Player Eng;                  // the man he is locked up with
        public double Shed;                 // just off a block: nobody can block him for this long
        public RushMove Move; public double MoveSide;   // a rusher on a block: how he means to beat it, and toward which side (+1 = larger x)
        public double BlkAt, ShedNext; public int ShedTries;   // the man being blocked: when this block began, when he may try to shed it (again), and tries so far
        public double BlkWin, BlkHold;      // the man being blocked: how far he has won it (free at 1), and seconds it takes at par
        public Player BeatenBy; public double BeatenAt = -99;   // a blocker: the last man who got off his block, and when
        public Player Beat; public double BeatAt = -99;         // a man who was blocked: the last blocker he beat, and when

        // defense
        public Job Job;
        public double SeenVx, SeenVz;       // receiver velocity as this defender perceives it (reaction lag)
        public double NoiseX, NoiseZ;
        public double FlightId = -1;
        public int SeenBreakN;              // the last break of his man he has reacted to
        public double BeatT, BeatAntT;      // lost a step: still running the old way / not yet anticipating again
        public double BeatVx, BeatVz;       // the way he was running when the receiver broke
        public bool Walked;   // Dec 27: a person moved this defender before the snap
        public bool LaneDone; public double LaneX;   // Dec 18: a blitzer's lane (x at the snap) and whether he has turned to the passer
        public RunRole Role;                // Phase 2: his part in stopping a runner (PlanPursuit)
        public double TipT0 = -1;   // the throw he already had his try at in the lane
        public double SawT0 = -1;   // the throw he has seen: he does not lose sight of it again
        public bool BiteRolled; public double BiteT = -1;   // Dec 17: bit on a rolling passer (one roll per play)
        public Player ZoneTgt;              // the receiver a zone defender is on
        public double ZoneSwT = -99;        // when he picked that receiver up
        public double Stun;
        public bool LayOut;                 // Dec 18: a defender's DIVE-button layout (Diving is set too)
        public double TackleCd;
        public bool Lunge;                  // in a wrap/dive lunge
        public bool Diving;
        public double RunSpeed, RunVx, RunVz, LungeAt;    // Dec 24: his speed (and which way) before the current lunge, and when it started (PlayT)
        // Dec 25: the human's press that sent him on this lunge, so it still counts if control moves on before contact
        public Contact.TacklePress Press;
        public double PressT;
        public bool PressHit;

        // carrier
        public double Imm;                  // immune to tackles for a moment after breaking one
        public double StripT;               // just had the ball ripped out: still staggering on (seconds left)
        public double MoveCd;
        public int MovesWon;                // tackles he beat with a move this carry (a QB gets one stiff arm, not a highlight reel)

        // wrap-and-drive (Dec 16): a tackle that lands but doesn't stop him dead. The carrier drags the tackler for
        // WrapDur seconds, then goes down (or breaks free when WrapBreaks). A second man arriving finishes it at once.
        public Player WrapBy;               // carrier: the man wrapped around him
        public Player Wrapping;             // tackler: the carrier he is holding
        public double WrapT, WrapDur, WrapVx, WrapVz, WrapOx, WrapOz;
        public bool WrapBreaks, WrapBehind, WrapMashed, WrapStrip;
        public int WrapMove;                // the move he had on when it landed (Contact.CarrierMove)

        // QB slide: the play is dead where it starts (SlideX/Z); a late one (a hit already on him) protects nothing
        public double SlideT = -1, SlideX, SlideZ;
        public bool SlideLate;
        // carrier dive (Dec 17): he leaves his feet forward; the ball is spotted where he lands (a hit mid-air still counts)
        public double DiveT = -1, DiveVx, DiveVz;

        // press coverage: the receiver's release against his jam (JamKind 1 clean / whiffed, 2 stalemate, 3 jammed)
        public Player JamBy;
        public int JamKind, JamSide;
        public double JamDur;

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

        public string Label => Offense ? ORole == OffRole.Z && Spot != null && Spot.Group == PositionGroup.TE ? "TE" : Roles.ShortName(ORole) : Roles.ShortName(DRole);
    }
}
