using System;
using System.Collections.Generic;
using FootballGame.Sim.Core;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// A full 7-on-7 game: play calling, the snap, the live play (routes, protection, coverage, the pass,
    /// the catch, the run after it, tackling), and the rules between plays. Runs at a fixed tick in the
    /// offense's frame: the offense always attacks +z, its own goal line is z = 0 and the target is z = 100.
    /// Pure C#: no Unity types, deterministic for a seed.
    /// </summary>
    public sealed partial class Match
    {
        public readonly AttributeModel Attr;
        public readonly MovementSystem Move;
        public readonly SimRandom Rng;
        public readonly TeamInfo[] Teams = new TeamInfo[2];

        /// <summary>The team the local player controls (0 home, 1 away), or -1 for CPU vs CPU.</summary>
        public int Human = 0;
        /// <summary>The defender the human starts each defensive snap on (a DefRole), or -1 for the middle linebacker. Career mode puts you on your own player.</summary>
        public int DefStartRole = -1;
        /// <summary>
        /// Career at a skill position (RB, WR, TE): the human starts each offensive snap on this player (an OffRole)
        /// instead of the quarterback. The CPU quarterback runs the play; the human runs the route (it runs itself
        /// with the stick at rest) and can call for the ball with the action button.
        /// </summary>
        public int OffStartRole = -1;
        Player _callFor;   // the human's receiver asked for the ball this play

        public readonly Player[] Off = new Player[Roles.Count];
        public readonly Player[] Def = new Player[Roles.Count];
        public readonly List<Player> All = new List<Player>(14);
        readonly List<Body> _bodies = new List<Body>(14);
        public readonly BallState Ball = new BallState();
        public readonly List<MatchEvent> Events = new List<MatchEvent>();

        // game state
        public Phase Phase { get; private set; } = Phase.PlayCall;
        public double PhaseT { get; private set; }
        public int Poss { get; private set; }
        public double Los { get; private set; } = ArcadeRules.DriveStart;
        public double FirstDown { get; private set; } = 50;
        public int Down { get; private set; } = 1;
        public ConvType Conv { get; private set; }
        public bool ConvPending { get; private set; }  // a touchdown was scored: the offense picks 1 or 2
        public Score Score;
        public int Half { get; private set; } = 1;
        public double Clock { get; private set; } = ArcadeRules.PeriodSec;
        /// <summary>Game clock seconds in each half (O5: quick games can play 2, 3 or 5 minute halves).</summary>
        public double PeriodSec { get; private set; } = ArcadeRules.PeriodSec;
        /// <summary>Sets the half length; only before the first tick.</summary>
        public void SetHalfLength(double sec)
        {
            if (TickNo > 0 || sec < 30) return;
            PeriodSec = sec; Clock = sec;
        }
        public bool ClockRunning { get; private set; }
        public OTState Ot;
        public string ResultText { get; private set; } = "";
        public string WhyFinal { get; private set; } = "";
        int _firstPoss;

        // the current play
        public OffPlay Play { get; private set; }
        public DefCall Call { get; private set; }
        public double PlayT { get; private set; }
        public double Bx { get; private set; }
        public double Flip { get; private set; } = 1;
        /// <summary>The man the human controls (in a two-player game: the one on the side whose input is being handled; outside that, the local side's).</summary>
        public Player Ctrl { get => _ctrl[CxSide]; private set { if (Mine(value, CxSide)) _ctrl[CxSide] = value; } }
        /// <summary>Dec 17: a human only ever controls his own team's players (never the other side's QB or carrier).</summary>
        static bool Mine(Player p, int side) => p == null || (p.TeamIdx & 1) == (side & 1);
        /// <summary>The man each side's human controls (null when that side is CPU or has no man yet).</summary>
        public Player CtrlOf(int side) => _ctrl[side & 1];
        public Player Target { get; private set; }  // the receiver the last pass went to
        public bool Thrown { get; private set; }
        public bool Handed { get; private set; }
        public bool Scramble { get; private set; }
        public PendingThrow PThrow { get; private set; }
        public bool Returning => Ball.Holder != null && !Ball.Holder.Offense; // defense has the ball
        public double LastGainLine { get; private set; }
        // ---- per-side human state: index 0 home, 1 away. The code that handles one human's input runs with that
        // side as the context (InSide), so Ctrl, _in and the press timers below mean that human's.
        readonly Player[] _ctrl = new Player[2];
        readonly MatchInput[] _inp = new MatchInput[2];
        int _cx = -1;
        int CxSide => _cx >= 0 ? _cx : Human >= 0 ? Human : 0;
        MatchInput _in => _inp[CxSide];
        void InSide(int side, Action a) { int prev = _cx; _cx = side & 1; try { a(); } finally { _cx = prev; } }
        string _offPick, _defPick;
        double _aiSnapT;

        /// <summary>
        /// Career mode plays only your own unit: 0 = the human plays offense only, 1 = defense only, -1 = both
        /// (a normal game). The other unit is played by the CPU for the human's team.
        /// </summary>
        public int HumanUnit = -1;
        /// <summary>Both teams are human (online head-to-head). <see cref="Human"/> is then the local side.</summary>
        public bool Versus;
        public bool SideHuman(int side) => Human >= 0 && (Versus || side == Human);
        bool PlaysUnit(int side, bool offense) => SideHuman(side) && (side != Human || HumanUnit < 0 || HumanUnit == (offense ? 0 : 1));
        /// <summary>A human runs the offense this play / the defense this play (either human, in a two-player game).</summary>
        public bool OffHuman => PlaysUnit(Poss, true);
        public bool DefHuman => PlaysUnit(1 - Poss, false);
        /// <summary>The local (or context) human is on offense / on defense right now.</summary>
        public bool HumanOnOffense => Poss == CxSide && OffHuman;
        public bool HumanOnDefense => Poss != CxSide && DefHuman;
        public TeamInfo OffTeam => Teams[Poss];
        public TeamInfo DefTeam => Teams[1 - Poss];
        public bool NeedOffenseCall => Phase == Phase.PlayCall && OffHuman && _offPick == null && !ConvPending;
        public bool NeedDefenseCall => Phase == Phase.PlayCall && DefHuman && _defPick == null && !(Versus && ConvPending);   // online the defense hears 1 or 2 points before it calls
        public bool NeedConvChoice => Phase == Phase.PlayCall && ConvPending && OffHuman;

        public Match(TeamInfo home, TeamInfo away, uint seed, Difficulty difficulty = Difficulty.Pro, int human = 0, bool versus = false)
        {
            Versus = versus && human >= 0;
            Attr = new AttributeModel { Difficulty = difficulty };
            Attr.Config.TopSpeed = ArcadeRules.TopSpeed; Attr.Config.AccelYds = ArcadeRules.AccelYds; Attr.Config.DecelYds = ArcadeRules.DecelYds;
            ArcadeRules.ApplyRealism(Attr.Config);
            Attr.Config.ThrowVelocity = new LinRange(Attr.Config.ThrowVelocity.R0, Attr.Config.ThrowVelocity.V0 * ArcadeRules.ThrowScale, Attr.Config.ThrowVelocity.R1, Attr.Config.ThrowVelocity.V1 * ArcadeRules.ThrowScale);
            Move = new MovementSystem(Attr);
            Move.FatigueOn = true;   // Dec 18: legs tire on a long run
            // Dec 18 (Chris: "on breakaways the receiver is way faster than the entire defense"): no extra burst for a
            // man in the open (it pulled him away from pursuers of the same speed), and turbo widens a speed gap less
            Move.BreakawayAccel = 1.0;
            Move.Turbo.RatingSwing = 0.015;
            Rng = new SimRandom(seed);
            Teams[0] = home; Teams[1] = away;
            Human = human;
            int id = 0;
            for (int i = 0; i < Roles.Count; i++) { Off[i] = new Player(id++, true, i); All.Add(Off[i]); }
            for (int i = 0; i < Roles.Count; i++) { Def[i] = new Player(id++, false, i); All.Add(Def[i]); }
            foreach (var p in All) _bodies.Add(p.B);
            _firstPoss = Rng.Next() < 0.5 ? 0 : 1;
            if (ArcadeRules.Kicking) StartKickoff(_firstPoss, ArcadeRules.KickoffSpot);
            else StartDrive(_firstPoss, ArcadeRules.DriveStart);
        }

        public Player O(OffRole r) => Off[(int)r];
        public Player D(DefRole r) => Def[(int)r];
        public Player QB => Off[(int)OffRole.QB];
        public bool IsHuman(Player p) => p != null && Human >= 0 && _ctrl[p.TeamIdx & 1] == p && SideHuman(p.TeamIdx) && !_inp[p.TeamIdx & 1].Auto;
        AttrContext Ctx(Player p) => new AttrContext { Cpu = Human >= 0 && p.TeamIdx != Human && !Versus };
        double Eff(Player p, Rating r) => Attr.Eff(p.A, r, Ctx(p));

        void Emit(EvKind k, string text, double x = 0, double z = 0, double power = 0) =>
            Events.Add(new MatchEvent { Kind = k, Text = text, X = x, Z = z, Power = power });

        // ================================================================ flow

        /// <summary>One tick with the local human's input (the other side, if human, keeps its last input).</summary>
        public void Tick(in MatchInput input, double dt)
        {
            _inp[Human >= 0 ? Human : 0] = input;
            Step(dt);
        }

        /// <summary>One tick with both sides' input (two-player games; a CPU side's input is ignored).</summary>
        public void Tick(in MatchInput home, in MatchInput away, double dt)
        {
            _inp[0] = home; _inp[1] = away;
            Step(dt);
        }

        // ---------------------------------------------------------------- head-to-head play clock and inactivity
        // Online games only (Versus). Both phones run the same sim, so the clock, the auto-call and a forfeit happen on
        // the same tick on both: no packets of their own, nothing to disagree about.

        /// <summary>Seconds each side has to call a play before the game calls one for them (no penalty, no delay of game).</summary>
        public const double CallLimit = 20;
        /// <summary>Seconds a side can sit doing nothing (no stick, no button, no call) before it forfeits.</summary>
        public const double IdleLimit = 60;
        /// <summary>Online the ball can't be snapped before this: the other player gets a look at the formation. An earlier tap counts then.</summary>
        public const double SetTime = 1.0;
        /// <summary>
        /// The same for a punt or field goal formation, real or fake (Chris, Dec 27: "if you see FG or punt formation you
        /// know what to do"): time to read it and check into block, return or safe. A kick let go earlier goes then.
        /// </summary>
        public const double KickLook = 4.0;
        double LookTime => LooksLike != KickKind.None ? KickLook : SetTime;
        /// <summary>Seconds until a snap or kick already asked for goes (online, while the defense has its look); -1 when none waits.</summary>
        public double EarlySnapLeft => _snapEarly && Phase == Phase.PreSnap ? Math.Max(0, LookTime - PhaseT) : -1;
        /// <summary>Overtimes an online game plays (a possession each) before it ends in a tie.</summary>
        public const int OnlineOvertimes = 4;
        /// <summary>Seconds before the snap (or kick) happens by itself when a human sits on it.</summary>
        public const double SnapLimit = 12;
        /// <summary>Seconds until the ball is snapped by itself; -1 when nobody is holding it up online.</summary>
        public double SnapClockLeft => Versus && Phase == Phase.PreSnap ? Math.Max(0, SnapLimit - PhaseT) : -1;
        bool _snapEarly;
        readonly double[] _idle = new double[2];
        /// <summary>The side that forfeited for inactivity (-1 none).</summary>
        public int ForfeitSide { get; private set; } = -1;
        /// <summary>Seconds left on the play clock while a human call is still owed online; -1 when there's no clock.</summary>
        public double CallClockLeft => Versus && Phase == Phase.PlayCall && (NeedOffenseCall || NeedDefenseCall || NeedConvChoice) ? Math.Max(0, CallLimit - PhaseT) : -1;
        /// <summary>Seconds before this side forfeits for doing nothing (online only; IdleLimit when there's no count running).</summary>
        public double IdleLeft(int side) => Versus ? Math.Max(0, IdleLimit - _idle[side & 1]) : IdleLimit;

        static bool Active(in MatchInput i) =>
            i.MoveX * i.MoveX + i.MoveZ * i.MoveZ > 0.01 || i.Turbo || i.PassX || i.PassZ || i.PassRB || i.Action || i.Spin || i.Switch || i.Snap
            || i.ThrowAway || i.StiffArm || i.HitStick || i.KickGo || i.Pick || i.Slide || i.Dive || i.Catch != 0 || i.Auto;   // Auto: autopilot is a choice the player made

        /// <summary>Is this side expected to do something right now (a call it owes, the snap, or a live play)?</summary>
        bool OnTheClock(int side)
        {
            switch (Phase)
            {
                case Phase.PlayCall:
                    return side == Poss ? (_offPick == null || ConvPending) : _defPick == null && !ConvPending;
                case Phase.PreSnap: return side == Poss;
                case Phase.Live: return true;
                default: return false;
            }
        }

        void TrackIdle(double dt)
        {
            for (int s = 0; s < 2; s++)
            {
                if (!SideHuman(s) || Active(_inp[s]) || !OnTheClock(s)) { if (Active(_inp[s])) _idle[s] = 0; continue; }
                _idle[s] += dt;
                if (_idle[s] >= IdleLimit && ForfeitSide < 0)
                {
                    ForfeitSide = s;
                    Final("FORFEIT");
                    return;
                }
            }
        }

        /// <summary>A call made by a person (not the auto-call) counts as activity for the side that made it.</summary>
        void Called(int side) { if (Versus) _idle[side & 1] = 0; }

        void Step(double dt)
        {
            TickNo++;
            PhaseT += dt;
            if (Versus && Phase != Phase.Final) { TrackIdle(dt); if (Phase == Phase.Final) return; }
            switch (Phase)
            {
                case Phase.PlayCall: TickPlayCall(); break;
                case Phase.PreSnap: TickPreSnap(dt); break;
                case Phase.Live: TickLive(dt); break;
                case Phase.Dead: TickDead(dt); break;
                case Phase.Halftime: if (PhaseT > 3) StartSecondHalf(); break;
            }
            StatsTick();
        }

        void SetPhase(Phase p) { Phase = p; PhaseT = 0; }

        void StartDrive(int side, double start)
        {
            Poss = side;
            Los = start;
            Down = 1;
            FirstDown = ArcadeRules.FirstDownLine(Los);
            Conv = ConvType.None;
            ConvPending = false;
            BeginPlayCall();
        }

        void BeginPlayCall()
        {
            _offPick = null; _defPick = null;
            HurryUp = false;
            Kick = KickKind.None;
            SetPhase(Phase.PlayCall);
            LoadUnits();
            if (!OffHuman) { if (ConvPending) ChooseConversion(CpuGoesForTwo(Rng.Next())); _offPick = CpuOffCall(); }
            if (!DefHuman) _defPick = CpuDefCall();
        }

        /// <summary>
        /// The CPU's try after a touchdown, from the score (the touchdown already counted). In the second half and
        /// overtime it follows the chart a coach would: 2 when it ties (down 2), when it gets within a field goal
        /// (down 5), when it puts a team up 3 (up 1) or up a touchdown and a try (up 5); down 1 it takes the 1 to tie. Otherwise, and in the first half, the 1 most of the time. r is one draw of the match RNG.
        /// </summary>
        bool CpuGoesForTwo(double r)
        {
            int us = Poss == 0 ? Score.H : Score.A, them = Poss == 0 ? Score.A : Score.H, d = us - them;
            if (Half >= 2 || Ot.Active)
            {
                if (d == -2 || d == -5 || d == -10 || d == 1 || d == 5) return true;
                if (d == -1 || d == -4 || d == -8) return false;
                return r < 0.15;
            }
            return r < 0.3;
        }

        /// <summary>Human offense after a touchdown: true = go for 2 from the 10, false = 1 from the 3.</summary>
        public void ChooseConversion(bool two)
        {
            if (!ConvPending) return;
            ConvPending = false;
            if (Versus) PhaseT = 0;   // a fresh play clock: both sides now call the try itself
            if (ArcadeRules.ConvForcedTwo(Ot)) two = true;
            Conv = two ? ConvType.Two : ConvType.One;
            Los = two ? ArcadeRules.ConvTwo : ArcadeRules.ConvOne;
            FirstDown = 100;
            Down = 1;
        }

        /// <summary>
        /// After the human takes over a unit during the play call (the career's clutch stand): the CPU's pick for that
        /// unit is dropped so the human calls the play.
        /// </summary>
        public void TakeOverUnits()
        {
            if (Phase != Phase.PlayCall) return;
            if (OffHuman && !ConvPending) _offPick = null;
            if (DefHuman) _defPick = null;
        }

        /// <summary>Tests and probes: put the ball at a down and spot before the play call (only between plays).</summary>
        public void SetSituation(int down, double los, double firstDown, double bx = 0)
        {
            if (Phase != Phase.PlayCall || ConvPending || Conv != ConvType.None) return;
            Down = down; Los = los; FirstDown = firstDown; Bx = bx;
        }

        public void ChooseOffense(string playId) { if (Phase == Phase.PlayCall && !ConvPending) { _offPick = playId; Called(Poss); } }
        public void ChooseDefense(string callId) { if (Phase == Phase.PlayCall) { _defPick = callId; Called(1 - Poss); } }

        string CpuOffCall()
        {
            if (Drill != null) return DrillCpuCall();
            var kick = CpuFourthDown();
            if (kick != null) return kick;
            var st = OffTeam.Style; double adapt = LevelOf(Poss).Adapt;
            return PlayCaller.CpuCall(CallSit(), st != null ? st.OffScheme : OffScheme.Balanced, Rng.Next(), adapt > 0 ? c => OffLean(c, adapt) : (Func<PlayCat, double>)null);
        }

        string CpuDefCall()
        {
            var sit = CallSit();
            var st = DefTeam.Style;
            var k = st != null ? st.DefScheme : DefScheme.Balanced;
            var lv = LevelOf(1 - Poss);
            double W(DefCall c) => PlayCaller.DefWeight(c, sit, k) * DefLean(c, lv);
            double total = 0;
            foreach (var c in PlayCaller.AllDef()) total += W(c);
            double x = Rng.Next() * total;
            foreach (var c in PlayCaller.AllDef()) { x -= W(c); if (x < 0) return c.Id; }
            return DefenseCalls.Calls[0].Id;
        }

        /// <summary>The play-calling situation for the team with the ball (coach's picks and the CPU's calls).</summary>
        public CallSituation CallSit() => new CallSituation
        {
            Down = Down, Los = Los, ToGo = FirstDown - Los,
            Try = Conv != ConvType.None || ConvPending, TwoPoint = Conv == ConvType.Two,
            Late = !Ot.Active && Clock < 60, Margin = Score[Poss] - Score[1 - Poss],
            Seed = TickNo,
            MobileQb = QB != null && Eff(QB, Rating.SPD) >= MobileQbSpeed,
            CanPunt = PuntAllowed, CanFg = FieldGoalAllowed,
            FourthKick = FourthKickPlan() == "punt" ? FakeKind.Punt : FourthKickPlan() == "fg" ? FakeKind.FieldGoal : FakeKind.None,
        };

        /// <summary>Speed at which a passer counts as a runner: QB DRAW is called for him and he scrambles more.</summary>
        public const double MobileQbSpeed = 80;

        /// <summary>The offense's last called play (a REPEAT / NO HUDDLE call reuses it).</summary>
        public string LastOffCall { get; private set; }
        /// <summary>
        /// No huddle (P6): set with the play call; the human offense hurries back to the line after this play (a short
        /// dead ball). Offline only. Cleared at the next play call.
        /// </summary>
        public bool HurryUp;
        /// <summary>The last call was made by the team that has the ball now (a REPEAT card makes sense).</summary>
        public bool CanRepeat => LastOffCall != null && _lastCallPoss == Poss && Playbook.Has(LastOffCall);
        int _humanFlip, _lastCallPoss = -1;

        void TickPlayCall()
        {
            if (Versus && PhaseT >= CallLimit)
            {
                // the play clock ran out: the game calls it, just as the CPU would (same RNG on both phones)
                if (ConvPending && OffHuman) { ChooseConversion(CpuGoesForTwo(Rng.Next())); return; }   // the try gets its own play clock
                if (_offPick == null && !ConvPending) _offPick = CpuOffCall();
                if (_defPick == null) _defPick = CpuDefCall();
            }
            if (ConvPending) return;
            if (_offPick == null || _defPick == null) return;
            if (_offPick == "punt") SetupKick(Kicks.Punt, KickKind.Punt);
            else if (_offPick == "fg") SetupKick(Kicks.FieldGoal, KickKind.FieldGoal);
            else
            {
                _humanFlip = OffHuman ? (Playbook.IsFlipped(_offPick) ? -1 : 1) : 0;
                // a fake isn't something to REPEAT on the next snap
                if (!Playbook.IsFake(_offPick)) { LastOffCall = _offPick; _lastCallPoss = Poss; }
                SetupPlay(Playbook.ById(_offPick), DefenseCalls.ById(_defPick));
                RememberCall();
            }
        }

        /// <summary>Puts each team's units on the field for this possession.</summary>
        void LoadUnits()
        {
            if (_hurt.Count > 0) InjuryTick();
            var o = Teams[Poss]; var d = Teams[1 - Poss];
            for (int i = 0; i < Roles.Count; i++)
            {
                Off[i].Spot = o.Offense[i]; Off[i].TeamIdx = Poss; Off[i].B.Athlete = o.Offense[i].Athlete; Off[i].B.Team = Poss;
                Def[i].Spot = d.Defense[i]; Def[i].TeamIdx = 1 - Poss; Def[i].B.Athlete = d.Defense[i].Athlete; Def[i].B.Team = 1 - Poss;
            }
        }

        // ================================================================ dead ball / rules

        double _deadDur;
        AfterResult? _after;
        bool _halfOver;

        void TickDead(double dt)
        {
            if (ClockRunning && !Ot.Active && Conv == ConvType.None && !ConvPending && Clock > 0) Clock = Math.Max(0, Clock - dt);   // Dec 19 (Chris): no clock on a conversion try
            foreach (var p in All) { p.B.Vx *= 0.9; p.B.Vz *= 0.9; if (p.ActT > 0) p.ActT -= dt; }
            Move.Integrate(_bodies, dt);
            if (PhaseT < _deadDur) return;
            NextAfterPlay();
        }

        void NextAfterPlay()
        {
            if (Drill != null) { NextDrillRep(); return; }
            if (_after.HasValue)
            {
                var a = _after.Value;
                _after = null;
                Score = a.Score;
                Ot = a.Ot;
                if (a.Final) { Final(a.Why); return; }
                if (Versus && Ot.Active && Ot.Poss == 0 && a.Next == NextKind.Drive)
                {
                    // two people can't be kept in overtime for good: still level after the last one, it's a tie
                    if (Ot.Period > OnlineOvertimes) { Final("tie"); return; }
                    if (Ot.Period == OnlineOvertimes) Emit(EvKind.Toast, "LAST OVERTIME  ·  THEN IT'S A TIE");
                }
                if (a.Next == NextKind.Conv)
                {
                    Poss = a.NextSide; ConvPending = true; Conv = ConvType.None; Los = ArcadeRules.ConvOne;
                    if (ArcadeRules.ConvForcedTwo(Ot)) { ConvPending = false; Conv = ConvType.Two; Los = ArcadeRules.ConvTwo; FirstDown = 100; Down = 1; }
                    BeginPlayCall();
                    return;
                }
                if (a.Next == NextKind.Drive)
                {
                    if (_halfOver || (Clock <= 0 && !Ot.Active)) { EndHalf(); return; }
                    if (a.Kickoff) StartKickoff(a.NextSide, a.KickFrom);
                    else StartDrive(a.NextSide, a.NextStart);
                    return;
                }
            }
            if (_halfOver || (Clock <= 0 && !Ot.Active)) { EndHalf(); return; }
            BeginPlayCall();
        }

        void EndHalf()
        {
            _halfOver = false;
            ClockRunning = false;
            if (Half == 1) { SetPhase(Phase.Halftime); Emit(EvKind.Big, "HALFTIME"); return; }
            if (Score.H != Score.A) { Final("regulation"); return; }
            if (!Ot.Active)
            {
                var (ot, side, start) = ArcadeRules.Overtime(_firstPoss, Score);
                Ot = ot;
                Emit(EvKind.Big, "OVERTIME");
                StartDrive(side, start);
            }
        }

        void StartSecondHalf()
        {
            Half = 2;
            Clock = PeriodSec;
            ClockRunning = false;
            if (ArcadeRules.Kicking) StartKickoff(1 - _firstPoss, ArcadeRules.KickoffSpot);
            else StartDrive(1 - _firstPoss, ArcadeRules.DriveStart);
        }

        void Final(string why)
        {
            WhyFinal = why;
            SetPhase(Phase.Final);
            Emit(EvKind.Big, "FINAL");
        }
    }
}
