namespace FootballGame.Sim.Matches
{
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
    }

    public enum EvKind { Toast, Big, Whistle, Score, Turnover, FirstDown, Hit, Catch, Throw, Snap, Info }

    public struct MatchEvent
    {
        public EvKind Kind;
        public string Text;
        public double X, Z;     // field spot in the offense frame of the play, when it matters
        public double Power;
    }
}
