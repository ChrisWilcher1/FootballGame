using System;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;

namespace FootballGame.Sim.Matches
{
    /// <summary>
    /// The box score: who threw, who was thrown to, who caught it, who ran it, who made the tackle, and how far
    /// the play went. Each play's yards are credited when the whistle blows. Kick plays and tries are not counted.
    /// </summary>
    public sealed partial class Match
    {
        public readonly MatchStats Stats = new MatchStats();
        /// <summary>Per side (0 home, 1 away): points by period, first downs, down conversions, plays, time of possession.</summary>
        public readonly TeamTotals[] Totals = { new TeamTotals(), new TeamTotals() };
        Score _stScore; double _stClock = -1;
        Player _stThrower, _stCatcher, _stRusher, _stCover, _stPicker;
        bool _stFumbled;

        bool StatsOn => Kick == KickKind.None && Conv == ConvType.None;
        StatLine S(Player p) => Stats.For(p?.Spot);

        void StatsReset() { _stThrower = _stCatcher = _stRusher = _stCover = _stPicker = null; _stFumbled = false; WorkReset(); }

        void StatThrow(Player qb, Player target)
        {
            if (!StatsOn) return;
            _stThrower = qb; S(qb).Att++;
            if (target != null) S(target).Tgt++;
        }

        /// <summary>The pass arrived: caught (cover = the nearest defender, who is charged with what it gains).</summary>
        void StatCatch(Player rec, Player cover)
        {
            if (!StatsOn) return;
            _stCatcher = rec; _stCover = cover;
            if (_stThrower != null) S(_stThrower).Comp++;
            S(rec).Rec++;
            if (cover != null) S(cover).Targeted++;
        }

        void StatPassDefended(string how, Player rec, Player defender)
        {
            if (!StatsOn) return;
            if (how == "DROPPED!" && rec != null) S(rec).Drop++;
            if ((how == "BROKEN UP" || how == "SWATTED!") && defender != null) { S(defender).Pbu++; S(defender).Targeted++; }
        }

        void StatInterception(Player d)
        {
            if (!StatsOn) return;
            _stPicker = d; S(d).DefInt++;
            if (_stThrower != null) S(_stThrower).Int++;
        }

        void StatRush(Player carrier)
        {
            if (!StatsOn || carrier == null) return;
            // a reverse is one carry, and it belongs to the last man
            if (_stRusher != null && _stRusher != carrier && Play != null && Play.Chain != null) S(_stRusher).Car--;
            _stRusher = carrier; S(carrier).Car++;
        }

        /// <summary>A tackle: credit the tackler, and a sack or a tackle for loss when it happened behind the line.</summary>
        void StatTackle(Player d, Player car, bool sack)
        {
            if (!StatsOn || d == null || car == null) return;
            S(d).Tkl++; WorkTackle(d, car, sack);
            if (!car.Offense) return;   // tackling the man who picked it off: just a tackle
            if (sack) { S(d).Sack++; S(car).Sacked++; }
            else if (car.B.Z < Los - 0.2) S(d).Tfl++;
        }

        void StatMissedTackle(Player d) { if (StatsOn && d != null) S(d).Miss++; }

        void StatFumble(Player car, Player forcedBy)
        {
            if (!StatsOn) return;
            _stFumbled = true;
            if (car != null) S(car).Fum++;
            if (forcedBy != null) S(forcedBy).FF++;
        }

        /// <summary>
        /// Once a tick, after the step: points that went up since last tick go to the period being played, game
        /// clock that ran goes to the team with the ball. Read-only bookkeeping, so lockstep is unaffected.
        /// </summary>
        void StatsTick()
        {
            if (Drill != null) return;
            int period = Ot.Active ? 2 : Half >= 2 ? 1 : 0;
            for (int s = 0; s < 2; s++)
            {
                int d = Score[s] - _stScore[s];
                if (d > 0) Totals[s].Pts[period] += d;
            }
            _stScore = Score;
            if (_stClock >= 0 && Clock < _stClock) Totals[Poss & 1].Top += _stClock - Clock;
            _stClock = Clock;
        }

        /// <summary>A scrimmage play ended at spot (not a kick or a try): first downs and 3rd/4th down tries.</summary>
        void StatsDown(int off, double spot, bool td)
        {
            if (!StatsOn || Drill != null) return;
            var t = Totals[off & 1];
            t.Plays++;
            bool made = td || spot >= FirstDown;
            if (made) t.FirstDowns++;   // a touchdown counts as one too, as in the official rules
            if (Down == 3) { t.ThirdAtt++; if (made) t.ThirdConv++; }
            else if (Down == 4) { t.FourthAtt++; if (made) t.FourthConv++; }
        }

        /// <summary>At the whistle: the play's yards to the passer and catcher, or to the runner; touchdowns.</summary>
        void StatsEndPlay(End kind, double z)
        {
            if (!StatsOn) { StatsReset(); return; }
            if (kind == End.DefTouchdown && _stPicker != null) S(_stPicker).DefTd++;
            bool offenseKept = kind == End.Tackled || kind == End.OutOfBounds || kind == End.Touchdown || kind == End.Safety;
            double spot = kind == End.Touchdown ? 100 : Math.Max(0, Math.Min(100, z));
            int yd = (int)Math.Round(spot - Los, MidpointRounding.AwayFromZero);
            WorkEnd(offenseKept, yd);
            if (offenseKept && !_stFumbled)
            {
                bool td = kind == End.Touchdown;
                if (_stCatcher != null)
                {
                    S(_stCatcher).RecYd += yd;
                    if (_stThrower != null) { S(_stThrower).PassYd += yd; if (td) S(_stThrower).PassTd++; }
                    if (td) S(_stCatcher).RecTd++;
                    if (_stCover != null) S(_stCover).Allowed += Math.Max(0, yd);
                }
                else if (_stRusher != null)
                {
                    S(_stRusher).RushYd += yd;
                    if (td) S(_stRusher).RushTd++;
                }
            }
            StatsReset();
        }
    }
}
