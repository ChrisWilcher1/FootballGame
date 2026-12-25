using System.Collections.Generic;
using FootballGame.Presentation.BallViews;
using FootballGame.Presentation.CameraRig;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Career;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Net;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using UnityEngine;
using Pose = FootballGame.Presentation.Players.Pose;

namespace FootballGame.Game
{
    /// <summary>
    /// Plays a 7-on-7 game against the CPU. The C# match simulation decides everything at 60 Hz; this script
    /// feeds it the touch controls, draws the players and ball between ticks, points the camera behind the
    /// offense, and drives the HUD and play calling. The simulation works in the offense's frame (attacking +z);
    /// the home team attacks +Z in the world, so the away team's plays are drawn mirrored.
    /// </summary>
    public sealed partial class MatchRunner : MonoBehaviour
    {
        [Header("Materials (assigned by FootballGame > Setup Project)")]
        public Material FieldMaterial, LineMaterial, EndZoneMaterial;
        public Material HomeMaterial, AwayMaterial, BallMaterial, LosMaterial, FirstDownMaterial, RingMaterial;
        public Material StandsMaterial, WallMaterial, GlowMaterial, PostMaterial;

        [Header("Game")]
        public uint Seed = 0;
        public Difficulty Difficulty = Difficulty.Pro;
        [Tooltip("Run CPU vs CPU (attract mode / soak test).")]
        public bool CpuOnly;
        /// <summary>Set by the in-game capture test: a full CPU-vs-CPU game with the broadcast (commentary, celebrations) on, no front end.</summary>
        public static bool Autoplay;
        /// <summary>Tests only: in a head-to-head game the CPU moves this phone's player (play calls and snaps still come from the test).</summary>
        public static bool OnlineAutopilot;
        public static uint SeedOverride;

        const float Y = PlayerView.YardsToMeters;

        Match _m;
        SimClock _clock;
        MatchControls _ctl;
        MatchHud _hud;
        GameAudio _audio;
        BroadcastCamera _cam;
        Camera _camera;
        readonly MatchPlayerView[,,] _models = new MatchPlayerView[2, 2, Roles.Count]; // team, unit (0 offense, 1 defense), slot
        readonly bool[] _lying = new bool[Roles.Count * 2]; readonly float[] _lieYaw = new float[Roles.Count * 2];
        readonly MatchPlayerView[] _views = new MatchPlayerView[Roles.Count * 2];      // current view per match player
        BallView _ball;
        Transform _focus, _los, _fd;
        int _drawnPoss = -1;
        Phase _lastPhase = Phase.Final;
        bool _menuShown, _attract, _paused;
        float _celeT, _hitStop, _bodyDt;
        BroadcastDirector _director;
        readonly ContactDirector _contacts = new ContactDirector();
        readonly System.Collections.Generic.List<Rect> _tagBlockers = new System.Collections.Generic.List<Rect>();
        readonly TouchdownDirector _td = new TouchdownDirector();
        StadiumDressing _dressing;
        SidelineLife _sideline;   // Dec 21: benches, coaches, officials, chain crew and cameras around the field
        int _celeTeam, _seenH, _seenA;
        // career game: the save, the fixture being played and your player's roster spot (null outside career mode)
        CareerSave _career;
        NextGame _careerGame;
        RosterSpot _mySpot;
        DrillMode _drill;
        // Dec 21: a tutorial lesson (a drill with no rep limit and the coach card), or null
        TutorialCoach _tutorial;
        int _tutLesson = -1;
        int _drillPts = -1;
        float _attractEnd;
        VenueStyle _venue;
        /// <summary>The weather this game is played in, and the venue as it looks in it. Only for show: the match never reads it.</summary>
        Weather _weather;
        VenueStyle _sky;
        public Weather Weather => _weather;
        /// <summary>Tests only: play in this weather instead of the game's own.</summary>
        public static Weather? WeatherOverride;
        StadiumInfo _stadium;
        // establishing shot before the opening kickoff: the camera sweeps in over the venue while the matchup card shows
        const float FlyDur = 4.2f;
        float _flyT;
        bool _flyCut;
        /// <summary>The venue the match is played at (the home team's stadium).</summary>
        public VenueStyle Venue => _venue;

        void Awake()
        {
            // ProMotion phones run at up to 120 Hz: the sim stays at 60 and the views interpolate between ticks
            Application.targetFrameRate = Mathf.Clamp(Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value), 60, 120);
            QualitySettings.vSyncCount = 0;
        }

        void Start()
        {
            uint seed = SeedOverride != 0 ? SeedOverride : Seed != 0 ? Seed : (uint)System.Environment.TickCount;
            // a tutorial lesson is read once: RUN IT AGAIN and NEXT LESSON set it again (Leave), anything else starts clean
            int tutorial = GameSetup.Tutorial; GameSetup.Tutorial = -1;
            // front end: until the player picks teams, a CPU-vs-CPU game plays behind the title screen
            _attract = !GameSetup.Started && !CpuOnly && !Autoplay;
            int n = League.Teams.Length;
            int hi = GameSetup.Home, ai = GameSetup.Away;
            if (_attract) { hi = (int)(seed % (uint)n); ai = (hi + 1 + (int)((seed >> 8) % (uint)(n - 1))) % n; }
            TeamInfo home, away;
            System.Func<TeamInfo> mkHome = null, mkAway = null;   // the same teams again, for the replay match
            int humanSide = 0;
            _peer = !_attract && GameSetup.Started && GameSetup.Online ? OnlineSession.Peer : null;
            if (_peer == null && GameSetup.Online) OnlineSession.End();
            if (_peer != null)
            {
                // head-to-head: the match was built by the connection (the same game on both phones)
                home = _peer.Match.Teams[0]; away = _peer.Match.Teams[1];
                humanSide = _peer.Side;
                _venue = Venues.ForTeam(_peer.Session.Log.Setup.Home);
                GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Practice = -1;
            }
            else if (!_attract && GameSetup.Started && GameSetup.Career && CareerSession.Load() != null && CareerRules.Next(CareerSession.Save) != null)
            {
                // career: your club against this week's opponent, at the home club's ground
                _career = CareerSession.Save;
                _careerGame = CareerRules.Next(_career);
                GameSetup.Practice = -1;
                if (GameSetup.Drill)
                {
                    // the weekly drill: your club at its own ground against a scout team playing like this week's opponent
                    _drill = new DrillMode { Kind = CareerRules.FieldDrill(CareerRules.DrillFor(_career.Player.Pos)) };
                    _careerGame = new NextGame { Kind = "drill", Week = _careerGame.Week, Opp = _careerGame.Opp, Home = true };
                }
                int hClub = _careerGame.Home ? 0 : _careerGame.Opp, aClub = _careerGame.Home ? _careerGame.Opp : 0;
                // a game picked back up is played with the player who started it, whatever was spent on him since
                var saved = GameSetup.Resume && !GameSetup.Drill ? ResumeStore.Peek() : null;
                _squad = saved != null && saved.Career && saved.Squad != null && saved.Squad.Seed == _career.Seed ? saved.Squad : ResumeStore.SquadOf(_career);
                var save = _squad;
                mkHome = () => CareerTeams.Build(save, hClub, seed ^ 0x51u);
                mkAway = () => CareerTeams.Build(save, aClub, seed ^ 0xA7u);
                home = mkHome(); away = mkAway();
                humanSide = _careerGame.Home ? 0 : 1;
                _mySpot = CareerTeams.MySpot(_career, _careerGame.Home ? home : away);
                _venue = CareerTeams.VenueFor(_career.League, hClub);
            }
            else
            {
                GameSetup.Career = false; GameSetup.Drill = false;
                int hh = hi, aa = ai;
                mkHome = () => League.Build(hh, seed ^ 0x51u);
                mkAway = () => League.Build(aa, seed ^ 0xA7u);
                home = mkHome(); away = mkAway();
                _venue = Venues.ForTeam(hi);
                // a practice drill picked on the title screen: ten reps, your team against the other as the scout team
                if (!_attract && GameSetup.Started && tutorial >= 0 && tutorial < Tutorial.Lessons.Length)
                {
                    // the tutorial: one lesson, its drill runs until every step is done
                    var lesson = Tutorial.Lessons[tutorial];
                    _tutLesson = tutorial;
                    _drill = new DrillMode { Kind = lesson.Kind, Reps = DrillMode.NoLimit, Los = lesson.Los };
                    GameSetup.Practice = -1;
                }
                else if (!_attract && GameSetup.Started && GameSetup.Practice >= 0)
                    _drill = new DrillMode { Kind = (DrillKind)GameSetup.Practice, Reps = PracticeScreen.Reps };
                else GameSetup.Practice = -1;
            }
            var difficulty = _tutLesson >= 0 ? Difficulty.Rookie : GameSetup.Started ? GameSetup.Difficulty : Difficulty;   // the tutorial goes easy on you
            int human = CpuOnly || _attract || Autoplay ? -1 : humanSide;
            _m = _peer != null ? _peer.Match : _drill != null ? new Match(home, away, seed, _drill, difficulty, human) : new Match(home, away, seed, difficulty, human);
            if (_career != null && CareerRules.IsDefense(_career.Player.Pos)) _m.DefStartRole = CareerRules.Slot(_career.Player.Pos);
            // a career RB, WR or TE plays as himself on offense: the CPU quarterback runs the play
            else if (_career != null && _drill == null && _career.Player.Pos != CareerPos.QB) _m.OffStartRole = CareerRules.Slot(_career.Player.Pos);
            // in a career game you play your own unit; the other one is played for you, fast-forwarded
            if (_career != null && _drill == null) _m.HumanUnit = CareerRules.IsDefense(_career.Player.Pos) ? 1 : 0;
            // career games only: now and then a man is shaken up after a big hit (never the star, never quick games or online)
            int injTeam = -1, injSlot = -1; bool injOff = false;
            if (_career != null && _drill == null && _peer == null && _mySpot != null)
            {
                injTeam = humanSide;
                var mine = _m.Teams[humanSide];
                for (int r = 0; r < mine.Offense.Length; r++) if (mine.Offense[r] == _mySpot) { injOff = true; injSlot = r; }
                for (int r = 0; r < mine.Defense.Length; r++) if (mine.Defense[r] == _mySpot) { injOff = false; injSlot = r; }
                _m.EnableInjuries(injTeam, injOff, injSlot);
            }
            if (_peer == null) Controls.ControlSettings.ApplyTo(_m);   // online both phones keep the match's own assist values
            var back = GameSetup.Resume && _drill == null ? ResumeStore.Peek() : null;
            if (back != null) { _m.AssistStrength = back.Assist; _m.HumanWrapReach = back.Reach; _m.InputBuffer = back.Buffer; _m.AutoSwitchOnThrow = back.AutoSwitch; }
            // quick games can play longer halves (O5); career, drills and online keep the standard length
            int halfSec = _career == null && _drill == null && _peer == null && !_attract && !CpuOnly && !Autoplay && GameSetup.Started ? GameSetup.HalfSec : 0;
            if (halfSec > 0 && halfSec != (int)ArcadeRules.PeriodSec) _m.SetHalfLength(halfSec);
            // every offline game goes on tape: a second match built the same way and fed the tape replays any play
            if (_peer == null && _drill == null && !_attract && mkHome != null)
            {
                _tape = new MatchTape();
                double aS = _m.AssistStrength, aR = _m.HumanWrapReach, aB = _m.InputBuffer; bool aW = _m.AutoSwitchOnThrow;
                _assist0 = new TapeCmd { A = aS, B = aR, C = aB, N = aW ? 1 : 0 };
                bool injOn = _m.Injuries;
                int defStart = _m.DefStartRole, offStart = _m.OffStartRole, unit0 = _m.HumanUnit, hum = human; var diff = difficulty; uint sd = seed; double per = _m.PeriodSec;
                _rebuild = () =>
                {
                    var mm = new Match(mkHome(), mkAway(), sd, diff, hum);
                    mm.DefStartRole = defStart; mm.OffStartRole = offStart; mm.HumanUnit = unit0;
                    if (injOn) mm.EnableInjuries(injTeam, injOff, injSlot);
                    mm.AssistStrength = aS; mm.HumanWrapReach = aR; mm.InputBuffer = aB; mm.AutoSwitchOnThrow = aW;
                    if (per != ArcadeRules.PeriodSec) mm.SetHalfLength(per);
                    return mm;
                };
                _resumeSeed = seed;
                if (GameSetup.Resume)
                {
                    ResumeFromSave();
                    home = _m.Teams[0]; away = _m.Teams[1];   // (a fresh match if the tape didn't fit)
                    if (_career != null) _mySpot = CareerTeams.MySpot(_career, _m.Teams[humanSide]);
                }
            }
            if (GameSetup.Resume) SeedOverride = 0;   // the saved game's seed was for this one game
            GameSetup.Resume = false;
            _clock = new SimClock();

            // online the seed is the one both phones agreed on, so they show the same weather; practice and lessons are dry
            _weather = WeatherOverride ?? (_drill != null ? Weather.Clear : Weather.For(_venue, _peer != null ? _peer.Session.Log.Setup.Seed : seed));
            _sky = _weather.Dress(_venue);
            Color hc = ToColor(home.Primary), ac = ToColor(away.Primary);
            var glowMat = GlowMaterial != null ? GlowMaterial : LineMaterial;
            Art.FieldPainter.Build(transform, FieldMaterial, PostMaterial != null ? PostMaterial : LineMaterial, home.Style, away.Style, _sky.Turf, venue: _sky, weather: _weather);
            _stadium = StadiumBuilder.Build(transform, StandsMaterial, WallMaterial, glowMat, _sky, hc, ac);
            var dressGo = new GameObject("StadiumDressing");
            dressGo.transform.SetParent(transform, false);
            _dressing = dressGo.AddComponent<StadiumDressing>();
            _dressing.Build(HomeMaterial, GlowMaterial, home.Style, away.Style);
            if (_venue.Halo) _dressing.Halo(_stadium.HaloY, _stadium.RoofTop, home.Style, away.Style);
            _los = Line("LineOfScrimmage", LosMaterial);
            _fd = Line("FirstDownLine", FirstDownMaterial);
            _fd.localScale = new Vector3(_fd.localScale.x, 0.5f * Y, 1f);   // Dec 21: twice as wide so it reads over the painted yard line
            // kickoff tee: a small orange stand the ball sits on until it's kicked (it stays on the spot afterwards)
            var teeGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(teeGo.GetComponent<Collider>());
            teeGo.name = "KickoffTee";
            teeGo.transform.SetParent(transform, false);
            teeGo.transform.localScale = new Vector3(0.13f, 0.045f, 0.13f);
            var teeSrc = HomeMaterial != null ? HomeMaterial : WallMaterial;
            if (teeSrc != null) { var tm = new Material(teeSrc); tm.color = new Color(1f, 0.42f, 0.05f); teeGo.GetComponent<MeshRenderer>().sharedMaterial = tm; }
            teeGo.SetActive(false);
            _tee = teeGo.transform;

            // one model per roster spot: each team has an offensive and a defensive unit of seven
            var uniforms = new[] { Uniform.ForTeam(HomeMaterial, home.Style, true), Uniform.ForTeam(HomeMaterial, away.Style, false) };
            var lifeGo = new GameObject("SidelineLife");
            lifeGo.transform.SetParent(transform, false);
            _sideline = lifeGo.AddComponent<SidelineLife>();
            _sideline.Build(HomeMaterial, uniforms[0], uniforms[1], home.Style, away.Style, _sky);
            for (int t = 0; t < 2; t++)
                for (int unit = 0; unit < 2; unit++)
                    for (int slot = 0; slot < Roles.Count; slot++)
                    {
                        var team = t == 0 ? home : away;
                        var spot = unit == 0 ? team.Offense[slot] : team.Defense[slot];
                        float bulk = spot.Group == PositionGroup.OL || spot.Group == PositionGroup.DL ? 1.18f : spot.Group == PositionGroup.LB ? 1.06f : 1f;
                        int tone = _career != null && spot == _mySpot ? _career.Player.Skin : -1;
                        var go = PlayerModelBuilder.Create($"{team.Abbr} {spot.Number}", uniforms[t], spot.Number, bulk, t * 97 + unit * 13 + slot, tone);
                        go.transform.SetParent(transform, false);
                        if (tone >= 0 && _career.Player.Height > 0)
                        {
                            // Dec 21: your created build, drawn a little taller or bigger than the usual player
                            var (tall, wide) = FootballGame.Sim.Career.CareerBody.Scale(_career.Player);
                            go.transform.localScale = new Vector3((float)wide, (float)tall, (float)wide);
                        }
                        var v = go.AddComponent<MatchPlayerView>();
                        if (unit == 0) v.StanceKind = slot <= (int)OffRole.RG ? 0 : slot == (int)OffRole.QB ? 2 : 1;
                        else v.StanceKind = slot <= (int)DefRole.OLBL ? 0 : 1;
                        v.Variation = ((uint)(t * 7919 + unit * 104729 + slot * 1299709) * 2654435761u >> 8) / 16777216f;
                        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Destroy(ring.GetComponent<Collider>());
                        ring.name = "YouRing";
                        ring.transform.SetParent(go.transform, false);
                        ring.transform.localPosition = new Vector3(0, 0.02f, 0);
                        ring.transform.localScale = new Vector3(1.3f, 0.01f, 1.3f);
                        ring.GetComponent<MeshRenderer>().sharedMaterial = RingMaterial;
                        ring.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        v.Ring = ring;
                        ring.SetActive(false);
                        if (_career != null && spot == _mySpot) StarRing(go.transform);
                        _models[t, unit, slot] = v;
                        go.SetActive(false);
                    }
            _ball = MakeBall(); _ballScale = _ball.transform.localScale;
            _focus = new GameObject("CameraFocus").transform;
            _focus.SetParent(transform, false);

            _camera = Camera.main;
            if (_camera != null)
            {
                _cam = _camera.GetComponent<BroadcastCamera>();
                if (_cam == null) _cam = _camera.gameObject.AddComponent<BroadcastCamera>();
                _cam.Target = _focus;
            }
            BroadcastLook.Apply(transform, _camera, _weather);
            VenueAtmosphere.Apply(transform, _sky, _camera, glowMat, StandsMaterial, _weather);
            var falling = WeatherFx.Add(transform, _camera, _weather, _sky.Sky);
            if (falling != null) falling.Frozen = () => _paused;
            // Dec 21 graphics pass: full resolution with MSAA (stepped down if the phone can't keep up) and the venue
            // rendered once into a reflection probe for helmets, masks and the ball
            RenderQuality.Apply(_camera);
            gameObject.AddComponent<RenderQuality.Governor>().Cam = _camera;
            BroadcastFill.Add(transform, _camera, _sky);
            StadiumReflections.Add(transform, transform.TransformPoint(new Vector3(0f, 0f, 50f * Y)), _camera != null ? _camera.backgroundColor : Color.black);
            _ctl = gameObject.AddComponent<MatchControls>();
            _ctl.PickAt = DefenderAt;
            _tackleRing = MakeTackleRing();
            _coverage = new CoverageView(transform, RingMaterial, (x, z, y) => World(x, z, y), Y);
            _kickAim = new KickAimView(transform, RingMaterial, Y);
            _passTarget = new PassTargetView(transform, RingMaterial, (x, z, y) => World(x, z, y), Y);
            _turboMeter = new TurboMeterView(transform, RingMaterial);
            _hud = gameObject.AddComponent<MatchHud>();
            _audio = gameObject.AddComponent<GameAudio>();
            _contacts.OnLand = p => _audio.PlayLanding(p);
            _audio.SetVenue(_venue);
            _audio.SetWeather(_weather);
            if (!_attract && !CpuOnly) _director = new BroadcastDirector(_audio);
            _hud.SetTeams(home.Style, away.Style);
            _hud.OnPause = Pause;
            if (_attract)
            {
                gameObject.AddComponent<FrontEnd>();
                _hud.ShowGameUi(false);
            }
            else if (!CpuOnly && !_resumed)
            {
                string diff = difficulty == Difficulty.AllPro ? "ALL-PRO" : difficulty.ToString().ToUpperInvariant();
                if (_tutLesson >= 0)
                    _hud.ShowMatchup(home.Style, away.Style, $"TUTORIAL  ·  LESSON {_tutLesson + 1} OF {Tutorial.Lessons.Length}  ·  {Tutorial.Lessons[_tutLesson].Name}");
                else if (_drill != null)
                    _hud.ShowMatchup(home.Style, away.Style, $"PRACTICE  ·  {_drill.Name} DRILL  ·  {_drill.Reps} REPS  ·  {_drill.Goal.ToUpperInvariant()}");
                else
                    _hud.ShowMatchup(home.Style, away.Style, $"LIVE FROM {_venue.Name.ToUpperInvariant()}  ·  {home.Style.City.ToUpperInvariant()}  ·  {diff}{(_weather.Falling ? "  ·  " + _weather.Label : "")}");
                _flyT = FlyDur; _flyCut = true;
            }
            Tips.Suppressed = _tutLesson >= 0;
            if (_tutLesson >= 0)
            {
                _tutorial = gameObject.AddComponent<TutorialCoach>();
                _tutorial.Hidden = () => _paused || _flyT > 0f || _hud.MenuOpen || _m.Phase == Phase.Final || _coachCam;
                _tutorial.OnComplete = () =>
                {
                    _m.FinishDrill();
                    if (_m.Phase == Phase.Final) { _menuShown = false; _hud.HideMenu(); }   // done between plays: the playbook gives way to the lesson cards
                };
                _tutorial.Init(_tutLesson, _m, _ctl);
            }
            PushAll(true);
            PauseAfterResume();
        }

