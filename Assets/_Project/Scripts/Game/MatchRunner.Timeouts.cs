using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using UnityEngine;

namespace FootballGame.Game
{
    // Timeouts (Dec 28): the player's button and the scorebug lights. The rule itself is in Match.Timeouts.cs.
    public sealed partial class MatchRunner
    {
        float _timeoutSaid;      // CLOCK STOPPED stays up until then (unscaled time)
        int _timeoutAsked = -1;  // online: the tick it was asked at, until the match has it

        /// <summary>The player may stop the clock on this screen now: his unit is up and nothing else has the screen.</summary>
        bool TimeoutAllowed => TimeoutScreen && _m.CanTimeout(_m.Human)
            && !_onlineOver && (_timeoutAsked < 0 || _m.TickNo >= _timeoutAsked + 60);

        bool TimeoutScreen =>
            !_attract && !CpuOnly && !Autoplay && !Replaying && !_cutting && !_fastForward && !_paused && !_audibleOpen && !_coachCam
            && _drill == null && _m.Human >= 0 && (_m.HumanOnOffense || _m.HumanOnDefense)
            && (!_hud.MenuOpen || _menuShown && _m.Phase == Phase.PlayCall);

        void UpdateTimeouts()
        {
            _hud.SetTimeouts(_m.TimeoutsLeft(0), _m.TimeoutsLeft(1), _drill == null && !_m.Ot.Active);
            if (_hud.OnTimeout == null) _hud.OnTimeout = CallTimeout;
            _hud.TimeoutButton(TimeoutAllowed, Time.unscaledTime < _timeoutSaid && TimeoutScreen && _m.Phase != Phase.Live);
        }

        /// <summary>The timeout goes through the same channels as a play call: the online log, the tape, or straight in.</summary>
        void CallTimeout()
        {
            if (!TimeoutAllowed) return;
            Haptics.Medium();
            if (_peer != null) { _peer.Call(CmdKind.Timeout, ""); _timeoutAsked = _m.TickNo; return; }   // it counts when both phones have it
            if (_tape != null) _tape.Timeout(_m, _m.Human); else _m.Timeout(_m.Human);
            _savedThisCall = false;   // the saved game has the timeout too
        }
    }
}
