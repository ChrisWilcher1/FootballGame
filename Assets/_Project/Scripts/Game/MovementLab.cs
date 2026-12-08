using System.Collections.Generic;
using FootballGame.Presentation.CameraRig;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Contact;
using FootballGame.Sim.Core;
using FootballGame.Sim.Movement;
using FootballGame.Sim.Players;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Movement lab: you run a ball carrier with the touch stick and turbo while three CPU defenders take
    /// pursuit angles at you. It exists to tune and judge acceleration, cuts, turning and turbo on a real phone
    /// before any football rules are added. Everything that moves is decided by the C# simulation at 60 Hz;
    /// this script only feeds it input and draws it.
    /// </summary>
    public sealed class MovementLab : MonoBehaviour
    {
        [Header("Materials (assigned by FootballGame > Setup Project)")]
        public Material FieldMaterial;
        public Material LineMaterial;
        public Material EndZoneMaterial;
        public Material OffenseMaterial;
        public Material DefenseMaterial;

        [Header("Lab")]
        public uint Seed = 20261208;
        public int Defenders = 3;
        public bool ShowReadout = true;

        private SimClock _clock;
        private SimRandom _rng;
        private MovementSystem _move;
        private readonly List<Body> _bodies = new List<Body>();
        private readonly List<PlayerView> _views = new List<PlayerView>();
        private Body _you;
        private TouchControls _controls;
        private Text _readout;
        private double _tagTimer = -1;
        private int _tags;
        private float _fpsSmooth = 60f, _worstFrame;
        private float _worstReset;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
        }

        private void Start()
        {
            _clock = new SimClock();
            _rng = new SimRandom(Seed);
            _move = new MovementSystem(new AttributeModel());
            _controls = gameObject.AddComponent<TouchControls>();

            FieldBuilder.Build(transform, FieldMaterial, LineMaterial, EndZoneMaterial);

            _you = AddBody(0, Ratings(Rating.SPD, 88, Rating.ACL, 88, Rating.AGI, 86, Rating.STR, 72, Rating.CAR, 80, Rating.BTK, 80, Rating.VIS, 78, Rating.AWR, 72), OffenseMaterial, "You (RB)");
            for (int i = 0; i < Defenders; i++)
            {
                var r = i == 0 ? Ratings(Rating.SPD, 88, Rating.AGI, 88, Rating.MCV, 76, Rating.ZCV, 72, Rating.AWR, 72, Rating.TAK, 60)
                      : i == 1 ? Ratings(Rating.SPD, 80, Rating.ACL, 82, Rating.AGI, 76, Rating.STR, 76, Rating.TAK, 84, Rating.AWR, 76)
                      : Ratings(Rating.SPD, 85, Rating.AGI, 82, Rating.ZCV, 76, Rating.MCV, 62, Rating.AWR, 76, Rating.TAK, 76);
                AddBody(1, r, DefenseMaterial, i == 0 ? "CB" : i == 1 ? "LB" : "S");
            }
            ResetRep();

            var cam = Camera.main;
            if (cam != null)
            {
                var rig = cam.GetComponent<BroadcastCamera>();
                if (rig == null) rig = cam.gameObject.AddComponent<BroadcastCamera>();
                rig.Target = _views[0].transform;
            }
            if (ShowReadout) BuildReadout();
        }

        private static Athlete Ratings(params object[] kv)
        {
            var a = new Athlete();
            for (int i = 0; i < kv.Length; i += 2) a.Ratings.Set((Rating)kv[i], System.Convert.ToDouble(kv[i + 1]));
            return a;
        }

        private Body AddBody(int team, Athlete a, Material mat, string label)
        {
            var b = new Body { Id = _bodies.Count, Team = team, Athlete = a };
            _move.RefreshCaps(b);
            _bodies.Add(b);
            var go = PlayerPlaceholder.Create(label, mat);
            go.transform.SetParent(transform, false);
            var v = go.AddComponent<PlayerView>();
            v.Bind(b);
            _views.Add(v);
            return b;
        }

        private void ResetRep()
        {
            _you.X = 0; _you.Z = 25; _you.Vx = _you.Vz = 0; _you.Face = 0;
            for (int i = 1; i < _bodies.Count; i++)
            {
                var d = _bodies[i];
                d.X = _rng.Range(-15, 15);
                d.Z = _rng.Range(40, 55);
                d.Vx = d.Vz = 0;
                d.Face = System.Math.PI;
                d.Down = false;
            }
            foreach (var b in _bodies) _move.ResetForSnap(b);
            _you.Carrying = true;
            foreach (var v in _views) { v.Capture(); v.Capture(); }
        }

        private void Update()
        {
            int n = _clock.Accumulate(Time.deltaTime);
            for (int i = 0; i < n; i++) { Step(SimClock.Dt); _clock.Advance(); foreach (var v in _views) v.Capture(); }
            float alpha = (float)_clock.Alpha;
            foreach (var v in _views) v.Draw(alpha);
            UpdateReadout();
        }

        private void Step(double dt)
        {
            if (_tagTimer >= 0)
            {
                _tagTimer -= dt;
                foreach (var b in _bodies) _move.Drive(b, 0, 0, dt);
                _move.Integrate(_bodies, dt);
                if (_tagTimer < 0) ResetRep();
                return;
            }

            // you: the stick asks for a velocity up to your top speed
            Vector2 s = _controls.Stick;
            double top = _you.Caps.Top * Attr.Config.CarryMult;
            _move.UpdateTurbo(_you, _controls.Turbo, true, dt);
            UpdateBreakaway();
            _move.Drive(_you, s.x * top, s.y * top, dt);

            // CPU defenders: take a pursuit angle, turbo when closing inside 14 yards
            for (int i = 1; i < _bodies.Count; i++)
            {
                var d = _bodies[i];
                var p = ContactMath.InterceptPoint(_you.X, _you.Z, _you.Vx, _you.Vz, d.X, d.Z, d.Caps.Top, 1.6);
                bool close = SimMath.Hypot(_you.X - d.X, _you.Z - d.Z) < 14;
                _move.UpdateTurbo(d, close, false, dt);
                _move.MoveToward(d, p.X, p.Z, d.Caps.Top, dt);
            }

            _move.Separate(_bodies);
            _move.Integrate(_bodies, dt);

            for (int i = 1; i < _bodies.Count; i++)
            {
                if (SimMath.Hypot(_you.X - _bodies[i].X, _you.Z - _bodies[i].Z) < 0.95)
                {
                    _tags++;
                    _tagTimer = 1.2;
                    break;
                }
            }
            if (_you.Z > 100 || System.Math.Abs(_you.X) > Field.HalfWidth) _tagTimer = 0.8;
        }

        private AttributeModel Attr => _move.Attr;

        private void UpdateBreakaway()
        {
            bool open = true;
            for (int i = 1; i < _bodies.Count; i++) if (!_bodies[i].Down && _bodies[i].Z - _you.Z > -0.5) { open = false; break; }
            _you.Breakaway = open;
        }

        // ---------- frame-rate and movement readout (same idea as the JavaScript build's SHOW FRAME RATE) ----------
        private void BuildReadout()
        {
            var go = new GameObject("Readout", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 90;
            _readout = new GameObject("Text", typeof(Text)).GetComponent<Text>();
            _readout.transform.SetParent(go.transform, false);
            _readout.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _readout.fontSize = Mathf.RoundToInt(Screen.height * 0.028f);
            _readout.color = Color.white;
            var rt = _readout.rectTransform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(Screen.height * 0.03f, -Screen.height * 0.03f);
            rt.sizeDelta = new Vector2(Screen.width * 0.6f, Screen.height * 0.3f);
        }

        private void UpdateReadout()
        {
            if (_readout == null) return;
            float dt = Time.unscaledDeltaTime;
            _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / Mathf.Max(dt, 1e-4f), 0.05f);
            _worstFrame = Mathf.Max(_worstFrame, dt * 1000f);
            _worstReset += dt;
            if (_worstReset > 1f) { _worstReset = 0; _worstFrame = dt * 1000f; }
            double mph = _you.Speed * 3600.0 / 1760.0;
            _readout.text = $"{_fpsSmooth:0} fps  worst {_worstFrame:0} ms\n" +
                            $"speed {_you.Speed:0.0} yd/s ({mph:0} mph)  turbo {(_you.TurboEnergy * 100):0}%{(_you.TurboOn ? " ON" : "")}{(_you.Breakaway ? "  BREAKAWAY" : "")}\n" +
                            $"tagged {_tags}{(_tagTimer >= 0 ? "  - TAGGED, resetting" : "")}";
        }
    }
}
