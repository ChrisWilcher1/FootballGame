using System;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Game.Menu;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>Finding an online match against another owner's team, and what it brought afterwards.</summary>
    public sealed partial class MyTeamScreen
    {
        const float VersusSeconds = 3.8f, Quiet = 25f;

        LanMatch _lan, _closing;
        string _account;
        int _search, _retries;   // a search that was cancelled is never picked up again
        bool _looking;
        float _lookingSince, _startAt, _closeAt;

        public bool OnlineOpen => _online != null && OnlineSession.InternetMeet != null;

        public void ShowPlay() { Note = null; StopLooking(); _pages.Go(new PlayPage(this)); }

        /// <summary>The time the goals go by. The server decides; this is for showing them.</summary>
        public long Now => NowOverride ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public static long? NowOverride;
        public void ShowGoals() => _pages.Turn(new GoalsPage(this), 1);
        public void ShowMastery() => _pages.Turn(new MasteryPage(this), 1);

        /// <summary>What the page says while nobody has been found.</summary>
        public string LookingLine =>
            _lan == null ? "Saving your team online" :
            _lan.Now == LanMatch.State.Hosting && Time.unscaledTime - _lookingSince > Quiet ? "Nobody else is looking right now. Keep waiting, or come back in a while." : MenuWords.Plain(_lan.Status);

        public void FindMatch()
        {
            if (!OnlineOpen) { Note = "Online matches need the internet and a saved team."; NoteTone = MenuTone.Bad; _pages.Put(new PlayPage(this)); return; }
            Note = null; _retries = 0; _lookingSince = Time.unscaledTime;
            _pages.Turn(new LookingPage(this), 1);
            Look();
        }

        async void Look()
        {
            int search = ++_search;
            _looking = true;
            OnlineSession.KeepAwake(true);
            string problem = null;
            try
            {
                // both phones and the server must mean the same team, so it is saved first
                _sentRevision = Team.Revision; _sendAt = 0;
                await _online.Run();
                while (_looking && search == _search && _online.State == SyncState.Working) await System.Threading.Tasks.Task.Yield();
                if (_online != null && _online.State == SyncState.Saved) _account = await TeamSession.Account();
                else problem = _online == null ? null : _online.State == SyncState.Offline ? "No connection. Online matches need the internet." : OnlineLine ?? "Your team isn't saved online yet.";
            }
            catch (ServerUnreachable) { problem = "No connection. Online matches need the internet."; }
            catch (Exception e) { Debug.LogWarning("Online match: " + e); problem = "That didn't work. Please try again."; }
            if (this == null || search != _search || !_looking) return;
            if (problem != null) { GiveUp(problem); return; }
            Team = TeamSession.Open(); _sentRevision = Team.Revision;   // the server may have brought something
            _lan = TeamOnline.Look(Team, _account);
        }

        void GiveUp(string why)
        {
            StopLooking();
            Note = why; NoteTone = MenuTone.Bad;
            if (_pages.Page is LookingPage || _pages.Page is PlayPage) _pages.Go(new PlayPage(this));
        }

        void StopLooking()
        {
            _looking = false; _search++; _startAt = 0;
            _lan?.Dispose(); _lan = null;
            OnlineSession.KeepAwake(false);
        }

        void TickMatch()
        {
            if (_closing != null && Time.unscaledTime > _closeAt) { _closing.Dispose(); _closing = null; }
            if (!_looking) return;
            if (_startAt > 0) { if (Time.unscaledTime >= _startAt) StartMatch(); return; }
            if (_lan != null)
            {
                _lan.Poll();
                if (_lan.Now == LanMatch.State.Failed)
                {
                    string e = _lan.Status;
                    _closing?.Dispose(); _closing = _lan; _closeAt = Time.unscaledTime + 1.5f; _lan = null;   // the other phone still reads the reason
                    if (e.StartsWith("CONNECTION LOST") && ++_retries <= 3) { Look(); return; }
                    GiveUp(MenuWords.Plain(e));
                    return;
                }
                if (_lan.Now == LanMatch.State.Ready)
                {
                    if (_lan.TheirAccount == _account) { GiveUp("That was your own team on another device. Try again with only one of them looking."); return; }
                    Haptics.Medium();
                    var s = _lan.Peer.Session.Log.Setup;
                    RosterSnapshot home = RosterWire.HomeOf(s), away = RosterWire.AwayOf(s); int mine = _lan.Peer.Side;
                    if (_theirs != null) Destroy(_theirs.gameObject);
                    _theirs = PortraitStudio.Create(transform, (mine == 0 ? away : home).Identity, mine == 1);   // whoever is at home wears the home uniform
                    foreach (var star in VersusPage.Stars(Team, mine == 0 ? away : home)) _theirs.Want(star.Template);
                    _pages.Turn(new VersusPage(this, home, away, mine), 1);
                    _startAt = Time.unscaledTime + VersusSeconds;
                    return;
                }
            }
            (_pages.Page as LookingPage)?.Say(LookingLine);
        }

        void StartMatch()
        {
            var lan = _lan;
            _lan = null; _looking = false; _startAt = 0;
            _pages.FinishMove();
            _pages.Block();
            TeamOnline.Start(lan, _account);
            LoadingScreen.Load(gameObject.scene.name);
        }

        // ------------------------------------------------------------------ what it brought

        /// <summary>The matches played since My Team was open last, the latest at the end.</summary>
        public List<TeamOnline.Played> JustPlayed { get; private set; } = new List<TeamOnline.Played>();

        /// <summary>The server decided a match: on the rewards page, or as a line when it is one from before.</summary>
        void MatchDecided(MatchPay pay)
        {
            if (JustPlayed.Exists(p => p.Note.Id == pay.Id)) { foreach (var p in JustPlayed) if (p.Note.Id == pay.Id) p.Pay = pay; }
            else if (pay.Coins > 0 || pay.Xp > 0) { int coins = pay.Coins + pay.ExtraCoins, xp = pay.Xp + pay.ExtraXp; Note = coins > 0 ? $"Your online match came in: {coins} Coins and {xp} XP." : $"Your online match came in: {xp} XP."; NoteTone = MenuTone.Good; }
            _refresh = true;
        }

        public TeamStyle MyStyle => SnapshotToTeam.StyleOf(Team.Identity);
    }
}
