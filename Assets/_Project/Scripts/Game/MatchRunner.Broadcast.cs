using System.Collections.Generic;
using FootballGame.Sim.Career;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    // =====================================================================================================
    // The broadcast layer (Dec 15, "final touches"):
    //  - every offline game is on tape (each tick's input and each call), so a second "ghost" match built the
    //    same way can play any stretch again: replays come from the real simulation, not a recording;
    //  - S1: in career, the unit you don't play runs off screen in a moment and is shown as a TV drive tracker,
    //    with the big plays replayed from the snap at real speed (no more 6x fast-forward);
    //  - S2: or, as a setting, you watch it live at normal speed with SKIP TO MY SERIES;
    //  - O1: instant replays after touchdowns, turnovers and big hits in your own play.
    // =====================================================================================================
    public sealed partial class MatchRunner
    {
        MatchTape _tape;
        System.Func<Match> _rebuild;
        MatchTape.Player _ghost;

        const string ReplaysKey = "fg.replays", SimViewKey = "fg.simview";
        /// <summary>Instant replays after big plays (on by default).</summary>
        public static bool ReplaysOn { get => PlayerPrefs.GetInt(ReplaysKey, 1) == 1; set { PlayerPrefs.SetInt(ReplaysKey, value ? 1 : 0); PlayerPrefs.Save(); } }
        /// <summary>The unit you don't play in career: false = broadcast cut-away (default), true = watch it live.</summary>
        public static bool WatchLive { get => PlayerPrefs.GetInt(SimViewKey, 0) == 1; set { PlayerPrefs.SetInt(SimViewKey, value ? 1 : 0); PlayerPrefs.Save(); } }

        // ---------------------------------------------------------------- calls (recorded on the tape)

        void CallOffense(string id)
        {
            if (_peer != null) { _peer.Call(CmdKind.Offense, id); _onlineCalled = true; }
            else if (_tape != null) _tape.Offense(_m, id);
            else _m.ChooseOffense(id);
        }

        void CallDefense(string id)
        {
            if (_peer != null) { _peer.Call(CmdKind.Defense, id); _onlineCalled = true; }
            else if (_tape != null) _tape.Defense(_m, id);
            else _m.ChooseDefense(id);
        }

        void CallConv(string id)
        {
            if (_peer != null) { _peer.Call(CmdKind.Conv, id); _onlineCalled = true; }
            else if (_tape != null) _tape.Conv(_m, id == "2");
            else _m.ChooseConversion(id == "2");
        }

        void SetHurryUp(bool on)
        {
            if (_peer != null) return;
            if (_tape != null) _tape.HurryUp(_m, on); else _m.HurryUp = on;
        }

        void SetUnit(int unit)
        {
            if (_tape != null) _tape.Unit(_m, unit); else _m.HumanUnit = unit;
        }

        void TakeOver()
        {
            if (_tape != null) _tape.TakeOver(_m); else { _m.HumanUnit = -1; _m.TakeOverUnits(); }
        }

        void ApplyAssists()
        {
            if (_peer != null) return;
            var m = LiveMatch;   // changed from the pause menu during a replay: it's the live game's setting, not the replay's
            Controls.ControlSettings.ApplyTo(m);
            if (_tape != null) _tape.Assist(m, m.AssistStrength, m.HumanWrapReach, m.InputBuffer, m.AutoSwitchOnThrow);
        }

        /// <summary>One tick of the live match (on tape when there is one).</summary>
        void TickLive(in MatchInput input)
        {
            if (_tape != null) _tape.Tick(_m, input, SimClock.Dt);
            else _m.Tick(input, SimClock.Dt);
        }

        // ---------------------------------------------------------------- plays: where each one starts and ends

        sealed class PlayMark
        {
            public int Start, Snap, End;
            public int Poss;
            public double Los, Spot, MaxGain;
            public string Down, Text, Name;
            public bool Kick, Score, Turnover, BigHit, Sack, Mine;
            public bool Big => Score || Turnover || BigHit || Sack || (!Kick && MaxGain >= 20) || (Kick && MaxGain >= 30);
            public int Rank => Score ? 4 : Turnover ? 3 : MaxGain >= 20 ? 2 : BigHit || Sack ? 1 : 0;
        }

        readonly List<PlayMark> _marks = new List<PlayMark>();
        PlayMark _cur;
        Phase _markPhase = Phase.Final;

        /// <summary>After each live tick: note where plays start, snap and end, and what happened in them.</summary>
        void MarkPlays()
        {
            if (_tape == null) return;
            var ph = _m.Phase;
            if (ph == Phase.PreSnap && _markPhase != Phase.PreSnap)
            {
                _retStart = -1;
                _cur = new PlayMark { Start = _m.TickNo, Poss = _m.Poss, Los = _m.Los, Down = _m.Kick == KickKind.None && _m.Conv == ConvType.None ? _m.DownText() : "",
                                      Kick = _m.Kick != KickKind.None, Name = _m.Kick != KickKind.None ? _m.Kick.ToString().ToUpperInvariant() : _m.Play != null ? _m.Play.Name : "",
                                      Mine = _m.HumanOnOffense || _m.HumanOnDefense };
            }
            if (_cur != null)
            {
                if (ph == Phase.Live && _markPhase != Phase.Live) _cur.Snap = _m.TickNo;
                if (ph == Phase.Live)
                {
                    var h = _m.Ball.Holder;
                    if (h != null && h.Offense == (_m.Kick == KickKind.None)) _cur.MaxGain = System.Math.Max(_cur.MaxGain, h.B.Z - _cur.Los);
                    if (_m.Kick != KickKind.None && h != null && _m.Returner == h && _retStart < 0) _retStart = h.B.Z;
                }
                foreach (var e in _m.Events)
                {
                    if (e.Kind == EvKind.Score && e.Text != "TRY GOOD") _cur.Score = true;
                    else if (e.Kind == EvKind.Turnover) _cur.Turnover = true;
                    else if (e.Kind == EvKind.Hit && e.Power > 0.9) _cur.BigHit = true;
                    else if (e.Kind == EvKind.Big && e.Text == "SACKED!") _cur.Sack = true;
                }
                if (ph == Phase.Dead && _markPhase == Phase.Live)
                {
                    _cur.End = _m.TickNo;
                    var b = _m.Ball;
                    // no one holding it: an incomplete pass (or a spike) ends at the line, not where the ball landed
                    _cur.Spot = b.Holder != null ? b.Holder.B.Z : _cur.Kick ? b.Z : _cur.Los;
                    _cur.Text = (string.IsNullOrEmpty(_cur.Name) ? "" : _cur.Name + "  ·  ") + (_m.ResultText ?? "");
                    if (_cur.Kick) _cur.MaxGain = _m.Kick == KickKind.Kickoff || _m.Kick == KickKind.Punt ? ReturnYards() : 0;
                    _marks.Add(_cur);
                    if (_marks.Count > 400) _marks.RemoveAt(0);
                    OnPlayDone(_cur);
                    _cur = null;
                }
            }
            _markPhase = ph;
        }

        double _retStart = -1;
        /// <summary>A kick return's yards: from where the returner caught it to where the play ended.</summary>
        double ReturnYards()
        {
            var r = _m.Returner;
            if (r == null) return 0;
            return System.Math.Abs(r.B.Z - (_retStart >= 0 ? _retStart : r.B.Z));
        }

        // ---------------------------------------------------------------- replays

        enum Rep { None, Catching, Playing }
        Rep _rep;
        Match _live;
        PlayMark _repMark;
        int _repEnd;
        bool _repFromCut;
        float _repSpeed = 1f;
        PlayMark _pendingReplay;

        bool Replaying => _rep != Rep.None;

        void StartReplay(PlayMark mk, bool fromCut)
        {
            if (_tape == null || _rebuild == null || mk == null || Replaying) return;
            if (_ghost == null || _ghost.Tick > mk.Start) _ghost = new MatchTape.Player(_rebuild(), _tape);
            _repMark = mk; _repFromCut = fromCut;
            int lead = System.Math.Max(mk.Start, mk.Snap - 50);   // just before the snap
            _repStart = lead;
            _repEnd = System.Math.Min(_tape.Ticks, mk.End + 45);
            _repSpeed = mk.Score || mk.Turnover ? 0.85f : 1f;
            _rep = Rep.Catching;
            _hud.ReplayTag(true);
        }
        int _repStart;

        /// <summary>Runs the replay: catch the ghost up to the play (a few thousand ticks a frame), then show it.</summary>
        void UpdateReplay(bool skip)
        {
            if (_rep == Rep.Catching)
            {
                int to = System.Math.Min(_repStart, _ghost.Tick + 5000);
                _ghost.RunTo(to, SimClock.Dt);
                _ghost.Match.Events.Clear();
                if (_ghost.Tick < _repStart) return;
                _live = _m; _m = _ghost.Match;
                _hud.ClearBanner();
                _contacts.Reset();
                _drawnPoss = -1; PushAll(true);
                if (_cam != null) _cam.Cut();
                _rep = Rep.Playing;
            }
            if (skip || _ghost.Tick >= _repEnd || _ghost.AtEnd) { EndReplay(); return; }
            int n = _clock.Accumulate(Time.deltaTime * _repSpeed);
            for (int i = 0; i < n; i++)
            {
                if (!_ghost.Step(SimClock.Dt) || _ghost.Tick >= _repEnd) break;
                _clock.Advance();
                ReplayEvents();
                PushAll(false);
            }
        }

        /// <summary>A replay keeps the sounds of the play (hits, catches, the crowd) but not the banners or the booth.</summary>
        void ReplayEvents()
        {
            foreach (var e in _m.Events)
            {
                switch (e.Kind)
                {
                    case EvKind.Hit: _audio.PlayHit((float)e.Power); if (_cam != null) _cam.Shake(e.Power > 0.9 ? 0.9f : 0.3f); if (e.Power > 0.9) _audio.Roar(0.5f); break;
                    case EvKind.Catch: _audio.PlayCatch(e.Text != "CAUGHT"); break;
                    case EvKind.Score: _audio.Roar(0.8f); break;
                    case EvKind.Turnover: _audio.Roar(0.7f); break;
                    case EvKind.Kick: _audio.PlayKick(); break;
                    case EvKind.Snap: if (e.Text == "HIKE") _audio.PlaySnap(); break;
                }
            }
            _m.Events.Clear();
        }

        void EndReplay()
        {
            if (_rep == Rep.Playing) { _m = _live; _live = null; _contacts.Reset(); _drawnPoss = -1; PushAll(true); if (_cam != null) _cam.Cut(); }
            _rep = Rep.None;
            _hud.ReplayTag(false);
            _hud.ActionButton(null, false, null);
            _seenH = _m.Score.H; _seenA = _m.Score.A;
            if (_repFromCut) _cutT = 0;   // back to the drive tracker, on the next play
        }

        /// <summary>A play just ended: in your own play, a touchdown, turnover, big hit or long gain gets an instant replay.</summary>
        void OnPlayDone(PlayMark mk)
        {
            if (_cutting || !mk.Mine || !ReplaysOn || _attract || CpuOnly || Autoplay || _drill != null) return;
            if (mk.Score || mk.Turnover || mk.BigHit || (!mk.Kick && mk.MaxGain >= 25) || (mk.Kick && mk.MaxGain >= 35)) _pendingReplay = mk;
        }

        /// <summary>The instant replay waits for the dead ball to breathe (and the scorer's dance), then runs.</summary>
        bool MaybeInstantReplay()
        {
            if (_pendingReplay == null || Replaying || _hud.MenuOpen) return false;
            bool ready = (_m.Phase == Phase.Dead && _m.PhaseT > 1.1 && !_td.Active) || _m.Phase == Phase.PlayCall || _m.Phase == Phase.PreSnap || _m.Phase == Phase.Halftime;
            if (!ready) return false;
            var mk = _pendingReplay; _pendingReplay = null;
            if (_m.Phase == Phase.Final) return false;
            StartReplay(mk, false);
            Tips.Show(_hud, "replay", "TAP SKIP TO JUMP BACK TO THE GAME");
            return true;
        }

        // ---------------------------------------------------------------- S1: the broadcast cut-away

        bool _cutting;          // the other unit is being played off screen / shown on the tracker
        bool _cutRunning;       // still simulating
        readonly List<PlayMark> _cutPlays = new List<PlayMark>();
        readonly List<DriveRow> _cutRows = new List<DriveRow>();
        int _cutStep, _cutReplays;
        float _cutT;
        int _cutPoss;
        bool _skipSeries;

        /// <summary>The unit you play is off the field (career): the other one is the CPU's to play for your team.</summary>
        bool OtherUnitOn => _career != null && _drill == null && _m.Human >= 0 && !_m.HumanOnOffense && !_m.HumanOnDefense
                            && _m.Phase != Phase.Final && _m.Phase != Phase.Halftime && _flyT <= 0f;

        bool ClutchDue()
        {
            if (_clutchOffered || _m.Ot.Active || _m.Half != 2 || _m.Phase != Phase.PlayCall) return false;
            if (_m.Clock > _m.PeriodSec * 0.35) return false;
            int me = _careerGame.Home ? 0 : 1;
            int us = me == 0 ? _m.Score.H : _m.Score.A, them = me == 0 ? _m.Score.A : _m.Score.H;
            return System.Math.Abs(us - them) <= 8;
        }

        void BeginCut()
        {
            _cutting = true; _cutRunning = true; _skipSeries = false;
            _cutPlays.Clear(); _cutRows.Clear(); _cutStep = 0; _cutT = 0; _cutReplays = 0;
            _cutPoss = _m.Poss;
            _hud.ActionButton(null, false, null);
            _hud.Hint("");
            Tips.Show(_hud, "tracker", "The unit you don't play is on the field. You'll see its drive here, with replays of the big plays. SKIP jumps to your series.");
        }

        /// <summary>
        /// Runs the other unit's series off screen: up to a few thousand ticks a frame until your unit is due (or the
        /// half ends, or the clutch stand is offered). Then the tracker shows it play by play.
        /// </summary>
        void RunCut()
        {
            int budget = 2500;
            int before = _marks.Count;
            while (budget-- > 0)
            {
                if (!OtherUnitOn || ClutchDue()) { _cutRunning = false; break; }
                TickLive(default);
                MarkPlays();
                if (_career != null) TrackStar();
                _m.Events.Clear();
            }
            for (int i = before; i < _marks.Count; i++) _cutPlays.Add(_marks[i]);
            _seenH = _m.Score.H; _seenA = _m.Score.A;
            if (!_cutRunning)
            {
                foreach (var p in _cutPlays) _cutRows.Add(new DriveRow { From = p.Los, To = p.Spot, Down = p.Down, Text = p.Text, Big = p.Big, Score = p.Score, Turnover = p.Turnover, Kick = p.Kick });
                // the biggest plays (up to two) get replays
                var ranked = new List<PlayMark>(_cutPlays);
                ranked.Sort((a, b) => b.Rank.CompareTo(a.Rank));
                _cutReplaySet.Clear();
                for (int i = 0; i < ranked.Count && _cutReplaySet.Count < 2; i++) if (ranked[i].Big && ranked[i].Rank >= 1) _cutReplaySet.Add(ranked[i]);
                if (_cutPlays.Count == 0) { EndCut(); return; }
            }
        }
        readonly HashSet<PlayMark> _cutReplaySet = new HashSet<PlayMark>();

        void UpdateCut()
        {
            if (_cutRunning)
            {
                RunCut();
                ShowTracker(System.Math.Min(_cutRows.Count, 0), "SIMULATING");
                return;
            }
            if (Replaying) return;
            _cutT += Time.unscaledDeltaTime;
            float wait = _cutStep == 0 ? 0.5f : _cutStep >= _cutRows.Count ? 1.6f : 0.85f;
            if (_cutT >= wait)
            {
                _cutT = 0;
                if (_cutStep >= _cutRows.Count) { EndCut(); return; }
                var mk = _cutPlays[_cutStep];
                _cutStep++;
                if (_cutReplaySet.Contains(mk) && ReplaysOn)
                {
                    _cutReplaySet.Remove(mk);
                    _hud.HideDrive();
                    StartReplay(mk, true);
                    _hud.ActionButton("SKIP REPLAY", true, () => _skipReplay = true);
                    return;
                }
            }
            ShowTracker(_cutStep, null);
        }

        void ShowTracker(int shown, string sub)
        {
            var off = _m.Teams[_cutPoss].Style; var def = _m.Teams[1 - _cutPoss].Style;
            int me = _careerGame.Home ? 0 : 1;
            bool ours = _cutPoss == me;
            string title = (ours ? "YOUR OFFENSE" : off.City.ToUpperInvariant() + " " + off.Name.ToUpperInvariant()) + "  ·  DRIVE";
            string line = sub ?? (ours ? "Your offense is on the field" : "Your defense is on the sideline") + $"  ·  {Situation()}";
            string score = $"{_m.Teams[0].Abbr} {_m.Score.H}  -  {_m.Teams[1].Abbr} {_m.Score.A}";
            _hud.ShowDrive(title, line, ToColor(off.Primary), ToColor(def.Primary), _cutRows, shown, score, () => { _skipSeries = true; });
        }

        void EndCut()
        {
            _cutting = false; _cutRunning = false;
            _hud.HideDrive();
            _hud.ActionButton(null, false, null);
            _drawnPoss = -1; PushAll(true);
            if (_cam != null) _cam.Cut();
        }

        bool _skipReplay;

        /// <summary>
        /// The frame's broadcast work, before the live match ticks. Returns true when the live match should not
        /// tick this frame (a replay or the cut-away has the screen).
        /// </summary>
        bool UpdateBroadcast()
        {
            bool skip = _skipReplay; _skipReplay = false;
            if (Replaying)
            {
                UpdateReplay(skip);
                if (Replaying && !_repFromCut) _hud.ActionButton("SKIP REPLAY", true, () => _skipReplay = true);
                return true;
            }
            if (_cutting)
            {
                if (_skipSeries && !_cutRunning) { _skipSeries = false; _cutReplaySet.Clear(); _cutStep = _cutRows.Count; EndCut(); return true; }
                UpdateCut();
                return true;
            }
            if (MaybeInstantReplay()) return true;
            if (OtherUnitOn && _tape != null)
            {
                if (_m.Phase == Phase.PlayCall && ClutchDue()) { OfferClutch(); return true; }
                if (!WatchLive || _skipSeries) { BeginCut(); return true; }
                // S2: watch it live, at normal speed, with a way out
                _hud.ActionButton("SKIP TO MY SERIES", true, () => _skipSeries = true);
            }
            else if (!_cutting) _hud.ActionButton(null, false, null);
            return false;
        }
    }
}
