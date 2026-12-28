namespace FootballGame.Sim.Matches
{
    public enum KickKind { None, Kickoff, Punt, FieldGoal }

    public enum Phase { PlayCall, PreSnap, Live, Dead, Halftime, Final }

    /// <summary>One tick of player input, already mapped to field directions (offense frame is handled by the match).
    /// MoveX/MoveZ: stick in screen terms, x right, z up the screen (toward the end zone being attacked by the home team).</summary>
    public struct MatchInput
    {
        public double MoveX, MoveZ;
        public bool Turbo;
        public bool PassX, PassZ, PassRB;   // throw to a receiver (pressed this tick)
        public bool Action;                 // defense: TACKLE (or swat with the ball in the air); offense carrier: JUKE
        public bool Spin;                   // carrier: SPIN
        public bool Switch;                 // defense: switch player
        public bool Snap;                   // offense: snap the ball
        // touch controls v1 (all default to the old behavior when left unset)
        public bool PassBullet;              // the receiver button was held: a bullet (Dec 17; a tap is lofted)
        public int BulletPower;              // how long it was held, 0..100: a firm bullet up to the hardest he can throw (Dec 28)
        public double AimX, AimZ;           // slide of the thumb on the receiver button, tapped or held: yards off the auto spot, same frame as Move (0,0 = auto spot)
        public bool ThrowAway;              // QB: throw it out of bounds
        public double JukeDir;              // -1 left, +1 right, 0 = take the side from MoveX
        public bool StiffArm;               // carrier: stiff arm (arm out at the nearest tackler)
        public bool HitStick;               // defender: TACKLE was held: bigger hit, bigger risk
        // human kicks (kickoff, punt, field goal): pull back on KICK to set power, slide to aim, release to kick
        public bool KickGo;                 // kick now with KickPower / KickAim (Snap alone = automatic kick)
        public double KickPower;            // 0..1; past Match.KickSweetMax the kick gets wild
        public double KickAim;              // degrees off the default line; + = toward +x in the sim frame
        public bool Auto;                   // the CPU moves this side's controlled player this tick (test bots; a player who stepped away)
        // gameplay pass 2 (Dec 14)
        public int Catch;                   // receiver with the ball in the air: 0 auto, 1 high-point, 2 possession, 3 run after catch
        public bool Pick;                   // defender with the ball in the air: go for the interception (Action alone = swat it down)
        public int Select;                  // defense: take control of this defender (DefRole + 1; 0 = none)
        // contact pass 3 (Dec 16). Pick with the ball carried = STRIP (rip at the ball on the next tackle).
        public bool Slide;                  // QB carrier: slide feet first and give himself up
        // Dec 17
        public bool Dive;                   // any carrier: dive forward for the extra yard (or the goal line)
        // Dec 28: flicks off TACKLE. The thumb's touch has already pressed Action, and this says what it turned into:
        // with Pick and JukeDir, SHED toward that side while blocked and STRIP otherwise; with Dive, a layout in place of the wrap
        public bool Flick;
    }

    public enum EvKind { Toast, Big, Whistle, Score, Turnover, FirstDown, Hit, Catch, Throw, Snap, Info, Kick }

    public struct MatchEvent
    {
        public EvKind Kind;
        public string Text;
        public double X, Z;     // field spot in the offense frame of the play, when it matters
        public double Power;
    }
}
