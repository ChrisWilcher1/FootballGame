namespace FootballGame.Sim.Teams
{
    /// <summary>7-on-7 offense: center, two guards, quarterback, running back and two receivers.</summary>
    public enum OffRole { C, LG, RG, QB, RB, X, Z }

    /// <summary>7-on-7 defense: two tackles, a rush/drop outside backer, a middle backer, two corners and a safety.</summary>
    public enum DefRole { DL, DT2, OLBL, LB, CBX, CBZ, S }

    public static class Roles
    {
        public const int Count = 7;
        public static readonly OffRole[] Eligible = { OffRole.X, OffRole.Z, OffRole.RB };

        public static string ShortName(OffRole r) => r switch
        {
            OffRole.C => "C", OffRole.LG => "LG", OffRole.RG => "RG", OffRole.QB => "QB",
            OffRole.RB => "RB", OffRole.X => "WR", OffRole.Z => "WR", _ => "?"
        };

        public static string ShortName(DefRole r) => r switch
        {
            DefRole.DL => "DT", DefRole.DT2 => "DT", DefRole.OLBL => "OLB", DefRole.LB => "MLB",
            DefRole.CBX => "CB", DefRole.CBZ => "CB", DefRole.S => "S", _ => "?"
        };
    }
}