        /// <summary>
        /// The opening shot: from high over the stadium (inside the roof for a dome) the camera sweeps around and
        /// down onto the field, settling near the broadcast angle, then the broadcast camera eases back in.
        /// </summary>
        void Flyover()
        {
            if (_cam == null) return;
            float k = 1f - Mathf.Clamp01(_flyT / FlyDur), e = Mathf.SmoothStep(0f, 1f, k);
            bool inside = _venue.Roof == RoofKind.Dome || _venue.Roof == RoofKind.Translucent;
            const float Y = PlayerView.YardsToMeters;
            Vector3 center = new Vector3(0f, 0f, 50f * Y);
            float ang = Mathf.Lerp(inside ? 235f : 215f, 160f, e) * Mathf.Deg2Rad;
            float r = inside ? Mathf.Lerp(48f, 40f, e) : Mathf.Lerp(150f, 40f, e);
            float h = inside ? Mathf.Lerp(Mathf.Min(36f, _stadium.Top * Y - 6f), 20f, e) : Mathf.Lerp(150f, 20f, e);
            var pos = center + new Vector3(Mathf.Sin(ang) * r, h, Mathf.Cos(ang) * r);
            var look = Vector3.Lerp(center, _focus != null ? _focus.localPosition : center, e);
            _cam.Shot(transform.TransformPoint(pos), transform.TransformPoint(look), _flyCut);
            _flyCut = false;
        }

        void Update()
        {
            if (_paused)
            {
                // frozen: keep drawing the last frame, no sim time passes
                _ctl.Consume();
                UpdateControlsMode();   // the menu is open, so the stick and buttons (AUDIBLE, SWITCH) go away instead of sitting on it
                return;
            }
            if (_attract && _m.Phase == Phase.Final)
            {
                _attractEnd += Time.deltaTime;
                if (_attractEnd > 4f) UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
            }
            // replays, the drive tracker and instant replays have the screen first
            _bodyDt = Time.deltaTime;
            if (UpdateBroadcast()) { if (_rep == Rep.Playing) _bodyDt *= _repSpeed; DrawFrame(); return; }
            // menus first: play calling pauses nothing in the sim (the play clock is not running)
            UpdateMenus();

            // career: while your unit is off the field the other one is the CPU's (the broadcast cut-away shows it,
            // or, as a setting, it plays live at normal speed)
            _fastForward = OtherUnitOn;
            EndClutch();
            float simDt = Time.deltaTime;
            // hit-stop: a big hit freezes the action for a few frames so the impact lands
            if (_hitStop > 0f) { _hitStop -= Time.unscaledDeltaTime; simDt *= 0.08f; }
            _bodyDt = simDt;                      // falling bodies hang in the hit-stop with everything else ...
            if (_td.Holding(_m)) simDt = 0f;   // the dead-ball pause waits for the scorer's dance
            if (_flyT > 0f) { _flyT -= Time.deltaTime; simDt = 0f; Flyover(); }
            // an audible: the game waits while you pick (online it can't: the menu closes at the snap)
            if (_audibleOpen) { if (!AudibleAllowed) CloseAudible(); else if (_peer == null) simDt = 0f; }
            // the coach cam: offline the game waits while you read the defense and pick your man (online it can't)
            // held, not toggled (Chris): up while ZOOM OUT is down, back to the play the moment it's let go
            bool wantCoach = _ctl.ViewHeld && CoachCamAllowed;
            if (wantCoach != _coachCam) SetCoachCam(wantCoach);
            bool coachHold = _coachCam && _peer == null;
            if (coachHold) simDt = 0f;
            if (coachHold || _audibleOpen && _peer == null) _bodyDt = 0f;   // ... and wait when the game waits, but not for a dance
            int n = _clock.Accumulate(simDt);
            // presses wait for a frame that runs a tick (at 120 fps half the frames run none)
            // online they also wait while the other phone is late: this side can't send then, and the tap would be lost.
            // After half a second the moment has passed, and old taps are dropped.
            bool hold = _peer != null && !_peer.CanSend && _peer.Waiting < 30;
            var presses = (n > 0 || _audibleOpen || coachHold) && !hold ? _ctl.Consume() : default;
            _tutorial?.Observe(presses);
            if (presses.Audible) OpenAudible();
            if (coachHold && n == 0)
            {
                if (presses.Select > 0) PickNow(presses.Select - 1);
                else if (presses.Switch) PickNow(-1);
            }
            for (int i = 0; i < n; i++)
            {
                var input = BuildInput(i == 0 ? presses : default);
                if (_peer != null)
                {
                    // head-to-head: send this tick's input; the match moves only when the other phone's has arrived too
                    _peer.Local(input);
                    if (_peer.Pump(1) == 0) { _clock.Advance(); continue; }
                }
                else TickLive(input);
                _clock.Advance();
                MarkPlays();
                HandleEvents();
                if (_career != null && _drill == null) TrackStar();
                PushAll(false);
            }
            // resume after the app closes: the game is saved at each play call
            if (_tape != null) { if (_m.Phase == Phase.PlayCall) { if (!_savedThisCall) { _savedThisCall = true; SaveForResume(); } } else _savedThisCall = false; }
            DrawFrame();
        }

        /// <summary>Draws the frame: players, ball, contact poses, the HUD and the controls.</summary>
        void DrawFrame()
        {
            if (_celeT > 0) _celeT -= Time.deltaTime;
            if (!Replaying && !_cutting) _director?.Tick(_m, Time.deltaTime);
            float a = (float)_clock.Alpha;
            foreach (var v in _views) v.Draw(a);
            Footsteps();
            _ball.Draw(a);
            // a kick high in the air (yours, or one coming down to you) is far from the camera: draw the ball bigger up there, its true size at the ends
            float high = (PassTargetView.IsOwnKickInAir(_m) || PassTargetView.IsKickToYouInAir(_m)) && !Replaying ? Mathf.Clamp01(_ball.transform.position.y / 8f) : 0f;
            _ball.transform.localScale = _ballScale * (1f + 1.5f * high);
            _contacts.Tick(_m, _views, _ball.transform, _bodyDt);
            if (!Replaying) _td.Tick(_m, _views, _cam, Time.deltaTime, _contacts.OnTurf);
            if (_td.Active) _celeT = Mathf.Max(_celeT, _td.Remaining);
            BallInHands();
            UpdateHud();
            _passTarget?.Tick(_m, PassTargetView.On && !_attract && !CpuOnly && !Autoplay && !Replaying && !_cutting);
            _passTarget?.TickBall(_ball.transform.position, _camera, high);
            TickTurboMeter();
            if (_coachCam) { _ctl.VisibleButtonRects(_tagBlockers); _coverage?.Draw(_m, _camera, _views, _ctl.PointPx, _tagBlockers); }
            StarTag();
            if (_peer != null) WatchOnline();
            UpdateControlsMode();
        }

        /// <summary>Coach tips (O3): the first couple of times each control situation comes up.</summary>
        void CoachTip(ControlMode mode)
        {
            if (_attract || CpuOnly || Autoplay) return;
            switch (mode)
            {
                case ControlMode.PreSnapOffense:
                    if (_m.OffStartRole >= 0) Tips.Show(_hud, "snap_skill", "You play as yourself, not the quarterback. Tap SNAP and run your route.");
                    else Tips.Show(_hud, "snap", "Tap SNAP, then tap a receiver's button for a lofted pass. Hold it for a bullet (drag while holding to place it).");
                    break;
                case ControlMode.PreSnapDefense: Tips.Show(_hud, "defense3", "Tap any defender to take him. Hold ZOOM OUT to see every defender's job. Let go of the stick and he plays his assignment."); break;
                case ControlMode.Kick: Tips.Show(_hud, "kick", "Drag left or right on the field to point the kick. Then pull back on KICK for power and let go. Field goals start straight ahead: line them up.", true); break;
                case ControlMode.Defense:
                    if (!Tips.Show(_hud, "tackle", "Get close and tap TACKLE. Flick up on TACKLE for a big hit. STRIP rips at the ball, but he breaks more tackles."))
                        Tips.Show(_hud, "divetackle", "DIVE lays out at the runner from a few yards away. Get a hand on him and he's down; miss and you're on the turf.");
                    break;
                case ControlMode.Route: Tips.Show(_hud, "route", "You're on the field as yourself: your route runs on its own, steer to adjust it. Tap BALL! when you're open and the quarterback will throw it to you."); break;
                case ControlMode.QbRunner: Tips.Show(_hud, "slide", "Out of the pocket: SLIDE (or swipe down) to give yourself up safely. Slide late and you still take the hit."); break;
                case ControlMode.Receiver: Tips.Show(_hud, "catch", "The ball is coming to you: HIGH POINT over a defender, SECURE to hold on, IN STRIDE to keep running."); break;
                case ControlMode.DefenseBallInAir: Tips.Show(_hud, "pick", "Ball in the air: SWAT knocks it down, PICK goes for the interception (riskier)."); break;
                case ControlMode.Carrier: Tips.Show(_hud, "dive", "DIVE stretches for the goal line or the first down. You go down where you land."); break;
                case ControlMode.Returner: Tips.Show(_hud, "fair2", "Tap FAIR CATCH to call for it, or SWITCH to a blocker. Catch it in the end zone and you can run it out; stand still there to take a knee.", true); break;
                case ControlMode.Coverage when _m.Ctrl != null && (_m.Kick == KickKind.Punt ? !_m.Ctrl.Offense : _m.Kick == KickKind.Kickoff && _m.Ctrl.Offense):
                    Tips.Show(_hud, "kickreturn", "Setting up the return: SWITCH picks a blocker and the stick steers him. You take over the returner when he catches it.", true); break;
                case ControlMode.Coverage: Tips.Show(_hud, "cover", "Covering the kick: steer your man, or SWITCH to the one closest to the ball.", true); break;
                case ControlMode.Blocker: Tips.Show(_hud, "takeball", "Your team has the ball: block for him, or TAKE BALL to run it yourself."); break;
            }
        }

