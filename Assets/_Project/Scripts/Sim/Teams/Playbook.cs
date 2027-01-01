using System.Collections.Generic;

namespace FootballGame.Sim.Teams
{
    public enum PlayType { Pass, Run, Kick }
    /// <summary>The playbook tab a play sits under (P1): what kind of throw or run it is.</summary>
    public enum PlayCat { Quick, Short, Deep, Run, Special, Trick }
    public enum RouteEnd { Continue, Sit }

    /// <summary>A route leg: (inward, forward) yards. Inward = toward the ball (for X and Z); for the RB of a
    /// backfield set the first number is "outward" on the play side, as in the reference playbook.</summary>
    public readonly struct Leg
    {
        public readonly double In, Fwd;
        public Leg(double i, double f) { In = i; Fwd = f; }
    }

    /// <summary>Formation: [x toward the X side, z from the line of scrimmage] for X, Z and RB, and the QB depth.</summary>
    public sealed class Formation
    {
        public string Id, Name;
        public double Xx, Xz, Zx, Zz, RBx, RBz, QB;
        public bool RbWide;
        /// <summary>The team's tight end comes in for the Z receiver and lines up next to the guard.</summary>
        public bool Te;
    }

    /// <summary>
    /// How the front blocks a play (who goes where, not who wins). Straight: each man the threat in front of him.
    /// Pull: the guard on the back side comes around to lead through the hole. Kick: he comes around to kick out the
    /// last man on the edge. Crack: the play-side receiver blocks in on the edge and the guard on his side leads
    /// around him. PassSet: they show pass until the ball is handed over. Peel: they block for the fake, then the
    /// play-side guard and the center get out in front of the man who ends up with it. Wall: they let the rush go and set up in front of the screen.
    /// </summary>
    public enum FrontBlock { Straight, Pull, Kick, Crack, PassSet, Peel, Wall }

    /// <summary>One time the ball changes hands on a trick play: who gets it next and where (lateral toward the play side
    /// from the ball, depth from the line of scrimmage).</summary>
    public readonly struct Exchange
    {
        public readonly OffRole To;
        public readonly double Lat, Depth;
        public readonly bool Toss;   // through the air instead of hand to hand
        public Exchange(OffRole to, double lat, double depth, bool toss = false) { To = to; Lat = lat; Depth = depth; Toss = toss; }
    }

    public sealed class OffPlay
    {
        public string Id, Name, Desc, Form = "gun";
        public PlayType Type;
        public PlayCat Cat;
        public bool PlayAction, Screen;
        public Leg[] X, Z, RB;
        public RouteEnd EndX, EndZ, EndRB;
        public Leg[] RunPath;      // run plays: the back's path, (lateral toward the play side, depth from the LOS)
        public int Side = 1;
        /// <summary>Dec 20: a fake out of a kick formation (punt or field goal). It lines up exactly like the real
        /// kick, so the defense can't tell, then plays as a normal run or pass.</summary>
        public FakeKind Fake;
        /// <summary>Run: the long snap goes straight to the back (the punt team's up-back), no handoff.</summary>
        public bool DirectSnap;
        /// <summary>Run: the quarterback (the holder) pitches it to the back, like HB TOSS.</summary>
        public bool Pitch;
        /// <summary>Who goes where up front.</summary>
        public FrontBlock Front;
        /// <summary>Peel and Wall: seconds after the snap when they leave their first block.</summary>
        public double LeaveAt;
        /// <summary>A trick play: every time the ball changes hands, in order (null = the normal handoff or pitch).</summary>
        public Exchange[] Chain;
        /// <summary>Trick plays: where a receiver runs once he has the ball (lateral toward the play side, depth). RunPath is still the back's.</summary>
        public Leg[] XPath, ZPath;
        /// <summary>The quarterback runs ahead of the play as a blocker once the ball is out of his hands.</summary>
        public bool QbLeads;
        /// <summary>A pass thrown (or set up) by somebody who takes a handoff first.</summary>
        public bool TrickPass => Chain != null && Type == PlayType.Pass;
        /// <summary>Who has the ball at the end of the chain: the runner, or the passer of a trick pass.</summary>
        public OffRole Last => Chain == null ? (Type == PlayType.Run ? OffRole.RB : OffRole.QB) : Chain[Chain.Length - 1].To;
    }

