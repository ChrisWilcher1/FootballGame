using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>What a defender does about a runner: only one of the last four each, everybody else chases.</summary>
    public enum RunRole { Chase, Force, Cutback, Trail, Deep }

    /// <summary>
    /// Phase 2, milestone 3: run support. Defenders read a run from the way the back is going before he has the ball, and
    /// once somebody carries it they share the work out: one keeps outside him, one stays behind for the cutback, one stays
    /// on top, and the rest run to him. A man a person is steering is left out, so his teammates cover for him.
    /// </summary>
    public sealed partial class Match
    {
        /// <summary>How soon a run is read before the handoff, as a share of the defender's Recognize time.</summary>
        public double RunKeyK = 0.85;
        /// <summary>Before the handoff: how deep the backers fill (yards past the line), how deep the last man stays with nobody
        /// behind him, and their share of top speed.</summary>
        public double FitDepth = 4, LastFit = 6, FitSpeed = 0.85;
        /// <summary>Seconds ahead a pursuer looks for a place to cut the runner off, and how much of a sideways run a far one
        /// expects to turn up the field (0 to 1).</summary>
        public double PursuitT = 4, TurnUp = 0.7;
        /// <summary>The most seconds down the runner's path that a man still in front of him aims when he can't win the race.</summary>
        public double LongLead = 1.8;
        /// <summary>The edge man: the least yards outside the runner to be given the job (a little inside counts), the yards he
        /// keeps outside him, and the seconds of the runner's sideways speed he adds. All fade out as he closes.</summary>
        public double ForceFrom = -0.5, ForceOut = 1.6, ForceLead = 0.3;
        /// <summary>Yards behind the runner the cutback man keeps, and the backside rusher's share of top speed.</summary>
        public double CutbackIn = 1.4, TrailSpeed = 0.75;
        /// <summary>Yards the last man keeps on top of a runner who still has help to beat, and his speed doing it.</summary>
        public double DeepCushion = 7, DeepSpeed = 0.7;

        /// <summary>Against a tight end: how far outside him and how deep the corner on his side meets a run.</summary>
        public double TeEdgeOut = 3, TeEdgeDepth = 2, TeHalfDepth = 9;

        /// <summary>He has seen that it's a run (Awareness, and a little luck). The ball hasn't been handed over yet.</summary>
        bool KeysRun(Player d) => Kick == KickKind.None && Play.Type == PlayType.Run && Play.Fake == FakeKind.None && !Handed && Ball.Holder == Passer
            && d.Job.Type != JobType.Rush && PlayT > Attr.Recognize(d.A, Ctx(d)) * RunKeyK + d.NoiseX * 0.06;

        /// <summary>Steps to his fit: the backers to where the back is heading right now (so a counter fools them), a corner
        /// whose man is blocking to the outside of it, a deep man sideways without coming up.</summary>
        void FitRun(Player d, double dt)
        {
            var b = d.B; var rb = O(OffRole.RB).B; double flow = rb.X + rb.Vx * 0.45, top = b.Caps.Top;
            b.Pedal = false;
            if (d.DRole == DefRole.CBZ && Playbook.NeedsTe(Play))
            {
                // the corner on the tight end's side has nobody split out to cover: he is the edge, outside everybody. In a
                // two-deep call he and the other corner are the last men, so he stays back
                var te = O(OffRole.Z).B;
                Move.MoveToward(b, te.X + Math.Sign(te.X - Bx) * TeEdgeOut, d.Job.Zone == ZoneSpot.Half && d.Job.Deep ? Math.Max(b.Z, Los + TeHalfDepth) : Los + TeEdgeDepth, top * FitSpeed, dt);
                return;
            }
            if (d.Job.Deep) { Move.MoveToward(b, SimMath.Lerp(b.X, flow, 0.3), b.Z, top * 0.5, dt); return; }
            if (d.Job.Type == JobType.Man && d.Job.On != OffRole.RB)
            {
                var w = Off[(int)d.Job.On].B; double outside = Math.Sign(w.X - Bx);
                Move.MoveToward(b, w.X + outside * 0.6, Math.Max(Los + 2, w.Z + 1.5), top * 0.7, dt);
                return;
            }
            // with nobody deep behind them, the last one doesn't come all the way up
            bool last = true; foreach (var o in Def) if (o != d && !o.B.Down && (o.Job.Deep || o.B.Z > b.Z)) last = false;
            Move.MoveToward(b, SimMath.Clamp(flow, b.X - 5, b.X + 5), Los + (last ? LastFit : FitDepth), top * FitSpeed, dt);
        }

        /// <summary>Shares the roles out again, as often as the blocks are planned.</summary>
        void PlanPursuit()
        {
            foreach (var d in Def) d.Role = RunRole.Chase;
            var car = Ball.Holder;
            if (Kick != KickKind.None || Play.Fake != FakeKind.None || Returning || car == null || !car.Offense || (car == Passer && !Scramble)) return;
            double s = FlowSide(car);
            Player force = null, cut = null, deep = null; double fk = 16, ck = 12, dk = DeepCushion - 1;
            foreach (var d in Def)
            {
                if (d.B.Down || d.Eng != null || d.Stun > 0 || IsHuman(d)) continue;
                double ahead = d.B.Z - car.B.Z;
                if (ahead > dk && Math.Abs(d.B.X - car.B.X) < ahead + 6) { dk = ahead; deep = d; }
            }
            foreach (var d in Def)
            {
                if (d == deep || d.B.Down || d.Eng != null || d.Stun > 0 || IsHuman(d)) continue;
                double ahead = d.B.Z - car.B.Z, outside = (d.B.X - car.B.X) * s, k = Dist(d, car);
                // the outside rusher the run goes away from: home for the cutback, not flat out down the line
                if (d.Job.Contain && outside < 0 && car.B.Z < Los + 0.5) { d.Role = RunRole.Trail; continue; }
                if (ahead < 0) continue;
                if (outside > ForceFrom && k < fk) { fk = k; force = d; }
                else if (outside < -0.8 && k < ck) { ck = k; cut = d; }
            }
            if (deep != null) deep.Role = RunRole.Deep;
            if (force != null) force.Role = RunRole.Force;
            if (cut != null) cut.Role = RunRole.Cutback;
        }

        /// <summary>The way the run is going: +1 toward larger x.</summary>
        double FlowSide(Player car) { double v = Math.Abs(car.B.Vx) > 1 ? car.B.Vx : car.B.X - Bx; return v < 0 ? -1 : 1; }

        /// <summary>Bends the chase to his role. True when he is only keeping his distance (no tackle yet).</summary>
        bool KeepRole(Player d, Player car, ref double tx, ref double tz, ref double sp)
        {
            if (d.Role == RunRole.Chase) return false;
            double k = Dist(d, car), far = SimMath.Clamp((k - 2) / 3, 0, 1), s = FlowSide(car), ahead = d.B.Z - car.B.Z, edge = Field.HalfWidth - 1;
            switch (d.Role)
            {
                case RunRole.Force: tx = SimMath.Clamp(s * Math.Max(s * tx, s * (car.B.X + car.B.Vx * ForceLead * far) + ForceOut * far), -edge, edge); break;
                case RunRole.Cutback: tx = s * Math.Min(s * tx, s * (car.B.X + car.B.Vx * 0.3) - CutbackIn * far); break;
                case RunRole.Trail: tx = s * Math.Min(s * tx, s * (car.B.X + car.B.Vx * 0.3) - CutbackIn * far); sp *= TrailSpeed; break;
                case RunRole.Deep:
                    if (ahead <= DeepCushion || !HelpAhead(d, car)) break;
                    tx = car.B.X + car.B.Vx * 0.4; tz = Math.Max(car.B.Z + DeepCushion, d.B.Z - 2); sp *= DeepSpeed;
                    return true;
            }
            return false;
        }

        /// <summary>Somebody else can still stop the runner before he gets to this man.</summary>
        bool HelpAhead(Player last, Player car)
        {
            foreach (var d in Def) if (d != last && !d.B.Down && d.Eng == null && d.B.Z > car.B.Z - 0.5 && Dist(d, car) < 7) return true;
            return false;
        }
    }
}