        /// <summary>+1 when the sim's +x shows on the right of the screen, so a slide right aims right whichever way the camera faces.</summary>
        float KickAimSign()
        {
            if (_camera == null) return 1f;
            float a = _camera.WorldToScreenPoint(World(5, _m.Los)).x, b = _camera.WorldToScreenPoint(World(-5, _m.Los)).x;
            return a >= b ? 1f : -1f;
        }

        /// <summary>Camera distance on defense (1 = the offense's camera). Wider so you can read the formation and the routes.</summary>
        public float DefenseZoom = 1.3f;
        bool DefenseView => _m.Human >= 0 && _m.HumanOnDefense && _m.Kick == KickKind.None && _m.LooksLike == KickKind.None && !_fastForward;   // Dec 20: a fake looks like the kick

        // ------------------------------------------------------------ Dec 18: the coach cam (ZOOM OUT on defense)

        /// <summary>Coach cam: how far out and how much higher than the normal camera (a steep, whole-defense view).</summary>
        public float CoachZoom = 2.15f, CoachLift = 1.45f;
        bool _coachCam;
        CoverageView _coverage;
        readonly List<Rect> _ltgBlockers = new List<Rect>();
        KickAimView _kickAim;         // Dec 25: which way the kick points
        PassTargetView _passTarget;   // Dec 20: where a thrown ball will land
        TurboMeterView _turboMeter;   // Dec 21: turbo left, on the grass around your man

        void TickTurboMeter()
        {
            if (_turboMeter == null) return;
            var c = _m.Ctrl;
            int vi = c != null ? _m.All.IndexOf(c) : -1;
            bool show = !_attract && !CpuOnly && !Autoplay && !Replaying && !_cutting && !_fastForward && _m.Phase == Phase.Live
                && vi >= 0 && _views[vi] != null && IsRinged(c);
            _turboMeter.Tick(show, show ? _views[vi].transform.position : Vector3.zero, c?.B, _camera, Time.deltaTime);
        }
        bool CoachCamAllowed => !_attract && DefenseView && _m.Phase == Phase.PreSnap && !Replaying && !_cutting;

        void SetCoachCam(bool on)
        {
            if (on && !CoachCamAllowed) return;
            if (on == _coachCam) return;
            _coachCam = on;
            _ctl.CoachCam = on;
            _coverage?.Show(on);
            _hud.HideTip();   // the tip box sat over the defense; the coach cam has its own colour key and the hint line says what to do
        }

        /// <summary>A defender taken while the coach cam holds the game: no tick runs, so it goes in between ticks (on the tape).</summary>
        void PickNow(int role)
        {
            if (_tape != null) _tape.Pick(_m, role); else _m.HumanPick(role);
            RefreshRings();
        }

        void RefreshRings()
        {
            for (int i = 0; i < _m.All.Count; i++)
                if (_views[i] != null) _views[i].SetControlled(IsRinged(_m.All[i]));
        }

        bool IsRinged(Player p) => p == _m.Ctrl && _m.Human >= 0 && (p.TeamIdx & 1) == (_m.Human & 1) && _m.Phase != Phase.PlayCall;

        float BaseYaw => _m.Poss == 1 ? 180f : 0f;
        bool _turned;

        /// <summary>
        /// Dec 17 (expert panel): the camera sits behind whoever has the ball. A punt swings it around as soon as it is
        /// kicked; a pick or a defensive recovery swings it at the change. No freeze: the swing is the camera's own
        /// ~0.5 s ease, the play keeps going and the stick follows the screen through it. It stays turned while the ball
        /// is dead and resets for the next play.
        /// </summary>
        bool TurnAround()
        {
            if (_m.Phase == Phase.Live)
            {
                var h = _m.Ball.Holder;
                if (h != null) _turned = !h.Offense;
                else if (_m.Kick == KickKind.Punt && _m.Kicked && !_m.Ball.Loose && !_m.HumanKicks) _turned = true;
            }
            else if (_m.Phase != Phase.Dead) _turned = false;
            return _turned;
        }

        /// <summary>Dec 25: your own kickoff is seen from behind the kicker until somebody fields it (the camera sat with the
        /// receivers, so you couldn't see where you were aiming or watch it go there), then it swings around. Your own punt
        /// waits for the catch too.</summary>
        bool BehindTheTee => _m.Kick == KickKind.Kickoff && _m.HumanKicks && !_ownKickFielded && (_m.Phase == Phase.PreSnap || _m.Phase == Phase.Live || _m.Phase == Phase.Dead);
        bool _ownKickFielded;
        Vector3 _ballScale = Vector3.one;

        MatchInput BuildInput(ControlPresses p)
        {
            var s = _ctl.Stick;
            // the stick is screen-relative: when the camera has swung around (a return, a pick) turn it with the camera
            if (_cam != null && s != Vector2.zero)
            {
                float d = Mathf.DeltaAngle(BaseYaw, _cam.CurrentYaw);
                if (Mathf.Abs(d) > 0.5f) { var v = Quaternion.Euler(0f, d, 0f) * new Vector3(s.x, 0f, s.y); s = new Vector2(v.x, v.z); }
            }
            // sit on a kick until it goes by itself and it still goes where the line points
            if (_ctl.Mode == ControlMode.Kick && _m.Phase == Phase.PreSnap && _m.PhaseT > Match.SnapLimit - 0.25 && !p.KickGo && _ctl.KickUsesLine && !OnlineAutopilot)
            {
                p.KickGo = true; p.KickAim = _ctl.KickAimDeg;
                p.KickPower = _ctl.KickAiming ? _ctl.KickPower : MatchControls.KickTapPower;
            }
            return new MatchInput
            {
                MoveX = s.x, MoveZ = s.y, Turbo = _ctl.Turbo,
                PassX = p.Pass1, PassZ = p.Pass2, PassRB = p.Pass3,
                Action = p.Action, Spin = p.Spin, Switch = p.Switch,
                PassBullet = p.PassBullet, AimX = p.AimX, AimZ = p.AimZ, ThrowAway = p.ThrowAway,
                JukeDir = p.JukeDir, StiffArm = p.StiffArm, HitStick = p.HitStick,
                Catch = p.Catch, Pick = p.Pick || p.Strip, Select = p.Select, Slide = p.Slide, Dive = p.Dive,
                KickGo = p.KickGo, KickPower = p.KickPower, KickAim = p.KickAim * KickAimSign(),
                Auto = _peer != null && OnlineAutopilot,
                Snap = p.Snap || (_peer != null && OnlineAutopilot && _m.Phase == Phase.PreSnap && _m.PhaseT > 1.2)
            };
        }

        // ------------------------------------------------------------ drawing

        Vector3 World(double x, double z, double y = 0)
        {
            bool mirror = DrawnSide == 1;
            return new Vector3((float)(mirror ? -x : x) * Y, (float)y * Y, (float)(mirror ? 100 - z : z) * Y);
        }

        /// <summary>Whose way up the field is drawn: the offense's, or while the last play's men are still on it, the way it was.</summary>
        int DrawnSide => _asWas ? _drawnPoss : _m.Poss;
        bool _asWas; int _camPoss = -1;

        float Yaw(double face) => (float)(face * Mathf.Rad2Deg) + (DrawnSide == 1 ? 180f : 0f);

        MatchPlayerView ModelFor(Player p)
        {
            int unit = p.Offense ? 0 : 1, slot = p.Slot;
            var team = _m.Teams[p.TeamIdx];
            if (p.Spot != null && (p.Offense ? team.Offense[slot] : team.Defense[slot]) != p.Spot)
                for (int u = 0; u < 2; u++)
                    for (int k = 0; k < Roles.Count; k++)
                        if ((u == 0 ? team.Offense : team.Defense)[k] == p.Spot) { unit = u; slot = k; }
            return _models[p.TeamIdx, unit, slot];
        }

