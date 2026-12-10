using System.Collections.Generic;

namespace FootballGame.Sim.Teams
{
    public enum PlayType { Pass, Run, Kick }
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
    }

    public sealed class OffPlay
    {
        public string Id, Name, Desc, Form = "gun";
        public PlayType Type;
        public bool PlayAction, Screen;
        public Leg[] X, Z, RB;
        public RouteEnd EndX, EndZ, EndRB;
        public Leg[] RunPath;      // run plays: the back's path, (lateral toward the play side, depth from the LOS)
        public int Side = 1;
    }

    /// <summary>The 7-on-7 playbook, ported from the reference game's PLAYS7 / FORMS7 tables.</summary>
    public static class Playbook
    {
        static Leg L(double i, double f) => new Leg(i, f);
        const RouteEnd C = RouteEnd.Continue, S = RouteEnd.Sit;

        public static readonly Dictionary<string, Formation> Formations = new Dictionary<string, Formation>
        {
            ["gun"] = new Formation { Id = "gun", Name = "SHOTGUN", Xx = 13, Xz = -1, Zx = -13, Zz = -1, RBx = 1.8, RBz = -5.5, QB = -5 },
            ["twins"] = new Formation { Id = "twins", Name = "SHOTGUN TWINS", Xx = 13, Xz = -1, Zx = 8.5, Zz = -1.4, RBx = -1.8, RBz = -5.5, QB = -5 },
            ["empty"] = new Formation { Id = "empty", Name = "SHOTGUN EMPTY", Xx = 13, Xz = -1, Zx = -13, Zz = -1, RBx = 6, RBz = -1.4, QB = -5, RbWide = true },
            ["ace"] = new Formation { Id = "ace", Name = "PISTOL", Xx = 12, Xz = -1, Zx = -12, Zz = -1, RBx = 0, RBz = -7, QB = -3.6 },
            ["tight"] = new Formation { Id = "tight", Name = "TIGHT", Xx = 6, Xz = -1.4, Zx = -6, Zz = -1.4, RBx = 0, RBz = -6, QB = -1.6 },
        };

        public static readonly OffPlay[] Plays =
        {
            new OffPlay { Id = "slant", Name = "SLANTS", Desc = "Quick hitter", Type = PlayType.Pass,
                X = new[] { L(0, 2.5), L(7, 8) }, Z = new[] { L(0, 2.5), L(7, 8) }, RB = new[] { L(3, 1), L(9, 2.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "curl", Name = "CURL FLAT", Desc = "Move the sticks", Type = PlayType.Pass,
                X = new[] { L(0, 11), L(1.2, 8.5) }, Z = new[] { L(0, 6), L(-9, 6.5) }, RB = new[] { L(4, 0.5), L(11, 2) }, EndX = S, EndZ = C, EndRB = C },
            new OffPlay { Id = "mesh", Name = "MESH", Desc = "Crossers underneath", Type = PlayType.Pass,
                X = new[] { L(0, 4), L(15, 6) }, Z = new[] { L(0, 3), L(17, 4.5) }, RB = new[] { L(-1.5, 4), L(-3, 12) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "post", Name = "DEEP POST", Desc = "Shot play", Type = PlayType.Pass,
                X = new[] { L(0, 30) }, Z = new[] { L(0, 10), L(8, 28) }, RB = new[] { L(2, 3.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "verts", Name = "FOUR VERTS", Desc = "Stretch the safety", Type = PlayType.Pass,
                X = new[] { L(0, 32) }, Z = new[] { L(0, 32) }, RB = new[] { L(-1.8, 3), L(-1.8, 30) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "pa", Name = "PA BOOT", Desc = "Fake it, roll out", Type = PlayType.Pass, PlayAction = true,
                X = new[] { L(0, 12), L(18, 17) }, Z = new[] { L(0, 10), L(-7, 20) }, RB = new[] { L(-1.6, 2.5), L(-9, 3.5), L(-14, 4) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "screen", Name = "HB SCREEN", Desc = "Let them come", Type = PlayType.Pass, Screen = true,
                X = new[] { L(0, 22) }, Z = new[] { L(0, 3), L(6, 9) }, RB = new[] { L(4, -0.6), L(7.5, -1.2) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "smash7", Name = "TWINS SMASH", Desc = "Hitch + corner", Type = PlayType.Pass, Form = "twins",
                X = new[] { L(0, 5.5), L(0.4, 5) }, Z = new[] { L(0, 10), L(-7, 18) }, RB = new[] { L(-3, 1), L(-9, 2.5) }, EndX = S, EndZ = C, EndRB = S },
            new OffPlay { Id = "flood7", Name = "TWINS FLOOD", Desc = "Clear, out, flat", Type = PlayType.Pass, Form = "twins",
                X = new[] { L(0, 28) }, Z = new[] { L(0, 10), L(-7, 9.5) }, RB = new[] { L(4, 0.5), L(13, 2) }, EndX = C, EndZ = S, EndRB = C },
            new OffPlay { Id = "wheel", Name = "RB WHEEL", Desc = "Back up the sideline", Type = PlayType.Pass,
                X = new[] { L(0, 12), L(9, 12.5) }, Z = new[] { L(0, 10), L(8, 26) }, RB = new[] { L(4, 0), L(9, 3), L(10, 22) }, EndX = C, EndZ = C, EndRB = C },
            new OffPlay { Id = "fades", Name = "DOUBLE FADE", Desc = "Red zone jump balls", Type = PlayType.Pass, Form = "tight",
                X = new[] { L(-2, 8), L(-3, 20) }, Z = new[] { L(-2, 8), L(-3, 20) }, RB = new[] { L(3, 1), L(8, 2) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "stick", Name = "STICK", Desc = "Sit in the hole", Type = PlayType.Pass,
                X = new[] { L(0, 6), L(0.6, 5.4) }, Z = new[] { L(0, 3.5), L(-7, 4.5) }, RB = new[] { L(-3, 1), L(-9, 2) }, EndX = S, EndZ = C, EndRB = C },
            new OffPlay { Id = "dagger", Name = "DAGGER", Desc = "Clear out, dig under", Type = PlayType.Pass,
                X = new[] { L(0, 14), L(11, 14.5) }, Z = new[] { L(0, 30) }, RB = new[] { L(2, 3.5) }, EndX = C, EndZ = C, EndRB = S },
            new OffPlay { Id = "snag", Name = "TWINS SNAG", Desc = "Corner, snag, flat", Type = PlayType.Pass, Form = "twins",
                X = new[] { L(0, 7), L(-6, 16) }, Z = new[] { L(0, 5), L(3, 5.5) }, RB = new[] { L(-4, 0.5), L(-11, 2) }, EndX = C, EndZ = S, EndRB = C },
            new OffPlay { Id = "counter", Name = "HB COUNTER", Desc = "Step away, cut back", Type = PlayType.Run, Form = "ace",
                RunPath = new[] { L(-1.6, -6.2), L(0.7, -3.9), L(3, -1.2), L(4.2, 9) } },
            new OffPlay { Id = "dive", Name = "HB DIVE", Desc = "Hit the A gap", Type = PlayType.Run,
                RunPath = new[] { L(0.3, -3), L(0.3, 8) } },
            new OffPlay { Id = "toss", Name = "HB TOSS", Desc = "Get to the edge", Type = PlayType.Run,
                RunPath = new[] { L(7.5, -5), L(11.5, -2.2), L(12, 9) } },
        };

        public static OffPlay ById(string id)
        {
            foreach (var p in Plays) if (p.Id == id) return p;
            return Plays[0];
        }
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
