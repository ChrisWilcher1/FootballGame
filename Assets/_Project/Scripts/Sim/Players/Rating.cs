namespace FootballGame.Sim.Players
{
    /// <summary>Every player rating (0-99). Each position group carries only some of them; the rest fall back to stand-ins.</summary>
    public enum Rating
    {
        ACC, // Throw Accuracy
        PWR, // Throw Power
        SPD, // Speed
        ACL, // Acceleration
        AGI, // Agility
        AWR, // Awareness
        STR, // Strength
        CAR, // Carrying
        BTK, // Break Tackle
        VIS, // Vision
        CTH, // Catching
        RTE, // Route Running
        REL, // Release
        JMP, // Jumping
        RBK, // Run Block
        PBK, // Pass Block
        MCV, // Man Coverage
        ZCV, // Zone Coverage
        TAK, // Tackling
        PRS, // Pass Rush
        BSH, // Block Shedding
        KPW, // Kick Power
        KAC, // Kick Accuracy
        STA, // Stamina: how long his turbo lasts, and how little a long run tires him
        RCT, // Reaction (derived stand-in)
        CMP, // Composure (derived stand-in)
        // Dec 29, split off from the rating that decided the play before. Nobody carries them yet: each stands in for that one.
        SAC, // Short accuracy (from ACC)
        MAC, // Medium accuracy (from ACC)
        DAC, // Deep accuracy (from ACC)
        TOR, // Throwing on the run (from AGI)
        CIT  // Catching in traffic (from CTH)
    }

    /// <summary>Position groups, which decide which ratings a player carries.</summary>
    public enum PositionGroup { QB, RB, WR, TE, OL, DL, LB, CB, S, K }

    /// <summary>Player traits. Flags so a player can have several.</summary>
    [System.Flags]
    public enum Traits
    {
        None = 0,
        Clutch = 1 << 0,
        HighMotor = 1 << 1,
        StrongHands = 1 << 2,
        QuickRelease = 1 << 3,
        BigHitter = 1 << 4,
        InjuryProne = 1 << 5,
        FumbleProne = 1 << 6,
        ExcellentBallCarrier = 1 << 7
    }
}