        void PushAll(bool snap)
        {
            // between plays the men of the last one stay on the field where they are, in their own shirts, getting up; the next
            // units (another side's ball, a sub, the quarterback back from the kick return) come on with the lineup
            bool between = _m.Phase != Phase.Live && _m.Phase != Phase.Dead && _m.Phase != Phase.PreSnap;
            bool lineup = _m.Phase == Phase.PreSnap && _lastPhase != Phase.PreSnap;
            if (lineup && !_contacts.Cleared) _contacts.Reset();   // before anyone is drawn: men and ball go to their spots in the same frame
            _asWas = between && !snap && _drawnPoss >= 0;
            bool possChanged = !_asWas && _drawnPoss != _m.Poss;
            if (possChanged)
            {
                _drawnPoss = _m.Poss;
                foreach (var mv in _models) mv.gameObject.SetActive(false);
            }
            // each slot shows the model of the man in it (a corner stands in for the QB on kickoff returns)
            bool swapped = false;
            for (int i = 0; i < _m.All.Count; i++)
            {
                if (_asWas) break;
                var want = ModelFor(_m.All[i]);
                if (_views[i] == want && !possChanged) continue;
                if (_views[i] != null && _views[i] != want && !possChanged) _views[i].gameObject.SetActive(false);
                _views[i] = want;
                want.gameObject.SetActive(true);
                swapped = true;
            }
            bool mirror = DrawnSide == 1;
            var ballNow = _m.Ball;
            Vector3 lookPt = ballNow.Holder != null ? World(ballNow.Holder.B.X, ballNow.Holder.B.Z, 1.2) : World(ballNow.X, ballNow.Z, ballNow.Y);
            bool live = _m.Phase == Phase.Live;
            for (int i = 0; i < _m.All.Count; i++)
            {
                var p = _m.All[i];
                bool holder = ballNow.Holder == p;
                bool passer = holder && p == _m.QB && (live || _m.Phase == Phase.PreSnap) && !_m.Thrown && !_m.Handed && !_m.Scramble && _m.Play != null && _m.Play.Type == PlayType.Pass;
                bool lookAtBall = !holder && (live || _m.Phase == Phase.PreSnap || _m.Phase == Phase.Dead && _m.PhaseT < 1.6 && _celeT <= 0) && !(p.Offense && _m.Phase == Phase.PreSnap);
                _views[i].SetContext(holder, passer, lookAtBall ? lookPt : (Vector3?)null);
                var b = p.B;
                Vector3 vel = new Vector3((float)(mirror ? -b.Vx : b.Vx), 0f, (float)(mirror ? -b.Vz : b.Vz)) * Y;
                Pose pose = PoseOf(p, out float poseT, out int dir);
                // a man on the turf doesn't swivel: keep the heading he went down with (after the whistle the sim turns
                // everyone toward the ball, which spun a dived carrier lying flat into a man seen end-on, like standing)
                float yaw = Yaw(b.Face);
                if (b.Down) { if (!_lying[i]) { _lying[i] = true; _lieYaw[i] = yaw; } else yaw = _lieYaw[i]; }
                else _lying[i] = false;
                _views[i].Push(World(b.X, b.Z), yaw, vel, pose, poseT, dir);
                _views[i].SetControlled(IsRinged(p));
                if (snap || possChanged || swapped || lineup) _views[i].Snap();
            }
            var bs = _m.Ball;
            Quaternion rot = Quaternion.Euler((float)(bs.RotX * Mathf.Rad2Deg), Yaw(bs.RotY), (float)(bs.RotZ * Mathf.Rad2Deg));
            Vector3 bp;
            if (bs.Holder != null)
            {
                var h = bs.Holder.B;
                // play-action: the ball rides out to the back's belly and comes back
                double ride = bs.Holder.IsAct(Act.Fake) ? System.Math.Sin(System.Math.PI * (1 - bs.Holder.ActT / System.Math.Max(0.01, bs.Holder.ActDur))) : 0;
                double fwdO = 0.35 + ride * 0.25, sideO = 0.25 + ride * 0.3;
                bp = World(h.X + System.Math.Sin(h.Face) * fwdO + System.Math.Cos(h.Face) * sideO, h.Z + System.Math.Cos(h.Face) * fwdO - System.Math.Sin(h.Face) * sideO, 1.15 - ride * 0.1);
                rot = Quaternion.Euler(-20f, Yaw(h.Face), 0f);
            }
            else bp = World(bs.X, bs.Z, bs.Y);
            // the whistle freezes the match's ball where it was, often in mid-air (an incompletion): here it finishes its bounce and dies
            if (_m.Phase == Phase.Live)
            {
                // on the ground or still in flight (a throw out of bounds); the whistle clears the match's own marks
                _looseLast = bs.Loose || bs.Fl != null && bs.Holder == null;
                Vector3 now = new Vector3((float)bs.X, (float)bs.Y, (float)bs.Z);
                _freeV = snap || possChanged ? Vector3.zero : Vector3.ClampMagnitude((now - _freeAt) * 60f, 45f); _freeAt = now;
            }
            if (_m.Phase != Phase.Live && _m.Phase != Phase.PreSnap && bs.Holder == null && _looseLast && !snap && !possChanged)
            {
                const float dt = 1f / 60f;
                if (!_dying) { _dying = true; _dieAt = new Vector3((float)bs.X, (float)bs.Y, (float)bs.Z); _dieV = _freeV; _dieTurn = 0f; }
                _dieV.y -= 10.7f * dt; _dieAt += _dieV * dt;   // yards
                if (_dieAt.y < 0.12f) { _dieAt.y = 0.12f; _dieV.y = _dieV.y < -0.9f ? Mathf.Min(_dieV.y * -0.45f, 5f) : 0f; _dieV.x *= 0.72f; _dieV.z *= 0.72f; }
                if (_dieAt.y <= 0.121f) { _dieV.x *= 0.95f; _dieV.z *= 0.95f; }
                // it stops against the sideline wall (and well short of the seats behind the end zone)
                float side = (float)(Sim.Core.Field.HalfWidth + Sim.Core.Field.SidelineRunoff) - 0.3f;
                if (Mathf.Abs(_dieAt.x) > side) { _dieAt.x = Mathf.Sign(_dieAt.x) * side; _dieV.x *= -0.15f; _dieV.z *= 0.5f; }
                if (_dieAt.z < -14f || _dieAt.z > 114f) { _dieAt.z = Mathf.Clamp(_dieAt.z, -14f, 114f); _dieV.z *= -0.3f; }
                _dieTurn += dt * (_dieAt.y > 0.13f ? 240f : 0f) + dt * 170f * new Vector2(_dieV.x, _dieV.z).magnitude;
                bp = World(_dieAt.x, _dieAt.z, _dieAt.y); rot = rot * Quaternion.Euler(_dieTurn, 0f, 0f);
            }
            else _dying = false;
            // a pitch in the air: arc from the QB's hands to the back's
            double pu = _m.PitchU;
            if (pu >= 0)
            {
                var rbp = _m.O(OffRole.RB).B;
                Vector3 to = World(rbp.X + System.Math.Sin(rbp.Face) * 0.4, rbp.Z + System.Math.Cos(rbp.Face) * 0.4, 1.2);
                float u = (float)pu;
                bp = Vector3.Lerp(bp, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.45f;
                rot = Quaternion.Euler(-10f, Yaw(rbp.Face) + u * 180f, 0f);
            }
            // the ball changes hands (a handoff): it slides across instead of jumping
            if (bs.Holder != _xferHolder)
            {
                if (bs.Holder != null && _xferHolder != null && bs.Holder.Offense == _xferHolder.Offense && pu < 0 && !snap && !possChanged) { _xferFrom = _lastBp; _xferT = 0f; }
                _xferHolder = bs.Holder;
            }
            if (_xferT < 0.18f) { _xferT += 1f / 60f; bp = Vector3.Lerp(_xferFrom, bp, Mathf.SmoothStep(0, 1, _xferT / 0.18f)); }
            _lastBp = bp;
            _ball.Push(bp, rot);
            if (snap || possChanged || lineup) _ball.Snap();   // it goes to the new spot, it doesn't streak there from the last man's arm
            _asWas = false;

            _los.position = World(0, _m.Los) + Vector3.up * 0.03f;   // Dec 21: higher off the grass so it never flickers out at a distance
            bool teeOn = _m.Kick == KickKind.Kickoff && (_m.Phase == Phase.PreSnap || _m.Phase == Phase.Live || _m.Phase == Phase.Dead);
            if (_tee.gameObject.activeSelf != teeOn) _tee.gameObject.SetActive(teeOn);
            if (teeOn && !_m.Kicked) _tee.position = World(_m.Ball.X, _m.Ball.Z, 0.05);
            _fd.position = World(0, _m.FirstDown) + Vector3.up * 0.028f;
            _fd.gameObject.SetActive(_m.FirstDown < 100 && _m.Conv == ConvType.None);

            if (_cam != null)
            {
                Vector3 f;
                float zoom = 1f, up = 0f, lift = 1f;
                if (_m.Phase == Phase.PreSnap) _ownKickFielded = false;
                else if (_m.Kicked && _m.Ball.Holder != null) _ownKickFielded = true;
                if (BehindTheTee && !_m.Kicked) { f = World(0, _m.Los + 4); zoom = 1.15f; up = 4f; }
                else if (_m.Phase == Phase.PreSnap && _m.Kick == KickKind.FieldGoal && _m.HumanKicks) { f = World(_m.Bx, _m.Los - 6); zoom = 1.25f; up = 10f; }   // the kicker and the whole posts
                else if (_m.Phase == Phase.PreSnap && _m.Kick == KickKind.Punt && _m.HumanKicks) { f = World(_m.Bx, _m.Los - 8); zoom = 1.15f; up = 2f; }
                else if ((_m.Phase == Phase.PreSnap || (_m.Phase == Phase.Live && !_m.Kicked)) && _m.Kick == KickKind.Kickoff) { f = World(0, _m.Los - 8); zoom = 1.25f; }
                else if (_m.Phase == Phase.PreSnap && _m.LooksLike == KickKind.Punt) { f = World(_m.Bx, _m.Los - 6); zoom = 1.05f; }
                else if (_coachCam) { f = World(_m.Bx * 0.4, _m.Los + 7); zoom = CoachZoom; lift = CoachLift; }   // Dec 18: the whole defense from up high
                else if ((_m.Phase == Phase.PlayCall || _m.Phase == Phase.PreSnap) && DefenseView) { f = World(_m.Bx * 0.6, _m.Los + 3); zoom = DefenseZoom * (_audibleOpen ? 1.3f : 1f); }
                else if (_m.Phase == Phase.PlayCall || _m.Phase == Phase.PreSnap) { f = World(_m.Bx, _m.Los - 3); zoom = 0.82f; }
                else if (_m.PitchU >= 0)
                {
                    var qb = _m.QB.B; var rbb = _m.O(OffRole.RB).B; float u = (float)_m.PitchU;
                    f = Vector3.Lerp(World(qb.X, qb.Z), World(rbb.X, rbb.Z), u);   // follow the pitch
                }
                else if (bs.Holder != null)
                {
                    f = World(bs.Holder.B.X, bs.Holder.B.Z);
                    zoom = bs.Holder.B.Breakaway ? 1.12f : bs.Holder == _m.QB && !_m.Thrown && !_m.Handed ? 0.95f : 1.02f;
                }
                else if (bs.Fl != null && bs.Fl.Kick && _m.HumanKicks && _m.Kick != KickKind.FieldGoal)
                {
                    // your own kickoff or punt climbs over 20 yards: trail it and look up at it, so you watch it go where you pointed it
                    double back = _m.Kick == KickKind.Kickoff ? 14 : -14;   // a kickoff flies toward the receivers' own goal
                    f = World(bs.X, bs.Z + back);
                    zoom = 1.3f;
                    up = Mathf.Max(3f, (float)bs.Y * Y * 1.4f);
                }
                else if (bs.Fl != null)
                {
                    // ride with the ball, widen for a deep throw and look up at it
                    var fl = bs.Fl;
                    double u = System.Math.Min(1, fl.t / fl.T);
                    f = World(fl.Sx + (fl.Ex - fl.Sx) * (0.35 + 0.65 * u), fl.Sz + (fl.Ez - fl.Sz) * (0.35 + 0.65 * u));
                    double dist = System.Math.Sqrt((fl.Ex - fl.Sx) * (fl.Ex - fl.Sx) + (fl.Ez - fl.Sz) * (fl.Ez - fl.Sz));
                    zoom = 1f + Mathf.Clamp01((float)(dist - 10) / 30f) * 0.35f;
                    up = (float)bs.Y * Y * 0.6f;
                }
                else f = World(bs.X, bs.Z);
                // Dec 25: your return man (the returner or a blocker you switched to) stays in the picture while the kick is in
                // the air. The frame rides with the ball; when that leaves him behind the camera or off the side it comes to him.
                // The returner stays in it too, and the camera looks up far enough to keep the ball under the top edge.
                if (PassTargetView.IsKickToYouInAir(_m) && _m.Ctrl != null)
                {
                    var turn = Quaternion.Euler(0f, BaseYaw + (TurnAround() ? 180f : 0f), 0f);
                    var to = Quaternion.Inverse(turn) * (World(_m.Ctrl.B.X, _m.Ctrl.B.Z) - f);   // how far ahead of the frame's middle, and to the side
                    float near = to.z;
                    if (_m.Returner != null) near = Mathf.Min(near, (Quaternion.Inverse(turn) * (World(_m.Returner.B.X, _m.Returner.B.Z) - f)).z);
                    var shift = new Vector3(to.x - Mathf.Clamp(to.x, -6f, 6f), 0f, Mathf.Min(0f, near - 11f));
                    float ease = Mathf.SmoothStep(0f, 1f, (float)bs.Fl.t / 0.8f);
                    f += turn * shift * ease;
                    up = Mathf.Lerp(up, (float)bs.Y * Y * 0.85f, ease);
                    zoom = Mathf.Max(zoom, 1.35f);
                }
                // on defense, keep the whole play in view: pull out and lean the frame toward your man
                if (DefenseView && _m.Phase == Phase.Live && _m.Kick == KickKind.None && _m.Ctrl != null && !_m.Ctrl.B.Down)
                {
                    var cb = _m.Ctrl.B;
                    f = Vector3.Lerp(f, World(cb.X, cb.Z), 0.3f);
                    zoom = Mathf.Max(zoom * 1.15f, DefenseZoom * 0.94f);
                }
                // a career RB/WR/TE on offense: lean the frame toward your man (before the snap and while the QB holds it)
                // so he stays well inside the picture; the camera's own smoothing damps the move. The QB camera is unchanged.
                if (_m.HumanOnOffense && _m.OffStartRole >= 0 && _m.Kick == KickKind.None && _m.Ctrl != null && _m.Ctrl != _m.QB
                    && (_m.Phase == Phase.PreSnap || (_m.Phase == Phase.Live && bs.Holder == _m.QB && !_m.Thrown && !_m.Handed)))
                {
                    var cb = _m.Ctrl.B;
                    f += Vector3.ClampMagnitude((World(cb.X, cb.Z) - f) * 0.45f, 9f);
                    zoom *= 1.06f;
                }
                _focus.position = f;
                _cam.Zoom = zoom; _cam.LookUp = up; _cam.Lift = lift;
                _cam.ZoomRate = DefenseView && _m.Phase == Phase.PreSnap ? 7f : 2.2f;   // a held peek goes out and comes back quickly
                _cam.Yaw = BaseYaw + (TurnAround() || BehindTheTee ? 180f : 0f);
                if (possChanged || _camPoss != _m.Poss || (_m.Phase == Phase.PreSnap && _lastPhase != Phase.PreSnap)) _cam.Cut();
            }
            if (_m.Phase == Phase.PreSnap && _lastPhase != Phase.PreSnap)
            {
                int c = _m.All.IndexOf(_m.O(OffRole.LG));
                int cc = _m.All.IndexOf(_m.O(OffRole.C));
                if (c >= 0 && cc >= 0 && _views[c] != null) GameplayLog.Note("presnap_stance", _views[c].transform, _views[cc].transform);

            }
            _camPoss = _m.Poss; _lastPhase = _m.Phase;
        }

        // ------------------------------------------------------------ HUD, events, menus

        /// <summary>The benches and the officials answer the play (presentation only).</summary>
        void SidelineReact(MatchEvent e)
        {
            if (_sideline == null) return;
            int off = _m.Poss, def = 1 - _m.Poss;
            int holder = _m.Ball.Holder != null ? _m.Ball.Holder.TeamIdx : def;
            switch (e.Kind)
            {
                case EvKind.Score:
                    _sideline.React(_m.Score.H != _seenH ? 0 : _m.Score.A != _seenA ? 1 : off, 1f);
                    if (e.Text != "SAFETY!") _sideline.SignalScore();
                    break;
                case EvKind.Turnover: _sideline.React(e.Text == "TURNOVER ON DOWNS" ? def : holder, 0.9f); break;
                case EvKind.FirstDown: _sideline.React(off, 0.3f); break;
                case EvKind.Hit: if (e.Power > 0.9) _sideline.React(def, 0.4f); break;
                case EvKind.Big:
                    if (e.Text == "SACKED!" || e.Text == "PUNT BLOCKED!" || e.Text == "KICK BLOCKED!") _sideline.React(def, 0.6f);
                    else if (e.Text == "GOOD!") _sideline.SignalScore();
                    break;
            }
        }

        void HandleEvents()
        {
            foreach (var e in _m.Events)
            {
                _director?.OnEvent(e, _m);
                SidelineReact(e);
                switch (e.Kind)
                {
                    case EvKind.Big:
                        _hud.Banner(e.Text);
                        if (e.Text == "SACKED!") { _audio.Roar(0.5f); Haptics.Medium(); }
                        break;
                    case EvKind.Score:
                        _hud.Banner(e.Text, 2.2f); _audio.Roar(1f); Haptics.Heavy();
                        _celeTeam = _m.Score.H != _seenH ? 0 : _m.Score.A != _seenA ? 1 : _m.Poss;
                        _celeT = 3.2f;
                        if (e.Text == "TOUCHDOWN!") _td.Begin(_m, _views, _celeTeam, e.X, e.Z, _director != null ? _audio.Booth : null);
                        break;
                    case EvKind.Turnover:
                        _hud.Banner(e.Text); _audio.Roar(0.9f); Haptics.Heavy();
                        if (e.Text == "FUMBLE!" || e.Text == "STRIP SACK!" || e.Text == "STRIPPED!") GameplayLog.Note("fumble", Vector3.zero);
                        break;
                    case EvKind.FirstDown: _hud.Banner(e.Text, 1.2f); _audio.Roar(0.35f); break;
                    case EvKind.Toast:
                        _hud.Toast(e.Text);
                        if (e.Text == "FUMBLE... HE FELL ON IT") GameplayLog.Note("fumble_fell_on", Vector3.zero);
                        if (e.Text == "JUKED!" || e.Text == "SPUN AWAY!" || e.Text == "STIFF ARM!" || e.Text == "TRUCKED!" || Match.IsBrokenTackle(e.Text)) { _audio.Roar(0.45f); Haptics.Light(); }
                        break;
                    case EvKind.Hit:
                        _hud.Toast(e.Text);
                        _audio.PlayHit((float)e.Power);
                        if (_cam != null) _cam.Shake(e.Power > 0.9 ? 0.9f : 0.3f);
                        if (e.Power > 0.9) { Haptics.Heavy(); _audio.Roar(0.6f); _hitStop = 0.09f; } else Haptics.Medium();
                        break;
                    case EvKind.Catch:
                        if (e.Text != "CAUGHT") _hud.Toast(e.Text);
                        _audio.PlayCatch(e.Text != "CAUGHT"); Haptics.Light();
                        break;
                    case EvKind.Whistle: _audio.PlayWhistle(); break;
                    case EvKind.Snap: if (e.Text == "HIKE") _audio.PlaySnap(); break;
                    case EvKind.Kick:
                    {
                        _audio.PlayKick(); Haptics.Light();
                        int ki = _m.Kicker != null ? _m.All.IndexOf(_m.Kicker) : -1;
                        if (ki >= 0 && _views[ki] != null) GameplayLog.Note(e.Text == "KICKOFF" ? "kick_kickoff" : e.Text == "PUNT" ? "kick_punt" : "kick_fg", _views[ki].transform);
                        break;
                    }
                    case EvKind.Info:
                        if (e.Text == "PUNT DROP" && _m.Kicker != null)
                        {
                            int pi = _m.All.IndexOf(_m.Kicker);
                            if (pi >= 0 && _views[pi] != null) GameplayLog.Note("punt_drop", _views[pi].transform);
                        }
                        if (e.Text == "RETURN" && _m.Returner != null)
                        {
                            int ri = _m.All.IndexOf(_m.Returner);
                            if (ri >= 0 && _views[ri] != null) GameplayLog.Note(_m.Kick == KickKind.Punt ? "punt_return" : "kick_return", _views[ri].transform);
                        }
                        break;
                }
            }
            _m.Events.Clear();
            _seenH = _m.Score.H; _seenA = _m.Score.A;
        }

        void UpdateHud()
        {
            var h = _m.Teams[0]; var aw = _m.Teams[1];
            string half = _m.Ot.Active ? "OT" : _m.Half == 1 ? "1ST" : "2ND";
            string time = _m.Ot.Active ? "--" : $"{(int)(_m.Clock / 60)}:{(int)(_m.Clock % 60):00}";
            bool red = _m.Los >= 80 && _m.Conv == ConvType.None && (_m.Phase == Phase.PreSnap || _m.Phase == Phase.PlayCall);
            if (_drill != null)
            {
                // practice: the bug shows the drill, the rep and the good reps instead of downs and the game clock
                int rep = System.Math.Min(_drill.Rep + (_m.Phase == Phase.Dead || _m.Phase == Phase.Final ? 0 : 1), _drill.Reps);
                string reps = _drill.Reps >= DrillMode.NoLimit ? $"REP {rep}" : $"REP {rep}/{_drill.Reps}";   // the tutorial has no rep limit
                _hud.SetScore(_m.Score.H, _m.Score.A, _m.Poss, $"{reps}  ·  {_drill.Good} GOOD", "", _tutorial != null ? "TUTORIAL" : _drill.Name, false);   // the drill's name in the big clock slot
            }
            else
                _hud.SetScore(_m.Score.H, _m.Score.A, _m.Poss, _m.DownText() + "  ·  " + _m.SpotText(), half, time, red);
            // Dec 21: the line to gain gets a "1ST DOWN" chip, pinned to the screen edge with the yards to go when the line is out of shot
            {
                bool ltg = _fd.gameObject.activeSelf && _drill == null && !_attract && !Replaying && !_cutting && _m.Kick != KickKind.Kickoff
                    && (_m.Phase == Phase.PreSnap || _m.Phase == Phase.Live);
                if (ltg) _ctl.VisibleButtonRects(_ltgBlockers);
                double fdl = System.Math.Round(_m.FirstDown);
                string fdSpot = fdl == 50 ? "AT THE 50" : fdl < 50 ? "AT OWN " + fdl : "AT OPP " + (100 - fdl);
                double from = _m.Phase == Phase.PreSnap ? _m.Los : _m.Ball.Z;
                int togo = (int)System.Math.Max(0, System.Math.Round(_m.FirstDown - from));
                _hud.LineToGain(_camera, World(-Field.HalfWidth, _m.FirstDown), World(Field.HalfWidth, _m.FirstDown), fdSpot, togo, ltg, true, _ltgBlockers);
            }
            _dressing.UpdateState(_los.position, _fd.position, _fd.gameObject.activeSelf, _m.Down, _m.Score.H, _m.Score.A, _m.Poss, half + "  " + time, _m.DownText().ToUpperInvariant());
            _sideline.Tick(Time.deltaTime, _ball.transform.position, _los.position, _dressing.DownBox, _dressing.BackStick, _dressing.FrontStick, _m.Poss == 1 ? -1f : 1f, _m.Phase == Phase.Live, _views, _camera);
            bool showResult = _m.Phase == Phase.Dead || _m.Phase == Phase.PlayCall;
            _hud.Result(showResult ? _m.ResultText : "");

            // receiver markers while the human QB can throw
            bool qbMode = _m.HumanOnOffense && _m.OffStartRole < 0 && (_m.Phase == Phase.PreSnap || (_m.Phase == Phase.Live && _m.Ball.Holder == _m.QB && !_m.Thrown && !_m.Scramble)) && _m.Play != null && _m.Play.Type == PlayType.Pass;
            var recv = new[] { _m.O(OffRole.X), _m.O(OffRole.Z), _m.O(OffRole.RB) };
            for (int i = 0; i < 3; i++)
            {
                int vi = _m.All.IndexOf(recv[i]);
                // career (C7): your player's button wears a gold ring, so the coach's "look for him" is right there
                bool you = _career != null && _mySpot != null && recv[i].Spot == _mySpot;
                _hud.Marker(i, _camera, _views[vi].transform.position + Vector3.up * 2.4f, qbMode || _coachCam, you);   // coach cam: who WR 1 / WR 2 / RB are
            }
            // rating tags under every player before the snap; they step aside from each other and from the buttons (pause menu > RATINGS turns them off)
            bool tags = RatingTagsOn && !_attract && !_fastForward && _m.Phase == Phase.PreSnap && _m.LooksLike == KickKind.None && !_hud.MenuOpen && !_coachCam;   // the coach cam has its own tags; no tags on a fake, as on the real kick (they gave it away)
            if (tags) { _ctl.VisibleButtonRects(_tagBlockers); _hud.BeginTags(_tagBlockers); }
            for (int i = 0; i < _m.All.Count; i++)
            {
                var p = _m.All[i];
                if (!tags || p.Spot == null) { _hud.RatingTag(i, _camera, Vector3.zero, "", "", Color.white, false); continue; }
                bool mine = _m.Human >= 0 && p == _m.CtrlOf(_m.Human);
                var st = _m.Teams[p.TeamIdx].Style;
                Color edge = mine ? new Color(1f, 0.8f, 0.18f) : st != null ? Art.LogoPainter.Contrast(Art.LogoPainter.C(st.Primary), Art.LogoPainter.C(st.Secondary), Art.LogoPainter.C(st.Accent)) : Color.white;
                _hud.RatingTag(i, _camera, _views[i].transform.position, PosLabel(p) + " " + p.Spot.Overall, KeyLine(p.Spot, 2), edge, true);
            }
            // touch-pass landing spot while a receiver button is held and dragged
            int ai = _ctl.AimReceiver;
            if (ai >= 0 && qbMode && _camera != null)
            {
                var r = recv[ai];
                double lead = SimMath.Hypot(r.B.X - _m.QB.B.X, r.B.Z - _m.QB.B.Z) / 17.0 + 0.1;   // rough flight time
                var spot = World(r.B.X + r.B.Vx * lead + _ctl.AimYards.x, r.B.Z + r.B.Vz * lead + _ctl.AimYards.y, 0.05);
                _ctl.ShowAimAt(_camera.WorldToScreenPoint(spot), true);
            }
            else _ctl.ShowAimAt(Vector3.zero, false);
            // kick preview: the aim line and the spot, from the moment you can kick (before the pull: where a good kick goes)
            bool aimKick = _ctl.Mode == ControlMode.Kick && _m.HumanKicks && _camera != null;
            if (aimKick)
            {
                _ctl.KickMaxAimDeg = (float)_m.MaxKickAim;
                var k = _m.PredictKick(_ctl.KickAiming ? _ctl.KickPower : MatchControls.KickTapPower, _ctl.KickAimDeg * KickAimSign());
                var spot = World(k.X, k.Z, _m.Kick == KickKind.FieldGoal ? 3.3 : 0.05);   // field goal: the crossbar
                _ctl.ShowKickAt(_camera.WorldToScreenPoint(spot), true, k.Carries);
                double fromX = _m.Kick == KickKind.Kickoff ? _m.Ball.X : _m.Bx;
                double fromZ = _m.Kick == KickKind.Kickoff ? _m.Ball.Z : _m.Los - (_m.Kick == KickKind.Punt ? 13 : 7);
                _kickAim?.Show(World(fromX, fromZ, 0.04), World(k.X, k.Z, 0.04), _ctl.KickPreviewColor(k.Carries));
            }
            else { _ctl.ShowKickAt(Vector3.zero, false, true); _kickAim?.Hide(); }
            if (_ctl.Mode == ControlMode.Kick) _ctl.KickHintAvoid = _hud.ScorebugScreenRect(out var bugRect) ? bugRect : Rect.zero;
            string hint = "";
            if (_m.Phase == Phase.PreSnap)
            {
                const string pull = "DRAG LEFT OR RIGHT TO AIM · THEN PULL BACK ON KICK AND LET GO";
                if (_m.Kick == KickKind.Kickoff) hint = _m.HumanKicks ? pull : "KICKOFF";
                else if (_m.Kick == KickKind.Punt) hint = _m.HumanOnOffense ? pull : "PUNT · YOUR MAN RETURNS IT · AUDIBLE: BLOCK OR SAFE";
                else if (_m.Kick == KickKind.FieldGoal) hint = _m.HumanOnOffense ? pull : "FIELD GOAL TRY · AUDIBLE: BLOCK OR SAFE";
                // Dec 20: a fake shows the defense exactly what the real kick shows
                else if (_m.LooksLike == KickKind.Punt && !_m.HumanOnOffense) hint = "PUNT · YOUR MAN RETURNS IT · AUDIBLE: BLOCK OR SAFE";
                else if (_m.LooksLike == KickKind.FieldGoal && !_m.HumanOnOffense) hint = "FIELD GOAL TRY · AUDIBLE: BLOCK OR SAFE";
                else if (_m.LooksLike != KickKind.None) hint = "IT'S A FAKE · TAP SNAP";
                else if (_drill != null && _tutorial == null) hint = _drill.Goal.ToUpperInvariant() + (_m.HumanOnOffense ? " · TAP SNAP" : "");
                else if (_m.Human < 0) hint = "";
                else if (_coachCam) hint = _m.Call.Name + (_peer == null ? " · GAME WAITS" : "") + " · LET GO TO PLAY";
                else hint = !_m.HumanOnOffense ? "TAP A DEFENDER TO PLAY HIM · HOLD ZOOM OUT TO SEE EVERY JOB" : _m.OffStartRole >= 0 ? "TAP SNAP · RUN YOUR ROUTE · TAP BALL! WHEN OPEN" : _m.Play != null && _m.Play.Type == PlayType.Run ? "TAP SNAP · TAKE THE HANDOFF AND HIT THE HOLE" : "TAP SNAP · THEN TAP A RECEIVER TO THROW";
            }
            else if (_m.Phase == Phase.Live && _m.HumanOnDefense && _m.Ball.Holder != null && _m.Ball.Holder.Offense) hint = "GET CLOSE · TAP TACKLE";
            // a kick fielded in your end zone: run it out, or stand still and take a knee
            if (_m.Phase == Phase.Live && _m.ReturnerInEndZone && _m.Returner == _m.Ctrl && _m.Human >= 0)
                hint = _m.KneelProgress > 0.05 ? "TAKING A KNEE..." : "RUN IT OUT · OR STAND STILL TO TAKE A KNEE";
            if (_fastForward) hint = _m.HumanUnit == 0 ? "YOUR DEFENSE IS ON THE FIELD" : "YOUR OFFENSE HAS THE BALL";
            if (Replaying || _cutting) hint = "";   // the replay and the drive tracker have the screen
            if (_tutorial != null) hint = "";   // the tutorial's coach card says what to do (the hint line ran under it)
            _hud.Hint(hint, _ctl.Mode == ControlMode.Kick);
        }

        void UpdateMenus()
        {
            if (_attract || _onlineOver) return;
            if (_m.Phase == Phase.Final)
            {
                if (!_menuShown)
                {
                    _menuShown = true;
                    if (_tape != null) ResumeStore.Clear();
                    var hs = _m.Teams[0].Style; var aws = _m.Teams[1].Style;
                    int me = _career != null ? (_careerGame.Home ? 0 : 1) : _m.Human >= 0 ? _m.Human : 0;
                    int us = me == 0 ? _m.Score.H : _m.Score.A, them = me == 0 ? _m.Score.A : _m.Score.H;
                    // Dec 21 (Chris): a mercy-rule finish gives the reason with the result; a second line under the header ran into the score band on iPhone
                    bool mercy = _m.WhyFinal == "mercy";
                    string head = (us > them ? (mercy ? "YOU WIN BY MERCY RULE  " : "YOU WIN  ") : us < them ? (mercy ? "YOU LOSE BY MERCY RULE  " : "YOU LOSE  ") : _m.WhyFinal == "tie" ? "IT'S A TIE  " : "FINAL  ") + $"{hs.Abbr} {_m.Score.H}  -  {aws.Abbr} {_m.Score.A}";
                    // head-to-head: whoever sat idle too long forfeits, whatever the score
                    if (_m.ForfeitSide >= 0)
                        head = (_m.ForfeitSide == me ? "YOU FORFEIT  ·  NO MOVES FOR " : "YOU WIN BY FORFEIT  ·  NO MOVES FROM YOUR OPPONENT FOR ") + (int)Match.IdleLimit + " SECONDS";
                    if (_tutorial != null)
                    {
                        int next = _tutLesson + 1;
                        bool last = next >= Tutorial.Lessons.Length;
                        var items = new List<CardItem>();
                        if (!last) items.Add(new CardItem("NEXT LESSON", $"Lesson {next + 1}: {Tutorial.Lessons[next].Name.ToLowerInvariant()}", "tnext", null, Tutorial.Lessons[next].Name));
                        else items.Add(new CardItem("PLAY A GAME", "Pick your teams and kick it off", "menu", null, "READY"));
                        items.Add(new CardItem("RUN IT AGAIN", $"The {Tutorial.Lessons[_tutLesson].Name.ToLowerInvariant()} lesson from the start", "tagain"));
                        items.Add(new CardItem("ALL LESSONS", "Pick any lesson", "tmenu"));
                        if (!last) items.Add(new CardItem("MAIN MENU", "Back to the title screen", "menu"));
                        _hud.ShowCards(last ? "TUTORIAL COMPLETE  ·  YOU'RE READY TO PLAY" : $"LESSON {_tutLesson + 1} COMPLETE  ·  {Tutorial.Lessons[_tutLesson].Name}",
                                       $"TUTORIAL  ·  {Tutorial.Lessons[_tutLesson].Steps.Length} MOVES LEARNED", items, Leave);
                    }
                    else if (_drill != null && _career == null)
                    {
                        bool best = PracticeScreen.Record(_drill.Kind, _drill.Good);
                        var items = new List<CardItem>
                        {
                            new CardItem("RUN IT AGAIN", $"Another {_drill.Reps} reps of the {_drill.Name.ToLowerInvariant()} drill", "again"),
                            new CardItem("MAIN MENU", "Back to the title screen", "menu"),
                        };
                        _hud.ShowCards($"PRACTICE COMPLETE  ·  {_drill.Good} OF {_drill.Reps} GOOD REPS", best ? $"{_drill.Name} DRILL  ·  NEW BEST!" : $"{_drill.Name} DRILL  ·  BEST {PracticeScreen.Best(_drill.Kind)} OF {_drill.Reps}", items, Leave);
                    }
                    else if (_drill != null)
                    {
                        int pts = RecordDrill();
                        var drillName = CareerRules.DrillName(CareerRules.DrillFor(_career.Player.Pos)).ToUpperInvariant();
                        _hud.ShowCards($"DRILL COMPLETE  ·  {_drill.Good} OF {_drill.Reps} GOOD REPS", $"{drillName}  ·  +{pts} SKILL POINTS", new List<CardItem> { new CardItem("CONTINUE", "Back to your career", "career") }, Leave);
                    }
                    else if (_career != null)
                    {
                        var o = RecordCareerGame(us, them);
                        var line = _m.Stats.For(_mySpot);
                        // the post-game grade card: your grade, where the development came from, what the coach thinks
                        var why = new List<string>();
                        int gradePts = o.Grade >= 90 ? 4 : o.Grade >= 80 ? 3 : o.Grade >= 70 ? 2 : o.Grade >= 60 ? 1 : 0;
                        if (gradePts > 0) why.Add($"GRADE +{gradePts}");
                        if (o.BigPlays > 0) why.Add($"BIG PLAYS +{o.BigPlays}");
                        if (o.Met) why.Add("COACH'S ASK +2");
                        if (o.Win) why.Add("WIN +1");
                        if (o.DailyMet) why.Add("DAILY REP +1");
                        var items = new List<CardItem>
                        {
                            new CardItem("GRADE " + o.Letter, CareerStatText(line), "career", null, _career.Player.Pos.ToString()),
                            new CardItem($"+{o.DevPoints} SKILL POINTS", why.Count > 0 ? string.Join("  ·  ", why) : "NO BONUS POINTS THIS TIME", "career", null, "PROGRESS"),
                            new CardItem($"COACH TRUST {o.Trust}", (o.TrustDelta >= 0 ? "+" : "") + o.TrustDelta + (o.RoleUp ? "  ·  YOU'RE NOW " + o.Role + "!" : o.RoleDown ? "  ·  DOWN TO " + o.Role : "  ·  " + o.Role), "career", null, "COACH"),
                            new CardItem("GAME STATS", "Box score, team stats and leaders", "stats", null, "FINAL"),
                            new CardItem("CONTINUE", "Back to your career", "career"),
                        };
                        if (o.GoalMet && o.Goal != null) items.Insert(items.Count - 2, new CardItem("STATEMENT MADE", (o.Goal.Text + "  ·  " + o.GoalReward).ToUpperInvariant(), "career", null, "STORY"));
                        string sub = CareerTeams.Tag(_career.Player) + (o.Challenge != null ? "  ·  COACH'S ASK " + (o.Met ? "DELIVERED" : "MISSED") : "") + (o.GoalMet ? "  ·  STATEMENT MADE" : "");
                        void Cards() => _hud.ShowCards(head, sub, items, id =>
                        {
                            if (id != "stats") { Leave(id); return; }
                            _hud.ShowGameStats(head, sub, _m, new List<CardItem> { new CardItem("CONTINUE", null, "career"), new CardItem("BACK", null, "back") },
                                               b => { if (b == "back") Cards(); else Leave(b); });
                        });
                        Cards();
                    }
                    else if (_peer != null)
                    {
                        _finalHead = head;
                        int won = _m.ForfeitSide >= 0 ? 1 - _m.ForfeitSide : _m.Score.H > _m.Score.A ? 0 : _m.Score.A > _m.Score.H ? 1 : -1;
                        if (won >= 0) OnlineSession.Series[won]++;
                        OnlineSession.Record(won < 0 ? 0 : won == me ? 1 : -1, us, them);
                        string name = OnlineSession.TheirName;
                        if (name != null && _m.ForfeitSide < 0 && won >= 0)
                            _finalHead = (won == me ? "YOU BEAT " + name : name + " BEATS YOU") + (mercy ? " BY MERCY RULE  " : "  ") + $"{hs.Abbr} {_m.Score.H}  -  {aws.Abbr} {_m.Score.A}";
                        ShowOnlineFinal();
                    }
                    else
                    {
                        // Dec 18 (Chris): the game stats come up by themselves at the final whistle, the way out under them
                        var items = new List<CardItem>
                        {
                            new CardItem("REMATCH", "Same teams, new game", "again"),
                            new CardItem("MAIN MENU", "Pick new teams", "menu"),
                        };
                        _hud.ShowGameStats(head, null, _m, items, Leave);
                    }
                }
                return;
            }
            if (_peer != null)
            {
                if (_m.Phase == Phase.PlayCall) _owedPlay = _m.NeedOffenseCall && Mine(true) || _m.NeedDefenseCall && Mine(false);
                else
                {
                    if (_owedPlay && _m.Phase == Phase.PreSnap) _hud.Toast("TIME'S UP  ·  COACH CALLED IT", 2f);
                    _calledPlay = _calledTry = _owedPlay = false;
                }
            }
            if (_m.NeedConvChoice && Mine(true))
            {
                if (!_menuShown)
                {
                    _menuShown = true;
                    _hud.ShowMenu("TOUCHDOWN! GO FOR...", new List<(string, string, string)> { ("1 POINT", "One play from the 3", "1"), ("2 POINTS", "One play from the 10", "2") },
                        id => { CallConv(id); _menuShown = false; _hud.HideMenu(); });
                }
                return;
            }
            if (_m.NeedOffenseCall && Mine(true))
            {
                if (!_menuShown) { _menuShown = true; ShowOffenseBook(0); }
                return;
            }
            if (_m.NeedDefenseCall && Mine(false))
            {
                if (!_menuShown) { _menuShown = true; ShowDefenseBook(0); }
                return;
            }
            if (_menuShown) { _menuShown = false; _hud.HideMenu(); }
        }

        string Situation()
        {
            var m = LiveMatch;   // paused in the middle of a replay: the game's score, not the replay's
            var h = m.Teams[0]; var a = m.Teams[1];
            string clock = m.Ot.Active ? "OVERTIME" : $"{(m.Half == 1 ? "1ST" : "2ND")} HALF  {(int)(m.Clock / 60)}:{(int)(m.Clock % 60):00}";
            return $"{h.Abbr} {m.Score.H}  -  {a.Abbr} {m.Score.A}   ·   {clock}";
        }

        void Pause()
        {
            if (_attract || _paused || _hud.MenuOpen || _m.Phase == Phase.Final) return;
            if (_peer != null)
            {
                // online the game can't stop for one player: a small menu over the running game
                _hud.ShowCards("HEAD-TO-HEAD", "The game keeps running", new List<CardItem>
                {
                    new CardItem("RESUME", "Back to the game", "resume"),
                    new CardItem("LEAVE GAME", "Your opponent wins by forfeit", "menu"),
                }, id => { if (id == "menu") ConfirmLeaveOnline(); else _hud.HideMenu(); });
                return;
            }
            _paused = true;
            Time.timeScale = 0f;
            ShowPauseMenu();
        }

        const string TagsKey = "fg.ratingtags";
        static bool RatingTagsOn { get => PlayerPrefs.GetInt(TagsKey, 1) == 1; set { PlayerPrefs.SetInt(TagsKey, value ? 1 : 0); PlayerPrefs.Save(); } }

        static string PosLabel(Player p) => p.Offense ? Roles.ShortName(p.ORole) : Roles.ShortName(p.DRole);

        /// <summary>His key ratings as "SPD 95  CTH 88", the first n of the ones that make his position overall.</summary>
        static string KeyLine(RosterSpot s, int n)
        {
            var k = RosterFactory.KeyRatings(s.Group);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < k.Length && i < n; i++)
            {
                if (i > 0) sb.Append(n > 2 ? "  ·  " : "  ");
                sb.Append(k[i]).Append(' ').Append((int)System.Math.Round(s.Athlete.Ratings.Get(k[i]) ?? 60));
            }
            return sb.ToString();
        }

