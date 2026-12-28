using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// Phase 2, milestone 4: zone defenders close on the receiver in their area and stand in the throwing lane, look for one
    /// nobody has when their own area is empty, read the throwing motion, and get a hand on a ball that passes within reach.
    /// </summary>
    public sealed partial class Match
    {
        /// <summary>Underneath zones: how far toward the receiver he goes (0 = stays on his spot, 1 = all the way), the most yards
        /// he may leave his spot, how far on the passer's side of the receiver he plays, and the extra yards he looks for a
        /// receiver nobody has when his own area is empty.</summary>
        public double ZoneClose = 0.85, ZoneLeashMax = 8, Undercut = 1.2, ZoneHelp = 5;

        /// <summary>Where an underneath zone defender wants to be: on the passer's side of where the receiver is going, as far
        /// as he has read it (his zone reaction lags a cut).</summary>
        void LaneSpot(Player d, Player w, double react, double dt, out double x, out double z)
        {
            double k = Math.Min(1, dt / Math.Max(0.05, react));
            d.SeenVx += (w.B.Vx - d.SeenVx) * k; d.SeenVz += (w.B.Vz - d.SeenVz) * k;
            x = w.B.X + d.SeenVx * 0.2; z = w.B.Z + d.SeenVz * 0.2;
            double qx = Passer.B.X - x, qz = Passer.B.Z - z, m = Math.Max(0.1, SimMath.Hypot(qx, qz)), u = Math.Min(Undercut, m * 0.3);
            x += qx / m * u; z += qz / m * u;
        }

        /// <summary>A deep third or half: yards he keeps over a receiver still running up the field, and over one he has seen
        /// stop or break; and the least depth he gives up to come down on him.</summary>
        public double DeepStem = 5, DeepSquat = 2.8, DeepLeast = 7, DeepHold = 3;

        /// <summary>Yards the middle safety keeps over the deepest receiver: he turns and runs before he is run by.</summary>
        public double MiddleCushion = 7;

        /// <summary>How deep a deep defender on the outside plays: over the receiver in his part of the field, not on a spot 15
        /// yards off with nobody near it. The man in the middle stays home, so there is still help over the top.</summary>
        double MatchDepth(Player d, Player w, double home, double react, double dt)
        {
            d.SeenVz += (w.B.Vz - d.SeenVz) * Math.Min(1, dt / Math.Max(0.05, react));
            double over = SimMath.Lerp(DeepSquat, DeepStem, SimMath.Clamp((d.SeenVz - 1) / 4, 0, 1));
            double z = Math.Min(home, Math.Max(Los + DeepLeast, w.B.Z + over));
            // he gives no ground up to a man coming at him: coming down is for one he has seen stop or break
            return d.SeenVz > DeepHold ? Math.Max(z, Math.Min(home, d.B.Z)) : z;
        }

        /// <summary>How far the middle safety leaves the middle, and how many yards shallower than the deepest receiver another
        /// one still counts as a threat to get behind him.</summary>
        public double MiddleLean = 0.6, ThreatDepth = 6;

        /// <summary>The one man over the top plays between the receivers who can beat him, not on top of the first one: leaning
        /// all the way to one side left the other a free run at the end zone.</summary>
        double MiddleOfThreats(Player deepest)
        {
            double lo = deepest.B.X, hi = lo;
            foreach (var role in Roles.Eligible)
            {
                var w = Off[(int)role];
                if (w.B.Down || w.Route.Count == 0 || w.BlockOn != null || w.B.Z < Los + 3 || w.B.Z < deepest.B.Z - ThreatDepth || w.B.Vz < 3) continue;
                lo = Math.Min(lo, w.B.X); hi = Math.Max(hi, w.B.X);
            }
            return (lo + hi) / 2;
        }

        /// <summary>Yards downfield from which a pass is a deep ball every deep or man defender on that side sprints with.</summary>
        public double DeepBall = 16;

        /// <summary>A deep defender goes for a deep ball unless he would be this many yards short when it comes down: near enough
        /// to make the tackle, not only the play on the ball.</summary>
        public double DeepBallSlack = 7;

        /// <summary>A deep ball is up and he has seen it: whoever has the man it goes to, and the deep defenders, run flat out
        /// with the receiver, who is sprinting too.</summary>
        bool RunsWithDeepBall(Player d)
        {
            var f = Ball.Fl;
            if (f.Kick || f.Snap || f.Away || Kick != KickKind.None || Play.Fake != FakeKind.None || f.Ez < Los + DeepBall) return false;
            if (PlayT - f.T0 < Attr.React(d.A, Ctx(d)) + FindBallDelay(d)) return false;
            return d.Job.Deep || d.Job.Type == JobType.Man && f.Tgt != null && d.Job.On == f.Tgt.ORole;
        }

        /// <summary>Yards past the line from which a man defender sprints with a receiver he has seen running deep and who is about
        /// to get behind him (0: never before the throw).</summary>
        public double ManSprint = 3;

        bool RunsWithHisMan(Player d)
        {
            if (ManSprint <= 0 || d.Job.Type != JobType.Man || d.BeatT > 0 || Play.Fake != FakeKind.None) return false;
            var w = Off[(int)d.Job.On];
            return !w.B.Down && w.B.Z > Los + ManSprint && d.SeenVz > 5 && w.B.Z > d.B.Z - 1;
        }

        /// <summary>The nearest receiver no other defender has, within reach of this spot, or null.</summary>
        Player Uncovered(Player me, double x, double z, double reach)
        {
            Player best = null; double bk = reach;
            foreach (var role in Roles.Eligible)
            {
                var w = Off[(int)role];
                if (w.B.Down || w.Route.Count == 0 || w.BlockOn != null || w.B.Z < Los - 1) continue;
                double k = SimMath.Hypot(w.B.X - x, w.B.Z - z);
                if (k >= bk) continue;
                bool had = false;
                foreach (var d in Def)
                    if (d != me && !d.B.Down && (d.Job.Type == JobType.Man ? d.Job.On == role : d.Job.Type == JobType.Zone && d.ZoneTgt == w && (!d.Job.Deep || Dist(d, w) < 5))) { had = true; break; }
                if (!had) { bk = k; best = w; }
            }
            return best;
        }

        // ================================================================ the throwing motion

        /// <summary>The share of the passer's motion a defender looking at him gains on the ball (Awareness 50 and 99).</summary>
        public double MotionSlow = 0.2, MotionSharp = 0.7;

        /// <summary>Seconds sooner he breaks because he saw the arm come up. Never more than the motion itself took, so nobody
        /// moves before his reaction time has passed since it began.</summary>
        double ReadsThrow(Player d, Flight f)
        {
            if (f.Wind <= 0 || Play.Fake != FakeKind.None || FindBallDelay(d) > 0) return 0;
            return f.Wind * SimMath.Lerp(MotionSlow, MotionSharp, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1));
        }

        // ================================================================ a ball within reach

        /// <summary>A hand on a ball passing by: how high he reaches standing (jumping comes on top), how far to the side, his
        /// best chance to touch it, and the share of touches he holds on to with average hands.</summary>
        public double TipHigh = 2.6, TipWide = 1.0, TipBest = 0.6, TipCatch = 0.2;

        /// <summary>A long ball hangs, and a defender who is there has time to play it: added to the chance he breaks it up, in full
        /// from 24 yards in the air on.</summary>
        public double DeepContest = 0.05;

        SimRandom _tipRng = new SimRandom(2);   // its own dice, so a man in the lane doesn't change the rest of the game's

        /// <summary>The ball is on its way: a defender it passes within reach, who has had time to see it, may knock it down or
        /// pick it off. One try a man for each throw. The catch point itself belongs to ResolveFlight.</summary>
        bool TipTick(Flight f)
        {
            if (f.Away || f.Kick || f.Snap || Kick != KickKind.None || Play.Fake != FakeKind.None) return false;
            if (SimMath.Hypot(Ball.X - f.Ex, Ball.Z - f.Ez) < 1.6 || SimMath.Hypot(Ball.X - f.Sx, Ball.Z - f.Sz) < 1.5) return false;
            foreach (var d in Def)
            {
                if (d.B.Down || d.Eng != null || d.TipT0 == f.T0) continue;
                double k = Dist(d, Ball.X, Ball.Z), high = TipHigh + (Eff(d, Rating.JMP) - 70) / 100;
                if (k > TipWide || Ball.Y > high) continue;
                // wait for the closest point: the ball comes nearer for a moment yet
                double vx = (f.Ex - f.Sx) / f.T, vz = (f.Ez - f.Sz) / f.T;
                if ((d.B.X - Ball.X) * vx + (d.B.Z - Ball.Z) * vz > 0.25 * SimMath.Hypot(vx, vz) * 0.5) continue;
                d.TipT0 = f.T0;
                double need = Attr.React(d.A, Ctx(d)) + (d.SawT0 == f.T0 ? 0 : FindBallDelay(d)) - ReadsThrow(d, f), had = PlayT - f.T0;
                double ready = SimMath.Clamp((had - need) / 0.25, 0, 1);
                double p = TipBest * ready * (1 - 0.6 * k / TipWide) * (1 + (Math.Max(Eff(d, Rating.ZCV), Eff(d, Rating.MCV)) - 75) / 100)
                           * (Ball.Y > high - 0.4 ? 0.6 : 1) * (d.Job.Type == JobType.Rush ? 0.5 : 1);
                if (_tipRng.Next() >= p) continue;
                if (_tipRng.Next() < SimMath.Clamp(TipCatch * _intMult + (Eff(d, Rating.CTH) - 60) / 150, 0.05, 0.6)) { Ball.Fl = null; Interception(d); return true; }
                Ball.Fl = null;
                StatPassDefended("BROKEN UP", f.Tgt, d); LoosePass("BROKEN UP", d);
                return true;
            }
            return false;
        }
    }
}
