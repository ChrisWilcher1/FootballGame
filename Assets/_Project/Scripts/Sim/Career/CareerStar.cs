using System;
using FootballGame.Sim.Matches;

namespace FootballGame.Sim.Career
{
    /// <summary>A play built around your player, shown first on the play-call screen.</summary>
    public sealed class FeaturedPlay
    {
        public string Id, Why;
        public FeaturedPlay(string id, string why) { Id = id; Why = why; }
    }

    // =====================================================================================================
    // "Your unit, starring you" (Chris picked it, Dec 10): in career games you call and play the whole unit,
    // but your created player is the star. The play-call screen leads with two or three plays built around
    // your position, big plays by your player earn development on the spot, and your own numbers drive
    // most of what a game is worth. Pure C#: no Unity types.
    // =====================================================================================================
    public static class CareerStar
    {
        /// <summary>Most big-play development points one game can give.</summary>
        public const int BigPlayCap = 4;

        /// <summary>
        /// The featured plays for your position: offense play ids for QB, RB, WR (the X receiver) and TE (the Z
        /// receiver); defense call ids for defenders. Every id is a real Playbook play or DefenseCalls call.
        /// </summary>
        public static FeaturedPlay[] For(CareerPos p)
        {
            switch (p)
            {
                case CareerPos.QB: return new[] { new FeaturedPlay("post", "Your deep shot"), new FeaturedPlay("pa", "Fake it and throw on the run"), new FeaturedPlay("verts", "Pick your deep ball") };
                case CareerPos.RB: return new[] { new FeaturedPlay("counter", "Your cutback run"), new FeaturedPlay("toss", "You to the edge"), new FeaturedPlay("wheel", "You up the sideline") };
                case CareerPos.WR: return new[] { new FeaturedPlay("dagger", "Your dig over the middle"), new FeaturedPlay("curl", "Your curl at the sticks"), new FeaturedPlay("slant", "Your quick slant") };
                case CareerPos.TE: return new[] { new FeaturedPlay("post", "Your deep post"), new FeaturedPlay("smash7", "Your corner route"), new FeaturedPlay("flood7", "Your out route") };
                case CareerPos.LB: return new[] { new FeaturedPlay("lbblitz", "You come late through the gap"), new FeaturedPlay("firezone", "You come off the edge"), new FeaturedPlay("man", "You take the back") };
                case CareerPos.CB: return new[] { new FeaturedPlay("cover1", "You press the top receiver"), new FeaturedPlay("blitz", "You on an island"), new FeaturedPlay("zone", "You sit in the deep third") };
                case CareerPos.S: return new[] { new FeaturedPlay("cover1", "You patrol the middle"), new FeaturedPlay("zone", "You read the quarterback"), new FeaturedPlay("sfire", "You walk down and blitz the edge") };
                default: return new[] { new FeaturedPlay("rush3", "You lead the rush"), new FeaturedPlay("blitz", "Everybody goes, you first"), new FeaturedPlay("firezone", "You and the linebacker") };
            }
        }

        /// <summary>
        /// One play's big moment for your player, from your stat line before and after the play: a touchdown,
        /// a turnover, a sack, a tackle for loss or a gain of 20+ yards. At most one point a play.
        /// Returns 0 and null when the play was routine.
        /// </summary>
        public static (int pts, string label) BigPlay(CareerPos pos, StatLine before, StatLine after)
        {
            if (before == null || after == null) return (0, null);
            int d(Func<StatLine, int> f) => f(after) - f(before);
            if (pos == CareerPos.QB && d(s => s.PassTd) > 0) return (1, "TOUCHDOWN PASS");
            if (d(s => s.RushTd + s.RecTd + s.DefTd) > 0) return (1, "TOUCHDOWN");
            if (d(s => s.DefInt) > 0) return (1, "INTERCEPTION");
            if (d(s => s.FF) > 0) return (1, "FORCED FUMBLE");
            if (d(s => s.Sack) > 0) return (1, "SACK");
            if (d(s => s.Tfl) > 0) return (1, "TACKLE FOR LOSS");
            int pass = d(s => s.PassYd), rush = d(s => s.RushYd), rec = d(s => s.RecYd);
            if (pos == CareerPos.QB && pass >= 20) return (1, pass + "-YARD STRIKE");
            if (rec >= 20) return (1, rec + "-YARD CATCH");
            if (rush >= 20) return (1, rush + "-YARD RUN");
            return (0, null);
        }
    }
}