        int _rosterPage;   // 0 home offense, 1 home defense, 2 away offense, 3 away defense

        /// <summary>
        /// The ratings page: one unit at a time, every player with his position overall and the ratings that make it,
        /// plus the team's identity. NEXT flips through both teams' offense and defense.
        /// </summary>
        void ShowRatingsMenu()
        {
            int side = _rosterPage / 2; bool def = (_rosterPage & 1) == 1;
            var team = _m.Teams[side];
            var unit = def ? team.Defense : team.Offense;
            var items = new List<CardItem>();
            for (int r = 0; r < unit.Length; r++)
            {
                var sp = unit[r];
                string pos = def ? Roles.ShortName((DefRole)r) : Roles.ShortName((OffRole)r);
                string last = sp.Name.Contains(" ") ? sp.Name.Substring(sp.Name.LastIndexOf(' ') + 1) : sp.Name;
                items.Add(new CardItem($"{pos} {sp.Overall}  #{sp.Number} {last.ToUpperInvariant()}", KeyLine(sp, 5), "noop"));
            }
            string[] pages = { "OFFENSE", "DEFENSE" };
            int nextPage = (_rosterPage + 1) % 4;
            var nt = _m.Teams[nextPage / 2];
            items.Add(new CardItem("NEXT", $"{nt.Abbr} {pages[nextPage & 1].ToLowerInvariant()}", "next"));
            items.Add(new CardItem("TAGS: " + (RatingTagsOn ? "ON" : "OFF"), "Ratings under players before the snap", "tags"));
            items.Add(new CardItem("DONE", "Back to pause", "done"));
            string ident = team.Style != null && !string.IsNullOrEmpty(team.Style.Identity) ? team.Style.Identity : "";
            int ti = team.Style != null ? League.IndexOf(team.Style) : -1;
            int uo = 0; foreach (var sp in unit) uo += sp.Overall; uo = (int)System.Math.Round(uo / (double)unit.Length);
            string head = $"{team.City} {team.Name}".ToUpperInvariant() + $"  ·  {pages[def ? 1 : 0]} {uo}";
            string sub = (ti >= 0 ? $"TEAM OVR {League.Grades(ti).Ovr}   " : "") + ident;
            _hud.ShowCards(head, sub, items, id =>
            {
                if (id == "next") { _rosterPage = nextPage; ShowRatingsMenu(); return; }
                if (id == "tags") { RatingTagsOn = !RatingTagsOn; ShowRatingsMenu(); return; }
                if (id == "done") { ShowPauseMenu(); return; }
            });
        }

