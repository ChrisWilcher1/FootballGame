using System.Collections.Generic;
using FootballGame.Presentation.BallViews;
using FootballGame.Presentation.CameraRig;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Players;
using FootballGame.Sim.Rules;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Plays a 7-on-7 game against the CPU. The C# match simulation decides everything at 60 Hz; this script
    /// feeds it the touch controls, draws the players and ball between ticks, points the camera behind the
    /// offense, and drives the HUD and play calling. The simulation works in the offense's frame (attacking +z);
    /// the home team attacks +Z in the world, so the away team's plays are drawn mirrored.
    /// </summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        [Header("Materials (assigned by FootballGame > Setup Project)")]
        public Material FieldMaterial, LineMaterial, EndZoneMaterial;
        public Material HomeMaterial, AwayMaterial, BallMaterial, LosMaterial, FirstDownMaterial, RingMaterial;
        public Material StandsMaterial, WallMaterial;

        [Header("Game")]
        public uint Seed = 0;
        public Difficulty Difficulty = Difficulty.Pro;
        [Tooltip("Run CPU vs CPU (attract mode / soak test).")]
        public bool CpuOnly;

        const float Y = PlayerView.YardsToMeters;

        Match _m;
        SimClock _clock;
        MatchControls _ctl;
        MatchHud _hud;
        BroadcastCamera _cam;
        Camera _camera;
        readonly List<MatchPlayerView> _views = new List<MatchPlayerView>();
        readonly List<MeshRenderer[]> _renderers = new List<MeshRenderer[]>();
        BallView _ball;
        Transform _focus, _los, _fd;
        int _drawnPoss = -1;
        Phase _lastPhase = Phase.Final;
        bool _menuShown;

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
        }

        void Start()
        {
            uint seed = Seed != 0 ? Seed : (uint)System.Environment.TickCount;
            var home = RosterFactory.Make("Home", "Home", "HOME", 0x1E4FA0, 0xF2F2F2, 80, seed ^ 0x51u);
            var away = RosterFactory.Make("Away", "Away", "AWAY", 0xB3262C, 0xF2F2F2, 77, seed ^ 0xA7u);
            _m = new Match(home, away, seed, Difficulty, CpuOnly ? -1 : 0);
            _clock = new SimClock();

            FieldBuilder.Build(transform, FieldMaterial, LineMaterial, EndZoneMaterial);
            StadiumBuilder.Build(transform, StandsMaterial, WallMaterial, LineMaterial);
            _los = Line("LineOfScrimmage", LosMaterial);
            _fd = Line("FirstDownLine", FirstDownMaterial);

            foreach (var p in _m.All)
            {
                var go = PlayerPlaceholder.Create(p.Offense ? "Off" + p.Slot : "Def" + p.Slot, HomeMaterial);
                go.transform.SetParent(transform, false);
                var v = go.AddComponent<MatchPlayerView>();
                v.Visual = go.transform.Find("Body");
                // put the facing marker on the body so it leans and falls with it
                var nose = go.transform.Find("Facing");
                if (nose != null && v.Visual != null) nose.SetParent(v.Visual, true);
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
                _views.Add(v);
                _renderers.Add(go.GetComponentsInChildren<MeshRenderer>());
            }
            _ball = MakeBall();
            _focus = new GameObject("CameraFocus").transform;
            _focus.SetParent(transform, false);

            _camera = Camera.main;
            if (_camera != null)
            {
                _cam = _camera.GetComponent<BroadcastCamera>();
                if (_cam == null) _cam = _camera.gameObject.AddComponent<BroadcastCamera>();
                _cam.Target = _focus;
            }
            _ctl = gameObject.AddComponent<MatchControls>();
            _hud = gameObject.AddComponent<MatchHud>();
            PushAll(true);
        }

        void Update()
        {
            // menus first: play calling pauses nothing in the sim (the play clock is not running)
            UpdateMenus();

            var presses = _ctl.Consume();
            int n = _clock.Accumulate(Time.deltaTime);
            for (int i = 0; i < n; i++)
            {
                var input = BuildInput(i == 0 ? presses : default);
                _m.Tick(input, SimClock.Dt);
                _clock.Advance();
                HandleEvents();
                PushAll(false);
            }
            float a = (float)_clock.Alpha;
            foreach (var v in _views) v.Draw(a);
            _ball.Draw(a);
            UpdateHud();
            UpdateControlsMode();
        }

        MatchInput BuildInput(ControlPresses p)
        {
            var s = _ctl.Stick;
            return new MatchInput
            {
                MoveX = s.x, MoveZ = s.y, Turbo = _ctl.Turbo,
                PassX = p.Pass1, PassZ = p.Pass2, PassRB = p.Pass3,
                Action = p.Action, Spin = p.Spin, Switch = p.Switch, Snap = p.Snap
            };
        }

        // ------------------------------------------------------------ drawing

        Vector3 World(double x, double z, double y = 0)
        {
            bool mirror = _m.Poss == 1;
            return new Vector3((float)(mirror ? -x : x) * Y, (float)y * Y, (float)(mirror ? 100 - z : z) * Y);
        }

        float Yaw(double face) => (float)(face * Mathf.Rad2Deg) + (_m.Poss == 1 ? 180f : 0f);

        void PushAll(bool snap)
        {
            bool possChanged = _drawnPoss != _m.Poss;
            if (possChanged)
            {
                _drawnPoss = _m.Poss;
                for (int i = 0; i < _m.All.Count; i++)
                {
                    var mat = _m.All[i].TeamIdx == 0 ? HomeMaterial : AwayMaterial;
                    foreach (var r in _renderers[i]) if (r.name != "YouRing") r.sharedMaterial = mat;
                }
            }
            for (int i = 0; i < _m.All.Count; i++)
            {
                var p = _m.All[i];
                var b = p.B;
                float lean = p.Lunge ? 35f : p.IsAct(Act.Juke) ? 8f : 0f;
                _views[i].Push(World(b.X, b.Z), Yaw(b.Face), (float)b.Gait, b.Down, lean);
                _views[i].SetControlled(p == _m.Ctrl && _m.Human >= 0 && _m.Phase != Phase.PlayCall);
                if (snap || possChanged) _views[i].Snap();
            }
            var bs = _m.Ball;
            Quaternion rot = Quaternion.Euler((float)(bs.RotX * Mathf.Rad2Deg), Yaw(bs.RotY), (float)(bs.RotZ * Mathf.Rad2Deg));
            Vector3 bp;
            if (bs.Holder != null)
            {
                var h = bs.Holder.B;
                bp = World(h.X + System.Math.Sin(h.Face) * 0.35 + System.Math.Cos(h.Face) * 0.25, h.Z + System.Math.Cos(h.Face) * 0.35 - System.Math.Sin(h.Face) * 0.25, 1.15);
                rot = Quaternion.Euler(-20f, Yaw(h.Face), 0f);
            }
            else bp = World(bs.X, bs.Z, bs.Y);
            _ball.Push(bp, rot);
            if (snap || possChanged) _ball.Snap();

            _los.position = World(0, _m.Los) + Vector3.up * 0.012f;
            _fd.position = World(0, _m.FirstDown) + Vector3.up * 0.011f;
            _fd.gameObject.SetActive(_m.FirstDown < 100 && _m.Conv == ConvType.None);

            if (_cam != null)
            {
                Vector3 f;
                if (_m.Phase == Phase.PlayCall || _m.Phase == Phase.PreSnap) f = World(_m.Bx, _m.Los - 4);
                else if (bs.Holder != null) f = World(bs.Holder.B.X, bs.Holder.B.Z);
                else f = World(bs.X, bs.Z);
                _focus.position = f;
                _cam.Yaw = _m.Poss == 1 ? 180f : 0f;
                if (possChanged || (_m.Phase == Phase.PreSnap && _lastPhase != Phase.PreSnap)) _cam.Cut();
            }
            _lastPhase = _m.Phase;
        }

        // ------------------------------------------------------------ HUD, events, menus

        void HandleEvents()
        {
            foreach (var e in _m.Events)
            {
                switch (e.Kind)
                {
                    case EvKind.Big: case EvKind.Score: case EvKind.Turnover: _hud.Banner(e.Text); break;
                    case EvKind.FirstDown: _hud.Banner(e.Text, 1.2f); break;
                    case EvKind.Toast: case EvKind.Hit: _hud.Toast(e.Text); break;
                    case EvKind.Catch: if (e.Text != "CAUGHT") _hud.Toast(e.Text); break;
                }
            }
            _m.Events.Clear();
        }

        void UpdateHud()
        {
            var h = _m.Teams[0]; var aw = _m.Teams[1];
            string clock = _m.Ot.Active ? "OT" : $"{(int)(_m.Clock / 60)}:{(int)(_m.Clock % 60):00}  {(_m.Half == 1 ? "1ST" : "2ND")}";
            _hud.SetScore(h.Abbr, aw.Abbr, ToColor(h.Primary), ToColor(aw.Primary), _m.Score.H, _m.Score.A, _m.Poss, _m.DownText() + "  ·  " + _m.SpotText(), clock);
            bool showResult = _m.Phase == Phase.Dead || _m.Phase == Phase.PlayCall;
            _hud.Result(showResult ? _m.ResultText : "");

            // receiver markers while the human QB can throw
            bool qbMode = _m.HumanOnOffense && (_m.Phase == Phase.PreSnap || (_m.Phase == Phase.Live && _m.Ball.Holder == _m.QB && !_m.Thrown && !_m.Scramble)) && _m.Play != null && _m.Play.Type == PlayType.Pass;
            var recv = new[] { _m.O(OffRole.X), _m.O(OffRole.Z), _m.O(OffRole.RB) };
            for (int i = 0; i < 3; i++)
            {
                int vi = _m.All.IndexOf(recv[i]);
                _hud.Marker(i, _camera, _views[vi].transform.position + Vector3.up * 2.4f, qbMode);
            }
            string hint = "";
            if (_m.Phase == Phase.PreSnap) hint = _m.HumanOnOffense ? "TAP SNAP · THEN TAP A RECEIVER TO THROW" : "SWITCH TO PICK YOUR DEFENDER";
            else if (_m.Phase == Phase.Live && _m.HumanOnDefense && _m.Ball.Holder != null && _m.Ball.Holder.Offense) hint = "GET CLOSE · TAP TACKLE";
            _hud.Hint(hint);
        }

        void UpdateMenus()
        {
            if (_m.Phase == Phase.Final)
            {
                if (!_menuShown)
                {
                    _menuShown = true;
                    var items = new List<(string, string, string)> { ("PLAY AGAIN", $"FINAL {_m.Score.H}-{_m.Score.A}", "again") };
                    _hud.ShowMenu(_m.Score.H > _m.Score.A ? "YOU WIN" : _m.Score.H < _m.Score.A ? "YOU LOSE" : "FINAL", items, _ => UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name));
                }
                return;
            }
            if (_m.NeedConvChoice)
            {
                if (!_menuShown)
                {
                    _menuShown = true;
                    _hud.ShowMenu("TOUCHDOWN! GO FOR...", new List<(string, string, string)> { ("1 POINT", "One play from the 3", "1"), ("2 POINTS", "One play from the 10", "2") },
                        id => { _m.ChooseConversion(id == "2"); _menuShown = false; _hud.HideMenu(); });
                }
                return;
            }
            if (_m.NeedOffenseCall)
            {
                if (!_menuShown)
                {
                    _menuShown = true;
                    var items = new List<(string, string, string)>();
                    foreach (var p in Playbook.Plays) items.Add((p.Name, p.Desc, p.Id));
                    _hud.ShowMenu("OFFENSE · " + _m.DownText() + " · " + _m.SpotText(), items, id => { _m.ChooseOffense(id); _menuShown = false; _hud.HideMenu(); });
                }
                return;
            }
            if (_m.NeedDefenseCall)
            {
                if (!_menuShown)
                {
                    _menuShown = true;
                    var items = new List<(string, string, string)>();
                    foreach (var c in DefenseCalls.Calls) items.Add((c.Name, c.Desc, c.Id));
                    _hud.ShowMenu("DEFENSE · " + _m.DownText() + " · " + _m.SpotText(), items, id => { _m.ChooseDefense(id); _menuShown = false; _hud.HideMenu(); });
                }
                return;
            }
            if (_menuShown) { _menuShown = false; _hud.HideMenu(); }
        }

        void UpdateControlsMode()
        {
            ControlMode mode = ControlMode.Hidden;
            if (_m.Human >= 0 && !_hud.MenuOpen)
            {
                if (_m.Phase == Phase.PreSnap) mode = _m.HumanOnOffense ? ControlMode.PreSnapOffense : ControlMode.PreSnapDefense;
                else if (_m.Phase == Phase.Live && _m.Ctrl != null)
                {
                    var c = _m.Ctrl;
                    var car = _m.Ball.Holder;
                    if (c == car)
                        mode = c == _m.QB && !_m.Thrown && !_m.Scramble && _m.Play.Type == PlayType.Pass ? ControlMode.Quarterback : ControlMode.Carrier;
                    else if (car != null && car.Offense != c.Offense) mode = ControlMode.Defense;   // tackle the man with the ball
                    else mode = c.Offense ? ControlMode.OffenseNoBall : ControlMode.Defense;
                }
            }
            if (mode != _ctl.Mode) _ctl.SetMode(mode);
        }

        // ------------------------------------------------------------ props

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

        static Color ToColor(uint rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