    /// <summary>Which kick a fake lines up as.</summary>
    public enum FakeKind { None, Punt, FieldGoal }

    /// <summary>The 7-on-7 playbook, ported from the reference game's PLAYS7 / FORMS7 tables.</summary>
    public static class Playbook
    {
        /// <summary>The play needs a tight end on the roster (<see cref="TeamInfo.TightEnd"/>).</summary>
        public static bool NeedsTe(OffPlay p) => Form(p.Form).Te;

        static Leg L(double i, double f) => new Leg(i, f);
        const RouteEnd C = RouteEnd.Continue, S = RouteEnd.Sit;

        public static readonly Dictionary<string, Formation> Formations = new Dictionary<string, Formation>
        {
            ["gun"] = new Formation { Id = "gun", Name = "SHOTGUN", Xx = 13, Xz = -1, Zx = -13, Zz = -1, RBx = 1.8, RBz = -5.5, QB = -5 },
            ["twins"] = new Formation { Id = "twins", Name = "SHOTGUN TWINS", Xx = 13, Xz = -1, Zx = 8.5, Zz = -1.4, RBx = -1.8, RBz = -5.5, QB = -5 },
            ["empty"] = new Formation { Id = "empty", Name = "SHOTGUN EMPTY", Xx = 13, Xz = -1, Zx = -13, Zz = -1, RBx = 6, RBz = -1.4, QB = -5, RbWide = true },
            ["ace"] = new Formation { Id = "ace", Name = "PISTOL", Xx = 12, Xz = -1, Zx = -12, Zz = -1, RBx = 0, RBz = -7, QB = -3.6 },
            ["tight"] = new Formation { Id = "tight", Name = "TIGHT", Xx = 6, Xz = -1.4, Zx = -6, Zz = -1.4, RBx = 0, RBz = -6, QB = -1.6 },
            // Jan 2027: one receiver comes off for a tight end, next to the guard on the side away from X
            ["te"] = new Formation { Id = "te", Name = "TIGHT END", Xx = 12, Xz = -1, Zx = -2.45, Zz = -1, RBx = 0, RBz = -6, QB = -1.6, Te = true },
        };