        /// <summary>
        /// Pause (Dec 17 cleanup, Chris: simpler, better put together): one column, RESUME first. CONTROLS and GAME
        /// OPTIONS are one SETTINGS page; quitting asks first; REPORT A PROBLEM is a quiet link at the bottom.
        /// </summary>
        void ShowPauseMenu()
        {
            var items = new List<CardItem>
            {
                new CardItem("RESUME", null, "resume"),
                new CardItem("SETTINGS", null, "settings"),
                new CardItem("GAME STATS", null, "stats"),
                new CardItem("TEAM RATINGS", null, "ratings"),
                new CardItem("RESTART GAME", null, "again"),
                new CardItem(_career != null ? "QUIT TO CAREER" : "QUIT TO MAIN MENU", null, "quit"),
                new CardItem("REPORT A PROBLEM", null, "~report"),
            };
            if (_tutorial != null)
                items = new List<CardItem>
                {
                    new CardItem("RESUME", null, "resume"),
                    new CardItem("SETTINGS", null, "settings"),
                    new CardItem("RESTART LESSON", null, "again"),
                    new CardItem("ALL LESSONS", null, "tmenu"),
                    new CardItem("QUIT TO MAIN MENU", null, "quit"),
                };
            _hud.ShowList("PAUSED", _tutorial != null ? $"TUTORIAL  ·  LESSON {_tutLesson + 1}  ·  {Tutorial.Lessons[_tutLesson].Name}" : Situation(), items, id =>
            {
                if (id == "tmenu") { Leave("tmenu"); return; }
                if (id == "resume") { _paused = false; Time.timeScale = 1f; _hud.HideMenu(); return; }
                if (id == "settings") { ShowSettingsMenu(); return; }
                if (id == "stats")
                {
                    _hud.ShowGameStats("GAME STATS", Situation(), LiveMatch, new List<CardItem> { new CardItem("RESUME", null, "resume"), new CardItem("BACK", null, "back") },
                                       b => { if (b == "resume") { _paused = false; Time.timeScale = 1f; _hud.HideMenu(); } else ShowPauseMenu(); });
                    return;
                }
                if (id == "report") { Report(); return; }
                if (id == "ratings") { _rosterPage = (_m.Human >= 0 ? _m.Human : 0) * 2 + (_m.HumanOnDefense ? 1 : 0); ShowRatingsMenu(); return; }
                if (id == "again" && _tutorial != null) { Leave("again"); return; }
                if (id == "again") { ConfirmLeave("RESTART THIS GAME?", "From the opening kickoff, same teams", "again"); return; }
                if (id == "quit") { ConfirmLeave("QUIT THIS GAME?", _career != null ? "It won't count in your career" : "Back to team select", _career != null ? "career" : "menu"); return; }
            }, primaryFirst: true);
        }

        void ConfirmLeave(string head, string sub, string leaveId)
        {
            var items = new List<CardItem> { new CardItem("KEEP PLAYING", null, "back"), new CardItem("YES", null, "yes") };
            _hud.ShowList(head, sub, items, id => { if (id == "yes") Leave(leaveId); else ShowPauseMenu(); }, primaryFirst: true);
        }

        /// <summary>The post-game second line: total yards and turnovers for both teams.</summary>
        string FinalStatLine()
        {
            var a = CareerRules.BoxFor(_m.Teams[0], _m.Stats, ""); var b = CareerRules.BoxFor(_m.Teams[1], _m.Stats, "");
            string ha = _m.Teams[0].Style.Abbr, hb = _m.Teams[1].Style.Abbr;
            return $"TOTAL YARDS  {ha} {a.PassYd + a.RushYd} - {hb} {b.PassYd + b.RushYd}  ·  TURNOVERS  {ha} {a.Turnovers} - {hb} {b.Turnovers}";
        }

        /// <summary>Every setting on one page, in two groups; tapping a row changes it and saves right away.</summary>
        void ShowSettingsMenu()
        {
            Controls.ControlSettings.EnsureLoaded();
            string Pct(float v) => Mathf.RoundToInt(v * 100) + "%";
            string On(bool v) => v ? "ON" : "OFF";
            var items = new List<CardItem>
            {
                new CardItem("CONTROLS", null, null),
                new CardItem("Button layout", null, "scheme", null, Controls.ControlSettings.Scheme.ToString().ToUpperInvariant()),
                new CardItem("Assist", null, "assist", null, Controls.ControlSettings.Assist == Controls.AssistLevel.AllPro ? "ALL-PRO" : Controls.ControlSettings.Assist.ToString().ToUpperInvariant()),
                new CardItem("Button size", null, "size", null, Pct(Controls.ControlSettings.ButtonScale)),
                new CardItem("Button opacity", null, "opacity", null, Pct(Controls.ControlSettings.Opacity)),
                new CardItem("Buttons on", null, "hand", null, Controls.ControlSettings.LeftHanded ? "LEFT" : "RIGHT"),
                new CardItem("Vibration", null, "haptics", null, On(Controls.ControlSettings.HapticsOn)),
                new CardItem("Swipe moves", null, "gestures", null, On(Controls.ControlSettings.Gestures)),
                new CardItem("GAME", null, null),
                new CardItem("Instant replays", null, "replays", null, On(ReplaysOn)),
                new CardItem("Coach tips", null, "tips", null, On(Tips.On)),
                new CardItem("Pass target", null, "passtarget", null, On(PassTargetView.On)),
            };
            if (_career != null) items.Add(new CardItem("Your other unit", null, "simview", null, WatchLive ? "LIVE" : "TRACKER"));
            items.Add(new CardItem("DONE", null, "done"));
            _hud.ShowList("SETTINGS", "TAP A ROW TO CHANGE IT", items, id =>
            {
                switch (id)
                {
                    case "scheme": Controls.ControlSettings.Scheme = Controls.ControlSettings.Scheme == Controls.ControlScheme.Arcade ? Controls.ControlScheme.Classic : Controls.ControlScheme.Arcade; break;
                    case "assist": Controls.ControlSettings.Assist = (Controls.AssistLevel)(((int)Controls.ControlSettings.Assist + 1) % 3); break;
                    case "size": Controls.ControlSettings.ButtonScale = Controls.ControlSettings.ButtonScale >= 1.29f ? 0.85f : Controls.ControlSettings.ButtonScale + 0.15f; break;
                    case "opacity": Controls.ControlSettings.Opacity = Controls.ControlSettings.Opacity >= 0.84f ? 0.4f : Controls.ControlSettings.Opacity + 0.15f; break;
                    case "hand": Controls.ControlSettings.LeftHanded = !Controls.ControlSettings.LeftHanded; break;
                    case "haptics": Controls.ControlSettings.HapticsOn = !Controls.ControlSettings.HapticsOn; break;
                    case "gestures": Controls.ControlSettings.Gestures = !Controls.ControlSettings.Gestures; break;
                    case "replays": ReplaysOn = !ReplaysOn; break;
                    case "passtarget": PassTargetView.On = !PassTargetView.On; break;
                    case "simview": WatchLive = !WatchLive; break;
                    case "tips": Tips.On = !Tips.On; if (Tips.On) Tips.Reset(); break;
                    case "done": ShowPauseMenu(); return;
                }
                Controls.ControlSettings.Save();
                ApplyAssists();
                ShowSettingsMenu();
            });
        }

        /// <summary>
        /// The career game is over: your stat line and the score go into the career (grade, development points,
        /// standings, the rest of the week's games) and the save is written straight away, so quitting the app
        /// from the final screen loses nothing. A tie goes down as a loss, as in the career rules.
        /// </summary>
        GameOutcome RecordCareerGame(int us, int them)
        {
            if (_careerOutcome != null) return _careerOutcome;
            int mine = _careerGame.Home ? 0 : 1;
            var opp = _m.Teams[1 - mine].Style;
            var usBox = CareerRules.BoxFor(_m.Teams[mine], _m.Stats, _m.Teams[mine].Style.City + " " + _m.Teams[mine].Style.Name);
            var themBox = CareerRules.BoxFor(_m.Teams[1 - mine], _m.Stats, opp.City + " " + opp.Name);
            var o = _careerOutcome = CareerRules.RecordGame(_career, us, them, _m.Stats.For(_mySpot), _bigPlays, CareerSession.Today, usBox, themBox);
            CareerSession.LastOutcome = o; CareerSession.LastDrill = null;
            CareerSession.LastScore = $"{(o.Win ? "W" : "L")} {us}-{them} vs {opp.City} {opp.Name}";
            try { CareerSession.Write(); } catch (System.Exception e) { Debug.LogWarning("Career save failed: " + e.Message); }
            return o;
        }
        GameOutcome _careerOutcome;
        bool _fastForward;

        // ---------------------------------------------------------------- head-to-head

