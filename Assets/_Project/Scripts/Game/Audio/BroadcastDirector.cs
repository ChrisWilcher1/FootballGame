using FootballGame.Sim.Matches;
using FootballGame.Sim.Rules;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Decides what the booth, the PA and the crowd react to: maps match events to commentary events with a
    /// priority, adds the analyst after big moments, and calls situations between plays (third and fourth down,
    /// red zone, two-minute warning, a close game late, a blowout). Knows which side the human is on so the
    /// crowd cheers for the home team and groans when it is hurt.
    /// </summary>
    public sealed class BroadcastDirector
    {
        readonly GameAudio _audio;
        readonly Commentary _booth;
        bool _deepThrow, _spoke, _opened, _twoMin, _closeLate, _blowout, _redZoneCalled, _picked, _caught, _dove;
        int _driveSnaps, _drivePoss = -1;
        double _snapLos;
        int _snapPoss;
        Phase _lastPhase = Phase.Final;
        float _openT = 3.6f;

        public BroadcastDirector(GameAudio audio) { _audio = audio; _booth = audio.Booth; }

        /// <summary>Per frame (between ticks is fine).</summary>
        public void Tick(Match m, float dt)
        {
            if (!_opened)
            {
                _openT -= dt;
                if (_openT <= 0f) { _opened = true; _booth.PA("PA_WELCOME"); _booth.Call("GAME_OPEN", 2, 0.8f); }
            }
            if (m.Phase != _lastPhase)
            {
                if (m.Phase == Phase.PlayCall && m.Phase != _lastPhase) Situation(m);
                if (m.Phase == Phase.PreSnap && m.HumanOnDefense && m.Down >= 3) {
                    // the PA "Defense! Defense!" only rides the crowd's own chant, never a quiet crowd
                    if (_audio.Crowd("defense", 0.5f)) _booth.PA("PA_DEFENSE", 0.2f);
                }
                // lining up for the try after a touchdown
                // (priority 3: the touchdown play already used its routine line, and the try has not snapped yet)
                if (m.Phase == Phase.PreSnap && m.Conv != ConvType.None) _booth.Call(m.Conv == ConvType.Two ? "TRY_2" : "TRY_1", 3, 0f, 0.8f);
                _lastPhase = m.Phase;
            }
        }

        double _retZ = double.NaN;   // where the current kick was fielded

        void Situation(Match m)
        {
            int diff = System.Math.Abs(m.Score.H - m.Score.A);
            if (m.Half == 2 && !m.Ot.Active)
            {
                if (!_twoMin && m.Clock <= 60) { _twoMin = true; _booth.Call("TWO_MINUTE", 2); _booth.PA("TWO_MINUTE"); return; }
                if (!_closeLate && m.Clock <= 40 && diff <= 8) { _closeLate = true; _booth.Call("CLOSE_LATE", 3, 0.7f); return; }
                if (!_blowout && diff >= 21) { _blowout = true; _booth.Color("BLOWOUT"); return; }
            }
            if (m.Conv != ConvType.None) return;
            if (m.Los >= 80 && !_redZoneCalled) { _redZoneCalled = true; _booth.Call("RED_ZONE", 1, 0f, 0.5f); return; }
            if (m.Los < 80) _redZoneCalled = false;
            if (m.Down == 4) _booth.Call("DOWN_4", 2, 0f, 0.7f);
            else if (m.Down == 3) _booth.Call("DOWN_3", 1, 0f, 0.35f);
            
        }

        /// <summary>Each match event as it happens. homeIsHuman: the crowd is on the home side.</summary>
        public void OnEvent(in MatchEvent e, Match m)
        {
            bool homeBall = m.Poss == 0;
            switch (e.Kind)
            {
                case EvKind.Snap:
                    _spoke = false; _deepThrow = false; _picked = false; _caught = false; _dove = false; _snapLos = m.Los; _snapPoss = m.Poss;
                    if (m.Kick == KickKind.None) { _driveSnaps = m.Poss == _drivePoss ? _driveSnaps + 1 : 1; _drivePoss = m.Poss; } else _drivePoss = -1;
                    _booth.NewPlay();
                    // kick plays: no snap call and no gain/loss call at the whistle (the yardage means nothing there)
                    if (m.Kick != KickKind.None) { _spoke = true; break; }
                    _booth.Call("SNAP", 0, 0f, 0.1f);
                    break;
                case EvKind.Kick:
                    _audio.Crowd("ooh", e.Text == "FIELD GOAL" ? 0.3f : 0.45f);
                    _retZ = double.NaN;
                    // big enough to get past the quiet spell after the 4th-down call (a punt was never heard at priority 2)
                    if (e.Text == "KICKOFF") _booth.Call("KICKOFF", 3, 0f, 0.85f);
                    else if (e.Text == "PUNT") _booth.Call("PUNT", 3, 0.35f, 1f);
                    break;
                case EvKind.Info:
                    if (e.Text == "RETURN") _retZ = e.Z;
                    break;
                case EvKind.Throw:
                    _deepThrow = e.Text == "DEEP SHOT";
                    _audio.PlayThrow();
                    break;
                case EvKind.Catch:
                    _spoke = true; _caught = true;
                    if (_deepThrow) { _booth.Call("CATCH_DEEP", 3, 0.6f); _audio.Crowd(homeBall ? "ooh" : "groan", 0.6f); }
                    else _booth.Call("CATCH", 1, 0f, 0.35f);
                    break;
                case EvKind.Big:
                    switch (e.Text)
                    {
                        case "SACKED!": _spoke = true; _booth.Call("SACKED!", 3, 0.6f); _audio.Crowd(homeBall ? "groan" : "int", 0.7f); break;
                        case "INCOMPLETE": _spoke = true; _booth.Call("INCOMPLETE", 1, 0f, 0.35f); break;
                        case "BROKEN UP": _spoke = true; _booth.Call("BROKEN UP", 2, 0.4f); _audio.Crowd("ooh", 0.5f); break;
                        case "DROPPED!": _spoke = true; _booth.Call("DROPPED!", 2, 0.5f); _audio.Crowd("ooh", 0.5f); break;
                        case "HALFTIME": _booth.Call("HALFTIME", 4, 0.9f); _booth.PA("HALFTIME"); break;
                        case "FINAL":
                            // Dec 21 (Chris): a mercy-rule finish gets its own call, not the routine final whistle
                            if (m.WhyFinal == "mercy" && _booth.Has("pbp", "MERCY")) { _booth.Call("MERCY", 5, 0.9f); _booth.PA("MERCY"); }
                            else { _booth.Call("FINAL", 5, 0.9f); _booth.PA("FINAL"); }
                            break;
                        case "IT'S GOOD!": _booth.Call("FG_GOOD", 4, 0.45f); break;
                        case "WIDE LEFT!": case "WIDE RIGHT!": _booth.Call("FG_MISS", 4, 0.5f); _audio.Crowd(homeBall ? "groan" : "int", 0.7f); break;
                        case "SWATTED!": _spoke = true; _booth.Call("SWATTED!", 2, 0.3f); _audio.Crowd("ooh", 0.5f); break;
                        case "GOOD!": _spoke = true; _booth.Call("TRY_GOOD", 4, 0f); _audio.Crowd(homeBall ? "td_roar" : "groan", 0.6f); break;
                        case "NO GOOD": _spoke = true; _booth.Call("TRY_FAILED", 4, 0.4f); _audio.Crowd(homeBall ? "groan" : "int", 0.6f); break;
                        case "OVERTIME": _booth.PA("OVERTIME"); _booth.Call("OVERTIME", 4, 1f); break;
                        case "SHORT!": _booth.Call("FG_SHORT", 4, 0f); _booth.Color("FG_MISS", 0.6f); _audio.Crowd(homeBall ? "groan" : "int", 0.7f); break;
                    }
                    break;
                case EvKind.Turnover:
                    _spoke = true;
                    if (e.Text == "FUMBLE!" || e.Text == "STRIP SACK!" || e.Text == "STRIPPED!")
                    {
                        // the ball is loose, not yet lost: the recovery call says who has it (a strip uses the fumble call)
                        _booth.Call(e.Text == "STRIPPED!" ? "FUMBLE!" : e.Text, 5, e.Text == "STRIP SACK!" ? 0.6f : 0.4f);
                        _audio.Crowd("ooh", 0.8f);
                        break;
                    }
                    if (e.Text == "PICKED OFF!") { _picked = true; _booth.Call("PICKED OFF!", 5, 0.8f); }
                    else if (e.Text.Contains("RECOVER")) _booth.Call("RECOVERED!", 4, 0f);
                    else if (e.Text == "TURNOVER ON DOWNS") _booth.Call("TURNOVER ON DOWNS", 4, 0.6f);
                    else _booth.Call("TURNOVER", 5, 0.7f);
                    _audio.Crowd(homeBall ? "groan" : "int", 0.9f);   // possession hasn't flipped yet when this fires
                    break;
                case EvKind.Score:
                    _spoke = true;
                    if (e.Text == "SAFETY!") _booth.Call("SAFETY!", 5, 0.7f);
                    else if (e.Text == "FIELD GOAL!") { }   // no field goal lines recorded yet: the crowd carries it
                    else if (_picked) { _booth.Call("PICK_SIX", 5, 0.9f); _booth.PA("TOUCHDOWN!", 0.6f); }
                    else
                    {
                        // Dec 17: the call fits the play ("pick six" only ever for a pick); the plain call when there's no special line
                        // a fumble run back is the other side's: not a touchdown pass, nor the end of the offense's long drive
                        bool runBack = m.LastEnd == End.DefTouchdown;
                        string ev = runBack && m.Kick == KickKind.None ? "TOUCHDOWN!" : _dove ? "TD_DIVE" : _caught && m.Kick == KickKind.None ? "TD_PASS"
                                  : m.Kick != KickKind.None || (100 - _snapLos) >= 25 ? "TD_LONG" : "TOUCHDOWN!";
                        if (ev != "TOUCHDOWN!" && (!_booth.Has("pbp", ev) || Random.value < 0.35f)) ev = "TOUCHDOWN!";
                        _booth.Call(ev, 5, 0.85f); _booth.PA("TOUCHDOWN!", 0.6f);
                        if (!runBack && m.Kick == KickKind.None && _driveSnaps >= 5) _booth.Color("TD_DRIVE", 0.5f);
                    }
                    _audio.Crowd(m.ScoringTeam == 0 ? "td_roar" : "groan", 1f);
                    break;
                case EvKind.FirstDown:
                    _spoke = true;
                    _booth.Call(e.Text == "FIRST AND GOAL" ? "FIRST AND GOAL" : "FIRST DOWN", e.Text == "FIRST AND GOAL" ? 2 : 1, 0f, 0.45f);
                    _booth.PA("FIRST DOWN", homeBall ? 0.15f : 0f);
                    break;
                case EvKind.Toast:
                    switch (e.Text)
                    {
                        case "JUKED!": _booth.Call("JUKED!", 2, 0f, 0.6f); _audio.PlayCut(); break;
                        case "SPUN AWAY!": _booth.Call("SPUN AWAY!", 2, 0.4f, 0.7f); _audio.PlayCut(); break;
                        case "STIFF ARM!": _booth.Call("STIFF ARM!", 2, 0.4f, 0.7f); _audio.Crowd("ooh", 0.4f); break;
                        case "TRUCKED!": _booth.Call("TRUCKED!", 3, 0.5f); _audio.Crowd("ooh", 0.6f); break;
                        case var t when Match.IsBrokenTackle(t): _booth.Call("BROKEN TACKLE", 2, 0.3f, 0.7f); break;
                        case "DIVES!": _dove = true; _booth.Call("DIVES!", 2, 0f, 0.5f); break;
                        case "BREAKS THE PLANE!": _dove = true; break;
                        case "TOE TAP!": _booth.Call("TOE TAP!", 3, 0.6f); _audio.Crowd("ooh", 0.5f); break;
                        case "RECOVERED!": case "SCOOPED UP": case "OFFENSE RECOVERS": _booth.Call("RECOVERED!", 3, 0f); break;
                        case "GANG TACKLE": _booth.Call("GANG TACKLE", 2, 0f, 0.4f); break;
                        case "SCRAMBLE!": _booth.Call("SCRAMBLE!", 2, 0f, 0.6f); break;
                        case "THROWN AWAY": _spoke = true; _booth.Call("THROWN AWAY", 1, 0f, 0.4f); break;
                        // priority 3: the kick call already used this play's one routine line
                        case "TOUCHBACK": _booth.Call("TOUCHBACK", 3, 0f, 0.8f); break;
                        case "FAIR CATCH": _booth.Call("FAIR_CATCH", 3, 0f, 0.9f); break;
                    }
                    break;
                case EvKind.Hit:
                    if (e.Text == "BIG HIT!") { _spoke = true; _booth.Call("BIG HIT!", 3, 0.6f); _audio.Crowd("ooh", 0.7f); }
                    break;
                case EvKind.Whistle:
                    // a long kick or punt return
                    if (m.Kick != KickKind.None && !double.IsNaN(_retZ))
                    {
                        if (System.Math.Abs(m.Ball.Z - _retZ) >= 25) _booth.Call("RETURN_BIG", 3, 0.4f);
                        else _booth.Call("KICK_RETURN", 3, 0f, 0.5f);   // priority 3: the kick call already used the play's routine slot
                        _retZ = double.NaN; break;
                    }
                    if (_spoke || m.Poss != _snapPoss) break;
                    _spoke = true;
                    double gain = m.Ball.Z - _snapLos;
                    if (m.Ball.Holder != null) gain = m.Ball.Holder.B.Z - _snapLos;
                    if (gain >= 15) _booth.Call("BIG_GAIN", 2, 0.3f);
                    else if (gain < -0.5) _booth.Call("LOSS", 1, 0f, 0.4f);
                    else _booth.Call("TACKLE", 1, 0f, 0.2f);
                    break;
            }
        }
    }
}
