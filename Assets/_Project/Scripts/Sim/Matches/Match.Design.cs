using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>What the called play asks of a blocker. None: the biggest threat in front of him (PlanBlocks alone).</summary>
    public enum FrontJob { None, Lead, KickOut, Crack, Wall }

    /// <summary>
    /// Dec 27 (Chris: "the blockers have to block the way that the play is designed"): each play's own blocking on top of
    /// the matching in Match.Blocking. A man with a job goes where the play needs him and only takes the men who matter
    /// there; everybody else is matched to what is left. Nothing here decides who wins a block. Also the plays on which the
    /// ball changes hands more than once.
    /// </summary>
    public sealed partial class Match
    {
        // ================================================================ who has what job

        /// <summary>+1 or -1: the side the called play goes to, toward larger x.</summary>
        double PlaySide => Flip * (Play != null ? Play.Side : 1);
        double Lat(double x) => (x - Bx) * PlaySide;

        void SetFront()
        {
            foreach (var e in Off) e.Front = FrontJob.None;
            if (Kick != KickKind.None) return;
            Player near = O(Play.Side > 0 ? OffRole.LG : OffRole.RG), far = O(Play.Side > 0 ? OffRole.RG : OffRole.LG), c = O(OffRole.C), edge = O(OffRole.X);
            switch (Play.Front)
            {
                case FrontBlock.Pull: far.Front = FrontJob.Lead; break;
                case FrontBlock.Kick: far.Front = FrontJob.KickOut; break;
                case FrontBlock.Crack: near.Front = FrontJob.Lead; edge.Front = FrontJob.Crack; break;
                case FrontBlock.Peel: near.Front = c.Front = FrontJob.Lead; if (Play.XPath == null) edge.Front = FrontJob.Crack; break;
                case FrontBlock.Wall: near.Front = c.Front = far.Front = FrontJob.Wall; break;
            }
        }

        /// <summary>
        /// The center's read of the defense at the lineup (Awareness): which men back off the line are coming. A man who hides it
        /// (the delayed blitzer) is read far less often. A read blitzer is somebody's man from the snap on.
        /// </summary>
        void ReadBlitz()
        {
            var c = O(OffRole.C); double aw = SimMath.Clamp((Eff(c, Rating.AWR) - 50) / 49, 0, 1);
            var dice = new SimRandom(Rng.State ^ 0x6C8E9CF5u);   // its own, so reading a blitz changes nothing else on the play
            foreach (var d in Def) d.BlitzRead = dice.Next() < SimMath.Lerp(BlitzReadMin, BlitzReadMax, aw) * (d.Job.Delay ? 0.4 : 1) && d.Job.Type == JobType.Rush;
        }
        /// <summary>How often a blitz from depth is read before the snap: Awareness 50 and 99.</summary>
        public double BlitzReadMin = 0.35, BlitzReadMax = 0.95;

        /// <summary>When he leaves for his job: at the snap for a pull, later when the line sells something first. On a screen the
        /// center slips out first, underneath the guard, and the back-side guard last, so the passer has time to throw it.</summary>
        double LeaveTime(Player e) => Play.LeaveAt + (e.Front != FrontJob.Wall ? 0 : e.ORole == OffRole.C ? -0.2 : e.ORole == FarGuard ? WallLast : 0);
        OffRole FarGuard => Play.Side > 0 ? OffRole.RG : OffRole.LG;
        /// <summary>How much later the back-side guard leaves on a screen.</summary>
        public double WallLast = 0.45;

        /// <summary>He is doing what the play asks of him now (out of the first block, not yet a free blocker).</summary>
        bool OnJob(Player e) => e.Front != FrontJob.None && Phase == Phase.Live && PlayT >= LeaveTime(e) && !Returning && !(Ball.Loose && !_looseIsPass) && !Scramble;

        /// <summary>The screen is being set up or run: the wall blocks for the back, not for the passer.</summary>
        bool OnWall(Player e) => e.Front == FrontJob.Wall && OnJob(e);

        /// <summary>
        /// Anticipating a blitz: a guard who is meant to pull stays home when more men are seen coming than the two he would
        /// leave behind can take. The man a kick-out block is meant for doesn't count: he gets blocked anyway.
        /// </summary>
        void CheckPull()
        {
            if (Play.Front != FrontBlock.Pull && Play.Front != FrontBlock.Kick && Play.Front != FrontBlock.Crack || Handed || PlayT > 0.7) return;
            int inside = 0; double hole = Lat(RunHole().X);
            foreach (var d in Def) if (RushSeen(d) && !(Play.Front == FrontBlock.Kick && Lat(d.B.X) > hole - 0.5)) inside++;
            // a man coming around the side he pulls from would run the play down from behind, and one blitzing off the other
            // edge is in the backfield before he gets there: the guard on that side takes him
            foreach (var d in Def) if (RushSeen(d) && Play.Front != FrontBlock.Crack && (Lat(d.B.X) < -2 || d.Job.Blitz && Lat(d.B.X) > 2)) inside = 9;
            if (inside <= 2) return;
            foreach (var e in Off) if ((e.Front == FrontJob.Lead || e.Front == FrontJob.KickOut) && IsLineman(e)) e.Front = FrontJob.None;
        }

        /// <summary>He leaves his first block on purpose: nobody won it, so nobody is thrown aside.</summary>
        void LeaveBlocks()
        {
            foreach (var e in Off)
            {
                if (e.Front == FrontJob.None || Play.LeaveAt <= 0 || e.Eng == null || e.Left || !OnJob(e)) continue;
                var man = e.Eng;
                e.Left = true;
                if (IsHuman(man) && Play.Front != FrontBlock.Wall) continue;
                man.Eng = null; man.B.InContact = false; e.Eng = null; e.B.InContact = false; e.BlockOn = null;
                e.BeatenBy = man; e.BeatenAt = PlayT - BeatenLag;   // he doesn't pick the same man up again
                if (e.Act == Act.Block) e.SetAct(Act.None, 0);
            }
        }

        /// <summary>Two of the three linemen are out in front of the back.</summary>
        bool WallSet()
        {
            var rb = O(OffRole.RB).B; int n = 0;
            foreach (var e in Off) if (e.Front == FrontJob.Wall && !e.B.Down && Math.Abs(e.B.X - rb.X) < 3.5 && e.B.Z > rb.Z + 1) n++;
            return n >= 2 && PlayT > 1.1;
        }

        /// <summary>Somebody read it and is standing on the back: the passer looks elsewhere.</summary>
        bool ScreenDead(Player qb)
        {
            var rb = O(OffRole.RB);
            foreach (var d in Def) if (!d.B.Down && d.Eng == null && Dist(d, rb) < 1.8 && Dist(d, qb) > 2) return true;
            return false;
        }

        // ================================================================ which man, and the way there

        /// <summary>What this man is worth to a blocker with a job, on top of the threat he is. Under -50: not his man at all.</summary>
        double JobWorth(Player e, Player d)
        {
            double lat = Lat(d.B.X), depth = d.B.Z - Los;
            double no = e.JobDone && e.Front != FrontJob.Wall ? 0 : -99;   // once he has got there he helps where he can
            switch (e.Front)
            {
                case FrontJob.Lead:
                    if (lat < Lat(JobSpot(e).X) - 3.2 && !(RushSeen(d) && lat > Lat(e.B.X) + 0.5)) return no;   // he doesn't run past a man coming at the play
                    return depth > 1.8 || d.Job.Type != JobType.Rush ? 4 : 1;     // up on a linebacker or a corner first
                case FrontJob.KickOut:
                    if (lat < Lat(RunHole().X) - 3.2 || depth > 7 || d.DRole <= DefRole.DT2 && !d.Job.Blitz) return no;
                    return 5 - Math.Abs(depth - 1) * 0.6;                        // the last man on the line
                case FrontJob.Crack:
                    double from = Lat(e.B.X);
                    if (lat > from + 0.5 || lat < 0.8 || depth > 5.5 || d.DRole <= DefRole.DT2 || from - lat > 7) return 0;   // too far in to crack: he blocks the man over him
                    return 4;
                case FrontJob.Wall:
                    var rb = O(OffRole.RB).B;
                    if (Math.Abs(d.B.X - rb.X) > 11 || depth < (Ball.Holder == O(OffRole.RB) ? -1.5 : -0.5)) return -99;   // let the rush go by
                    return 2;
            }
            return 0;
        }

        /// <summary>Where the job is: through the hole, around the edge, or his place in the wall.</summary>
        (double X, double Z) JobSpot(Player e)
        {
            double s = PlaySide;
            if (e.Front == FrontJob.Wall)
            {
                var rb = O(OffRole.RB); double x = rb.Route.Count > 0 && Ball.Holder != rb ? rb.Route[rb.Route.Count - 1].X : rb.B.X;
                double side = Math.Sign(x - Bx); if (side == 0) side = 1;
                double off = e.ORole == OffRole.C ? -0.6 : (e.ORole == OffRole.LG) == (Play.Side > 0) ? 2.2 : -3.4;
                return (SimMath.Clamp(x + side * off, -Field.HalfWidth + 2, Field.HalfWidth - 2), Los + (off < -1 ? 0.2 : 1.0));
            }
            double hole = Lat(RunHole().X);
            if (e.Front == FrontJob.Lead && Play.Front != FrontBlock.Pull) { hole = Math.Min(hole, 7) - (e.ORole == OffRole.C ? 2.4 : 0); }
            return (Bx + s * hole, Los + 2);
        }

        /// <summary>Nobody within reach yet: he runs to his spot, behind the line until he is there. False once he has got there.</summary>
        bool GoToJob(Player e, double dt)
        {
            if (!OnJob(e) || e.JobDone) return false;
            var b = e.B; var at = JobSpot(e);
            double left = (at.X - b.X) * Math.Sign(at.X - Bx == 0 ? PlaySide : at.X - Bx);
            if (e.Front == FrontJob.Wall)
            {
                if (Ball.Holder == O(OffRole.RB)) { e.JobDone = true; return false; }   // he has it: go
                // flat down the line behind the rush that has gone by; the center underneath, while the guard still has his man
                double z = Math.Abs(at.X - b.X) < 2.5 ? at.Z : e.ORole == OffRole.C && Math.Abs(b.X - Bx) < 2.4 ? Los - 2 : Los + 0.4;
                Move.MoveToward(b, at.X, z, b.Caps.Top, dt, 8);
                if (Dist(e, at.X, at.Z) < 0.8) b.FaceAt = 0;
                return true;
            }
            if (e.Front == FrontJob.Crack || left < 0.9 || b.Z > Los + 1) { e.JobDone = true; return false; }
            Move.MoveToward(b, at.X, Los - PullDepth, b.Caps.Top, dt, 9);
            return true;
        }
        /// <summary>How deep a guard runs behind the line when he pulls.</summary>
        public double PullDepth = 2.0;

        // ================================================================ the ball changes hands

        int _link; double _linkT; Player _prevHands;

        /// <summary>The ball still has to change hands on this play.</summary>
        public bool Exchanging => Play != null && Play.Chain != null && _link < Play.Chain.Length && Kick == KickKind.None;
        /// <summary>Who the ball goes to next on a trick play (null when it is where it ends up).</summary>
        public Player NextHands => Exchanging ? O(Play.Chain[_link].To) : null;
        /// <summary>The man with the ball is a passer who can throw it now (on a trick pass: once it has reached him).</summary>
        public bool CanThrow => Phase == Phase.Live && Play != null && Play.Type == PlayType.Pass && Ball.Holder == Passer && !Thrown && !Handed && !Scramble && !Exchanging;
        /// <summary>The man a pitch or a toss back is going to.</summary>
        public Player PitchTo => NextHands ?? O(OffRole.RB);
        /// <summary>The man the run is for: the back, or whoever ends up with the ball.</summary>
        Player Runner => O(Play.Last);

        (double X, double Z) LinkSpot(int k) => (Bx + PlaySide * Play.Chain[k].Lat, Los + Play.Chain[k].Depth);

        bool WaitsForBall(Player e)
        {
            if (Exchanging) for (int k = _link; k < Play.Chain.Length; k++) if (O(Play.Chain[k].To) == e) return true;
            return false;
        }

        /// <summary>Everybody who still has a part in the exchanges: the man with the ball runs to the next one, the next men
        /// time their run to meet him. The people playing don't steer it: it would never meet.</summary>
        bool ExchangeAI(Player e, double dt)
        {
            if (!Exchanging || Phase != Phase.Live || Returning || Ball.Loose || Thrown) return false;
            var h = Ball.Holder; var b = e.B; double top = b.Caps.Top;
            if (h == e)
            {
                var to = O(Play.Chain[_link].To); var at = LinkSpot(_link);
                if (e == QB && !e.Ran)
                {
                    // he opens up and meets the first man at the spot; a toss he throws from where he stands
                    if (Play.Chain[_link].Toss || Dist(e, at.X, at.Z) < 0.8) Move.MoveToward(b, b.X, b.Z, 0, dt); else Move.MoveToward(b, at.X, at.Z, top * 0.6, dt, 9);
                    b.Face = SimMath.AngleLerp(b.Face, DetMath.Atan2(to.B.X - b.X, to.B.Z - b.Z), Math.Min(1, dt * 10)); return true;
                }
                bool there = Dist(e, at.X, at.Z) < 0.7;
                Move.MoveToward(b, at.X, at.Z, there ? 0 : top * 0.85, dt, 9);
                if (there && Play.Chain[_link].Toss) b.Face = SimMath.AngleLerp(b.Face, DetMath.Atan2(to.B.X - b.X, to.B.Z - b.Z), Math.Min(1, dt * 12));
                return true;
            }
            // when does the ball get to him?
            double t = 0; double px = h != null ? h.B.X : b.X, pz = h != null ? h.B.Z : b.Z; bool standing = h == QB && !h.Ran;
            for (int k = _link; k < Play.Chain.Length; k++)
            {
                var at = LinkSpot(k); var to = O(Play.Chain[k].To);
                double mine = Covers(to.B.Speed, to.B.Caps.Top * 0.9, 1);   // yards in the next second
                if (!standing) t += SimMath.Hypot(at.X - px, at.Z - pz) / Math.Max(1, top * 0.85);
                double run = Dist(to, at.X, at.Z) / Math.Max(1, (mine + to.B.Caps.Top * 0.9) / 2);
                if (to == e)
                {
                    if (e == QB)
                    {
                        // the toss back: he drops a few steps, watching the back
                        Move.MoveToward(b, Bx, Los - 7.5, 6 * Rules.ArcadeRules.SpeedScale, dt);
                        return true;
                    }
                    double slack = t - run;
                    if (slack > 0.1 && k > _link || slack > 0.35)
                    {
                        // too early: he sells a block for a step, then goes
                        Move.MoveToward(b, b.X, Math.Min(Los - 0.8, b.Z + 0.2), 1.2, dt);
                        return true;
                    }
                    if (Play.Chain[k].Toss) Move.MoveToward(b, at.X, at.Z, top * 0.9, dt, 9);
                    else
                    {
                        // a yard deeper than the man bringing it, and through the spot at full speed
                        double dir = Math.Abs(at.X - b.X) > 2 ? Math.Sign(at.X - b.X) : 0;
                        Move.MoveToward(b, at.X + dir * 1.2, at.Z - Math.Abs(dir) * 0.5, top * 0.95, dt, 9);
                    }
                    return true;
                }
                t = Math.Max(t, run); px = at.X; pz = at.Z; standing = false;
            }
            return false;
        }

        /// <summary>Hands the ball on when the two men meet. If the play has been broken up, whoever has it keeps it.</summary>
        void ExchangeTick()
        {
            if (!Exchanging || Phase != Phase.Live) return;
            var h = Ball.Holder; if (h == null || !h.Offense) { if (Returning) _link = Play.Chain.Length; return; }
            var ex = Play.Chain[_link]; var to = O(ex.To);
            if (h.WrapBy != null || h.B.Down) return;
            if (_pitchDur > 0) { if (PlayT >= _pitchT0 + _pitchDur) { _pitchDur = 0; Give(h, to); } return; }
            if (to.B.Down || to.WrapBy != null || PlayT - _linkT > 1.7) { KeepIt(h); return; }
            var at = LinkSpot(_link);
            if (ex.Toss)
            {
                if (h == QB && _link == 0 ? PlayT < 0.28 : Dist(h, at.X, at.Z) > 0.9 && PlayT - _linkT < 0.9) return;
                _pitchT0 = PlayT; _pitchDur = SimMath.Clamp(Dist(h, to) / 11.0, 0.25, 0.5);
                h.SetAct(Act.Pitch, 0.4, to.B.X > h.B.X ? 1 : -1); to.SetAct(Act.Catch, _pitchDur + 0.12);
                return;
            }
            if (Dist(h, to) < 1.45) Give(h, to);
        }

        void Give(Player from, Player to)
        {
            bool first = _link == 0; _prevHands = first ? null : from; _link++; _linkT = PlayT;
            from.Ran = to.Ran = true; to.Ri = 0; SetPath(to);
            from.B.Carrying = false; to.B.Carrying = true; Ball.Holder = to; _possT = PlayT;
            if (OffHuman) _ctrl[Poss] = to;
            if (Play.Type == PlayType.Run)
            {
                Handed = true;
                StatRush(to);
                if (first) AutoSwitch(to);
                else Emit(EvKind.Toast, Exchanging ? "REVERSE!" : Play.Chain.Length > 2 ? "DOUBLE REVERSE!" : "REVERSE!", to.B.X, to.B.Z);
                return;
            }
            if (Exchanging) return;
            _passer = to; _passT0 = PlayT; _readInit = false;
            Emit(EvKind.Toast, to == QB ? "FLEA FLICKER!" : "TRICK PLAY!", to.B.X, to.B.Z);
        }

        /// <summary>The next man isn't coming: he runs with it (or, on a trick pass, he is the passer now).</summary>
        void KeepIt(Player h)
        {
            _link = Play.Chain.Length;
            if (Play.Type == PlayType.Pass) { _passer = h; _passT0 = PlayT; _readInit = false; return; }
            if (!Handed) { Handed = true; StatRush(h); if (OffHuman) _ctrl[Poss] = h; }
        }

        /// <summary>
        /// A trick pass: does this man fall for the run? One roll a play (Awareness). A corner or a deep man who stays with his
        /// job is what beats the play; the men up front always go for the ball.
        /// </summary>
        bool SmellsIt(Player d)
        {
            if (!Play.TrickPass || Thrown || Scramble || d.Job.Type == JobType.Rush || d.Job.Type == JobType.Spy) return false;
            if (!d.TrickRolled)
            {
                d.TrickRolled = true;
                double aw = SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1);
                d.TrickBit = Rng.Next() < SimMath.Lerp(TrickBiteMax, TrickBiteMin, aw) * (d.Job.Deep ? 0.7 : 1);
            }
            return !d.TrickBit;
        }
        /// <summary>How often a defender falls for the run on a trick pass: Awareness 50 and 99.</summary>
        public double TrickBiteMax = 0.75, TrickBiteMin = 0.25;

        /// <summary>A reverse: he is still running after the man who had it before (Awareness decides how long).</summary>
        bool ChasesTheFake(Player d, double react, double dt)
        {
            if (_prevHands == null || (Play.Type == PlayType.Run ? !Handed : Thrown || Ball.Holder != Passer || d.Job.Type != JobType.Rush) || d.Job.Deep || PlayT - _linkT > react + SimMath.Lerp(FakeLast, 0.05, SimMath.Clamp((Eff(d, Rating.AWR) - 50) / 49, 0, 1))) return false;
            var p = _prevHands.B;
            if (Dist(d, Ball.Holder) < 4) return false;
            Move.MoveToward(d.B, p.X + p.Vx * 0.4, Math.Max(p.Z + p.Vz * 0.4, Math.Min(d.B.Z, Los + 1)), d.B.Caps.Top * 0.85, dt);
            return true;
        }
        /// <summary>Seconds longer a poor reader (Awareness 50) follows the wrong man on a reverse.</summary>
        public double FakeLast = 0.6;

        /// <summary>When the passer of a trick pass got the ball (-1 on a normal pass).</summary>
        double _passT0 = -1;

        void ResetExchange()
        {
            _link = 0; _linkT = 0; _prevHands = null; _passer = null; _passT0 = -1;
            foreach (var p in Off) { p.Ran = false; p.Left = false; p.JobDone = false; }
            foreach (var p in Def) p.TrickRolled = p.TrickBit = false;
        }

        void SetPath(Player e)
        {
            var legs = e.ORole == OffRole.X ? Play.XPath : e.ORole == OffRole.Z ? Play.ZPath : e.ORole == OffRole.RB ? Play.RunPath : null;
            if (legs == null) return;
            e.Route.Clear();
            foreach (var l in legs) e.Route.Add((Bx + PlaySide * l.In, Los + l.Fwd));
        }

        /// <summary>The computer's runner at the end of a chain keeps to the way the play is drawn until he turns the corner, or
        /// until somebody is in it.</summary>
        bool FollowDesign(Player e, double dt)
        {
            if (Play.Chain == null || Play.Type != PlayType.Run || Exchanging || e != Runner || e.B.Z > Los - 0.5 || e.Ri >= e.Route.Count - 1) return false;
            var p = e.Route[e.Ri]; double ux = p.X - e.B.X, uz = p.Z - e.B.Z, um = Math.Max(1e-6, SimMath.Hypot(ux, uz));
            foreach (var d in Def)
            {
                if (d.B.Down || d.Eng != null) continue;
                double k = Dist(d, e);
                if (k < 3.2 && (d.B.X - e.B.X) * ux + (d.B.Z - e.B.Z) * uz > 0.5 * k * um) return false;
            }
            Move.MoveToward(e.B, p.X, p.Z, e.B.Caps.Top, dt, 9);
            if (um < 1) e.Ri++;
            return true;
        }
    }
}