        LockstepPeer _peer;
        // what this phone has sent for this play call (the try after a touchdown is two: 1 or 2 points, then the play)
        bool _calledPlay, _calledTry, _owedPlay, _onlineOver;

        /// <summary>Is this call this phone's to make? Offline: always. Online: only for the side this phone plays, once a play.</summary>
        bool Mine(bool offense)
        {
            if (_peer == null) return true;
            if (_m.ConvPending ? _calledTry : _calledPlay) return false;
            return offense ? _m.Poss == _peer.Side : _m.Poss != _peer.Side;
        }

        string _finalHead;
        int _rematchSeen;   // 0 nothing, 1 they asked, 2 they left

        /// <summary>Leaving costs the game, so one stray tap doesn't do it.</summary>
        void ConfirmLeaveOnline() => _hud.ShowCards("LEAVE THE GAME?", "Your opponent wins by forfeit", new List<CardItem>
        {
            new CardItem("KEEP PLAYING", "Back to the game", "stay"),
            new CardItem("LEAVE", "Give up this game", "menu"),
        }, id =>
        {
            if (id != "menu") { _hud.HideMenu(); return; }
            if (_m.Phase != Phase.Final) RecordOnline(-1);
            Leave("menu");
        });

        /// <summary>A game that ended with someone leaving, for the records: 1 this phone won, -1 it lost.</summary>
        void RecordOnline(int result)
        {
            bool home = _peer.Side == 0;
            OnlineSession.Record(result, home ? _m.Score.H : _m.Score.A, home ? _m.Score.A : _m.Score.H);
        }

        /// <summary>Between the two final scores, home first: every game against this friend, or this sitting's games against a stranger.</summary>
        string SeriesChip()
        {
            var r = OnlineSession.Rival;
            if (r == null) return $"SERIES  {OnlineSession.Series[0]} - {OnlineSession.Series[1]}";
            return "ALL-TIME  " + (_peer.Side == 0 ? $"{r.W} - {r.L}" : $"{r.L} - {r.W}");
        }

        // this phone's own time in the background: past a few seconds the other phone gives up on it
        const double AwayLimit = 5, AwayMemory = 20;
        System.DateTime _awaySince, _backAt;
        double _awaySec;

        void NoteAway(bool paused)
        {
            if (paused) { _awaySince = System.DateTime.UtcNow; return; }
            if (_awaySince == default) return;
            _backAt = System.DateTime.UtcNow;
            _awaySec = (_backAt - _awaySince).TotalSeconds;
        }

        bool WasAway => _awaySec > AwayLimit && (System.DateTime.UtcNow - _backAt).TotalSeconds < AwayMemory;

        /// <summary>The final stats; the games won so far sit between the two scores (a line under the header would run into them on iPhone).</summary>
        void ShowOnlineFinal(bool left = false)
        {
            var items = left ? new List<CardItem> { new CardItem("MAIN MENU", "Back to the title screen", "menu", null, "OPPONENT LEFT") } : new List<CardItem>
            {
                new CardItem("REMATCH", _peer.TheyWantRematch ? "Your opponent is ready" : "Same teams, new game", "rematch", null, _peer.TheyWantRematch ? "THEY'RE READY" : null),
                new CardItem("MAIN MENU", "Back to the title screen", "menu"),
            };
            _hud.ShowGameStats(_finalHead, null, _m, items, id =>
            {
                if (id != "rematch") { Leave(id); return; }
                _peer.AskRematch();
                _hud.HideMenu();
                if (!_peer.RematchReady)
                    _hud.ShowCards(_finalHead, "REMATCH  ·  WAITING FOR " + OnlineSession.Them, new List<CardItem> { new CardItem("MAIN MENU", "Back to the title screen", "menu") }, Leave);
            }, SeriesChip());
        }

        /// <summary>After the final whistle: a rematch both phones asked for starts; the other phone leaving or asking shows up.</summary>
        void WatchFinal()
        {
            _peer.Pump(0);   // read only: the other phone's rematch request
            bool left = OnlineSession.Lan == null || OnlineSession.Lan.LinkClosed;
            if (!left && _peer.RematchReady) { StartRematch(); return; }
            if (left && _rematchSeen < 2)
            {
                _rematchSeen = 2;
                _hud.HideMenu();
                ShowOnlineFinal(true);   // the stats stay up; there's just no one left for a rematch
            }
            else if (_peer.TheyWantRematch && !_peer.WantRematch && _rematchSeen == 0)
            {
                _rematchSeen = 1;
                _hud.HideMenu();
                ShowOnlineFinal();
            }
        }

        bool _rematching;
        void StartRematch()
        {
            if (_rematching) return;
            _rematching = true;
            OnlineSession.Lan.Rematch();
            OnlineSession.Again();
            Time.timeScale = 1f;
            GameSetup.Online = true; GameSetup.Started = true;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
        }

        /// <summary>The other phone: waiting for it, or it's gone, or the two games disagree.</summary>
        void WatchOnline()
        {
            if (_onlineOver) { _hud.PlayClock(null); return; }
            if (_m.Phase == Phase.Final) { _hud.PlayClock(null); if (_menuShown && _finalHead != null) WatchFinal(); return; }
            var link = OnlineSession.Lan?.Link;
            // at kickoff the other phone may still be loading the stadium: give it longer
            int limit = _m.TickNo <= LockstepPeer.MaxDelay ? 1800 : 600;
            // only a player who really left loses: a dropped line, or this phone's own time in the background, isn't a win
            bool gone = link == null || link.Closed, away = WasAway && (gone || _peer.Waiting > limit);
            bool left = gone && !away && link != null && link.Error == LanMatch.LeftError;
            string why = away ? "YOU WERE AWAY TOO LONG" : left ? "YOUR OPPONENT LEFT" : _peer.DesyncTick >= 0 ? "THE TWO GAMES FELL OUT OF SYNC" : gone || _peer.Waiting > limit ? "CONNECTION LOST" : null;
            if (why != null)
            {
                _onlineOver = true;
                if (left) RecordOnline(1);
                _hud.ShowCards(left ? "YOU WIN BY FORFEIT  ·  " + OnlineSession.Them + " LEFT" : why, left ? "HEAD-TO-HEAD  ·  " + FinalStatLine() : away ? "Leaving the app ends an online game" : "This game doesn't count for either of you", new List<CardItem> { new CardItem("MAIN MENU", "Back to the title screen", "menu") }, Leave);
                return;
            }
            double clock = _m.CallClockLeft, idle = _m.IdleLeft(_peer.Side);
            bool owe = _m.Phase == Phase.PlayCall && (_m.NeedOffenseCall && Mine(true) || _m.NeedDefenseCall && Mine(false) || _m.NeedConvChoice && Mine(true));
            if (idle < 15) _hud.PlayClock("FORFEIT IN " + Mathf.CeilToInt((float)idle) + "  ·  MAKE A MOVE", true);
            else if (owe && clock >= 0) _hud.PlayClock("PLAY CLOCK  " + Mathf.CeilToInt((float)clock), clock < 6);
            else if (_m.SnapClockLeft >= 0 && _m.SnapClockLeft <= 6) _hud.PlayClock((_m.Kick == KickKind.None ? "SNAP IN  " : "KICK IN  ") + Mathf.CeilToInt((float)_m.SnapClockLeft), _m.SnapClockLeft < 3);
            else _hud.PlayClock(null);
            if (_peer.Waiting > 180) _hud.Hint("WAITING FOR " + OnlineSession.Them + "  ·  " + Mathf.Max(1, Mathf.CeilToInt((limit - _peer.Waiting) / 60f)));
            else if (_peer.Waiting > 30) _hud.Hint("WAITING FOR " + OnlineSession.Them);
            else if (_calledPlay && _m.Phase == Phase.PlayCall) _hud.Hint("WAITING FOR " + OnlineSession.Them + "'S CALL");
            else if (_m.Phase == Phase.PlayCall && !_hud.MenuOpen && !_calledTry) _hud.Hint(OnlineSession.Them + (_m.ConvPending ? " IS PICKING 1 OR 2 POINTS" : " IS CALLING A PLAY"));
        }

        // ---------------------------------------------------------------- the simmed side: highlights and the clutch stand

        int _clutchPoss = -1;
        bool _clutchOffered;

        /// <summary>
        /// The clutch stand: late in the second half of a close game, when the other unit is about to take the field,
        /// you can choose to play that series yourself. Offered once a game; skipping it simulates as usual.
        /// </summary>
        bool OfferClutch()
        {
            if (_clutchOffered || _menuShown || _hud.MenuOpen || _m.Ot.Active || _m.Half != 2) return false;
            if (_m.Clock > _m.PeriodSec * 0.35) return false;
            int me = _careerGame.Home ? 0 : 1;
            int us = me == 0 ? _m.Score.H : _m.Score.A, them = me == 0 ? _m.Score.A : _m.Score.H;
            if (System.Math.Abs(us - them) > 8) return false;
            _clutchOffered = true;
            _paused = true; Time.timeScale = 0f;
            bool theirBall = _m.Poss != me;
            string unit = theirBall ? "DEFENSE" : "OFFENSE";
            string sub = $"{(us > them ? "UP" : us < them ? "DOWN" : "TIED")} {(us == them ? "" : System.Math.Abs(us - them).ToString())}  ·  {(int)(_m.Clock / 60)}:{(int)(_m.Clock % 60):00} LEFT";
            var items = new List<CardItem>
            {
                new CardItem("PLAY THIS SERIES", theirBall ? "Take the defense and make the stop" : "Take the offense and win it", "clutch", null, "CLUTCH"),
                new CardItem("SIMULATE IT", "Watch the highlights", "sim"),
            };
            _hud.ShowCards("CLUTCH STAND  ·  " + unit, sub, items, id =>
            {
                _paused = false; Time.timeScale = 1f; _hud.HideMenu();
                if (id == "clutch") { _clutchPoss = _m.Poss; TakeOver(); _menuShown = false; _hud.Banner("CLUTCH STAND", 1.6f, "YOU HAVE THE " + unit); }
            });
            return true;
        }

        /// <summary>The clutch series is over when the ball changes hands (or the game ends): back to your own unit.</summary>
        void EndClutch()
        {
            if (_clutchPoss < 0) return;
            if (_m.Poss != _clutchPoss || _m.Phase == Phase.Final || _m.Ot.Active)
            {
                _clutchPoss = -1;
                SetUnit(CareerRules.IsDefense(_career.Player.Pos) ? 1 : 0);
            }
        }

        // ---------------------------------------------------------------- your career player is the star

        int _bigPlays;
        Challenge _liveGoal, _liveAsk;
        bool _liveGoalSaid, _liveAskSaid, _liveGoalsSet;

        /// <summary>The first time this game's statement or the coach's ask is reached, say so on the field.</summary>
        void LiveGoalToasts()
        {
            if (_career == null || _drill != null) return;
            if (!_liveGoalsSet)
            {
                _liveGoalsSet = true;
                _liveGoal = CareerStory.Week(_career)?.Goal;
                _liveAsk = CareerRules.ChallengeFor(_career.Player.Pos, _career.Games);
            }
            var line = _m.Stats.For(_mySpot);
            if (!_liveGoalSaid && _liveGoal != null && CareerRules.ChallengeMet(_liveGoal, line))
            { _liveGoalSaid = true; _hud.Toast("STATEMENT MADE  ·  " + _liveGoal.Text.ToUpperInvariant(), 2.2f); }
            else if (!_liveAskSaid && _liveAsk != null && CareerRules.ChallengeMet(_liveAsk, line))
            { _liveAskSaid = true; _hud.Toast("COACH'S ASK DELIVERED  ·  +2 SKILL POINTS", 2.2f); }
        }
        StatLine _starBefore;
        Phase _starPhase = Phase.PreSnap;

        /// <summary>A thin gold ring that stays under your career player all game, so you can always find him.</summary>
        void StarRing(Transform parent)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.name = "StarRing";
            ring.transform.SetParent(parent, false);
            ring.transform.localPosition = new Vector3(0, 0.012f, 0);
            ring.transform.localScale = new Vector3(1.75f, 0.006f, 1.75f);
            var mat = new Material(RingMaterial);
            var gold = new Color(1f, 0.78f, 0.15f, 0.85f);
            mat.color = gold;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", gold);
            var r = ring.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// Watches your player's stat line across each live play: a touchdown, turnover, sack, tackle for loss or a
        /// 20-yard gain is a big play, worth a development point on the spot (up to the game's cap).
        /// </summary>
        void TrackStar()
        {
            var ph = _m.Phase;
            if (ph == Phase.Live && _starPhase != Phase.Live) _starBefore = _m.Stats.For(_mySpot).Clone();
            else if (ph != Phase.Live && _starPhase == Phase.Live && _starBefore != null)
            {
                var (pts, label) = CareerStar.BigPlay(_career.Player.Pos, _starBefore, _m.Stats.For(_mySpot));
                if (pts > 0 && _bigPlays < CareerStar.BigPlayCap)
                {
                    _bigPlays++;
                    _hud.DevPop($"+1 DEV  ·  {label}");
                }
                _starBefore = null;
                LiveGoalToasts();
            }
            _starPhase = ph;
        }

        /// <summary>Your player's name tag rides over his head whenever the play is on screen.</summary>
        void StarTag()
        {
            bool show = _career != null && _mySpot != null && !_fastForward && _m.Phase != Phase.PlayCall && _m.Phase != Phase.Final && _m.Phase != Phase.Halftime && !_menuShown;
            int vi = -1;
            if (show) for (int i = 0; i < _m.All.Count; i++) if (_m.All[i].Spot == _mySpot) { vi = i; break; }
            if (vi < 0 || _views[vi] == null || !_views[vi].gameObject.activeSelf) { _hud.StarTag(_camera, Vector3.zero, null, false); return; }
            _hud.StarTag(_camera, _views[vi].transform.position + Vector3.up * 1.8f, CareerTeams.Tag(_career.Player), true);
        }

        /// <summary>The drill is done: its good reps become development points (once a week) and the save is written.</summary>
        int RecordDrill()
        {
            if (_drillPts >= 0) return _drillPts;
            _drillPts = CareerRules.Train(_career, _drill.Good);
            CareerSession.LastDrill = $"{CareerRules.DrillName(CareerRules.DrillFor(_career.Player.Pos))}: {_drill.Good} of {_drill.Reps} good reps, +{_drillPts}";
            try { CareerSession.Write(); } catch (System.Exception e) { Debug.LogWarning("Career save failed: " + e.Message); }
            return _drillPts;
        }

        /// <summary>A short stat line for your position, e.g. "8/12  96 YDS  1 TD".</summary>
        string CareerStatText(StatLine s)
        {
            switch (_career.Player.Pos)
            {
                case CareerPos.QB: return $"{s.Comp}/{s.Att}  {s.PassYd} YDS  {s.PassTd} TD" + (s.Int > 0 ? $"  {s.Int} INT" : "");
                case CareerPos.RB: return $"{s.Car} CAR  {s.RushYd} YDS  {s.RushTd + s.RecTd} TD";
                case CareerPos.WR: case CareerPos.TE: return $"{s.Rec} REC  {s.RecYd} YDS  {s.RecTd} TD";
                default: return $"{s.Tkl} TKL  {s.Sack} SACK  {s.DefInt} INT  {s.Pbu} PBU";
            }
        }

