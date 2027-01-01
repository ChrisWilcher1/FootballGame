using System;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Players;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// Phase 2 blocking. The blockers without a man are matched to the free defenders as a unit, a few times a second:
    /// who is the biggest threat to this play, and who can get in his way in time. Each block is then decided a little
    /// every tick from position, ratings, strength and momentum (<see cref="BlockMath"/>).
    /// </summary>
    public sealed partial class Match
    {
        /// <summary>The luck of each block. Its own stream, started from the game's at each lineup, so that how many blocks there
        /// were doesn't shift the dice of a tackle or a catch.</summary>
        SimRandom _blockRng = new SimRandom(1);
        /// <summary>How long a blocker who lost his man is off balance, instead of sliding back in front of him.</summary>
        public double BeatenLag = 0.7;
        /// <summary>How hard a man who sheds a block throws the blocker aside (yards a second).</summary>
        public double ShedShove = 6;
        /// <summary>How fast the man who sheds comes off the block toward the ball: he wins it going forward, not from a standstill.</summary>
        public double ShedBurst = 3;
        /// <summary>What a blocker's present man is worth over a new one, so the plan doesn't flicker.</summary>
        const double Sticky = 0.5;
        const double PlanEvery = 0.1;
        double _planT;
        readonly Player[] _blockers = new Player[Roles.Count];
        readonly double[] _worth = new double[Roles.Count * Roles.Count];
        readonly double[] _planBest = new double[1 << Roles.Count], _planNext = new double[1 << Roles.Count];
        readonly sbyte[] _planPick = new sbyte[Roles.Count << Roles.Count];

        /// <summary>The offense has a runner (or will on this play): blockers clear a way for him instead of keeping a pocket.</summary>
        bool RunBlocking => Play.Type == PlayType.Run || Handed || Scramble || (Thrown && Ball.Holder != null && Ball.Holder.Offense);

        static bool IsLineman(Player p) => p.Offense && p.Slot <= (int)OffRole.RG;

        /// <summary>Where the back's path crosses the line: what a run is blocked for until he has the ball.</summary>
        (double X, double Z) RunHole()
        {
            if (Play.Chain != null && Play.Type == PlayType.Run)
            {
                // a trick run is blocked for where the last man ends up
                var path = Play.Last == OffRole.X ? Play.XPath : Play.Last == OffRole.Z ? Play.ZPath : Play.RunPath;
                foreach (var l in path) if (l.Fwd >= 0) return (Bx + PlaySide * l.In, Los);
            }
            var rb = O(OffRole.RB); double px = rb.B.X, pz = rb.B.Z;
            foreach (var pt in rb.Route)
            {
                if (pt.Z >= Los) return (pt.Z - pz > 1e-6 ? SimMath.Lerp(px, pt.X, SimMath.Clamp((Los - pz) / (pt.Z - pz), 0, 1)) : pt.X, Los);
                px = pt.X; pz = pt.Z;
            }
            return (px, Los);
        }

        /// <summary>A blitzer read before the snap counts this much less while he is still off the line: the men on it get there first,
        /// and with one too many coming the back has the time to take the deep one.</summary>
        public double OffTheLine = 3;

        /// <summary>Who the blocks are for. At the lineup the ball is still where the last play left it, so it's the passer until the snap.</summary>
        Player BlockHolder => Phase == Phase.Live ? Ball.Holder : Passer;

        /// <summary>What the blockers keep defenders away from: the hole before the handoff, the runner a step ahead, the passer, or a loose ball.</summary>
        (double X, double Z) BlockFor()
        {
            var h = BlockHolder;
            if (h == null && (Ball.Loose || Thrown)) return (Ball.X, Ball.Z);
            if (Kick == KickKind.None && Play.Type == PlayType.Run && (!Handed && (h == null || h == Passer) || Exchanging)) return RunHole();
            if (Play.TrickPass && Exchanging)
            {
                var at = Play.Last == OffRole.QB ? (X: Bx, Z: Los - 6.5) : LinkSpot(Play.Chain.Length - 1);   // where the pass will come from
                return at;
            }
            if (h == null) return (Passer.B.X, Passer.B.Z);
            double lead = h == Passer && !Scramble ? 0 : 0.3;
            return (h.B.X + h.B.Vx * lead, h.B.Z + h.B.Vz * lead);
        }

        /// <summary>
        /// The same for one defender: before the handoff the men rushing on a run are coming for the backfield, whatever the
        /// play is, so they have to be kept off the back where he is now and not off the hole.
        /// </summary>
        (double X, double Z) BlockFrom(Player man, (double X, double Z) g)
        {
            if (Kick != KickKind.None || man.Offense) return g;
            var on = man.Eng;
            if (on != null && OnWall(on) && !Handed && Ball.Holder != O(OffRole.RB)) { var r = O(OffRole.RB).B; return (r.X, r.Z); }
            if (Play.Type != PlayType.Run || Handed && !Exchanging || man.Job.Type != JobType.Rush) return g;
            var rb = (Exchanging && Ball.Holder != null && Ball.Holder != QB ? Ball.Holder : Exchanging && _link == 0 ? NextHands : O(OffRole.RB)).B;
            if (Exchanging) return ((g.X + 2 * rb.X) / 3, SimMath.Lerp(Los, rb.Z, 0.7));
            return ((g.X + rb.X) / 2, SimMath.Lerp(Los, rb.Z, 0.7));
        }

        /// <summary>Cosine between the ball and the blocker as the man being blocked sees them: 1 = he is right in the way.</summary>
        static double InTheWay(Player blocker, Player man, double gx, double gz)
        {
            double ax = gx - man.B.X, az = gz - man.B.Z, bx = blocker.B.X - man.B.X, bz = blocker.B.Z - man.B.Z;
            return (ax * bx + az * bz) / Math.Max(1e-6, SimMath.Hypot(ax, az) * SimMath.Hypot(bx, bz));
        }

        /// <summary>
        /// Where a blocker can first get in this man's way: along the path he is on (a blitzer's lane, then the ball).
        /// False when the man gets there first; the spot is then the last chance, next to the ball, and late is by how many
        /// yards the blocker misses him.
        /// </summary>
        bool MeetHim(Player e, Player t, double gx, double gz, out double x, out double z, out double time, out double late)
        {
            double top = Math.Max(1, e.B.Caps.Top);
            // rusher and blocker both have to get going; everybody else is read as on the move already
            bool start = t.Job.Type == JobType.Rush;
            double ts = start ? t.B.Speed : Math.Max(t.B.Speed, t.B.Caps.Top * 0.8), es = start ? e.B.Speed : top;
            late = 0;
            double vx = t.B.X, vz = t.B.Z;
            if (!t.Offense && Kick == KickKind.None && !Handed && !Scramble && !Thrown && t.Job.Blitz && !t.LaneDone) (vx, vz) = DefenseCalls.RushPoint(t.Job, t.LaneX, Los, Passer.B.Z);
            double l1 = SimMath.Hypot(vx - t.B.X, vz - t.B.Z), l2 = SimMath.Hypot(gx - vx, gz - vz);
            x = t.B.X; z = t.B.Z;
            for (time = 0; time < 2; time += 0.1)
            {
                double s = Covers(ts, t.B.Caps.Top * (start ? 0.9 : 0.8), time);
                if (s < l1) { x = SimMath.Lerp(t.B.X, vx, s / l1); z = SimMath.Lerp(t.B.Z, vz, s / l1); }
                else { double k = l2 < 1e-6 ? 1 : Math.Min(1, (s - l1) / l2); x = SimMath.Lerp(vx, gx, k); z = SimMath.Lerp(vz, gz, k); if (k >= 1) break; }
                if (Dist(e, x, z) <= 0.8 + Covers(es, top, time - 0.1)) return true;
            }
            late = Math.Max(0, Dist(e, x, z) - 0.8 - Covers(es, top, time - 0.1));
            return false;
        }

        /// <summary>Yards a man covers in this time from his speed now, getting up to his top speed.</summary>
        static double Covers(double speed, double top, double time)
        {
            const double accel = 8;
            if (time <= 0) return 0;
            if (speed >= top - 1e-9) return speed * time;
            double up = (top - speed) / accel;
            return time < up ? speed * time + accel * time * time / 2 : (speed + top) / 2 * up + top * (time - up);
        }

        /// <summary>
        /// Has the line seen that this man is coming? A man up on the line shows it before the snap; one from depth has to be
        /// read (the center's Awareness), and a delayed blitzer only once he goes.
        /// </summary>
        bool RushSeen(Player d)
        {
            if (d.Job.Type != JobType.Rush) return false;
            if (d.BlitzRead && !(d.Job.Delay && Play.Type == PlayType.Run) || (!d.Job.Delay && d.B.Z < Los + 1.8)) return true;
            var c = O(OffRole.C);
            return Phase == Phase.Live && PlayT > (d.Job.Delay ? BlitzDelay : 0) + 0.6 * Attr.Recognize(c.A, Ctx(c));
        }

        /// <summary>How much this defender threatens the play (0 = leave him).</summary>
        double Threat(Player d, bool run, double gx, double gz)
        {
            if (d.B.Down || d.Eng != null || d.Shed > 0 || d.Wrapping != null) return 0;
            double k = Dist(d, gx, gz);
            if (!run) return RushSeen(d) ? 10 + 12 * DetMath.Exp(-k / 5) - (d.B.Z > Los + 1.8 && !d.Job.Delay ? OffTheLine : 0) : 0;
            var h = BlockHolder;
            if (h != null && h != Passer && h.Offense && !Exchanging && d.B.Z < h.B.Z - 1) return 0;   // the runner is already by him
            double danger = 12 * DetMath.Exp(-k / 7);
            // before the handoff a man already coming is in the backfield long before a linebacker reads the run
            if (Play.Type != PlayType.Run || Handed && !Exchanging || !RushSeen(d)) return danger;
            // with more men coming than blockers, the one left alone is on the back side, where the run is going away from him
            if (Exchanging) return 9 + danger * 0.3;   // the ball stays behind the line a long time: nobody may get through first
            double back = (RunHole().X - d.B.X) * Flip * Play.Side;
            return 8 + danger * 0.6 - 4 * SimMath.Clamp((back - 1.5) / 2.5, 0, 1);
        }

        /// <summary>Matches the free blockers to the free defenders: the best total over all of them, so two men don't take
        /// the same rusher while another comes free, and a lineman with nobody in front of him climbs to a linebacker.</summary>
        void PlanBlocks()
        {
            if (Kick != KickKind.None) return;
            // at the lineup the ball is still where the last play left it (an interception, a fumble): that isn't this play's
            if (Phase == Phase.Live && (Returning || (Ball.Loose && !_looseIsPass))) return;
            bool run = RunBlocking;
            bool wall = Play.Front == FrontBlock.Wall && !Returning && Phase == Phase.Live;
            if (!run && Thrown && !wall) return;
            bool sell = !run && Play.Fake == FakeKind.FieldGoal;
            if (sell)
            {
                // the line sells the kick: shoulder to shoulder on the men over it, and nobody looks for the extra rusher.
                // The holder has to beat that man himself, which is what makes the fake a gamble against FG SAFE. The kicker
                // isn't sent at the edge rusher either: he is the holder's short throw against FG BLOCK (OffenseAI).
                O(OffRole.LG).BlockOn = D(DefRole.DT2);
                O(OffRole.RG).BlockOn = O(OffRole.C).BlockOn = D(DefRole.DL);
            }
            int n = 0;
            foreach (var e in Off)
            {
                if (e.B.Down || e.Eng != null || e == Ball.Holder) continue;
                var r = e.ORole;
                if (WaitsForBall(e) || IsHuman(e) && Play.Chain != null && !IsLineman(e)) continue;
                if (!run && Thrown && !OnWall(e)) continue;
                bool blocks = (IsLineman(e) && !sell) || (Play.Type == PlayType.Run && (r == OffRole.X || r == OffRole.Z))
                    || (Play.Type == PlayType.Run && Play.Chain != null && Phase == Phase.Live && (r == OffRole.RB || r == OffRole.QB && Play.QbLeads && Handed))
                    || (r == OffRole.RB && !run && !sell && IqPass && !Play.Screen && !Play.TrickPass && Phase == Phase.Live && Ball.Holder == Passer && (PlayT < 1.6 || e.BlockOn != null) && RbStays(e));
                if (blocks) _blockers[n++] = e;
            }
            if (n == 0) return;
            var all = BlockFor();
            bool boot = Play.PlayAction && !run && PlayT < 1.45;
            CheckPull();
            int nd = Def.Length;
            for (int j = 0; j < nd; j++)
            {
                var d = Def[j]; var g = BlockFrom(d, all);
                double threat = Threat(d, run, g.X, g.Z), wallThreat = 0;
                // with one too many coming on a bootleg, the man on the side he rolls to can't be the one left alone
                if (boot && threat > 0) threat += 4 * SimMath.Clamp((d.B.X - Bx) * -Flip / 3, -1, 1);
                var back = O(OffRole.RB).B;
                if (wall && !run) wallThreat = Threat(d, true, back.X, back.Z);
                for (int i = 0; i < n; i++)
                {
                    var e = _blockers[i]; double w = 0, th = threat, gx = g.X, gz = g.Z, job = 0;
                    if (OnJob(e) || Phase != Phase.Live && Play.LeaveAt <= 0 && e.Front != FrontJob.None)
                    {
                        job = JobWorth(e, d);
                        if (e.Front == FrontJob.Wall && !run) { th = wallThreat; gx = back.X; gz = back.Z; }
                    }
                    if (th > 0 && job > -50 && !JustLost(e, d))
                    {
                        bool meets = MeetHim(e, d, gx, gz, out _, out _, out double tm, out double late);
                        w = meets ? th + 3 - tm * 3 + job : th * 0.25 - 1 - late * 0.3 + Math.Min(job, 1);
                        if (!IsLineman(e) && e.ORole != OffRole.RB && !OnTheLine(e) && e.Front != FrontJob.Crack && d.DRole <= DefRole.OLBL) w -= 6;   // a receiver doesn't take on the front
                        if (e.BlockOn == d) w += Sticky;
                    }
                    _worth[i * nd + j] = w;
                }
            }
            // best total match (dynamic programming over the set of defenders taken; at most 7 x 128 x 7 steps)
            int full = 1 << nd;
            for (int s = 0; s < full; s++) _planBest[s] = 0;
            for (int i = n - 1; i >= 0; i--)
            {
                for (int s = 0; s < full; s++)
                {
                    double best = _planBest[s]; sbyte pick = -1;
                    for (int j = 0; j < nd; j++)
                    {
                        if ((s & (1 << j)) != 0) continue;
                        double w = _worth[i * nd + j];
                        if (w > 0 && w + _planBest[s | (1 << j)] > best) { best = w + _planBest[s | (1 << j)]; pick = (sbyte)j; }
                    }
                    _planNext[s] = best; _planPick[i * full + s] = pick;
                }
                Array.Copy(_planNext, _planBest, full);
            }
            for (int i = 0, s = 0; i < n; i++)
            {
                int j = _planPick[i * full + s];
                if (j >= 0) s |= 1 << j;
                _blockers[i].BlockOn = j >= 0 ? Def[j] : null;
            }
        }

        /// <summary>A man who just beat a blocker can't be picked straight back up by him.</summary>
        public const double NoRelock = 2.5;
        /// <summary>A block downfield holds this share of one at the line: there is room to go around it.</summary>
        public double OpenFieldHold = 0.3;

        bool JustLost(Player bl, Player man) => (bl.BeatenBy == man && PlayT - bl.BeatenAt < NoRelock) || (man.Beat == bl && PlayT - man.BeatAt < NoRelock);

        void BlockAI(Player e, double dt)
        {
            if (e.Eng != null) return;   // Engagements moves both men of a block
            var b = e.B; var t = e.BlockOn;
            if (t == null || t.B.Down || t.Eng != null || t.Shed > 0) { e.BlockOn = null; IdleBlocker(e, dt); return; }
            var g = BlockFrom(t, BlockFor()); bool wall = OnWall(e) && Ball.Holder != O(OffRole.RB);
            if (wall) { var r = O(OffRole.RB).B; g = (r.X, r.Z); }
            if (TryBlock(e, t, g.X, g.Z)) return;
            if (Dist(e, t) > 3.5 && GoToJob(e, dt)) return;
            bool meets = MeetHim(e, t, g.X, g.Z, out double x, out double z, out _, out _);
            // a yard to the ball's side of where they meet, so he arrives in the way and not alongside
            double ux = g.X - x, uz = g.Z - z, um = Math.Max(1e-6, SimMath.Hypot(ux, uz)), k = meets ? Math.Min(0.6, um) : 0;
            x += ux / um * k; z += uz / um * k;
            if (Kick == KickKind.None && (!RunBlocking || Play.Front == FrontBlock.PassSet && !Handed)) z = Math.Min(z, Los + (wall ? Thrown ? 6 : 1.5 : Play.Front == FrontBlock.PassSet && !Handed ? -0.6 : 0.4));   // pass protection stays home
            Move.MoveToward(b, x, z, b.Caps.Top, dt, 8);
        }

        /// <summary>Nobody to block: look for work ahead of a runner, or drop back to help in front of the passer.</summary>
        void IdleBlocker(Player e, double dt)
        {
            var car = Ball.Holder; var b = e.B;
            if (GoToJob(e, dt)) return;
            if (e.BeatenBy != null && PlayT - e.BeatenAt < BeatenLag)
            {
                Move.MoveToward(b, b.X, b.Z, 0, dt);
                b.FaceAt = DetMath.Atan2(e.BeatenBy.B.X - b.X, e.BeatenBy.B.Z - b.Z);   // he looks at the man who threw him, not where he was thrown
                return;
            }
            if (car != null && car != e && car.Offense == e.Offense && (Kick != KickKind.None || RunBlocking) && (car != Passer || Scramble)) { Escort(e, car, dt); return; }
            if (!e.Offense || !IsLineman(e)) { Move.MoveToward(b, b.X, b.Z, 0, dt); return; }
            if (RunBlocking) { var g = BlockFor(); Move.MoveToward(b, g.X, Los + 3, b.Caps.Top * 0.8, dt, 8); return; }
            Move.MoveToward(b, SimMath.Lerp(b.X, Passer.B.X, 0.3), Math.Max(Passer.B.Z + 1.5, b.Z - 0.5), 2.5, dt);
        }

        /// <summary>Starts the block if he is close enough and in the man's way; a man already past him is gone.</summary>
        bool TryBlock(Player e, Player t, double gx, double gz)
        {
            if (Dist(e, t) >= BlockMath.Reach || t.Shed > 0 || t.Eng != null || e.Eng != null) return false;
            if (t.Wrapping != null || t.WrapBy != null || e.Wrapping != null || e.WrapBy != null) return false;   // already on the runner: too late
            if (JustLost(e, t)) return false;
            double inside = InTheWay(e, t, gx, gz);
            if (inside < BlockMath.EngageCos) return false;
            double dx = e.B.X - t.B.X, dz = e.B.Z - t.B.Z, m = Math.Max(1e-6, SimMath.Hypot(dx, dz));
            double man = (t.B.Vx * dx + t.B.Vz * dz) / m * t.A.Weight, blk = -(e.B.Vx * dx + e.B.Vz * dz) / m * e.A.Weight;
            e.Eng = t; t.Eng = e; e.BlockOn = t; t.BlockOn = null;
            t.BlkHold = BlockMath.Hold(BlockEdge(e, t), BlockIsRun || OnWall(e), _blockRng.Next()) * (Kick == KickKind.None && t.B.Z > Los + 3 ? OpenFieldHold : 1);
            t.BlkWin = BlockMath.StartWin(inside, man - blk);
            t.BlkAt = PlayT; t.ShedNext = 0; t.ShedTries = 0;
            PickMove(t, e);
            e.B.InContact = true; t.B.InContact = true; e.B.FaceAt = null;
            e.SetAct(Act.Block, 99);
            WorkBlock(e);
            return true;
        }

        bool BlockIsRun => Kick != KickKind.None || RunBlocking;

        /// <summary>Rating points the blocked man has over his blocker: rush and pass block on a pass, shed and run block on a run.</summary>
        double BlockEdge(Player bl, Player man)
        {
            bool run = BlockIsRun || OnWall(bl);
            return BlockMath.Edge(Eff(man, run ? Rating.BSH : Rating.PRS), Eff(bl, run ? Rating.RBK : Rating.PBK), Eff(man, Rating.STR), Eff(bl, Rating.STR));
        }

        /// <summary>Ends the block this man is in. He is past his blocker for a moment; the blocker is a step behind.</summary>
        void Release(Player man)
        {
            var bl = man.Eng;
            man.Eng = null; man.B.InContact = false; man.Shed = 0.8;
            if (bl == null) return;
            bl.BeatenBy = man; bl.BeatenAt = PlayT; man.Beat = bl; man.BeatAt = PlayT;
            bl.Eng = null; bl.BlockOn = null; bl.B.InContact = false;
            if (bl.Act == Act.Block) bl.SetAct(Act.None, 0);
        }

        /// <summary>Throws a beaten blocker out of the way. (ux, uz): the way the man is going; side: which side of that line the blocker leaves him, +1 or -1.</summary>
        void ThrowAside(Player bl, double ux, double uz, double side) { bl.B.Vx = -uz * side * ShedShove; bl.B.Vz = ux * side * ShedShove; }

        // ================================================================ SHED (Dec 28)

        /// <summary>
        /// A blocked human's flick to one side: he tries to throw the blocker off and go by him on that side. Better than
        /// waiting the block out only now and then, so it has a price: a try that fails gives back some of what he had won,
        /// and he can't try again at once, nor as well.
        /// </summary>
        public double ShedAgain = 0.7, ShedLost = 0.3, ShedLeave = 4;

        /// <summary>He is locked up with a man who is blocking him (not blocking somebody himself).</summary>
        public static bool IsBlocked(Player p) => p != null && p.Eng != null && p.Eng.BlockOn == p;

        /// <summary>His Block Shedding against the blocker's run or pass blocking, whichever this play asks for.</summary>
        double ShedEdge(Player bl, Player man) =>
            BlockMath.ShedEdge(Eff(man, Rating.BSH), Eff(bl, BlockIsRun || OnWall(bl) ? Rating.RBK : Rating.PBK), Eff(man, Rating.STR), Eff(bl, Rating.STR));

        void TryShed(Player p, double dir)
        {
            if (PlayT < p.ShedNext) return;
            var bl = p.Eng; var g = BlockFrom(p, BlockFor());
            double tx = g.X - p.B.X, tz = g.Z - p.B.Z, tm = Math.Max(1e-6, SimMath.Hypot(tx, tz)); tx /= tm; tz /= tm;
            double odds = BlockMath.ShedOdds(ShedEdge(bl, p), PlayT - p.BlkAt, dir * (g.X - p.B.X), p.ShedTries);
            p.ShedTries++; p.ShedNext = PlayT + ShedAgain;
            if (_blockRng.Next() >= odds)
            {
                p.BlkWin = Math.Max(0, p.BlkWin - ShedLost);
                Emit(EvKind.Toast, "HE HELD ON", p.B.X, p.B.Z);
                return;
            }
            WorkBeaten(bl);
            Release(p);
            // off the block toward the ball, around the side he picked; the blocker goes the other way
            double vx = dir * Math.Max(0.5, dir * tx + 0.8), vz = tz, vm = Math.Max(1e-6, SimMath.Hypot(vx, vz));
            p.B.Vx = vx / vm * ShedLeave; p.B.Vz = vz / vm * ShedLeave;
            if (!IsHuman(bl)) { bl.B.Vx = -dir * ShedShove; bl.B.Vz = 0; }
            Emit(EvKind.Toast, "SHED!", p.B.X, p.B.Z);
        }

        /// <summary>
        /// He has beaten his man, who is still standing between him and the ball: he goes around the shoulder he is on
        /// instead of pushing him all the way there. False once the way is clear.
        /// </summary>
        bool GoAround(Player d, double dt)
        {
            if (d.Shed <= 0) return false;
            foreach (var bl in Off)
            {
                if (bl.BeatenBy != d || bl.B.Down || PlayT - bl.BeatenAt > 0.8 || Dist(d, bl) > 1.5) continue;
                var g = BlockFrom(d, BlockFor());
                if (InTheWay(bl, d, g.X, g.Z) < 0.45) return false;
                double ux = g.X - d.B.X, uz = g.Z - d.B.Z, um = Math.Max(1e-6, SimMath.Hypot(ux, uz)); ux /= um; uz /= um;
                double side = (d.B.X - bl.B.X) * uz - (d.B.Z - bl.B.Z) * ux >= 0 ? 1 : -1;   // the side of him he is on, seen toward the ball
                Move.MoveToward(d.B, bl.B.X + uz * side * 1.3 + ux, bl.B.Z - ux * side * 1.3 + uz, d.B.Caps.Top, dt, 9);
                return true;
            }
            return false;
        }

        /// <summary>Every block, once a tick: the man works to the ball side, the blocker slides with him and drives him (or is
        /// driven back), and the block ends when he has won.</summary>
        void Engagements(double dt)
        {
            foreach (var p in All)
            {
                if (p.Eng == null || p.Eng.BlockOn != p) continue; // p is the man being blocked
                var bl = p.Eng;
                if (bl.B.Down || p.B.Down) { Release(p); continue; }
                var g = BlockFrom(p, BlockFor());
                double inside = InTheWay(bl, p, g.X, g.Z);
                double rate = BlockMath.PositionRate(inside);
                double sx = 0, sz = 0; bool hum = IsHuman(p);
                if (hum) { sx = _inp[p.TeamIdx & 1].MoveX; sz = _inp[p.TeamIdx & 1].MoveZ; if (SimMath.Hypot(sx, sz) > 0.5) rate *= 1.5; } // fighting the block
                // the passer gets outside him: a rusher stops fighting the block and peels off to chase (contain)
                if (!p.Offense && p.Job.Type == JobType.Rush && Ball.Holder == Passer && !Thrown && !Handed && _qbRunT > 0.3 && Math.Abs(Passer.B.X - p.B.X) > 2.5) rate += 2;
                if (Ball.Loose && !_looseIsPass) rate += 5;
                p.BlkWin += dt / p.BlkHold * rate;
                if (p.BlkWin >= 1)
                {
                    bool rush = !p.Offense && p.Job.Type == JobType.Rush && !Handed && !Thrown && Play.Type == PlayType.Pass;
                    WorkBeaten(bl);
                    Release(p);
                    double tx = g.X - p.B.X, tz = g.Z - p.B.Z, tm = Math.Max(1e-6, SimMath.Hypot(tx, tz));
                    if (!hum)
                    {
                        double gain = ShedBurst - (p.B.Vx * tx + p.B.Vz * tz) / tm;
                        if (gain > 0) { p.B.Vx += tx / tm * gain; p.B.Vz += tz / tm * gain; }
                    }
                    // thrown off to the side the man isn't going
                    if (!IsHuman(bl)) ThrowAside(bl, tx / tm, tz / tm, (p.B.X - bl.B.X) * tz - (p.B.Z - bl.B.Z) * tx >= 0 ? 1 : -1);
                    if (rush && OffHuman) Emit(EvKind.Toast, "BEAT HIS MAN");
                    continue;
                }
                double dx = p.B.X - bl.B.X, dz = p.B.Z - bl.B.Z, m = SimMath.Hypot(dx, dz);
                if (m < 1e-6) { dx = 0; dz = 1; m = 1; }
                dx /= m; dz /= m;
                double edge = BlockEdge(bl, p), drive = BlockMath.Drive(edge, bl.A.Weight - p.A.Weight, BlockIsRun, p.BlkWin);
                double ux = g.X - p.B.X, uz = g.Z - p.B.Z, um = Math.Max(1e-6, SimMath.Hypot(ux, uz));
                ux /= um; uz /= um;
                MoveAim(p, bl, um, ref ux, ref uz);
                double vx = dx * drive, vz = dz * drive;
                if (hum) { double sm = Math.Max(1, SimMath.Hypot(sx, sz)); vx += sx / sm * p.B.Caps.Top * 0.3; vz += sz / sm * p.B.Caps.Top * 0.3; }
                else
                {
                    // sideways, around the blocker toward the ball
                    double c = ux * dx + uz * dz, lx = ux - c * dx, lz = uz - c * dz, lm = SimMath.Hypot(lx, lz);
                    if (lm > 0.05) { double w = BlockMath.Work(Eff(p, Rating.AGI), edge) * Math.Min(1, lm * 2) * (p.Move == RushMove.Power ? PowerWork : 1); vx += lx / lm * w; vz += lz / lm * w; }
                    if (p.Move == RushMove.Power) { vx -= dx * PowerDrive; vz -= dz * PowerDrive; }
                }
                Move.Drive(p.B, vx, vz, dt, 6);
                p.B.Face = DetMath.Atan2(-dx, -dz);
                if (!IsHuman(bl))
                {
                    // the blocker keeps contact and slides back to the ball's side of him, as fast as his feet allow
                    double ex = p.B.X + ux * BlockMath.Gap - bl.B.X, ez = p.B.Z + uz * BlockMath.Gap - bl.B.Z, em = SimMath.Hypot(ex, ez);
                    double sp = Math.Min(em * 5, BlockMath.Mirror(Eff(bl, Rating.AGI), edge));
                    if (em < 1e-6) em = 1;
                    Move.Drive(bl.B, p.B.Vx + ex / em * sp, p.B.Vz + ez / em * sp, dt, 9);
                }
                bl.B.Face = DetMath.Atan2(dx, dz);
            }
        }
    }
}
