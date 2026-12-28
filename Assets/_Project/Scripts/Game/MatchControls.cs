using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using FootballGame.Game.Controls;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace FootballGame.Game
{
    public enum ControlMode { Hidden, PreSnapOffense, PreSnapDefense, Quarterback, Carrier, Defense, OffenseNoBall, Kick, Receiver, DefenseBallInAir, Route, QbRunner,
        /// <summary>Dec 17: a punt is coming down to you (FAIR CATCH); your team kicked and you cover (SWITCH); your team has the ball and you block for it (TAKE BALL).</summary>
        Returner, Coverage, Blocker }

    /// <summary>Presses since the runner last read them (a frame can hold zero or several sim ticks).</summary>
    public struct ControlPresses
    {
        public bool Pass1, Pass2, Pass3, Action, Spin, Switch, Snap;
        /// <summary>Receiver button was held, then released: a bullet. AimX/AimZ (yards) place it, or a lob, if the thumb slid.</summary>
        public bool PassBullet;
        /// <summary>How hard a bullet, 0..100, by how long he held it.</summary>
        public int BulletPower;
        public float AimX, AimZ;
        public bool ThrowAway, StiffArm, HitStick;
        /// <summary>The KICK button was pulled back and released: kick with this power (0..1) and aim (degrees, + = screen right).</summary>
        public bool KickGo;
        public float KickPower, KickAim;
        /// <summary>-1 / +1 when a swipe picked the juke side, 0 to take it from the stick.</summary>
        public float JukeDir;
        /// <summary>Receiver, ball in the air: 1 high-point, 2 possession, 3 catch in stride (0 = none).</summary>
        public int Catch;
        /// <summary>Defender, ball in the air: go for the interception.</summary>
        public bool Pick;
        /// <summary>A defender was tapped on the field: his role index + 1 (0 = none).</summary>
        public int Select;
        /// <summary>QB carrier: slide feet first and give himself up.</summary>
        public bool Slide;
        /// <summary>Defender, ball carried: rip at the ball on the next tackle.</summary>
        public bool Strip;
        /// <summary>Any ball carrier: dive forward (for the goal line or the marker).</summary>
        public bool Dive;
        /// <summary>Defense before the snap: open the audible cards.</summary>
        public bool Audible;
        /// <summary>Dec 18: defense before the snap: ZOOM OUT / ZOOM IN (the coach cam). Presentation only, never sent to the sim.</summary>
        public bool View;
    }

    /// <summary>
    /// Touch controls v1 (spec: project files footballgame/controls/controls-spec.md).
    /// Left thumb: floating stick (push past the ring to sprint in the Arcade scheme). Right thumb: never more than
    /// three context buttons, always in the same three slots, so muscle memory carries from offense to defense:
    ///   slot A (big): SNAP · receiver 1 · JUKE · TACKLE/SWAT · HIGH POINT;  slot B: receiver 2 · SPIN · SWITCH · SECURE;
    ///   slot C: RB · STIFF ARM · PICK · IN STRIDE. On defense a quick tap on a defender takes control of him.
    /// Receiver buttons: tap = lofted pass (fires on lift; very short ones still go on a line), hold 0.18 s = bullet (harder the longer it's held still; drag to place it), release to throw,
    /// drag back onto the button to cancel. Other buttons fire on touch-down. Swipes on the right half: left/right = juke
    /// that way, up = stiff arm (carrier) or hit stick (defense, also a flick up off TACKLE), down = throw it away (QB).
    /// Sizes are in points from the safe-area corners so they stay thumb-sized on every iPhone and iPad.
    /// Editor keys: WASD/arrows move, Shift turbo, 1/2/3 throw (hold Alt for a bullet), Space action, E spin,
    /// F stiff arm, R hit stick, X throw away, Q switch, Enter snap (auto kick on a kick), K kick at 85% straight.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class MatchControls : MonoBehaviour
    {
        // ---------------- tuning (points unless noted)
        public float StickRadiusPt = 52f;
        [Range(0f, 0.3f)] public float DeadZone = 0.10f;
        [Tooltip("Stick deflection (share of radius) that already gives full speed.")]
        [Range(0.5f, 1f)] public float Saturation = 0.75f;
        [Range(1f, 2f)] public float ResponseCurve = 1.0f;
        // Dec 28 (Chris: "I feel like I'm always using turbo on the joystick"): the stick ran at full speed from 0.75 and
        // sprinted from 0.95, and its base followed the thumb, so any full push stayed at the edge and never let go. Full
        // speed is now the whole ring, and turbo is a second push past it: out to SprintOn, until he eases back inside SprintOff.
        [Tooltip("Arcade scheme: how far past the ring (share of radius) the thumb goes for turbo, where it stops, and where the base starts to follow.")]
        public float SprintOn = 1.25f, SprintOff = 1.08f, StickReach = 1.45f;
        [Tooltip("How long it must be held out there to sprint.")]
        public float SprintDelay = 0.08f;
        [Tooltip("Closer than this to the edge of the screen the thumb has no room left: the ring's edge counts as past it (points).")]
        public float EdgeRoomPt = 14f;
        public float HoldToAim = 0.18f;
        [Tooltip("Seconds from the first of a bullet (HoldToAim) to the hardest one.")]
        public float BulletFillTime = 0.55f;
        public float AimYardsPerPt = 5f / 60f;
        public float SwipeMinPt = 28f, SwipeMaxTime = 0.30f;

        public Vector2 Stick { get; private set; }
        public bool Turbo { get; private set; }
        public ControlMode Mode { get; private set; } = ControlMode.Hidden;
        /// <summary>Receiver index (0..2) while a touch pass is being aimed, else -1.</summary>
        public int AimReceiver { get; private set; } = -1;
        /// <summary>Aim offset in yards, same frame as the stick (x right, y downfield).</summary>
        public Vector2 AimYards { get; private set; }
        /// <summary>The throw being aimed is a bullet (he held the button before he slid), not a lob.</summary>
        public bool AimBullet { get; private set; }
        /// <summary>How hard the bullet being aimed is so far, 0..100: it fills while the thumb is still, and stays put once it slides.</summary>
        public int AimPower { get; private set; }

        /// <summary>Receiver colors, matched by the receiver markers on the field (pair with <see cref="TargetShape"/>).</summary>
        public static readonly Color[] TargetColors = { new Color(0.2f, 0.62f, 1f), new Color(1f, 0.78f, 0.15f), new Color(0.3f, 0.85f, 0.4f) };
        /// <summary>Receiver shape: 1 circle, 2 triangle, RB square. The field markers should use the same sprite.</summary>
        public static Sprite TargetShape(int i) => ControlArt.Shape(i);

        enum Slot { A, B, C, T, D }
        enum FingerKind { Stick, Button, Gesture }

        sealed class Btn
        {
            public string Key; public Slot Slot; public float SizeMul = 1;
            public RectTransform Rt, Glow; public Image Img, GlowImg; public Text Label; public Color Color;
            public bool Visible, Held; public float ShownAt, Behind;
        }

        sealed class Finger
        {
            public FingerKind Kind; public Btn Btn;
            public Vector2 Start; public float T0;
            public bool Aiming, Cancel, Fired, Dragged, Bullet, Slid; public int Power;
        }

        ControlPresses _p;
        readonly Dictionary<string, Btn> _btn = new Dictionary<string, Btn>();
        readonly Dictionary<int, Finger> _fingers = new Dictionary<int, Finger>();
        int _stickFinger = -1;
        Vector2 _stickOrigin;
        float _edgeT = -1;
        bool _edgeSprint;
        Vector2 _raw;           // unshaped stick, for drawing the knob under the thumb
        bool _ballInAir;
        float _pt = 1;          // pixels per point
        /// <summary>Pixels per point on this screen (labels drawn by others size with it).</summary>
        public float PointPx => _pt;
        Rect _safe;
        Canvas _canvas;
        RectTransform _base, _knob, _rim, _aimMark, _turboRing;
        Image _turboRingImg; Text _turboTag;
        RectTransform _aimTag, _aimBody, _aimTrack, _aimFill; Text _aimTagText;   // LOB or BULLET beside the aiming ring, with a bar for the bullet's power
        RectTransform _zipTrack, _zipGlow, _zipMeter, _zipHead, _zipTail; Image _zipImg, _zipGlowImg;   // the same power around the button
        /// <summary>The controlled player's turbo bar, 0..1, pushed in each frame by the match.</summary>
        public float TurboEnergy = 1f;
        /// <summary>Dec 21: what the sim did with the turbo ask this tick (on, or refused because the bar ran dry).
        /// The TURBO! tag and orange rim follow this, not the button, so an empty bar no longer looks like turbo.</summary>
        public bool TurboActive, TurboGassed;
        Image _baseImg, _knobImg, _rimImg, _aimImg;
        Text _tackleLabel;
        /// <summary>
        /// Tap-to-select on defense: the runner answers with the defender (role index) whose body is nearest a screen
        /// point within the given radius in pixels, or -1.
        /// </summary>
        public System.Func<Vector2, float, int> PickAt;
        // Dec 18: 46 pt / 0.28 s / 14 pt missed real taps (a deliberate tap on glass often runs 0.3 s and drifts)
        public float SelectTapPt = 54f, SelectTapTime = 0.45f, SelectTapMovePt = 20f;

        /// <summary>Dec 18: the coach cam is on. Set by the runner.</summary>
        public bool CoachCam { get; set; }
        /// <summary>Dec 18 (Chris after 1218.1748): ZOOM OUT is held, not toggled: the coach cam shows while it's down.</summary>
        public bool ViewHeld => Mode == ControlMode.PreSnapDefense && ((_btn.TryGetValue("view", out var b) && b.Visible && b.Held) || _keyView || ViewHold);
        /// <summary>Capture tests: hold ZOOM OUT without a finger.</summary>
        public bool ViewHold;
        /// <summary>Tests: the stick held at this value (with <see cref="TurboHold"/> for a sprint), and KICK held pulled back.</summary>
        public Vector2? StickHold;
        public bool TurboHold, KickAimHold;
        /// <summary>Tests: a thumb on this receiver button (0-2), slid by AimHoldYards; a lob unless AimHoldBullet.</summary>
        public int AimHold = -1; public Vector2 AimHoldYards; public bool AimHoldBullet; public int AimHoldPower;
        bool _keyView;

        void OnEnable() { EnhancedTouchSupport.Enable(); }
        void OnDisable() { EnhancedTouchSupport.Disable(); }

        void Awake()
        {
            ControlSettings.EnsureLoaded();
            // ProMotion iPhones/iPads sample touch at 120 Hz: draw at 120 too so a press shows on the next frame
            var hz = Screen.currentResolution.refreshRateRatio.value;
            Application.targetFrameRate = hz >= 119 ? 120 : 60;
            BuildUi();
        }

        void Start()
        {
            // MatchRunner.Awake sets 60; take the higher rate on displays that have it
            var hz = Screen.currentResolution.refreshRateRatio.value;
            if (hz >= 119) Application.targetFrameRate = 120;
        }

        /// <summary>The human's side may audible before this snap (set by the runner before it picks the mode).</summary>
        public bool AudibleOn = true;

        public ControlPresses Consume() { var p = _p; _p = default; return p; }

        /// <summary>While the ball is in the air the defensive action button reads PLAY BALL (swat or pick).</summary>
        public void SetBallInAir(bool inAir)
        {
            if (inAir == _ballInAir) return;
            _ballInAir = inAir;
            if (_tackleLabel != null) _tackleLabel.text = inAir ? "SWAT" : "TACKLE";
        }

        public void SetMode(ControlMode m, string[] targetLabels = null)
        {
            var old = Mode;
            Mode = m;
            bool classic = ControlSettings.Scheme == ControlScheme.Classic;
            var show = new HashSet<string>();
            switch (m)
            {
                case ControlMode.PreSnapOffense: show.Add("snap"); if (AudibleOn) show.Add("audible"); break;   // Dec 20: the offense can audible too
                case ControlMode.Kick: show.Add("kick"); break;
                case ControlMode.PreSnapDefense: show.Add("switch"); show.Add("view"); if (AudibleOn) show.Add("audible"); break;
                case ControlMode.Quarterback: show.Add("t1"); show.Add("t2"); show.Add("t3"); if (classic) show.Add("turbo"); break;
                case ControlMode.Carrier: show.Add("juke"); show.Add("spin"); show.Add("stiff"); show.Add("dive"); if (classic) show.Add("turbo"); break;
                case ControlMode.Defense: show.Add("tackle"); show.Add("switch"); show.Add("strip"); show.Add("dive"); if (classic) show.Add("turbo"); break;   // Dec 18: DIVE lays out at the carrier
                case ControlMode.QbRunner: show.Add("juke"); show.Add("slide"); show.Add("stiff"); show.Add("dive"); if (classic) show.Add("turbo"); break;
                case ControlMode.Returner: show.Add("fair"); if (classic) show.Add("turbo"); break;
                case ControlMode.Coverage: show.Add("switch"); if (classic) show.Add("turbo"); break;
                case ControlMode.Blocker: show.Add("take"); if (classic) show.Add("turbo"); break;
                case ControlMode.DefenseBallInAir: show.Add("tackle"); show.Add("switch"); show.Add("pick"); if (classic) show.Add("turbo"); break;
                case ControlMode.Receiver: show.Add("high"); show.Add("secure"); show.Add("stride"); if (classic) show.Add("turbo"); break;
                case ControlMode.OffenseNoBall: if (classic) show.Add("turbo"); break;
                case ControlMode.Route: show.Add("call"); if (classic) show.Add("turbo"); break;
            }
            foreach (var b in _btn.Values)
            {
                bool v = show.Contains(b.Key);
                if (v && !b.Visible) b.ShownAt = Time.unscaledTime;
                b.Visible = v;
                b.Rt.gameObject.SetActive(v); b.Glow.gameObject.SetActive(v);
            }
            if (targetLabels != null)
                for (int i = 0; i < 3 && i < targetLabels.Length; i++) _btn["t" + (i + 1)].Label.text = targetLabels[i];
            // a finger resting on a slot keeps it, but never fires the new button; a half-aimed pass is dropped
            foreach (var f in _fingers.Values)
                if (f.Kind == FingerKind.Button && f.Btn != null && !f.Btn.Visible) { f.Btn = null; f.Fired = true; }
            if (m != ControlMode.Quarterback) AimReceiver = -1;
            if (m != ControlMode.Kick) { KickAiming = false; KickPower = 0; KickAimDeg = 0; }
            else if (old != ControlMode.Kick) { _kickModeT0 = Time.unscaledTime; _kickTouched = false; }
            if (m == ControlMode.Hidden || m == ControlMode.PreSnapOffense) { _stickFinger = -1; _edgeT = -1; }
            if (m != old) Haptics.Prepare();
        }

        // ================================================================ input

        void Update()
        {
            ComputeMetrics();
            Layout();
            bool stickOn = StickShown;
            float radiusPx = StickRadiusPt * _pt * (IsTablet ? 60f / 52f : 1f);
            Vector2 raw = Vector2.zero;
            bool stickSeen = false, turboHeld = false, noRoom = false;
            foreach (var b in _btn.Values) b.Held = false;

            foreach (var t in Touch.activeTouches)
            {
                int id = t.finger.index;
                Vector2 p = t.screenPosition;
                var ph = t.phase;
                if (ph == TouchPhase.Began) Begin(id, p, stickOn);
                else if (!_fingers.ContainsKey(id) && stickOn && _stickFinger < 0 && OnStickSide(p) && ph != TouchPhase.Ended && ph != TouchPhase.Canceled)
                {
                    // a thumb already resting on the left before the snap becomes the stick the moment it is live
                    _stickFinger = id; _stickOrigin = p;
                    _fingers[id] = new Finger { Kind = FingerKind.Stick, Start = p, T0 = Time.unscaledTime };
                }
                if (!_fingers.TryGetValue(id, out var f)) continue;

                if (f.Kind == FingerKind.Stick)
                {
                    stickSeen = true;
                    Vector2 d = p - _stickOrigin;
                    float reach = radiusPx * (ControlSettings.Scheme == ControlScheme.Arcade ? StickReach : 1f);
                    if (d.magnitude > reach) { _stickOrigin = p - d.normalized * reach; d = p - _stickOrigin; }   // the base follows the thumb
                    raw = d / radiusPx;
                    noRoom = NoRoom(p, d, EdgeRoomPt * _pt, Screen.width, Screen.height);
                }
                else if (f.Kind == FingerKind.Button) TrackButton(f, p, ph);
                else TrackGesture(f, p);

                if (f.Btn != null && f.Kind == FingerKind.Button && f.Btn.Visible && ph != TouchPhase.Ended && ph != TouchPhase.Canceled)
                {
                    f.Btn.Held = true;
                    if (f.Btn.Key == "turbo") turboHeld = true;
                }
                if (ph == TouchPhase.Ended || ph == TouchPhase.Canceled)
                {
                    if (f.Kind == FingerKind.Button) ReleaseButton(f);
                    else if (ph == TouchPhase.Ended) TrySelect(f, p);
                    _fingers.Remove(id);
                    if (id == _stickFinger) _stickFinger = -1;
                }
            }
            if (!stickSeen) _stickFinger = -1;
            // drop fingers the system lost without an Ended phase
            if (_fingers.Count > 0 && Touch.activeTouches.Count == 0) { _fingers.Clear(); AimReceiver = -1; KickAiming = false; }

            Keys(ref raw, ref turboHeld);

            bool hidden = Mode == ControlMode.Hidden;
            _raw = Vector2.ClampMagnitude(raw, StickReach);
            Stick = hidden || !stickOn ? Vector2.zero : Shape(raw);
            // Arcade: pushing past the ring sprints. Classic: the TURBO button (or Shift).
            bool edge = PastRing(raw.magnitude, _edgeT >= 0, noRoom, SprintOn, SprintOff);
            if (edge) { if (_edgeT < 0) _edgeT = Time.unscaledTime; } else _edgeT = -1;
            bool edgeSprint = ControlSettings.Scheme == ControlScheme.Arcade && _edgeT >= 0 && Time.unscaledTime - _edgeT >= SprintDelay;
            if (edgeSprint && !_edgeSprint && !hidden && stickOn && TurboEnergy > 0.02f && !TurboGassed) Haptics.Light();   // he feels it click in
            _edgeSprint = edgeSprint;
            Turbo = !hidden && (turboHeld || edgeSprint);
            // tests: a thumb held on the stick / at its edge, or pulling back on KICK (the tutorial's capture test)
            if (StickHold.HasValue && !hidden && stickOn) { Stick = StickHold.Value; Turbo = TurboHold; }
            if (KickAimHold && Mode == ControlMode.Kick) KickAiming = true;
            if (AimHold >= 0 && Mode == ControlMode.Quarterback) { AimReceiver = AimHold; AimYards = AimHoldYards; AimBullet = AimHoldBullet; AimPower = AimHoldPower; }
            Draw(radiusPx, stickOn);
        }

        bool StickShown => Mode != ControlMode.Hidden && Mode != ControlMode.PreSnapOffense && Mode != ControlMode.Kick;

        void Begin(int id, Vector2 p, bool stickOn)
        {
            var hit = HitButton(p);
            if (hit != null)
            {
                var f = new Finger { Kind = FingerKind.Button, Btn = hit, Start = p, T0 = Time.unscaledTime };
                _fingers[id] = f;
                hit.Held = true;
                Haptics.Selection();
                if (!IsHoldButton(hit)) { Fire(hit); f.Fired = true; }   // everything but a throw or a kick fires on touch-down
                return;
            }
            if (OnStickSide(p) && stickOn && _stickFinger < 0)
            {
                _stickFinger = id; _stickOrigin = p;
                _fingers[id] = new Finger { Kind = FingerKind.Stick, Start = p, T0 = Time.unscaledTime };
                return;
            }
            bool actionSide = ControlSettings.LeftHanded ? p.x < _safe.center.x : p.x > _safe.center.x;
            // Dec 18: before the snap on defense a tap anywhere can take a defender (the strip between the stick zone and
            // the middle, and the top of the stick side, used to swallow it)
            if ((actionSide || Mode == ControlMode.PreSnapDefense) && Mode != ControlMode.Hidden)
                _fingers[id] = new Finger { Kind = FingerKind.Gesture, Start = p, T0 = Time.unscaledTime };
        }

        float StickZoneShare => IsTablet ? 0.35f : 0.45f;

        /// <summary>Stick zone: the near 45 % of the width (35 % on iPad), below the top 20 % where the score bug sits.</summary>
        bool OnStickSide(Vector2 p)
        {
            bool side = ControlSettings.LeftHanded ? p.x > _safe.xMax - _safe.width * StickZoneShare : p.x < _safe.xMin + _safe.width * StickZoneShare;
            return side && p.y < _safe.yMin + _safe.height * 0.8f;
        }

        static bool IsReceiver(Btn b) => b.Key[0] == 't' && b.Key != "tackle" && b.Key != "turbo";
        static bool IsHoldButton(Btn b) => IsReceiver(b) || b.Key == "kick";

        void TrackButton(Finger f, Vector2 p, TouchPhase ph)
        {
            if (f.Btn == null) return;
            // a flick up off TACKLE re-presses it as a hit stick
            if (f.Btn.Key == "tackle" && ControlSettings.Gestures && !f.Aiming)
            {
                Vector2 d = (p - f.Start) / _pt;
                if (d.y > SwipeMinPt && d.y > Mathf.Abs(d.x) && Time.unscaledTime - f.T0 < SwipeMaxTime)
                {
                    f.Aiming = true;   // reuse the flag: only once per touch
                    _p.Action = true; _p.HitStick = true; Haptics.Medium();
                }
                return;
            }
            if (f.Btn.Key == "kick") { TrackKick(f, p); return; }
            if (!IsReceiver(f.Btn) || f.Fired || Mode != ControlMode.Quarterback) return;
            Vector2 dp = (p - f.Start) / _pt;
            // hold still first = a bullet, slide right away = a lob; either way the slide places it (Dec 28: any slide used
            // to be a bullet, so a lob could not be placed)
            if (!f.Aiming && (Time.unscaledTime - f.T0 >= HoldToAim || dp.magnitude > 14f))
            {
                f.Aiming = true; f.Bullet = Time.unscaledTime - f.T0 >= HoldToAim;
                if (f.Bullet) Haptics.Medium(); else Haptics.Selection();
            }
            if (f.Aiming)
            {
                if (dp.magnitude > 14f) f.Slid = true;   // aiming takes time, so sliding sets how hard it is: he can look before he lets go
                if (f.Bullet && !f.Slid)
                {
                    int pow = Mathf.RoundToInt(100f * Mathf.Clamp01((Time.unscaledTime - f.T0 - HoldToAim) / BulletFillTime));
                    if (pow >= 100 && f.Power < 100) Haptics.Heavy();
                    f.Power = pow;
                }
                AimReceiver = ReceiverIndex(f.Btn); AimBullet = f.Bullet; AimPower = f.Power;
                if (dp.magnitude > 24f) f.Dragged = true;
                // dragged out and brought back onto the button = cancel the throw
                f.Cancel = f.Dragged && dp.magnitude < 12f;
                Vector2 aim = f.Cancel ? Vector2.zero : dp * AimYardsPerPt;
                if (aim.magnitude > 5f) aim = aim.normalized * 5f;
                AimYards = aim;
            }
        }

        // ---------------- kicking: pull back on KICK for power, slide left/right to aim, let go to kick; a plain tap kicks automatically

        /// <summary>True while the KICK button is being pulled back.</summary>
        public bool KickAiming { get; private set; }
        /// <summary>Kick power 0..1 while aiming (pull distance).</summary>
        public float KickPower { get; private set; }
        /// <summary>Kick aim in degrees while aiming, + = toward screen right.</summary>
        public float KickAimDeg { get; private set; }
        public float KickPullPt = 130f, KickPtPerDeg = 7f, KickMaxAimDeg = 22f;
        /// <summary>Power band that kicks long and true; past its top the kick sprays (matches Match.KickSweetMax).</summary>
        public const float KickSweetMin = 0.75f, KickSweetMax = 0.92f;

        void TrackKick(Finger f, Vector2 p)
        {
            if (f.Fired || Mode != ControlMode.Kick) return;
            Vector2 dp = (p - f.Start) / _pt;
            if (!f.Aiming && (dp.magnitude > 10f || Time.unscaledTime - f.T0 >= HoldToAim))
            {
                f.Aiming = true; KickAiming = true;
                Haptics.Selection();
            }
            if (!f.Aiming) return;
            if (dp.magnitude > 24f) f.Dragged = true;
            float pow = Mathf.Clamp01(-dp.y / KickPullPt);
            // feel the meter: a tick entering the sweet spot, a thump going past it
            if (KickPower < KickSweetMin && pow >= KickSweetMin) Haptics.Selection();
            if (KickPower <= KickSweetMax && pow > KickSweetMax) Haptics.Medium();
            KickPower = pow;
            KickAimDeg = Mathf.Clamp(dp.x / KickPtPerDeg, -KickMaxAimDeg, KickMaxAimDeg);
            // dragged out and brought back up onto the button = cancel
            f.Cancel = f.Dragged && pow < 0.08f;
        }

        void ReleaseKick(Finger f)
        {
            if (f.Fired || Mode != ControlMode.Kick) { KickAiming = false; return; }
            f.Fired = true;
            if (!f.Aiming) { _p.Snap = true; Haptics.Light(); }                      // tap: automatic kick
            else if (!f.Cancel) { _p.KickGo = true; _p.KickPower = KickPower; _p.KickAim = KickAimDeg; Haptics.Heavy(); }
            KickAiming = false; KickPower = 0; KickAimDeg = 0;
        }

        void ReleaseButton(Finger f)
        {
            if (f.Btn != null && f.Btn.Key == "kick") { ReleaseKick(f); return; }
            if (f.Btn == null || f.Fired || !IsReceiver(f.Btn)) { AimReceiver = -1; return; }
            if (Mode != ControlMode.Quarterback) { AimReceiver = -1; return; }
            int i = ReceiverIndex(f.Btn);
            if (f.Aiming && f.Cancel) { AimReceiver = -1; AimYards = Vector2.zero; return; }
            if (i == 0) _p.Pass1 = true; else if (i == 1) _p.Pass2 = true; else _p.Pass3 = true;
            if (f.Aiming) { _p.PassBullet = f.Bullet; _p.BulletPower = f.Power; _p.AimX = AimYards.x; _p.AimZ = AimYards.y; }
            f.Fired = true;
            AimReceiver = -1; AimYards = Vector2.zero;
            Haptics.Light();
        }

        void TrackGesture(Finger f, Vector2 p)
        {
            if (f.Fired || !ControlSettings.Gestures) return;
            if (Time.unscaledTime - f.T0 > SwipeMaxTime) { f.Fired = true; return; }
            Vector2 d = (p - f.Start) / _pt;
            if (d.magnitude < SwipeMinPt) return;
            f.Fired = true;
            bool horiz = Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.2f;
            switch (Mode)
            {
                case ControlMode.Carrier:
                    if (horiz) { _p.Action = true; _p.JukeDir = Mathf.Sign(d.x); }
                    else if (d.y > 0) _p.StiffArm = true;
                    else _p.Spin = true;
                    Haptics.Selection();
                    break;
                case ControlMode.QbRunner:
                    if (horiz) { _p.Action = true; _p.JukeDir = Mathf.Sign(d.x); }
                    else if (d.y > 0) _p.StiffArm = true;
                    else _p.Slide = true;   // swipe down: slide
                    Haptics.Selection();
                    break;
                case ControlMode.Quarterback:
                    if (!horiz && d.y < 0) { _p.ThrowAway = true; Haptics.Selection(); }
                    break;
                case ControlMode.Defense:
                    if (!horiz && d.y > 0) { _p.Action = true; _p.HitStick = true; Haptics.Medium(); }
                    break;
            }
        }

        /// <summary>A quick tap on the field (not a stick push or a swipe) on defense takes the defender under it.</summary>
        void TrySelect(Finger f, Vector2 end)
        {
            if (PickAt == null) return;
            // Dec 17: before the snap only. Mid-play a stray tap near the buttons took a far defender and you lost your man.
            if (Mode != ControlMode.PreSnapDefense) return;
            if (Time.unscaledTime - f.T0 > SelectTapTime || (end - f.Start).magnitude / _pt > SelectTapMovePt) return;
            int i = PickAt(f.Start, SelectTapPt * _pt * (IsTablet ? 1.15f : 1f));
            if (i < 0) return;
            _p.Select = i + 1;
            Haptics.Selection();
        }

        static int ReceiverIndex(Btn b) => b.Key == "t1" ? 0 : b.Key == "t2" ? 1 : 2;

        void Fire(Btn b)
        {
            switch (b.Key)
            {
                case "juke": case "tackle": case "call": _p.Action = true; break;
                case "spin": _p.Spin = true; break;
                case "stiff": _p.StiffArm = true; break;
                case "switch": _p.Switch = true; break;
                case "snap": _p.Snap = true; break;
                case "pick": _p.Pick = true; break;
                case "slide": _p.Slide = true; break;
                case "strip": _p.Strip = true; break;
                case "dive": _p.Dive = true; Haptics.Medium(); break;
                case "audible": _p.Audible = true; break;
                case "view": _p.View = true; break;
                case "fair": _p.Catch = 2; break;
                case "take": _p.Switch = true; break;
                case "high": _p.Catch = 1; break;
                case "secure": _p.Catch = 2; break;
                case "stride": _p.Catch = 3; break;
            }
        }

        /// <summary>Nearest visible button whose (generous) hit circle holds the touch: overlapping hit areas never steal a press.</summary>
        Btn HitButton(Vector2 p)
        {
            Btn best = null; float bd = float.MaxValue;
            foreach (var b in _btn.Values)
            {
                if (!b.Visible) continue;
                Vector2 c = b.Rt.anchoredPosition; float r = b.Rt.sizeDelta.x * 0.5f * 1.2f;
                float d = (p - c).sqrMagnitude;
                if (d <= r * r && d < bd) { bd = d; best = b; }
            }
            return best;
        }

        /// <summary>Radial dead zone, saturation (full speed before the edge), response curve and north-south snap.</summary>
        public Vector2 Shape(Vector2 raw) => ShapeStick(raw, DeadZone, Saturation, ResponseCurve, ControlSettings.NorthSouthSnapDeg);

        public static Vector2 ShapeStick(Vector2 raw, float deadZone, float saturation, float curve, float snapDeg)
        {
            float m = Mathf.Min(1f, raw.magnitude);
            if (m < deadZone || m < 1e-5f) return Vector2.zero;
            float mag = Mathf.Pow(Mathf.Clamp01((m - deadZone) / Mathf.Max(0.01f, saturation - deadZone)), curve);
            Vector2 dir = raw / raw.magnitude;
            if (snapDeg > 0)
            {
                float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                float axis = Mathf.Round(a / 90f) * 90f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, axis)) <= snapDeg)
                    dir = new Vector2(Mathf.Cos(axis * Mathf.Deg2Rad), Mathf.Sin(axis * Mathf.Deg2Rad));
            }
            return dir * mag;
        }

        /// <summary>Is the thumb out past the ring for turbo? It takes a clear push to start and easing back inside to stop.</summary>
        public static bool PastRing(float deflection, bool was, bool noRoom, float on, float off) =>
            deflection >= (noRoom ? 0.95f : was ? off : on);

        /// <summary>Pushing toward the edge of the screen with nowhere left to go.</summary>
        public static bool NoRoom(Vector2 p, Vector2 push, float room, float width, float height) =>
            push.x < 0 && p.x < room && -push.x > Mathf.Abs(push.y) || push.x > 0 && p.x > width - room && push.x > Mathf.Abs(push.y) ||
            push.y < 0 && p.y < room && -push.y > Mathf.Abs(push.x) || push.y > 0 && p.y > height - room && push.y > Mathf.Abs(push.x);

        void Keys(ref Vector2 raw, ref bool turbo)
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            Vector2 k = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1;
            if (k != Vector2.zero) raw = k.normalized * (kb.leftShiftKey.isPressed ? 1f : 0.9f);
            if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) turbo = true;
            bool lob = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
            if (kb.digit1Key.wasPressedThisFrame) { _p.Pass1 = true; _p.PassBullet = lob; _p.BulletPower = lob ? 50 : 0; }
            if (kb.digit2Key.wasPressedThisFrame) { _p.Pass2 = true; _p.PassBullet = lob; _p.BulletPower = lob ? 50 : 0; }
            if (kb.digit3Key.wasPressedThisFrame) { _p.Pass3 = true; _p.PassBullet = lob; _p.BulletPower = lob ? 50 : 0; }
            if (kb.spaceKey.wasPressedThisFrame) _p.Action = true;
            if (kb.eKey.wasPressedThisFrame) _p.Spin = true;
            if (kb.fKey.wasPressedThisFrame) _p.StiffArm = true;
            if (kb.rKey.wasPressedThisFrame) { _p.Action = true; _p.HitStick = true; }
            if (kb.xKey.wasPressedThisFrame) _p.ThrowAway = true;
            if (kb.qKey.wasPressedThisFrame) _p.Switch = true;
            if (kb.cKey.wasPressedThisFrame) _p.Catch = 1;
            if (kb.vKey.wasPressedThisFrame) _p.Catch = 2;
            if (kb.bKey.wasPressedThisFrame) _p.Catch = 3;
            if (kb.gKey.wasPressedThisFrame) { _p.Pick = true; _p.Strip = true; }
            if (kb.vKey.wasPressedThisFrame) _p.Slide = true;
            if (kb.enterKey.wasPressedThisFrame) _p.Snap = true;
            _keyView = kb.oKey.isPressed;   // cOach cam, held
            if (kb.zKey.wasPressedThisFrame) _p.Dive = true;
            if (kb.tKey.wasPressedThisFrame) _p.Audible = true;
            if (kb.kKey.wasPressedThisFrame && Mode == ControlMode.Kick) { _p.KickGo = true; _p.KickPower = 0.85f; _p.KickAim = 0; }
        }

        // ================================================================ layout

        /// <summary>Capture tests: lay the buttons out for this screen size (pixels) and safe area (fractions) instead of the editor's.</summary>
        public static Vector2? ScreenOverride;
        static float ScrW => ScreenOverride?.x ?? Screen.width;
        static float ScrH => ScreenOverride?.y ?? Screen.height;

        bool IsTablet => ScrW / Mathf.Max(1, ScrH) < 1.6f;

        void ComputeMetrics()
        {
            if (ScreenOverride.HasValue)
            {
                var n = SafeFrame.Normalized();
                _safe = new Rect(n.x * ScrW, n.y * ScrH, n.width * ScrW, n.height * ScrH);
                _pt = ScrH / 393f;
                return;
            }
            _safe = Screen.safeArea;
            if (_safe.width < 10) _safe = new Rect(0, 0, Screen.width, Screen.height);
#if UNITY_EDITOR
            _pt = Screen.height / 393f;   // preview the iPhone 16 Pro layout at any window size
#else
            float dpi = Screen.dpi;
            _pt = dpi > 10 ? dpi / 163f : Screen.height / 393f;
            if (!Application.isMobilePlatform) _pt = Screen.height / 393f;
#endif
        }

        /// <summary>Slot centers in points from the safe area's bottom-right corner (bottom-left when left-handed).</summary>
        static Vector2 SlotPt(Slot s) => s switch
        {
            Slot.A => new Vector2(96, 92),
            Slot.B => new Vector2(208, 62),
            Slot.C => new Vector2(74, 200),
            // DIVE: where TURBO sits in Classic (Arcade has no TURBO button); Classic puts it left of slot B
            Slot.D => ControlSettings.Scheme == ControlScheme.Classic ? new Vector2(304, 66) : new Vector2(196, 168),
            _ => new Vector2(196, 168),
        };

        static float SlotSizePt(Slot s) => s == Slot.A ? 92 : s == Slot.T || s == Slot.D ? 66 : 70;

        void Layout()
        {
            float k = _pt * ControlSettings.ButtonScale * (IsTablet ? 1.15f : 1f);
            float kPos = _pt * (IsTablet ? 1.15f : 1f) * Mathf.Lerp(1f, ControlSettings.ButtonScale, 0.6f);
            foreach (var b in _btn.Values)
            {
                Vector2 o = SlotPt(b.Slot) * kPos;
                float x = ControlSettings.LeftHanded ? _safe.xMin + o.x : _safe.xMax - o.x;
                float size = SlotSizePt(b.Slot) * b.SizeMul * k;
                b.Rt.anchoredPosition = new Vector2(x, _safe.yMin + o.y);
                b.Rt.sizeDelta = Vector2.one * size;
                // labels scale with the button (a fixed pixel size read tiny on a 3x phone) and keep clear of the rim
                int fs = Mathf.Max(12, Mathf.RoundToInt(size * (b.Label.text.Contains("\n") ? 0.2f : 0.24f)));
                b.Label.resizeTextMaxSize = fs; b.Label.fontSize = fs;
                var lr = b.Label.rectTransform; lr.anchorMin = new Vector2(0.08f, lr.anchorMin.y); lr.anchorMax = new Vector2(0.92f, lr.anchorMax.y);
                b.Glow.anchoredPosition = b.Rt.anchoredPosition;
                b.Glow.sizeDelta = Vector2.one * size * 1.35f;
            }
        }

        /// <summary>Screen rects (pixels) of the buttons showing now, so name tags can step out from under them.</summary>
        /// <summary>A showing button's rect in screen pixels (the tutorial rings the one it's teaching).</summary>
        public bool ButtonScreenRect(string key, out Rect r)
        {
            r = default;
            if (!_btn.TryGetValue(key, out var b) || !b.Visible || b.Rt == null) return false;
            var c = new Vector3[4]; b.Rt.GetWorldCorners(c);   // overlay canvas: world corners are screen pixels
            r = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
            return true;
        }

        /// <summary>The scorebug in screen pixels, kept clear of by the TURBO tag (zero when it is hidden).</summary>
        public Rect TurboTagAvoid;

        /// <summary>
        /// Where the TURBO tag goes and how much it shrinks (x center, scale). On a small 16:9 phone the scorebug starts
        /// under the stick, so the tag slides out from it, toward the edge of the screen.
        /// </summary>
        public static (float X, float Shrink) TagPlace(float x, float width, float y, float height, Rect avoid, Rect safe, float gap)
        {
            if (avoid.width <= 0 || y - height / 2 > avoid.yMax || y + height / 2 < avoid.yMin) return (x, 1f);
            float lo = safe.xMin, hi = safe.xMax;
            if (x < avoid.xMin) hi = avoid.xMin - gap; else if (x > avoid.xMax) lo = avoid.xMax + gap; else return (x, 1f);
            if (x - width / 2 >= lo && x + width / 2 <= hi) return (x, 1f);
            float k = Mathf.Clamp((hi - lo) / Mathf.Max(1f, width), 0.5f, 1f), half = width * k / 2;
            return (x < avoid.xMin ? Mathf.Min(x, hi - half) : Mathf.Max(x, lo + half), k);
        }

        /// <summary>Set each frame by the tutorial's sprint steps: the turbo ring flashes, full strength, until the next draw.</summary>
        public bool TeachTurbo;

        /// <summary>The floating stick's base in screen pixels, when it is showing.</summary>
        public bool StickScreenRect(out Rect r)
        {
            r = default;
            if (_base == null || !_base.gameObject.activeInHierarchy) return false;
            var c = new Vector3[4]; _base.GetWorldCorners(c);
            r = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
            return r.width > 1f;
        }

        public void VisibleButtonRects(List<Rect> into)
        {
            into.Clear();
            foreach (var b in _btn.Values)
            {
                if (!b.Visible) continue;
                Vector2 c = b.Rt.anchoredPosition, sz = b.Rt.sizeDelta * 1.1f;
                into.Add(new Rect(c - sz * 0.5f, sz));
            }
        }

        // ================================================================ drawing

        void BuildUi()
        {
            var go = new GameObject("MatchControlsCanvas", typeof(Canvas));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 90;

            _base = UiKit.Img(_canvas.transform, "StickBase", ControlArt.Circle, new Color(1, 1, 1, 0.14f)); _baseImg = _base.GetComponent<Image>();
            _rim = UiKit.Img(_canvas.transform, "StickRim", ControlArt.Ring, new Color(1, 1, 1, 0.35f)); _rimImg = _rim.GetComponent<Image>();
            _knob = UiKit.Img(_canvas.transform, "StickKnob", ControlArt.Circle, new Color(1, 1, 1, 0.5f)); _knobImg = _knob.GetComponent<Image>();
            _aimMark = UiKit.Img(_canvas.transform, "AimSpot", ControlArt.Ring, Color.white); _aimImg = _aimMark.GetComponent<Image>();
            _aimMark.gameObject.SetActive(false);
            // the tag, in the scorebug's dark blue with a hairline edge
            var round = UiKit.RoundRect(64, 24);
            _aimTag = Rounded(_canvas.transform, "AimTag", round, new Color(0.34f, 0.39f, 0.47f));
            _aimTagGroup = _aimTag.gameObject.AddComponent<CanvasGroup>(); _aimTagGroup.blocksRaycasts = _aimTagGroup.interactable = false;
            _aimBody = Rounded(_aimTag, "Body", round, new Color(0.075f, 0.095f, 0.145f));
            _aimTagText = UiKit.Label(_aimTag, "LOB", 20, Color.white);
            _aimTrack = Rounded(_aimTag, "Power", round, new Color(0.17f, 0.2f, 0.27f));
            _aimFill = Rounded(_aimTrack, "Fill", round, Color.white);
            _aimTag.gameObject.SetActive(false);
            // turbo meter: a ring around the stick that drains while sprinting, and a tag that lights up
            _turboRing = UiKit.Img(_canvas.transform, "TurboRing", ControlArt.Ring, new Color(1f, 0.55f, 0.1f, 0.6f));
            _turboRingImg = _turboRing.GetComponent<Image>();
            _turboRingImg.type = Image.Type.Filled; _turboRingImg.fillMethod = Image.FillMethod.Radial360;
            _turboRingImg.fillOrigin = (int)Image.Origin360.Top; _turboRingImg.fillClockwise = false;
            _turboRing.SetSiblingIndex(_rim.GetSiblingIndex() + 1);
            var tagRt = UiKit.Img(_canvas.transform, "TurboTag", null, new Color(0, 0, 0, 0));
            tagRt.sizeDelta = new Vector2(220, 40);
            _turboTag = UiKit.Label(tagRt, "TURBO", 20, new Color(1, 1, 1, 0.5f));

            Add("snap", "SNAP", new Color(0.2f, 0.8f, 0.35f), Slot.A, ControlArt.Circle);
            Add("kick", "KICK", new Color(0.2f, 0.8f, 0.35f), Slot.A, ControlArt.Circle);
            // kick power meter: a ring around KICK that fills as you pull back (white, green in the sweet spot, red over-swung)
            _kickMeter = UiKit.Img(_canvas.transform, "KickMeter", ControlArt.Ring, Color.white);
            _kickMeterImg = _kickMeter.GetComponent<Image>();
            _kickMeterImg.type = Image.Type.Filled; _kickMeterImg.fillMethod = Image.FillMethod.Radial360;
            _kickMeterImg.fillOrigin = (int)Image.Origin360.Bottom; _kickMeterImg.fillClockwise = true;
            _kickMeter.gameObject.SetActive(false);
            // the bullet's power: a fine white line that runs around the receiver's button on a dark track, with rounded ends.
            // White, because the ring's green, yellow and red say how covered the spot is and orange is turbo.
            _zipTrack = UiKit.Img(_canvas.transform, "ZipTrack", ControlArt.MeterTrack, new Color(0.03f, 0.05f, 0.09f, 0.6f));
            _zipGlow = UiKit.Img(_zipTrack, "Glow", ControlArt.MeterGlow, Color.clear); _zipGlowImg = _zipGlow.GetComponent<Image>();
            _zipMeter = UiKit.Img(_zipTrack, "ZipMeter", ControlArt.MeterLine, Color.white); _zipImg = Radial(_zipMeter);
            UiKit.Fill(_zipGlow); UiKit.Fill(_zipMeter);
            var cap = UiKit.Circle(16);   // drawn about this size, so its edge stays smooth
            _zipTail = UiKit.Img(_zipTrack, "Tail", cap, Color.white); _zipHead = UiKit.Img(_zipTrack, "Head", cap, Color.white);
            _zipTrack.gameObject.SetActive(false);
            Add("t1", "1", TargetColors[0], Slot.A, ControlArt.Shape(0));
            Add("t2", "2", TargetColors[1], Slot.B, ControlArt.Shape(1));
            Add("t3", "RB", TargetColors[2], Slot.C, ControlArt.Shape(2));
            Add("juke", "JUKE", new Color(0.25f, 0.75f, 1f), Slot.A, ControlArt.Circle);
            Add("spin", "SPIN", new Color(0.65f, 0.45f, 1f), Slot.B, ControlArt.Circle);
            Add("stiff", "STIFF\nARM", new Color(1f, 0.6f, 0.2f), Slot.C, ControlArt.Circle);
            Add("tackle", "TACKLE", new Color(0.95f, 0.25f, 0.25f), Slot.A, ControlArt.Circle);
            Add("switch", "SWITCH", new Color(0.85f, 0.85f, 0.85f), Slot.B, ControlArt.Circle);
            Add("call", "BALL!", new Color(1f, 0.8f, 0.18f), Slot.A, ControlArt.Circle);
            Add("turbo", "TURBO", new Color(1f, 0.5f, 0.1f), Slot.T, ControlArt.Circle);
            // ball in the air: the defender's PICK (SWAT is the TACKLE button), the receiver's three ways to catch it
            Add("pick", "PICK", new Color(0.2f, 0.75f, 0.95f), Slot.C, ControlArt.Circle);
            // QB out of the pocket gives himself up; a defender rips at the ball on his next tackle
            Add("slide", "SLIDE", new Color(0.3f, 0.85f, 0.4f), Slot.B, ControlArt.Circle);
            Add("strip", "STRIP", new Color(1f, 0.75f, 0.15f), Slot.C, ControlArt.Circle);
            Add("dive", "DIVE", new Color(0.95f, 0.3f, 0.55f), Slot.D, ControlArt.Circle);
            Add("audible", "AUDIBLE", new Color(1f, 0.8f, 0.18f), Slot.C, ControlArt.Circle);
            // Dec 18: the coach cam, where DIVE sits (slot D: never shown with it)
            Add("view", "ZOOM\nOUT", new Color(0.35f, 0.7f, 1f), Slot.D, ControlArt.Circle);
            Add("fair", "FAIR\nCATCH", new Color(0.85f, 0.85f, 0.85f), Slot.B, ControlArt.Circle);
            Add("take", "TAKE\nBALL", new Color(0.3f, 0.85f, 0.4f), Slot.B, ControlArt.Circle);
            Add("high", "HIGH\nPOINT", new Color(0.25f, 0.75f, 1f), Slot.A, ControlArt.Circle);
            Add("secure", "SECURE", new Color(0.3f, 0.85f, 0.4f), Slot.B, ControlArt.Circle);
            Add("stride", "IN\nSTRIDE", new Color(1f, 0.6f, 0.2f), Slot.C, ControlArt.Circle);
            _aimMark.SetAsLastSibling(); _aimTag.SetAsLastSibling();   // over the buttons
            BuildKickHint();
            _tackleLabel = _btn["tackle"].Label;
            // the triangle reads smaller than a circle at the same box size
            _btn["t2"].SizeMul = 1.08f;
            _btn["t2"].Label.rectTransform.offsetMin = new Vector2(0, -6);
            SetMode(ControlMode.Hidden);
        }

        static RectTransform Rounded(Transform parent, string name, Sprite round, Color c)
        {
            var rt = UiKit.Img(parent, name, round, c);
            rt.GetComponent<Image>().type = Image.Type.Sliced;
            return rt;
        }

        static Image Radial(RectTransform rt)
        {
            var img = rt.GetComponent<Image>();
            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Radial360; img.fillOrigin = (int)Image.Origin360.Top; img.fillClockwise = true;
            return img;
        }

        void Add(string key, string label, Color c, Slot slot, Sprite shape)
        {
            var glow = UiKit.Img(_canvas.transform, key + "Glow", ControlArt.Glow, new Color(c.r, c.g, c.b, 0));
            var rt = UiKit.Img(_canvas.transform, key, shape, c);
            var t = UiKit.Label(rt, label, 30, Color.white);
            _btn[key] = new Btn { Key = key, Slot = slot, Rt = rt, Img = rt.GetComponent<Image>(), Glow = glow, GlowImg = glow.GetComponent<Image>(), Label = t, Color = c };
        }

        /// <summary>
        /// Shows the touch-pass landing spot while a receiver button is held (MatchRunner passes the screen point of
        /// receiver + AimYards, or show=false).
        /// </summary>
        RectTransform _kickMeter; Image _kickMeterImg;

        /// <summary>Kick preview: the spot the kick comes down (or crosses the posts). carries=false paints it red (short).</summary>
        public void ShowKickAt(Vector3 screen, bool show, bool carries)
        {
            show &= KickAiming && screen.z > 0;
            if (_aimMark.gameObject.activeSelf != show) _aimMark.gameObject.SetActive(show);
            if (!show) return;
            _aimMark.anchoredPosition = (Vector2)screen;
            _aimMark.sizeDelta = Vector2.one * 52f * _pt;
            _aimImg.color = KickColor(KickPower, carries);
        }

        static Color KickColor(float pow, bool carries) =>
            !carries || pow > KickSweetMax ? new Color(1f, 0.3f, 0.25f, 0.95f) : pow >= KickSweetMin ? new Color(0.3f, 1f, 0.45f, 0.95f) : new Color(1, 1, 1, 0.9f);

        const float AimTagW = 76f, AimTagWLob = 48f, AimTagH = 26f;   // points
        Vector2 _aimAt; float _aimHalf;   // where the aiming ring is on screen, and half its width (0: no ring)
        int _aimSide; CanvasGroup _aimTagGroup;   // which side of the ring the tag is on (TagOffset)

        /// <summary>The pass being aimed: the ring itself lies on the grass (<see cref="AimRingView"/>), this is its tag, LOB or
        /// BULLET with a bar for the power. screen: the middle of the ring; halfPx: half its width; players and marks: the men and the receiver
        /// markers on screen, which the tag keeps clear of.</summary>
        public void ShowAimAt(Vector3 screen, bool show, float halfPx = 0, List<Rect> players = null, List<Rect> marks = null)
        {
            show &= !KickAiming && AimReceiver >= 0 && screen.z > 0;
            bool fresh = show && !_aimTag.gameObject.activeSelf;
            if (_aimTag.gameObject.activeSelf != show) _aimTag.gameObject.SetActive(show);
            _aimHalf = show ? halfPx : 0f;
            if (!show) return;
            _aimAt = screen;
            var size = new Vector2((AimBullet ? AimTagW : AimTagWLob) * _pt, AimTagH * _pt);
            // right, left, over or under the ring: wherever it hides the least. It stays put unless another side is clearly better.
            // A marker is never worth staying for.
            float best = float.MaxValue, now = float.MaxValue, onMark = 0f; int pick = 0;
            for (int i = 0; i < 4; i++)
            {
                var box = new Rect(_aimAt + TagOffset(i, size) - size / 2f, size);
                float mark = MarkCost(box, marks), cost = mark + TagCost(box, players) + 0.05f * i * size.x * size.y;
                if (cost < best) { best = cost; pick = i; }
                if (i == _aimSide) { now = cost; onMark = mark; }
            }
            if (fresh || best < now - (onMark > 0f ? 0.05f : 0.25f) * size.x * size.y)
            {
                // it comes up on the new side; sliding there would take it across the ring
                if (fresh || pick != _aimSide) _aimTagGroup.alpha = 0f;
                _aimSide = pick;
            }
            _aimTagGroup.alpha = Mathf.MoveTowards(_aimTagGroup.alpha, 1f, Time.unscaledDeltaTime / 0.1f);
            float w = size.x;
            _aimTag.sizeDelta = size;
            _aimTag.anchoredPosition = _aimAt + TagOffset(_aimSide, size);
            SetSlice(_aimTag, 7f); SetSlice(_aimBody, 6f);
            UiKit.Fill(_aimBody, _pt, _pt, _pt, _pt);
            _aimTagText.text = AimBullet ? "BULLET" : "LOB";
            _aimTagText.color = AimBullet ? Color.white : new Color(0.65f, 0.9f, 1f);   // ice blue: the landing ring's color
            _aimTagText.fontSize = _aimTagText.resizeTextMaxSize = Mathf.RoundToInt(12.5f * _pt);
            _aimTagText.rectTransform.offsetMin = new Vector2(0f, AimBullet ? 7f * _pt : 0f);
            if (_aimTrack.gameObject.activeSelf != AimBullet) _aimTrack.gameObject.SetActive(AimBullet);
            if (!AimBullet) return;
            float bar = w - 16f * _pt, high = 3f * _pt;
            UiKit.Place(_aimTrack, new Vector2(0.5f, 0f), new Vector2(0f, 5f * _pt), new Vector2(bar, high), new Vector2(0.5f, 0f));
            UiKit.Place(_aimFill, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(AimPower > 0 ? Mathf.Max(high, bar * AimPower / 100f) : 0f, high), new Vector2(0f, 0.5f));
            SetSlice(_aimTrack, 1.5f); SetSlice(_aimFill, 1.5f);
        }

        /// <summary>From the middle of the ring to the middle of the tag: 0 right, 1 left, 2 over, 3 under.</summary>
        Vector2 TagOffset(int side, Vector2 size)
        {
            float gap = 11f * _pt;
            return side < 2 ? new Vector2((_aimHalf + gap + size.x / 2f) * (side == 0 ? 1f : -1f), 0f)
                : new Vector2(0f, (_aimHalf * 0.45f + gap + size.y / 2f) * (side == 2 ? 1f : -1f));
        }

        /// <summary>How much a tag there would hide, in square pixels: players, buttons and the scoreboard. Off the screen is worst.</summary>
        float TagCost(Rect tag, List<Rect> players)
        {
            float cost = tag.xMin < _safe.xMin || tag.xMax > _safe.xMax || tag.yMin < _safe.yMin || tag.yMax > _safe.yMax ? 1e6f : 0f;
            if (players != null) foreach (var r in players) cost += Shared(tag, r);
            foreach (var b in _btn.Values)
                if (b.Visible) cost += 2f * Shared(tag, new Rect(b.Rt.anchoredPosition - b.Rt.sizeDelta / 2f, b.Rt.sizeDelta));
            return cost + 2f * Shared(tag, TurboTagAvoid);
        }

        /// <summary>The same for the receiver markers, with some air around them. A marker says who is open, so hiding even a corner
        /// of one outweighs a player.</summary>
        float MarkCost(Rect tag, List<Rect> marks)
        {
            float cost = 0f, air = 4f * _pt;
            if (marks != null) foreach (var r in marks) cost += 6f * Shared(tag, new Rect(r.x - air, r.y - air, r.width + 2f * air, r.height + 2f * air));
            return cost;
        }

        static float Shared(Rect a, Rect b) =>
            Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

        /// <summary>Corner radius of a rounded box, in points (the sprite's corners are 24 pixels).</summary>
        void SetSlice(RectTransform rt, float pt) { var img = rt.GetComponent<Image>(); img.pixelsPerUnitMultiplier = 24f / Mathf.Max(0.5f, pt * _pt); }

        void Draw(float radiusPx, bool stickOn)
        {
            bool active = _stickFinger >= 0;
            _base.gameObject.SetActive(stickOn); _knob.gameObject.SetActive(stickOn); _rim.gameObject.SetActive(stickOn);
            Vector2 rest = new Vector2(ControlSettings.LeftHanded ? _safe.xMax - 110 * _pt : _safe.xMin + 110 * _pt, _safe.yMin + 100 * _pt);
            Vector2 origin = active ? _stickOrigin : rest;
            float a = active ? 1f : 0.55f;   // a faint ghost at rest, full when the thumb is down
            _base.sizeDelta = Vector2.one * radiusPx * 2f; _base.anchoredPosition = origin;
            _rim.sizeDelta = _base.sizeDelta; _rim.anchoredPosition = origin;
            _knob.sizeDelta = Vector2.one * radiusPx * 0.88f; _knob.anchoredPosition = origin + (active ? _raw : Vector2.zero) * radiusPx;
            _baseImg.color = new Color(1, 1, 1, 0.16f * a);
            _knobImg.color = new Color(1, 1, 1, 0.55f * a);
            bool burning = Turbo && TurboActive, dry = Turbo && !TurboActive && (TurboGassed || TurboEnergy < 0.05f);
            _rimImg.color = burning ? new Color(1f, 0.55f, 0.1f, 0.95f) : dry ? new Color(1f, 0.25f, 0.2f, 0.7f * a) : new Color(1, 1, 1, 0.3f * a);
            _turboRing.gameObject.SetActive(stickOn); _turboTag.transform.parent.gameObject.SetActive(stickOn);
            _turboRing.sizeDelta = _base.sizeDelta * (ControlSettings.Scheme == ControlScheme.Arcade ? SprintOn : 1.16f);   // out where turbo starts
            _turboRing.anchoredPosition = origin;
            _turboRingImg.fillAmount = Mathf.Clamp01(TurboEnergy);
            bool low = TurboEnergy < 0.2f || TurboGassed;
            float pulse = burning ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 18f) : 1f;
            _turboRingImg.color = low ? new Color(1f, 0.25f, 0.2f, 0.8f * a) : new Color(1f, 0.55f, 0.1f, (burning ? 1f : 0.55f) * a * pulse);
            if (TeachTurbo && !low) _turboRingImg.color = Color.Lerp(new Color(1f, 0.55f, 0.1f, 1f), new Color(1f, 0.9f, 0.55f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
            TeachTurbo = false;
            var tag = (RectTransform)_turboTag.transform.parent;
            tag.anchoredPosition = origin + new Vector2(0, -_turboRing.sizeDelta.y * 0.5f - 16 * _pt);
            tag.localScale = Vector3.one * (_pt * (burning || dry ? 1.15f : 1f));
            bool arcade = ControlSettings.Scheme == ControlScheme.Arcade;
            // the long "push to edge" line ran into the scoreboard; the coach tip teaches it
            _turboTag.text = burning ? "TURBO!" : dry ? "GASSED" : TurboGassed ? "RECOVERING" : low ? "TURBO LOW" : "TURBO";
            _turboTag.color = burning ? new Color(1f, 0.7f, 0.2f, 1f) : dry ? new Color(1f, 0.35f, 0.3f, 1f)
                : new Color(1, 1, 1, (arcade && !active ? 0.6f : 0.4f) * a);
            float tagK = tag.localScale.x;
            var (tagX, shrink) = TagPlace(tag.anchoredPosition.x, _turboTag.preferredWidth * tagK, tag.anchoredPosition.y, 24 * tagK, TurboTagAvoid, _safe, 4 * _pt);
            tag.anchoredPosition = new Vector2(tagX, tag.anchoredPosition.y); tag.localScale = Vector3.one * (tagK * shrink);

            // bullet meter: a ring around the receiver's button, wide enough to show past the thumb
            bool zip = AimReceiver >= 0 && AimBullet && Mode == ControlMode.Quarterback;
            if (_zipTrack.gameObject.activeSelf != zip) _zipTrack.gameObject.SetActive(zip);
            if (zip)
            {
                var tb = _btn[AimReceiver == 0 ? "t1" : AimReceiver == 1 ? "t2" : "t3"].Rt;
                float size = tb.sizeDelta.x * 1.36f, p = AimPower / 100f;
                _zipTrack.anchoredPosition = tb.anchoredPosition; _zipTrack.sizeDelta = Vector2.one * size;
                _zipImg.fillAmount = p;
                // it lights up when it is full, and breathes
                _zipGlowImg.color = new Color(1f, 1f, 1f, AimPower >= 100 ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 12f) : 0f);
                float r = size * 0.5f * ControlArt.MeterRadius, cap = size * 0.5f * ControlArt.MeterWidth;
                bool caps = p > 0.005f && p < 0.995f;
                ZipEnd(_zipTail, 0f, r, cap, caps); ZipEnd(_zipHead, p, r, cap, caps);
            }

            // kick meter
            bool meter = KickAiming && Mode == ControlMode.Kick;
            if (_kickMeter.gameObject.activeSelf != meter) _kickMeter.gameObject.SetActive(meter);
            if (meter)
            {
                var kb = _btn["kick"].Rt;
                _kickMeter.anchoredPosition = kb.anchoredPosition; _kickMeter.sizeDelta = kb.sizeDelta * 1.32f;
                _kickMeterImg.fillAmount = KickPower;
                _kickMeterImg.color = KickColor(KickPower, true);
                _btn["kick"].Label.text = KickPower > KickSweetMax ? "TOO\nMUCH" : Mathf.RoundToInt(KickPower * 100) + "%";
            }
            else _btn["kick"].Label.text = "KICK";
            DrawKickHint(meter);

            // Dec 27: walking a defender before the snap, the buttons go faint so they don't hide him; they still work
            bool walking = Mode == ControlMode.PreSnapDefense && Stick.magnitude > 0.15f;
            _walkFade = Mathf.MoveTowards(_walkFade, walking ? 1f : 0f, Time.unscaledDeltaTime * (walking ? 8f : 2.5f));
            if (Mode != ControlMode.PreSnapDefense) _walkFade = 0f;

            float now = Time.unscaledTime;
            foreach (var b in _btn.Values)
            {
                if (!b.Visible) continue;
                float seen = b.Held ? 1f : Mathf.Lerp(1f, WalkAlpha, _walkFade);
                b.Behind = Mathf.MoveTowards(b.Behind, !b.Held && OverRing(b) ? 1f : 0f, Time.unscaledDeltaTime * 8f);
                seen *= Mathf.Lerp(1f, 0.35f, b.Behind);
                float appear = Mathf.Clamp01((now - b.ShownAt) / 0.08f);   // 80 ms pop-in so a swap never lands as a surprise under the thumb
                var c = b.Color; c.a = (b.Held ? 1f : ControlSettings.Opacity) * appear * seen;
                b.Img.color = c;
                float sc = (b.Held ? 0.92f : 1f) * Mathf.Lerp(0.8f, 1f, appear);
                b.Rt.localScale = Vector3.one * sc;
                var g = b.Color; g.a = b.Held ? 0.85f : 0f;
                b.GlowImg.color = g;
                b.Label.color = new Color(1, 1, 1, appear * seen);
            }
        }

        static void ZipEnd(RectTransform end, float at, float r, float cap, bool on)
        {
            if (end.gameObject.activeSelf != on) end.gameObject.SetActive(on);
            float an = at * Mathf.PI * 2f;
            UiKit.Place(end, new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(an), Mathf.Cos(an)) * r, Vector2.one * cap);
        }

        /// <summary>A button the aiming ring is under goes faint, so a ball slid down or across can be seen behind it.</summary>
        bool OverRing(Btn b)
        {
            if (_aimHalf <= 0f) return false;
            Vector2 d = b.Rt.anchoredPosition - _aimAt; float half = b.Rt.sizeDelta.x / 2f;
            return Mathf.Abs(d.x) < half + _aimHalf && Mathf.Abs(d.y) < half + _aimHalf * 0.5f;
        }

        const float WalkAlpha = 0.22f;
        float _walkFade;

        // ---------------- kick hint (Chris, Dec 18): the KICK button shows a pull-back arrow instead of only the word, and if
        // nobody touches it for a moment a faint ghost thumb slides down from it along a dotted path, until a thumb lands on it

        /// <summary>Seconds in kick mode without a touch before the ghost thumb starts showing how to pull back.</summary>
        public float KickHintDelay = 2.5f;
        const float KickHintCycle = 1.8f, KickHintAlpha = 0.6f;
        float _kickModeT0; bool _kickTouched;
        RectTransform _kickArrow, _kickThumb, _kickHintTag; Image _kickArrowImg, _kickThumbImg; Text _kickHintText;
        readonly RectTransform[] _kickDots = new RectTransform[3]; readonly Image[] _kickDotImg = new Image[3];

        /// <summary>Screen rect (pixels) the hint must not run over: the scorebug, set by MatchRunner. Zero = none.</summary>
        public Rect KickHintAvoid;
        /// <summary>True while the ghost thumb is showing (tests and captures read it).</summary>
        public bool KickHintShowing { get; private set; }

        void BuildKickHint()
        {
            var kb = _btn["kick"];
            _kickArrow = UiKit.Img(kb.Rt, "KickArrow", ControlArt.ArrowDown, Color.white);
            _kickArrowImg = _kickArrow.GetComponent<Image>();
            _kickArrow.anchorMin = new Vector2(0.3f, 0.1f); _kickArrow.anchorMax = new Vector2(0.7f, 0.58f);
            _kickArrow.offsetMin = _kickArrow.offsetMax = Vector2.zero;
            _kickArrow.SetAsFirstSibling();   // under the label
            _kickThumb = UiKit.Img(_canvas.transform, "KickHintThumb", ControlArt.Thumb, new Color(1, 1, 1, 0));
            _kickThumbImg = _kickThumb.GetComponent<Image>();
            _kickThumb.gameObject.SetActive(false);
            // the dots go on top of the thumb so the last one still shows when the thumb stops on it
            for (int i = 0; i < _kickDots.Length; i++)
            {
                _kickDots[i] = UiKit.Img(_canvas.transform, "KickHintDot" + i, ControlArt.Circle, new Color(1, 1, 1, 0));
                _kickDotImg[i] = _kickDots[i].GetComponent<Image>();
                _kickDots[i].gameObject.SetActive(false);
            }
            _kickHintTag = UiKit.Img(_canvas.transform, "KickHintTag", null, new Color(0, 0, 0, 0));
            _kickHintTag.sizeDelta = new Vector2(200, 40);
            _kickHintText = UiKit.Label(_kickHintTag, "PULL BACK", 22, new Color(1, 1, 1, 0));
            _kickHintTag.gameObject.SetActive(false);
        }

        void DrawKickHint(bool aiming)
        {
            var kb = _btn["kick"];
            bool on = kb.Visible && Mode == ControlMode.Kick;
            if (on)
                foreach (var f in _fingers.Values)
                    if (f.Btn == kb) { _kickTouched = true; break; }

            // the button: a small KICK over a down arrow; while pulling, the arrow steps aside for the power read-out
            var lr = kb.Label.rectTransform;
            float size = kb.Rt.sizeDelta.x;
            if (aiming) { lr.anchorMin = new Vector2(lr.anchorMin.x, 0f); lr.anchorMax = new Vector2(lr.anchorMax.x, 1f); }
            else
            {
                lr.anchorMin = new Vector2(lr.anchorMin.x, 0.56f); lr.anchorMax = new Vector2(lr.anchorMax.x, 0.9f);
                int fs = Mathf.Max(10, Mathf.RoundToInt(size * 0.17f));
                kb.Label.resizeTextMaxSize = fs; kb.Label.fontSize = fs;
            }
            float now = Time.unscaledTime;
            float since = now - _kickModeT0 - KickHintDelay;
            bool hint = on && !aiming && !_kickTouched && since > 0;
            KickHintShowing = hint;
            if (_kickArrow.gameObject.activeSelf == aiming) _kickArrow.gameObject.SetActive(!aiming);
            if (!aiming)
            {
                float appear = Mathf.Clamp01((now - kb.ShownAt) / 0.08f);
                _kickArrowImg.color = new Color(1, 1, 1, 0.95f * appear);
                // once the hint is up the arrow nudges downward too
                float bob = hint ? Mathf.Abs(Mathf.Sin(since * Mathf.PI / (KickHintCycle * 0.5f))) * 0.06f : 0f;
                _kickArrow.anchorMin = new Vector2(0.3f, 0.1f - bob); _kickArrow.anchorMax = new Vector2(0.7f, 0.58f - bob);
            }

            if (_kickThumb.gameObject.activeSelf != hint)
            {
                _kickThumb.gameObject.SetActive(hint); _kickHintTag.gameObject.SetActive(hint);
                foreach (var d in _kickDots) d.gameObject.SetActive(hint);
            }
            if (!hint) return;

            // faint, fading in over 0.6 s: a nudge, not a banner
            float env = Mathf.Clamp01(since / 0.6f) * KickHintAlpha;
            Vector2 c = kb.Rt.anchoredPosition;
            // down the screen toward the sweet spot, but stop short of the bottom edge
            Vector2 thumbSz = new Vector2(size * 0.5f, size * 0.62f);
            // the whole thumb stays on screen (its centre stopping 18 pt up still let its lower half run off the bottom)
            float travel = Mathf.Min(KickPullPt * 0.82f * _pt, c.y - thumbSz.y * 0.5f - 8f * _pt);
            // and stop above the scorebug if the path would cross it (seen in the Dec 18 capture)
            var av = KickHintAvoid;
            if (av.width > 0 && c.x + thumbSz.x * 0.5f > av.xMin && c.x - thumbSz.x * 0.5f < av.xMax && av.yMax < c.y)
                travel = Mathf.Min(travel, c.y - av.yMax - thumbSz.y * 0.5f - 4f * _pt);
            travel = Mathf.Max(travel, size * 0.35f);
            float u = (since % KickHintCycle) / KickHintCycle;
            float a, t;
            if (u < 0.15f) { a = u / 0.15f; t = 0f; }                                   // thumb lands on the button
            else if (u < 0.7f) { a = 1f; t = Mathf.SmoothStep(0f, 1f, (u - 0.15f) / 0.55f); }   // pulls back
            else if (u < 0.85f) { a = 1f - (u - 0.7f) / 0.15f; t = 1f; }               // lets go
            else { a = 0f; t = 1f; }
            float press = u < 0.15f ? Mathf.Lerp(1.12f, 1f, u / 0.15f) : 1f;
            _kickThumb.anchoredPosition = c + new Vector2(0, -travel * t);
            _kickThumb.sizeDelta = thumbSz * press;
            _kickThumbImg.color = new Color(1, 1, 1, env * a);
            for (int i = 0; i < _kickDots.Length; i++)
            {
                // dots run from the button's rim to where the thumb stops (the first one used to hide under the button)
                float rim = Mathf.Min(size * 0.5f + 14f * _pt, travel * 0.6f) / travel;
                float at = Mathf.Lerp(rim, 1f, i / (_kickDots.Length - 1f));
                _kickDots[i].anchoredPosition = c + new Vector2(0, -travel * at);
                _kickDots[i].sizeDelta = Vector2.one * 9f * _pt;
                bool passed = t >= at - 0.02f && a > 0f;
                _kickDotImg[i].color = new Color(1, 1, 1, env * (passed ? 0.9f : 0.4f));
            }
            // PULL BACK sits just above the button (beside it, it landed on the punter)
            _kickHintTag.anchoredPosition = c + new Vector2(0, size * 0.5f + 16f * _pt);
            _kickHintTag.localScale = Vector3.one * _pt;
            _kickHintText.color = new Color(1, 1, 1, env * 0.9f);
        }
    }
}