        void Leave(string id)
        {
            Time.timeScale = 1f;
            _leaving = true;
            if (_tape != null) ResumeStore.Clear();   // quitting a game on purpose: nothing to resume (a saved game outlives an online one, a drill or a lesson)
            if (GameSetup.Online) OnlineSession.End();
            if (id == "menu") { GameSetup.Started = false; GameSetup.Career = false; GameSetup.Practice = -1; }
            // tutorial: the next lesson, this one again, or the lesson list on the title screen
            if (id == "tnext" && _tutLesson >= 0) GameSetup.Tutorial = System.Math.Min(_tutLesson + 1, Tutorial.Lessons.Length - 1);
            if ((id == "tagain" || id == "again") && _tutLesson >= 0) GameSetup.Tutorial = _tutLesson;   // the pause menu's RESTART too
            if (id == "tmenu") { GameSetup.Started = false; GameSetup.OpenTutorial = true; }
            Tips.Suppressed = false;
            if (id == "career") { GameSetup.Started = false; GameSetup.Drill = false; CareerSession.OpenHub = true; }
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
        }

        bool _turboHinted, _savedThisCall;
        /// <summary>
        /// The held ball follows the carrier's real hands (tucked in the right arm, or both hands for a passer), so it
        /// goes down with him in a tackle or a dive instead of hanging at running height where the sim keeps it.
        /// </summary>
        void BallInHands()
        {
            var h = _m.Ball.Holder;
            if (h == null || _m.PitchU >= 0 || _xferT < 0.18f) return;
            int i = _m.All.IndexOf(h);
            if (i < 0 || _views[i] == null || _views[i].Rig == null) return;
            var r = _views[i].Rig;
            if (r.ForearmR == null || r.ForearmL == null) return;
            Vector3 handR = r.ForearmR.position + r.ForearmR.rotation * new Vector3(0f, -0.27f, 0f);
            Vector3 handL = r.ForearmL.position + r.ForearmL.rotation * new Vector3(0f, -0.27f, 0f);
            bool passer = (h == _m.QB && !_m.Thrown && !_m.Handed && !_m.Scramble) || h.IsAct(Act.Catch)   // a fresh catch: still in both hands
                          || (_m.Kick == KickKind.Punt && h == _m.Kicker && !_m.Kicked);                      // the punter holds it out in front
            // hit with the ball in both hands, he pulls it in under his right arm: held between the hands it would hang in the air as they fly apart
            if (passer && (h.B.Down || h.WrapBy != null || _m.Phase != Phase.Live && _m.Phase != Phase.PreSnap || _contacts.OnTurf(i))) passer = false;
            if (_heldBy != i) { _heldBy = i; _tuck = _crook = passer ? 0f : 1f; }
            _tuck = Mathf.MoveTowards(_tuck, passer ? 0f : 1f, Time.deltaTime / 0.07f);
            _crook = passer ? 0f : Mathf.MoveTowards(_crook, 1f, Time.deltaTime / 0.4f);   // in his hand first, then down into the crook of the arm
            Vector3 both = (handL + handR) * 0.5f + r.Torso.forward * 0.04f;
            Quaternion bothRot = Quaternion.LookRotation(r.Torso.forward, r.Torso.up) * Quaternion.Euler(-20f, 0f, 0f);
            ContactIK.Tucked(r, Mathf.SmoothStep(0f, 1f, _crook), out var tuckAt, out var tuckRot);
            Vector3 pos = Vector3.Lerp(both, tuckAt, _tuck);
            Quaternion rot = Quaternion.Slerp(bothRot, tuckRot, _tuck);
            _ball.Attach(pos, rot, 1f);
        }

        Sim.Matches.Player _xferHolder; Vector3 _xferFrom, _lastBp; float _xferT = 9f;
        bool _dying, _looseLast; Vector3 _freeAt, _freeV, _dieAt, _dieV; float _dieTurn;
        int _heldBy = -1; float _tuck, _crook;

        /// <summary>Footsteps from the run animation: the ball carrier and the nearest man chasing him only.</summary>
        void Footsteps()
        {
            var car = _m.Phase == Phase.Live ? _m.Ball.Holder : null;
            Sim.Matches.Player chaser = null; double best = 1e9;
            if (car != null)
                foreach (var p in _m.All)
                {
                    if (p.Offense == car.Offense || p.B.Down) continue;
                    double dx = p.B.X - car.B.X, dz = p.B.Z - car.B.Z, d = dx * dx + dz * dz;
                    if (d < best) { best = d; chaser = p; }
                }
            if (best > 15 * 15) chaser = null;
            for (int i = 0; i < _m.All.Count; i++)
            {
                int n = _views[i].TakeSteps();
                if (n == 0) continue;
                var p = _m.All[i];
                if (p == car) _audio.PlayFootstep(true);
                else if (p == chaser) _audio.PlayFootstep(false);
            }
        }

        void UpdateControlsMode()
        {
            ControlMode mode = ControlMode.Hidden;
            if (_m.Human >= 0 && !_hud.MenuOpen && !Replaying && !_cutting)
            {
                if (_m.Phase == Phase.PreSnap)
                    mode = _m.HumanKicks ? ControlMode.Kick : _m.Kick == KickKind.Kickoff ? ControlMode.Hidden : _m.HumanOnOffense ? ControlMode.PreSnapOffense : ControlMode.PreSnapDefense;
                else if (_m.Phase == Phase.Live && _m.Ctrl != null)
                {
                    var c = _m.Ctrl;
                    var car = _m.Ball.Holder;
                    var fl = _m.Ball.Fl;
                    bool pass = fl != null && !fl.Kick && !fl.Snap && !fl.Away;
                    if (c == car)
                        mode = c == _m.QB && !_m.Thrown && !_m.Scramble && _m.Play.Type == PlayType.Pass ? ControlMode.Quarterback
                             : c == _m.QB ? ControlMode.QbRunner : ControlMode.Carrier;   // a QB on the move: SLIDE instead of SPIN
                    else if (_m.Kick == KickKind.Punt && c == _m.Returner && !c.Offense && fl != null && fl.Kick && !_m.FairCatchCalled) mode = ControlMode.Returner;   // FAIR CATCH is yours to call, or SWITCH to a blocker
                    else if (pass && c.Offense && c == fl.Tgt) mode = ControlMode.Receiver;            // pick how to catch it
                    else if (pass && !c.Offense) mode = ControlMode.DefenseBallInAir;                   // swat it or go for the pick
                    else if (car != null && car.Offense != c.Offense) mode = ControlMode.Defense;   // tackle the man with the ball
                    else if (car != null && car != c && !car.B.Down && (!c.Offense || _m.Kick == KickKind.Kickoff)) mode = ControlMode.Blocker;   // a pick or a return: block, or TAKE BALL
                    else if (car == null && _m.Kicked && (_m.Kick == KickKind.Kickoff ? !c.Offense || fl != null && fl.Kick : _m.Kick == KickKind.Punt && (c.Offense || fl != null && fl.Kick))) mode = ControlMode.Coverage;   // covering the kick, or on the return team: SWITCH
                    else if (c.Offense && c != _m.QB && car == _m.QB && !_m.Thrown && _m.Play.Type == PlayType.Pass && _m.Kick == KickKind.None) mode = ControlMode.Route;   // call for the ball
                    else mode = c.Offense ? ControlMode.OffenseNoBall : ControlMode.Defense;
                }
            }
            bool aud = AudibleAllowed;
            if (mode != _ctl.Mode || aud != _ctl.AudibleOn)
            {
                _ctl.AudibleOn = aud;
                if (_ctl.Mode == ControlMode.Kick && mode != ControlMode.Kick) _hud.HideTip();   // the KICK tip was left over the camera swing
                _ctl.SetMode(mode);
                _ctl.KickLineUp = _m.Kick == KickKind.FieldGoal;
                // you line a field goal up yourself (the camera is behind the kicker, so screen right is the sim's +x)
                if (mode == ControlMode.Kick) _ctl.StartKickLine((float)_m.StraightKickAim);
                CoachTip(mode);
                // the first few times he has the ball or is chasing it, say how turbo works
                if ((mode == ControlMode.Carrier || mode == ControlMode.Defense) && !_turboHinted)
                {
                    int seen = PlayerPrefs.GetInt("hint.turbo", 0);
                    if (seen < 3)
                    {
                        _turboHinted = true; PlayerPrefs.SetInt("hint.turbo", seen + 1);
                        _hud.Toast(Controls.ControlSettings.Scheme == Controls.ControlScheme.Arcade
                            ? "TURBO: PUSH THE STICK ALL THE WAY OUT" : "TURBO: HOLD THE TURBO BUTTON", 2.4f);
                    }
                }
            }
            _ctl.TurboEnergy = _m.Ctrl != null ? (float)_m.Ctrl.B.TurboEnergy : 1f;
            _ctl.TurboActive = _m.Ctrl != null && _m.Ctrl.B.TurboOn;
            _ctl.TurboGassed = _m.Ctrl != null && _m.Ctrl.B.TurboGassed;
            _ctl.SetBallInAir(_m.Phase == Phase.Live && _m.Ball.Fl != null);
            UpdateTackleRing();
        }

        // ------------------------------------------------------------ defense helpers

        /// <summary>Tap-to-select: the defender whose body (feet to chest) is nearest the screen point, within radiusPx.</summary>
        int DefenderAt(Vector2 screen, float radiusPx)
        {
            if (_camera == null || _m == null) return -1;
            int best = -1; float bd = radiusPx;
            for (int i = 0; i < _m.All.Count; i++)
            {
                var p = _m.All[i];
                if (p.Offense || _views[i] == null || !_views[i].gameObject.activeSelf) continue;
                var pos = _views[i].transform.position;
                for (int k = 0; k < 3; k++)
                {
                    var sp = _camera.WorldToScreenPoint(pos + Vector3.up * (0.2f + 0.6f * k));
                    if (sp.z <= 0) continue;
                    float d = Vector2.Distance(screen, sp);
                    if (d < bd) { bd = d; best = p.Slot; }
                }
            }
            return best;
        }

        Transform _tackleRing;
        Material _tackleRingMat;

        Transform MakeTackleRing()
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.name = "TackleRing";
            ring.transform.SetParent(transform, false);
            _tackleRingMat = new Material(RingMaterial);
            var r = ring.GetComponent<MeshRenderer>();
            r.sharedMaterial = _tackleRingMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.SetActive(false);
            return ring.transform;
        }

        /// <summary>
        /// On defense, a ring under the ball carrier tells you when TACKLE will land: green inside wrap-up range,
        /// yellow inside dive range (he's running away from you), white when you're closing in.
        /// </summary>
        void UpdateTackleRing()
        {
            if (_tackleRing == null) return;
            var c = _m.Ctrl; var car = _m.Ball.Holder;
            bool show = _m.Phase == Phase.Live && _m.HumanOnDefense && c != null && car != null && car.Offense != c.Offense && !c.B.Down && !car.B.Down && !_fastForward;
            double k = show ? System.Math.Sqrt((c.B.X - car.B.X) * (c.B.X - car.B.X) + (c.B.Z - car.B.Z) * (c.B.Z - car.B.Z)) : 99;
            show &= k < 7;
            if (_tackleRing.gameObject.activeSelf != show) _tackleRing.gameObject.SetActive(show);
            if (!show) return;
            int vi = _m.All.IndexOf(car);
            if (vi >= 0 && _views[vi] != null) _tackleRing.position = new Vector3(_views[vi].transform.position.x, 0.015f, _views[vi].transform.position.z);
            Color col = k < _m.HumanWrapReach ? new Color(0.3f, 1f, 0.4f, 0.9f) : k < 3.3 ? new Color(1f, 0.85f, 0.2f, 0.85f) : new Color(1f, 1f, 1f, 0.45f);
            if (c.TackleCd > 0 || c.Lunge || c.IsAct(Sim.Matches.Act.Stumble)) col = new Color(1f, 0.35f, 0.3f, 0.6f);
            _tackleRingMat.color = col;
            if (_tackleRingMat.HasProperty("_BaseColor")) _tackleRingMat.SetColor("_BaseColor", col);
            // the ring is drawn at wrap-up reach, so its edge is where the tackle starts
            float d = (float)(_m.HumanWrapReach * 2) * Y * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 9f));
            _tackleRing.localScale = new Vector3(d, 0.004f, d);
        }

        // ------------------------------------------------------------ props

        Transform _tee;

        Transform Line(string name, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3((float)Field.HalfWidth * 2 * Y, 0.25f * Y, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return q.transform;
        }

        BallView MakeBall()
        {
            var go = new GameObject("Football");
            go.transform.SetParent(transform, false);
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(mesh.GetComponent<Collider>());
            mesh.transform.SetParent(go.transform, false);
            mesh.transform.localScale = new Vector3(0.17f, 0.17f, 0.28f); // regulation ball: about 28 cm long
            mesh.GetComponent<MeshRenderer>().sharedMaterial = BallMaterial;
            var shadow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(shadow.GetComponent<Collider>());
            shadow.name = "BallShadow";
            shadow.transform.SetParent(transform, false);
            var sr = shadow.GetComponent<MeshRenderer>();
            sr.sharedMaterial = WallMaterial;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var v = go.AddComponent<BallView>();
            v.Shadow = shadow.transform;
            return v;
        }

        Pose PoseOf(Sim.Matches.Player p, out float t, out int dir)
        {
            t = p.ActDur > 0 ? Mathf.Clamp01(1f - (float)(p.ActT / p.ActDur)) : 0f;
            dir = p.ActDir;
            if (_celeT > 0 && _m.Phase != Phase.Live && _m.Phase != Phase.PreSnap)
            {
                int side = _asWas && _drawnPoss != _m.Poss ? 1 - p.TeamIdx : p.TeamIdx;   // the men still out there are the last play's
                if (side == _celeTeam) return Pose.Celebrate;
                if (!p.B.Down && ((p.Slot * 37 + p.TeamIdx * 11) % 5) < 3) return Pose.Dejected;
            }
            // the bodies were cleared away (a replay ran): between plays nobody is still lying there
            if (p.B.Down) return _contacts.Cleared && _m.Phase != Phase.Live && _m.Phase != Phase.Dead ? Pose.Normal : Pose.Down;
            if (_m.Phase == Phase.PreSnap) return p.Act == Act.Hold ? Pose.Hold : Pose.Stance;
            bool on = p.ActT > 0;
            switch (p.Act)
            {
                case Act.Stance: return Pose.Stance;
                case Act.Throw: if (on) return Pose.Throw; break;
                case Act.Catch: if (on) return Pose.Catch; break;
                case Act.Tackle: if (on) return Pose.Lunge; break;
                case Act.Dive: if (on) return Pose.Dive; break;
                case Act.Juke: if (on) return Pose.Juke; break;
                case Act.Spin: if (on) return Pose.Spin; break;
                case Act.Fake: if (on) return Pose.Fake; break;
                case Act.Pitch: if (on) return Pose.Pitch; break;
                case Act.Kick: if (on) return Pose.Kick; break;
                case Act.Hold: if (on) return Pose.Hold; break;
                case Act.Slide: if (on) return Pose.Slide; break;
                case Act.Kneel: if (on) return Pose.Hold; break;           // a knee in the end zone: the holder's kneel
                case Act.CarrierDive: if (on) return Pose.Dive; break;     // the carrier's dive for the line
                case Act.Wrap: if (on && p.Wrapping != null) return Pose.Block; break;   // the tackler upright, driving; the runner keeps churning
            }
            if (p.Eng != null) return Pose.Block;
            // reach for the ball as it arrives: the target, and any defender close to where it comes down
            var f = _m.Ball.Fl;
            if (f != null && f.T - f.t < 0.4)
            {
                double dx = p.B.X - f.Ex, dz = p.B.Z - f.Ez;
                if (p == f.Tgt || dx * dx + dz * dz < 4) return Pose.Catch;
            }
            return Pose.Normal;
        }

        static Color ToColor(uint rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