        public static readonly OffPlay[] Plays =
        {
            new OffPlay { Id = "slant", Cat = PlayCat.Quick, Name = "SLANTS", Desc = "Quick hitter", Type = PlayType.Pass,
                X = new[] { L(0, 2.5), L(7, 8) }, Z = new[] { L(0, 2.5), L(7, 8) }, RB = new[] { L(3, 1), L(9, 2.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "curl", Cat = PlayCat.Short, Name = "CURL FLAT", Desc = "Move the sticks", Type = PlayType.Pass,
                X = new[] { L(0, 11), L(1.2, 8.5) }, Z = new[] { L(0, 6), L(-9, 6.5) }, RB = new[] { L(4, 0.5), L(11, 2) }, EndX = S, EndZ = C, EndRB = C },
            new OffPlay { Id = "mesh", Cat = PlayCat.Short, Name = "MESH", Desc = "Crossers underneath", Type = PlayType.Pass,
                X = new[] { L(0, 4), L(15, 6) }, Z = new[] { L(0, 3), L(17, 4.5) }, RB = new[] { L(-1.5, 4), L(-3, 12) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "post", Cat = PlayCat.Deep, Name = "DEEP POST", Desc = "Shot play", Type = PlayType.Pass,
                X = new[] { L(0, 30) }, Z = new[] { L(0, 10), L(8, 28) }, RB = new[] { L(2, 3.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "verts", Cat = PlayCat.Deep, Name = "FOUR VERTS", Desc = "Stretch the safety", Type = PlayType.Pass,
                X = new[] { L(0, 32) }, Z = new[] { L(0, 32) }, RB = new[] { L(-1.8, 3), L(-1.8, 30) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "pa", Cat = PlayCat.Special, Name = "PA BOOT", Desc = "Fake it, roll out", Type = PlayType.Pass, PlayAction = true,
                X = new[] { L(0, 12), L(18, 17) }, Z = new[] { L(0, 10), L(-7, 20) }, RB = new[] { L(-1.6, 2.5), L(-9, 3.5), L(-14, 4) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "screen", Cat = PlayCat.Special, Name = "HB SCREEN", Desc = "Let them come", Type = PlayType.Pass, Screen = true, Front = FrontBlock.Wall, LeaveAt = 0.5,
                X = new[] { L(0, 22) }, Z = new[] { L(0, 3), L(6, 9) }, RB = new[] { L(0.6, 0.6), L(4.6, 0.2) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "smash7", Cat = PlayCat.Quick, Name = "TWINS SMASH", Desc = "Hitch + corner", Type = PlayType.Pass, Form = "twins",
                X = new[] { L(0, 5.5), L(0.4, 5) }, Z = new[] { L(0, 10), L(-7, 18) }, RB = new[] { L(-3, 1), L(-9, 2.5) }, EndX = S, EndZ = C, EndRB = S },
            new OffPlay { Id = "flood7", Cat = PlayCat.Short, Name = "TWINS FLOOD", Desc = "Clear, out, flat", Type = PlayType.Pass, Form = "twins",
                X = new[] { L(0, 28) }, Z = new[] { L(0, 10), L(-7, 9.5) }, RB = new[] { L(4, 0.5), L(13, 2) }, EndX = C, EndZ = S, EndRB = C },
            new OffPlay { Id = "wheel", Cat = PlayCat.Deep, Name = "RB WHEEL", Desc = "Back up the sideline", Type = PlayType.Pass,
                X = new[] { L(0, 12), L(9, 12.5) }, Z = new[] { L(0, 10), L(8, 26) }, RB = new[] { L(4, 0), L(9, 3), L(10, 22) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "fades", Cat = PlayCat.Special, Name = "DOUBLE FADE", Desc = "Red zone jump balls", Type = PlayType.Pass, Form = "tight",
                X = new[] { L(-2, 8), L(-3, 20) }, Z = new[] { L(-2, 8), L(-3, 20) }, RB = new[] { L(3, 1), L(8, 2) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "stick", Cat = PlayCat.Quick, Name = "STICK", Desc = "Sit in the hole", Type = PlayType.Pass,
                X = new[] { L(0, 6), L(0.6, 5.4) }, Z = new[] { L(0, 3.5), L(-7, 4.5) }, RB = new[] { L(-3, 1), L(-9, 2) }, EndX = S, EndZ = C, EndRB = C },
            new OffPlay { Id = "dagger", Cat = PlayCat.Deep, Name = "DAGGER", Desc = "Clear out, dig under", Type = PlayType.Pass,
                X = new[] { L(0, 14), L(11, 14.5) }, Z = new[] { L(0, 30) }, RB = new[] { L(2, 3.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "snag", Cat = PlayCat.Quick, Name = "TWINS SNAG", Desc = "Corner, snag, flat", Type = PlayType.Pass, Form = "twins",
                X = new[] { L(0, 7), L(-6, 16) }, Z = new[] { L(0, 5), L(3, 5.5) }, RB = new[] { L(-4, 0.5), L(-11, 2) }, EndX = C, EndZ = S, EndRB = C },
            new OffPlay { Id = "counter", Cat = PlayCat.Run, Name = "HB COUNTER", Desc = "Step away, cut back", Type = PlayType.Run, Form = "ace", Front = FrontBlock.Kick,
                RunPath = new[] { L(-1.6, -6.2), L(0.7, -3.9), L(3, -1.2), L(4.2, 9) } },
            new OffPlay { Id = "dive", Cat = PlayCat.Run, Name = "HB DIVE", Desc = "Hit the A gap", Type = PlayType.Run,
                RunPath = new[] { L(0.3, -3), L(0.3, 8) } },
            new OffPlay { Id = "toss", Cat = PlayCat.Run, Name = "HB TOSS", Desc = "Get to the edge", Type = PlayType.Run, Front = FrontBlock.Crack,
                RunPath = new[] { L(7.5, -5), L(11.5, -2.2), L(12, 9) } },
            // Dec 15 (P3): every formation gets real plays
            new OffPlay { Id = "spacing", Cat = PlayCat.Quick, Name = "EMPTY SPACING", Desc = "Three quick sit routes", Type = PlayType.Pass, Form = "empty",
                X = new[] { L(0, 5.5), L(0.5, 5) }, Z = new[] { L(0, 5), L(0.5, 4.5) }, RB = new[] { L(0, 6), L(1, 5.5) }, EndX = S, EndZ = S, EndRB = S },
            new OffPlay { Id = "outs", Cat = PlayCat.Short, Name = "EMPTY OUTS", Desc = "Outs at the sticks", Type = PlayType.Pass, Form = "empty",
                X = new[] { L(0, 8), L(-6, 8.5) }, Z = new[] { L(0, 8), L(-6, 8.5) }, RB = new[] { L(0, 3), L(8, 4) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "cross", Cat = PlayCat.Short, Name = "TWINS CROSS", Desc = "Deep crosser, shallow under", Type = PlayType.Pass, Form = "twins",
                X = new[] { L(0, 10), L(12, 16) }, Z = new[] { L(0, 4), L(14, 5) }, RB = new[] { L(-3, 1), L(-9, 2.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "papost", Cat = PlayCat.Special, Name = "PISTOL PA POST", Desc = "Sell the run, shot over the top", Type = PlayType.Pass, Form = "ace", PlayAction = true,
                X = new[] { L(0, 14), L(6, 26) }, Z = new[] { L(0, 8), L(10, 10) }, RB = new[] { L(2, 1.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "seams", Cat = PlayCat.Deep, Name = "TIGHT SEAMS", Desc = "Split the safety", Type = PlayType.Pass, Form = "tight",
                X = new[] { L(0, 6), L(1, 24) }, Z = new[] { L(0, 6), L(-8, 8) }, RB = new[] { L(3, 1), L(8, 2.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "zone", Cat = PlayCat.Run, Name = "INSIDE ZONE", Desc = "Read the front, cut it up", Type = PlayType.Run, Form = "ace",
                RunPath = new[] { L(0.6, -4.5), L(1.5, -1), L(2.2, 9) } },
            new OffPlay { Id = "power", Cat = PlayCat.Run, Name = "POWER", Desc = "Downhill behind the guard", Type = PlayType.Run, Form = "tight", Front = FrontBlock.Pull,
                RunPath = new[] { L(1.5, -4), L(3, -1.2), L(3.5, 9) } },
            // Dec 18: a designed run for a quarterback with legs: drop like a pass, the receivers clear out deep, then he takes off
            new OffPlay { Id = "qbdraw", Cat = PlayCat.Special, Name = "QB DRAW", Desc = "Show pass, then he runs it", Type = PlayType.Pass,
                X = new[] { L(0, 28) }, Z = new[] { L(0, 28) }, RB = new[] { L(3, 0.5), L(5, 1) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "draw", Cat = PlayCat.Run, Name = "HB DRAW", Desc = "Show pass, hand it late", Type = PlayType.Run, Front = FrontBlock.PassSet,
                RunPath = new[] { L(0.4, -5.2), L(0.3, -2.5), L(0.3, 9) } },
            // Dec 27 (Chris: "a double reverse run. Some runs that switch it up", "it can be trick passes too")
            new OffPlay { Id = "jet", Cat = PlayCat.Trick, Name = "JET SWEEP", Desc = "Receiver takes it at full speed", Type = PlayType.Run, Form = "tight", Front = FrontBlock.Crack,
                Chain = new[] { new Exchange(OffRole.Z, -0.4, -2.7) }, RunPath = new[] { L(4, -5), L(8.5, -2.5), L(10, 3) },
                ZPath = new[] { L(4, -3.6), L(8.5, -2.6), L(11, 0.5), L(11.5, 9) } },
            new OffPlay { Id = "reverse", Cat = PlayCat.Trick, Name = "REVERSE", Desc = "Sweep one way, receiver brings it back", Type = PlayType.Run, Form = "tight", Front = FrontBlock.Peel, LeaveAt = 0.75, QbLeads = true,
                Chain = new[] { new Exchange(OffRole.RB, -0.8, -3.8), new Exchange(OffRole.Z, -3.4, -4.8) }, RunPath = new[] { L(-7, -4), L(-10, 0) },
                ZPath = new[] { L(3, -5.4), L(8, -4), L(11, -0.5), L(11.5, 9) } },
            new OffPlay { Id = "dblreverse", Cat = PlayCat.Trick, Name = "DOUBLE REVERSE", Desc = "Two hand-backs, slow and dangerous", Type = PlayType.Run, Form = "tight", Front = FrontBlock.Peel, LeaveAt = 1.2, QbLeads = true,
                Chain = new[] { new Exchange(OffRole.RB, 0.8, -3.8), new Exchange(OffRole.X, 3.2, -4.8), new Exchange(OffRole.Z, -2.6, -6.4) }, RunPath = new[] { L(7, -4), L(10, 1) },
                XPath = new[] { L(-7, -5), L(-10, 0) }, ZPath = new[] { L(3, -6.8), L(8, -5), L(11.5, -1), L(12, 9) } },
            new OffPlay { Id = "hbpass", Cat = PlayCat.Trick, Name = "HB PASS", Desc = "Looks like a toss, the back throws it", Type = PlayType.Pass,
                Chain = new[] { new Exchange(OffRole.RB, 5.5, -6, true) }, RunPath = new[] { L(7.5, -6.5) },
                X = new[] { L(0.5, 3), L(1.5, 30) }, Z = new[] { L(0, 9), L(12, 13) }, EndX = C, EndZ = C },
            new OffPlay { Id = "flicker", Cat = PlayCat.Trick, Name = "FLEA FLICKER", Desc = "Handoff, back to the passer, deep shot", Type = PlayType.Pass, Form = "ace",
                Chain = new[] { new Exchange(OffRole.RB, 0.7, -4.6), new Exchange(OffRole.QB, 0.7, -3.2, true) }, RunPath = new[] { L(1.5, -1.8) },
                X = new[] { L(0.3, 5), L(1, 30) }, Z = new[] { L(0, 11), L(8, 24) }, EndX = C, EndZ = C },
            new OffPlay { Id = "wrpass", Cat = PlayCat.Trick, Name = "REVERSE PASS", Desc = "Receiver comes around and throws", Type = PlayType.Pass, Form = "tight",
                Chain = new[] { new Exchange(OffRole.RB, -0.8, -3.8), new Exchange(OffRole.Z, -3.4, -4.8) }, RunPath = new[] { L(-7, -3), L(-11, 2), L(-12, 8) },
                X = new[] { L(-1, 4), L(-5, 30) }, ZPath = new[] { L(3, -6), L(6.5, -6.5) }, EndX = C },
            // Jan 2027 (Chris: one formation with a tight end): runs to his side and away from him, and throws off the same look
            new OffPlay { Id = "teoff", Cat = PlayCat.Run, Name = "OFF TACKLE", Desc = "Run behind the tight end", Type = PlayType.Run, Form = "te", Side = -1, Front = FrontBlock.Pull,
                RunPath = new[] { L(2.2, -4.6), L(4.4, -1.5), L(5, 9) } },
            new OffPlay { Id = "teweak", Cat = PlayCat.Run, Name = "WEAK SIDE ZONE", Desc = "Run away from the tight end", Type = PlayType.Run, Form = "te",
                RunPath = new[] { L(0.6, -4.2), L(1.6, -1), L(2.4, 9) } },
            new OffPlay { Id = "testick", Cat = PlayCat.Quick, Name = "TIGHT END STICK", Desc = "He turns around at five yards", Type = PlayType.Pass, Form = "te",
                X = new[] { L(0, 10), L(1, 8.5) }, Z = new[] { L(0.6, 5.8), L(-0.4, 5.2) }, RB = new[] { L(-4, 0.5), L(-11, 2) }, EndX = S, EndZ = S, EndRB = C },
            new OffPlay { Id = "tecorner", Cat = PlayCat.Short, Name = "TIGHT END CORNER", Desc = "Inside, then out to the corner", Type = PlayType.Pass, Form = "te",
                X = new[] { L(0, 12), L(4, 24) }, Z = new[] { L(0.8, 7), L(-9, 15) }, RB = new[] { L(-4, 0.5), L(-11, 2) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "teseam", Cat = PlayCat.Deep, Name = "TIGHT END SEAM", Desc = "Straight up the middle of the field", Type = PlayType.Pass, Form = "te",
                X = new[] { L(0, 13), L(11, 13.5) }, Z = new[] { L(1, 2.5), L(-0.5, 28) }, RB = new[] { L(3, 1), L(8, 2.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "teboot", Cat = PlayCat.Special, Name = "TIGHT END BOOT", Desc = "Fake the run, he slips out", Type = PlayType.Pass, Form = "te", PlayAction = true,
                X = new[] { L(0, 12), L(18, 17) }, Z = new[] { L(0.5, 1.5), L(-9, 4) }, RB = new[] { L(1.6, 2.5) }, EndX = C, EndZ = C, EndRB = S },
        };

        /// <summary>A play id ending in this mark is the play flipped to the other side (P4).</summary>
        public const char FlipMark = '!';
        public static bool IsFlipped(string id) => !string.IsNullOrEmpty(id) && id[id.Length - 1] == FlipMark;
        public static string BaseId(string id) => IsFlipped(id) ? id.Substring(0, id.Length - 1) : id;
        public static string Flipped(string id, bool flip) => flip ? BaseId(id) + FlipMark : BaseId(id);

        /// <summary>
        /// Dec 20 (Chris): the kick formations, for the fakes. Same spots as the real punt and field goal units:
        /// punt = gunners split wide on the line, the up-back 6 deep, the punter 13 deep; field goal = two wings
        /// tight, the holder 7 deep, the kicker (the back) 2 to the side of him and 2.6 behind.
        /// </summary>
        public static readonly Dictionary<string, Formation> KickForms = new Dictionary<string, Formation>
        {
            ["punt"] = new Formation { Id = "punt", Name = "PUNT", Xx = -19, Xz = -0.9, Zx = 19, Zz = -0.9, RBx = 0.7, RBz = -6, QB = -13 },
            ["fgf"] = new Formation { Id = "fgf", Name = "FIELD GOAL", Xx = -2.5, Xz = -1.3, Zx = 2.5, Zz = -1.3, RBx = -2.0, RBz = -9.6, QB = -7.1 },
        };

        /// <summary>A formation by id: the playbook's or a kick formation (shotgun when unknown).</summary>
        public static Formation Form(string id) =>
            Formations.TryGetValue(id ?? "", out var f) ? f : KickForms.TryGetValue(id ?? "", out var k) ? k : Formations["gun"];

        /// <summary>
        /// Dec 20 (Chris: "fake field goal and fake punt, run and pass plays"): the fakes. They aren't in the
        /// regular tabs: the SPECIAL TEAMS tab offers them on 4th down next to PUNT and FIELD GOAL.
        /// Route legs as in the playbook: X and Z (inward, forward), the back (outward on the play side, forward).
        /// </summary>
        public static readonly OffPlay[] Fakes =
        {
            new OffPlay { Id = "fakepuntrun", Cat = PlayCat.Special, Name = "FAKE PUNT RUN", Desc = "Snap to the up-back, he takes it", Type = PlayType.Run, Form = "punt",
                Fake = FakeKind.Punt, DirectSnap = true, RunPath = new[] { L(2.6, -4.6), L(5.5, -2.2), L(7, 1), L(7.5, 9) } },
            new OffPlay { Id = "fakepuntpass", Cat = PlayCat.Special, Name = "FAKE PUNT PASS", Desc = "Punter throws: gunner up the sideline, up-back in the flat", Type = PlayType.Pass, Form = "punt",
                Fake = FakeKind.Punt, X = new[] { L(0, 24) }, Z = new[] { L(0, 8), L(-3, 7.5) }, RB = new[] { L(3, 3), L(10, 8) }, EndX = C, EndZ = S, EndRB = C },
            new OffPlay { Id = "fakefgrun", Cat = PlayCat.Special, Name = "FAKE FG RUN", Desc = "Holder pitches to the kicker on the sweep", Type = PlayType.Run, Form = "fgf",
                Fake = FakeKind.FieldGoal, Pitch = true, RunPath = new[] { L(-0.2, -7.4), L(4.5, -5.2), L(8.5, -1.2), L(10, 8) } },
            new OffPlay { Id = "fakefgpass", Cat = PlayCat.Special, Name = "FAKE FG PASS", Desc = "Holder rolls out: wing to the corner, other wing over the middle", Type = PlayType.Pass, Form = "fgf",
                Fake = FakeKind.FieldGoal, X = new[] { L(-1, 4), L(5, 12) }, Z = new[] { L(-4, 4), L(-9, 14) }, RB = new[] { L(4, 1.5), L(8, 3) }, EndX = C, EndZ = C, EndRB = S },
        };

        public static bool IsFake(string id) { id = BaseId(id); foreach (var p in Fakes) if (p.Id == id) return true; return false; }

        public static OffPlay ById(string id)
        {
            id = BaseId(id);
            foreach (var p in Plays) if (p.Id == id) return p;
            foreach (var p in Fakes) if (p.Id == id) return p;
            return Plays[0];
        }

        public static bool Has(string id)
        {
            id = BaseId(id);
            foreach (var p in Plays) if (p.Id == id) return true;
            foreach (var p in Fakes) if (p.Id == id) return true;
            return false;
        }

        public static string CatName(PlayCat c) => c == PlayCat.Quick ? "QUICK" : c == PlayCat.Short ? "SHORT" : c == PlayCat.Deep ? "DEEP" : c == PlayCat.Run ? "RUN" : c == PlayCat.Trick ? "TRICK" : "SPECIAL";
    }

    /// <summary>The kicking plays. They are not in the playbook menu: the kickoff starts on its own, and punt and
    /// field goal are offered on 4th down.</summary>
    public static class Kicks
    {
        public static readonly OffPlay Kickoff = new OffPlay { Id = "kickoff", Name = "KICKOFF", Desc = "Kick it deep", Type = PlayType.Kick };
        public static readonly OffPlay Punt = new OffPlay { Id = "punt", Name = "PUNT", Desc = "Flip the field", Type = PlayType.Kick };
        public static readonly OffPlay FieldGoal = new OffPlay { Id = "fg", Name = "FIELD GOAL", Desc = "Three points", Type = PlayType.Kick };
    }
}
