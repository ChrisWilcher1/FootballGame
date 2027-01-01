using System;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Net;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Head-to-head setup, over the internet or on the same Wi-Fi: pick a team, then GET A CODE hosts a game (SEND INVITE
    /// texts the code without leaving the game) and waits, or ENTER CODE takes one, typed or pasted straight from the
    /// friend's message. When the two phones have shaken hands (<see cref="LanMatch"/>), the game reloads into the
    /// online match. The host plays at home, the guest away with the team they picked.
    /// </summary>
    public sealed class OnlineScreen : MonoBehaviour
    {
        public Action OnClose;
        public int Home, Away;
        /// <summary>The last reason hosting or joining failed (shown on the page; tests read it).</summary>
        public string LastError;

        MenuPages _pages;
        LanMatch _lan;
        Text _status;
        InputField _field;
        bool _starting;
        Text _code;
        string _shownCode;
        bool _internet, _hosting;
        string _typed = "", _notice;
        bool _meeting, _quick;
        Rivals.Rival _rival;
        float _lookingSince, _startAt;
        const float VersusSeconds = 2.4f, Quiet = 25f;
        // a failed handshake's connection, kept a moment so this phone's last words reach the other one
        LanMatch _closing;
        float _closeAt;

        void Start()
        {
            _pages = MenuPages.Open(transform, "OnlineCanvas", 95);
            LanMatch.BuildId = OnlineSession.BuildId();
            ShowChoice();
        }

        /// <summary>Turns to a page (the same one again changes in place). Everything that updates by itself belongs to the page that made it.</summary>
        void Go(string name, int depth, Action<MenuSheet> build, Action back)
        {
            _status = null; _field = null; _code = null;
            _pages.Go(new MenuSheet(name, depth, build, back));
        }

        void ShowChoice() => ShowChoice(null);
        void ShowChoice(string error)
        {
            Note(error);
            Go("Head-to-head", 1, p => Choice(p, error), Close);
        }

        void Note(string error) { if (error != null) { LastError = error; Debug.LogWarning("Head-to-head: " + error); } }

        static string Score(Rivals.Rival r) => $"{r.W}-{r.L}" + (r.T > 0 ? $"-{r.T}" : "");
        static string QuickRecord() => Rivals.All.Quick.Games == 0 ? "Your first quick match" : "Your quick match record is " + Score(Rivals.All.Quick);

        void Choice(MenuSheet p, string error)
        {
            var style = p.Style;
            bool quick = OnlineSession.InternetMeet != null;
            p.Head("HEAD-TO-HEAD", OnlineSession.Internet ? "Play a friend anywhere, or on the same Wi-Fi" : "Two phones on the same Wi-Fi");

            // your team, changed right here with the arrows
            var team = League.Teams[Home];
            var mine = p.Piece(style.Panel(p.Stage, 0, 124, 440, 400), PieceKind.Card);
            style.Paint(mine, LogoPainter.C(team.Primary), LogoPainter.C(team.Secondary));
            style.Words(mine, 24, 18, 240, 32, "Your team", 25, MenuTone.Plain, TextAnchor.MiddleLeft, true);
            style.Image(mine, 110, 40, 220, 220, LogoPainter.Sprite(team, 256));
            style.Arrow(mine, 18, 112, 80, -1, () => ChangeTeam(-1));
            style.Arrow(mine, 342, 112, 80, 1, () => ChangeTeam(1));
            style.Words(mine, 20, 270, 400, 32, team.City, 26, MenuTone.Plain, TextAnchor.MiddleCenter);
            style.Name(mine, 20, 302, 400, team.Name, 52, TextAnchor.MiddleCenter);
            style.Words(mine, 20, 354, 400, 32, "Overall " + League.Grades(Home).Ovr, 25, MenuTone.Plain, TextAnchor.MiddleCenter, true);

            if (quick)
            {
                var go = p.Piece(style.MainPanel(p.Stage, 464, 124, 876, 192));
                style.Name(go, 36, 30, 520, "QUICK MATCH", 66);
                style.Words(go, 38, 98, 520, 34, "Play the next person looking. No code needed.", 26);
                style.Words(go, 38, 134, 520, 32, QuickRecord(), 24, MenuTone.Soft);
                style.Button(go, 584, 42, 262, 108, "PLAY NOW", MenuTone.Chosen, QuickMatch, 44);
            }
            // without internet play there is no quick match, and these two share its room
            Offer(p, quick ? 0 : 1, quick, "INVITE A FRIEND", "Get a code and send it to them", "GET A CODE", Host);
            Offer(p, quick ? 1 : 2, quick, "JOIN A FRIEND", "Type or paste the code they sent", "ENTER CODE", () => ShowJoin());

            if (error != null) p.Say(2, 532, 1338, 34, MenuWords.Plain(error), 26, MenuTone.Bad, TextAnchor.MiddleLeft, true);
            int n = Rivals.All.List.Count;
            p.Press(0, 580, 220, 84, n > 0 ? $"RIVALS ({n})" : "RIVALS", MenuTone.Plain, () => ShowRivals(0));
            if (OnlineSession.Internet) p.Press(232, 580, 208, 84, "SAME WI-FI", MenuTone.Plain, HostLan);
            p.Press(452, 580, 258, 84, "DEVICE CHECK", MenuTone.Plain, OpenDeviceCheck);
            p.Say(724, 580, 190, 84, "Name friends see", 26, MenuTone.Soft, TextAnchor.MiddleRight);
            NameBox(p);
        }

        /// <summary>Whether this phone works out the same plays as every other one (Dec 29).</summary>
        void OpenDeviceCheck()
        {
            _pages.gameObject.SetActive(false);
            var dc = gameObject.AddComponent<DeviceCheckScreen>();
            dc.OnClose = () => { if (_pages != null) _pages.gameObject.SetActive(true); };
        }

        void Offer(MenuSheet p, int i, bool half, string title, string line, string button, Action click)
        {
            float w = half ? 430 : 876;
            var b = half ? p.Box(464 + i * 446, 332, w, 192) : p.Box(464, 124 + (i - 1) * 208, w, 192);
            p.Style.Name(b, 28, 20, w - 56, title, 42);
            p.Style.Words(b, 29, 62, w - 56, 32, line, 24, MenuTone.Soft);
            p.Style.Button(b, 26, 104, half ? w - 52 : 300, 70, button, MenuTone.Plain, click);
        }

        /// <summary>The name friends see: tap it and type.</summary>
        void NameBox(MenuSheet p)
        {
            var field = p.Piece(p.Style.Field(p.Stage, 930, 580, 410, 84, "", "Tap to add your name", 34, Rivals.NameMax));
            field.onValidateInput += (t, i, c) => char.IsLetterOrDigit(c) || c == ' ' ? char.ToUpperInvariant(c) : '\0';
            field.text = Rivals.MyName;
            field.onEndEdit.AddListener(v => { Rivals.MyName = v; field.text = Rivals.MyName; });
        }

        /// <summary>The code from a friend's message, typed or pasted. The box is at the top, clear of the keyboard.</summary>
        void ShowJoin(string error = null)
        {
            Note(error);
            Go("Join", 2, p =>
            {
                p.Head("JOIN A FRIEND", "Type the code they sent, or copy their message and paste it");
                _field = p.Piece(p.Style.Field(p.Stage, 0, 136, 880, 130, "", "Their code", 76, 9));
                _field.keyboardType = TouchScreenKeyboardType.ASCIICapable; _field.characterValidation = InputField.CharacterValidation.None;
                _field.onValidateInput += (t, i, c) => char.ToUpperInvariant(c);
                _field.text = _typed;   // a wrong letter is fixed, not typed all over again
                _field.onValueChanged.AddListener(v => _typed = v);
                p.Press(900, 136, 440, 130, "JOIN", MenuTone.Main, Join, 70);
                p.Press(0, 290, 440, 90, "PASTE AND JOIN", MenuTone.Plain, PasteAndJoin, 38);
                if (error != null) p.Say(2, 396, 1330, 40, MenuWords.Plain(error), 30, MenuTone.Bad, TextAnchor.MiddleLeft, true);
            }, ShowChoice);
        }

        const int RivalRows = 5;

        /// <summary>Every friend played so far, the last one first: the record, and PLAY to meet again without a code.</summary>
        void ShowRivals(int page)
        {
            var list = Rivals.All.List;
            int pages = Mathf.Max(1, (list.Count + RivalRows - 1) / RivalRows);
            page = Mathf.Clamp(page, 0, pages - 1);
            bool meet = OnlineSession.InternetMeet != null;
            Go("Rivals", 2, p =>
            {
                p.Head("RIVALS", meet ? "Tap PLAY on both phones and you meet, no code needed" : "Your record against every friend you've played");
                if (list.Count == 0)
                {
                    var none = p.Box(0, 124, 1340, 200);
                    p.Style.Name(none, 40, 50, 1260, "NO RIVALS YET", 52, TextAnchor.MiddleCenter);
                    p.Style.Words(none, 40, 108, 1260, 40, "Play a friend with a code and they show up here.", 28, MenuTone.Soft, TextAnchor.MiddleCenter);
                }
                for (int i = 0; i < RivalRows && page * RivalRows + i < list.Count; i++)
                {
                    var r = list[page * RivalRows + i];
                    var row = p.Box(0, 124 + i * 92, 1340, 84);
                    p.Style.Name(row, 32, 22, 380, r.Name, 44);
                    p.Style.Words(row, 430, 8, 600, 38, MenuWords.Plain(Rivals.Standing(r)), 30, r.W > r.L ? MenuTone.Good : MenuTone.Plain, TextAnchor.MiddleLeft, true);
                    string streak = Rivals.StreakLine(r);
                    p.Style.Words(row, 430, 44, 600, 30, $"Last game {r.LastMine}-{r.LastTheirs}" + (streak != null ? ". " + MenuWords.Plain(streak) : ""), 24, MenuTone.Soft);
                    if (meet) p.Style.Button(row, 1120, 9, 206, 66, "PLAY", MenuTone.Main, () => PlayRival(r), 36);
                }
                if (pages > 1) p.Press(1040, 592, 300, 80, $"MORE, {page + 1} OF {pages}", MenuTone.Plain, () => ShowRivals((page + 1) % pages));
            }, ShowChoice);
        }

        void QuickMatch()
        {
            var s = NewSetup(); s.Difficulty = Sim.Players.Difficulty.Pro;   // the same game for every stranger, whatever the title screen says
            _quick = true; _rival = null;
            Begin(OnlineSession.InternetMeet(OnlineSession.QuickKey, s), true, true, true);
        }

        void PlayRival(Rivals.Rival r)
        {
            if (!ulong.TryParse(r.Id, out var id)) return;
            _quick = false; _rival = r;
            Begin(OnlineSession.InternetMeet(Rivals.MeetKey(Rivals.MyId, id), NewSetup()), true, true, true);
        }

        /// <summary>Looking for a stranger, or for one rival who has to tap PLAY too.</summary>
        void ShowLooking()
        {
            _shownCode = null;
            _lookingSince = Time.unscaledTime;
            var h = League.Teams[Home];
            Go("Looking", 3, p =>
            {
                var style = p.Style;
                p.Head(_quick ? "QUICK MATCH" : "CALLING OUT " + _rival.Name, _quick ? "Looking for someone to play" : "They open head-to-head, then rivals, and tap PLAY on your name");
                var box = p.Piece(style.Panel(p.Stage, 170, 150, 1000, 260), PieceKind.Card);
                style.Paint(box, LogoPainter.C(h.Primary), LogoPainter.C(h.Secondary));
                style.Image(box, 40, 20, 220, 220, LogoPainter.Sprite(h, 256));
                style.Words(box, 300, 54, 660, 36, h.City, 30);
                style.Name(box, 299, 92, 660, h.Name, 70);
                style.Words(box, 300, 166, 660, 38, _quick ? QuickRecord() : MenuWords.Plain(Rivals.Standing(_rival)), 30, MenuTone.Plain, TextAnchor.MiddleLeft, true);
                _status = p.Say(0, 430, 1340, 44, "", 30, MenuTone.Plain, TextAnchor.MiddleCenter, true);
                if (!_quick) p.Press(360, 508, 620, 100, "TEXT THEM TO JOIN", MenuTone.Main, SendInvite, 48);
            }, Cancel);
        }

        /// <summary>The moment before kickoff: who's playing whom, and what's at stake.</summary>
        void ShowVersus()
        {
            var s = _lan.Peer.Session.Log.Setup;
            int me = _lan.Peer.Side;
            string them = _quick ? null : Rivals.CleanName(_lan.TheirName);
            string mine = _quick || Rivals.MyName.Length == 0 ? "YOU" : Rivals.MyName;
            // the home side keeps its team when both picked the same one: say so instead of handing over another without a word
            bool swapped = me == 1 && _lan.MyTeam >= 0 && _lan.MyTeam != s.Away;
            var r = _quick ? null : Rivals.Find(_lan.TheirId);
            string streak = r != null ? Rivals.StreakLine(r) : null;
            string stake = _quick ? QuickRecord() : r == null ? "First meeting" : MenuWords.Plain(Rivals.Standing(r)) + (streak != null ? ". " + MenuWords.Plain(streak) : "");
            Go("Versus", 4, p =>
            {
                var style = p.Style;
                p.Piece(style.Title(p.Stage, 0, 20, 1340, _quick ? "QUICK MATCH" : "HEAD-TO-HEAD", 58, TextAnchor.MiddleCenter));
                p.Say(0, 74, 1340, 32, swapped ? $"You both picked the {League.Teams[s.Home].Name}. The home side keeps them." : "In " + League.Teams[s.Home].City, 26, MenuTone.Soft, TextAnchor.MiddleCenter);
                for (int i = 0; i < 2; i++)
                {
                    var t = League.Teams[i == 0 ? s.Home : s.Away];
                    var card = p.Piece(style.Panel(p.Stage, i * 730, 130, 610, 400), PieceKind.Card);
                    style.Paint(card, LogoPainter.C(t.Primary), LogoPainter.C(t.Secondary));
                    style.Image(card, 180, 16, 250, 250, LogoPainter.Sprite(t, 256));
                    style.Name(card, 20, 276, 570, i == me ? mine : string.IsNullOrEmpty(them) ? "OPPONENT" : them, 64, TextAnchor.MiddleCenter);
                    style.Words(card, 20, 338, 570, 36, t.City + " " + t.Name, 28, MenuTone.Plain, TextAnchor.MiddleCenter);
                }
                p.Piece(style.Title(p.Stage, 570, 280, 200, "VS", 84, TextAnchor.MiddleCenter));
                p.Say(0, 566, 1340, 50, stake, 38, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            }, () => { });
        }

        void ChangeTeam(int dir)
        {
            int n = League.Teams.Length;
            Home = (Home + dir + n) % n;
            GameSetup.Home = Home;
            ShowChoice();
        }

        void ShowWaiting(bool hosting)
        {
            _shownCode = null;
            Go("Waiting", 3, p =>
            {
                if (hosting)
                {
                    p.Head("YOUR INVITE CODE", "Your friend types or pastes this on their phone" + (_internet ? ", wherever they are" : ", on the same Wi-Fi"));
                    var box = p.Piece(p.Style.Panel(p.Stage, 170, 136, 1000, 200), PieceKind.Card);
                    _code = p.Style.Name(box, 30, 26, 940, "", 150, TextAnchor.MiddleCenter);
                    p.Press(170, 356, 600, 104, "SEND INVITE", MenuTone.Main, SendInvite, 56);
                    p.Press(790, 356, 380, 104, "COPY CODE", MenuTone.Plain, CopyCode, 40);
                    p.Say(0, 540, 1340, 36, _notice ?? "Keep the game open while you wait. It starts by itself when they join.", 26, _notice != null ? MenuTone.Plain : MenuTone.Soft, TextAnchor.MiddleCenter);
                }
                else p.Head("JOINING", _internet ? "Looking for your friend's game" : "Looking for the game on this Wi-Fi");
                _status = p.Say(0, hosting ? 484 : 300, 1340, 44, "", hosting ? 30 : 38, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            }, Cancel);
            ShowCode();
        }

        float _toldUntil;
        int _retries;

        /// <summary>A short note in the status line (it goes back to the connection's own status by itself).</summary>
        void Tell(string line) { if (_status == null) return; _status.text = MenuWords.Plain(line); _toldUntil = Time.unscaledTime + 2.5f; }

        void SendInvite()
        {
            if (string.IsNullOrEmpty(_lan?.Code)) { Tell("ONE MOMENT  ·  YOUR CODE IS ON ITS WAY"); return; }
            if (!Share.Text(OnlineSession.InviteText(_lan.Code, _internet, _meeting))) Tell("INVITE COPIED  ·  PASTE IT IN A MESSAGE");
        }

        void CopyCode()
        {
            if (string.IsNullOrEmpty(_lan?.Code)) { Tell("ONE MOMENT  ·  YOUR CODE IS ON ITS WAY"); return; }
            Share.Copy(_lan.Code);
            Tell("CODE COPIED");
        }

        void PasteAndJoin()
        {
            var code = InviteCode.Find(Share.Pasted);
            if (code == null) { ShowJoin("NO CODE TO PASTE  ·  COPY YOUR FRIEND'S MESSAGE FIRST"); return; }
            _typed = code;
            if (_field != null) _field.text = code;
            Join();
        }

        MatchSetup NewSetup()
        {
            uint seed = (uint)Environment.TickCount | 1u;
            int away = Away != Home ? Away : (Home + 1) % League.Teams.Length;   // only until the guest's own pick arrives
            return new MatchSetup { Seed = seed, Home = Home, Away = away, HomeSeed = seed ^ 0x51u, AwaySeed = seed ^ 0xA7u, Difficulty = GameSetup.Difficulty };
        }

        /// <summary>Host over the internet (Relay) when it's in the build, else on this Wi-Fi.</summary>
        void Host() { _quick = false; if (OnlineSession.Internet) Begin(OnlineSession.InternetHost(NewSetup()), true, true); else HostLan(); }

        void HostLan() { _quick = false; Begin(LanMatch.Host(NewSetup()), true, false); }

        void Join()
        {
            _quick = false;
            string code = _typed;
            bool internet = OnlineSession.Internet && OnlineSession.IsInternetCode(code);
            Begin(internet ? OnlineSession.InternetJoin(OnlineSession.Clean(code)) : LanMatch.Join(code), false, internet);
        }

        void Begin(LanMatch lan, bool hosting, bool internet, bool meeting = false)
        {
            DropClosing();   // its port or relay spot is needed again
            _lan = lan; _internet = internet; _hosting = hosting; _meeting = meeting;
            _lan.MyTeam = Home;   // a guest plays the team they picked (unless it's the host's)
            if (!_quick) { _lan.MyId = Rivals.MyId; _lan.MyName = Rivals.MyName; }   // strangers get no name and no id
            if (_lan.Now == LanMatch.State.Failed) { var e = _lan.Status; _lan.Dispose(); _lan = null; GiveUp(e); return; }
            OnlineSession.KeepAwake(true);
            if (meeting) ShowLooking(); else ShowWaiting(hosting);
        }

        /// <summary>It didn't work: back to where it was started from, with the reason.</summary>
        void GiveUp(string error) { if (_hosting) ShowChoice(error); else ShowJoin(error); }

        void DropClosing() { _closing?.Dispose(); _closing = null; }

        /// <summary>
        /// The code went dead while the game was in the background: get another by itself. An internet game's new code
        /// is a different one, so say so; a Wi-Fi code is the phone's address and stays the same.
        /// </summary>
        void HostAgain()
        {
            _lan?.Dispose(); _lan = null;
            _notice = _internet ? "Your old code ran out while you were away. Send this new one." : null;
            if (_internet) Host(); else HostLan();
            _notice = null;
        }

        System.DateTime _pausedAt;

        void OnApplicationPause(bool paused)
        {
            if (paused) { _pausedAt = System.DateTime.UtcNow; return; }
            // iOS may take a listening socket back from an app in the background
            if (_lan != null && _hosting && !_internet && !_starting && _lan.Now == LanMatch.State.Hosting && (System.DateTime.UtcNow - _pausedAt).TotalSeconds > 3) HostAgain();
        }

        /// <summary>An internet code arrives a moment after HOST (the relay hands it out): dots until then.</summary>
        void ShowCode()
        {
            if (_code == null || _lan == null || _lan.Code == _shownCode && _code.text.Length > 0) return;
            _shownCode = _lan.Code;
            _code.text = _shownCode ?? "· · ·";
        }

        void Cancel() { _lan?.Dispose(); _lan = null; _retries = 0; OnlineSession.KeepAwake(false); ShowChoice(); }

        void Update()
        {
            if (_closing != null && Time.unscaledTime > _closeAt) DropClosing();
            if (_startAt > 0 && Time.unscaledTime >= _startAt) { _startAt = 0; StartGame(); return; }
            if (_lan == null || _starting) return;
            _lan.Poll();
            if (_lan == null) return;
            if (_status != null && Time.unscaledTime > _toldUntil) _status.text = MenuWords.Plain(_quick && _lan.Now == LanMatch.State.Hosting && Time.unscaledTime - _lookingSince > Quiet
                ? "NO ONE ELSE IS LOOKING RIGHT NOW  ·  KEEP WAITING, OR CANCEL AND INVITE A FRIEND" : _lan.Status);
            ShowCode();
            if (_lan.Now == LanMatch.State.Failed)
            {
                if (_hosting && !_meeting && _lan.Status == OnlineSession.InviteExpired) { HostAgain(); return; }
                var e = _lan.Status;
                DropClosing(); _closing = _lan; _closeAt = Time.unscaledTime + 1.5f; _lan = null;
                // a stranger who backed out while the phones were connecting: look for the next one
                if (_quick && _meeting && e.StartsWith("CONNECTION LOST") && ++_retries <= 3) { QuickMatch(); return; }
                _retries = 0;
                OnlineSession.KeepAwake(false);
                GiveUp(e);
                return;
            }
            if (_lan.Now == LanMatch.State.Ready)
            {
                _starting = true;
                Haptics.Medium();
                ShowVersus();
                _startAt = Time.unscaledTime + VersusSeconds;
            }
        }

        void StartGame()
        {
            OnlineSession.Start(_lan, _quick);
            GameSetup.Online = true; GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false;
            LoadingScreen.Load(gameObject.scene.name);
        }

        void Close()
        {
            _lan?.Dispose(); _lan = null; DropClosing(); _startAt = 0;
            OnlineSession.KeepAwake(false);
            OnClose?.Invoke();
            Destroy(_pages.gameObject);
            Destroy(this);
        }
    }
}
