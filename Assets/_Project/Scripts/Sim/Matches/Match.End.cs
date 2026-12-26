using System;
using FootballGame.Sim.Core;
using FootballGame.Sim.Rules;

namespace FootballGame.Sim.Matches
{
    public enum End { Tackled, OutOfBounds, Incomplete, Touchdown, Safety, DefTouchdown, DefDowned, FieldGoal, Touchback }

    public sealed partial class Match
    {
        PossEnd _turnover = PossEnd.None;
        public End LastEnd { get; private set; }
        public double LastGain { get; private set; }

        /// <summary>
        /// Who the last score belongs to (0 home, 1 away). When the score event goes out, the points and the ball haven't
        /// changed hands yet (that waits for the end of the dead ball), so Score and Poss can't tell: a fumble or
        /// interception run back, a punt return and a safety all belong to the side that didn't start with the ball.
        /// </summary>
        public int ScoringTeam => LastEnd == End.DefTouchdown || LastEnd == End.Safety ? 1 - Poss : Poss;

        static string Ord(int d) => d == 1 ? "1st" : d == 2 ? "2nd" : d == 3 ? "3rd" : "4th";

        /// <summary>The whistle: spot the ball, then apply downs, scores and possession changes (rules.js arcadeAfter).</summary>
        void EndPlay(End kind, double x, double z)
        {
            if (Phase != Phase.Live) return;
            LastEnd = kind;
            SetPhase(Phase.Dead);
            _deadDur = kind == End.Touchdown || kind == End.DefTouchdown ? 2.8 : 1.9;
            if (HurryUp && OffHuman && !Versus && _deadDur < 2) _deadDur = 1.0;   // hurry-up: back to the line
            foreach (var p in All) { p.Lunge = false; p.B.InContact = false; if (p.Eng != null) { p.Eng = null; } p.BlockOn = null; p.WrapBy = null; p.Wrapping = null; }
            Ball.Fl = null; Ball.Loose = false;
            PThrow = null;
            Emit(EvKind.Whistle, "");
            var off = Poss;
            bool clockStops = false;
            bool clockLeft = Clock > 0;
            if (Clock <= 0 && !Ot.Active) _halfOver = true;

            if (Drill == null && Kick == KickKind.None && Conv == ConvType.None)
            {
                bool offKept = kind == End.Tackled || kind == End.OutOfBounds || kind == End.Touchdown || kind == End.Incomplete;
                if (offKept) StatsDown(off, kind == End.Incomplete ? Los : z, kind == End.Touchdown);
                else StatsDown(off, Los, false);   // turnover, safety: a play that didn't make it
            }
            StatsEndPlay(kind, z);
            if (Drill != null) { EndDrillPlay(kind, z); return; }
            // kick plays: touchbacks, returns, fair catches and field goals are spotted by the kicking rules
            if (Kick != KickKind.None && EndKick(kind, x, z, off)) { _turnover = PossEnd.None; ClockRunning = false; return; }

            // conversion try: good only on a touchdown
            if (Conv != ConvType.None)
            {
                bool good = kind == End.Touchdown;
                ResultText = good ? (Conv == ConvType.Two ? "2-POINT TRY GOOD" : "1-POINT TRY GOOD") : "TRY FAILED";
                Emit(EvKind.Big, good ? "GOOD!" : "NO GOOD");
                _after = ArcadeRules.After(new AfterInput { Off = off, Conv = Conv, ConvGood = good, Score = Score, Ot = Ot });
                _turnover = PossEnd.None;
                ClockRunning = false;
                return;
            }

            switch (kind)
            {
                case End.Touchdown:
                    ResultText = (Kick == KickKind.Kickoff ? "KICK RETURN TD " : "TOUCHDOWN ") + OffTeam.Abbr;
                    Emit(EvKind.Score, "TOUCHDOWN!", x, z);
                    _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.TD, Score = Score, Ot = Ot });
                    clockStops = true;
                    break;
                case End.DefTouchdown:
                    ResultText = (_turnover == PossEnd.Int ? "PICK SIX " : _turnover == PossEnd.Punt ? (_blocked ? "BLOCKED PUNT TD " : "PUNT RETURN TD ") : "SCOOP AND SCORE ") + DefTeam.Abbr;
                    Emit(EvKind.Score, "TOUCHDOWN!", x, z);
                    _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.IntTD, Score = Score, Ot = Ot });
                    clockStops = true;
                    break;
                case End.Safety:
                    ResultText = "SAFETY";
                    Emit(EvKind.Score, "SAFETY!", x, z);
                    _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.Safety, Score = Score, Ot = Ot });
                    clockStops = true;
                    break;
                case End.DefDowned:
                {
                    // the defense keeps it: its new line is measured from its own goal (z = 100 in this frame)
                    double start = z >= 100 ? ArcadeRules.DriveStart : SimMath.Clamp(100 - z, 1, 99);
                    ResultText = (_turnover == PossEnd.Int ? "INTERCEPTION" : _blocked ? "BLOCKED KICK" : "TURNOVER") + " · " + DefTeam.Abbr + " BALL";
                    _after = ArcadeRules.After(new AfterInput { Off = off, End = _turnover == PossEnd.None ? PossEnd.Int : _turnover, Start = start, Score = Score, Ot = Ot });
                    clockStops = true;
                    Bx = SimMath.Clamp(-x, -Field.HashHalf, Field.HashHalf);
                    break;
                }
                default:
                {
                    double spot = kind == End.Incomplete ? Los : SimMath.Clamp(z, 0.5, 99.5);
                    LastGain = spot - Los;
                    if (kind != End.Incomplete) Bx = SimMath.Clamp(x, -Field.HashHalf, Field.HashHalf);
                    clockStops = ArcadeRules.ClockStops(kind == End.Incomplete, kind == End.OutOfBounds, Clock);
                    if (kind == End.Incomplete) ResultText = "INCOMPLETE";
                    else ResultText = (LastGain >= 0 ? "GAIN OF " : "LOSS OF ") + Math.Abs(Math.Round(LastGain)) + (kind == End.OutOfBounds ? " · OUT OF BOUNDS" : "");
                    if (_turnover == PossEnd.Int || _turnover == PossEnd.FumLost)
                    {
                        // the defense had it and gave it back: a new series, not the next down of the old one
                        NewSeries(spot, x);
                        ResultText = "FUMBLE · " + OffTeam.Abbr + " BALL";
                    }
                    else if (spot >= FirstDown)
                    {
                        Los = spot; Down = 1; FirstDown = ArcadeRules.FirstDownLine(Los);
                        Emit(EvKind.FirstDown, FirstDown >= 100 ? "FIRST AND GOAL" : "FIRST DOWN");
                    }
                    else
                    {
                        Los = spot; Down++;
                        if (Down > 4)
                        {
                            ResultText = "TURNOVER ON DOWNS";
                            Emit(EvKind.Turnover, "TURNOVER ON DOWNS");
                            _after = ArcadeRules.After(new AfterInput { Off = off, End = PossEnd.Downs, Start = SimMath.Clamp(100 - Los, 1, 99), Score = Score, Ot = Ot });
                            clockStops = true;
                            Bx = -Bx;
                        }
                    }
                    break;
                }
            }
            _turnover = PossEnd.None;
            ClockRunning = !clockStops && !Ot.Active && clockLeft;
        }

        /// <summary>Down and distance text for the scoreboard, e.g. "2nd & 7" or "1st & GOAL".</summary>
        public string DownText()
        {
            if (Kick == KickKind.Kickoff && (Phase == Phase.PreSnap || Phase == Phase.Live)) return "KICKOFF";
            if (Conv != ConvType.None) return Conv == ConvType.Two ? "2-PT TRY" : "1-PT TRY";
            if (ConvPending) return "TRY";
            double togo = FirstDown - Los;
            return Ord(Down) + " & " + (FirstDown >= 100 ? "GOAL" : Math.Max(1, Math.Round(togo)).ToString());
        }

        /// <summary>Ball spot as broadcast text: "OWN 35", "50", "OPP 22".</summary>
        public string SpotText()
        {
            double l = Math.Round(Los);
            return l == 50 ? "50" : l < 50 ? "OWN " + l : "OPP " + (100 - l);
        }
    }
}
