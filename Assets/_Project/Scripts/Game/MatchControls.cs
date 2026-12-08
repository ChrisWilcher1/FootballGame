using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace FootballGame.Game
{
    public enum ControlMode { Hidden, PreSnapOffense, PreSnapDefense, Quarterback, Carrier, Defense, OffenseNoBall }

    /// <summary>Presses since the runner last read them (a frame can hold zero or several sim ticks).</summary>
    public struct ControlPresses
    {
        public bool Pass1, Pass2, Pass3, Action, Spin, Switch, Snap;
    }

    /// <summary>
    /// In-play touch controls: a floating stick under the left thumb, and big context buttons under the right
    /// thumb that change with the situation: SNAP before the play, the three receivers while the QB has the ball,
    /// JUKE and SPIN with the ball in your hands, TACKLE and SWITCH on defense, and TURBO held. Buttons are hit-tested
    /// on raw touches so a thumb can hold TURBO and tap another button at once.
    /// Editor keys: WASD/arrows move, Shift turbo, 1/2/3 throw, Space action (tackle/juke), E spin, Q switch, Enter snap.
    /// </summary>
    public sealed class MatchControls : MonoBehaviour
    {
        public float StickRadius = 0.11f;
        [Range(0f, 0.3f)] public float DeadZone = 0.08f;
        [Range(1f, 2f)] public float ResponseCurve = 1.25f;

        public Vector2 Stick { get; private set; }
        public bool Turbo { get; private set; }
        public ControlMode Mode { get; private set; } = ControlMode.Hidden;

        /// <summary>Receiver button colors, matched by the receiver markers on the field.</summary>
        public static readonly Color[] TargetColors = { new Color(0.2f, 0.62f, 1f), new Color(1f, 0.78f, 0.15f), new Color(0.3f, 0.85f, 0.4f) };

        ControlPresses _p;
        int _stickFinger = -1;
        Vector2 _stickOrigin;
        Canvas _canvas;
        RectTransform _base, _knob;
        Sprite _circle;

        sealed class Btn
        {
            public RectTransform Rt; public Image Img; public Text Label; public Color Color;
            public bool Held, Visible;
        }
        readonly Dictionary<string, Btn> _btn = new Dictionary<string, Btn>();
        readonly HashSet<int> _btnFingers = new HashSet<int>();

        void OnEnable() { EnhancedTouchSupport.Enable(); }
        void OnDisable() { EnhancedTouchSupport.Disable(); }
        void Awake() { BuildUi(); }

        public ControlPresses Consume() { var p = _p; _p = default; return p; }

        public void SetMode(ControlMode m, string[] targetLabels = null)
        {
            Mode = m;
            foreach (var b in _btn.Values) b.Visible = false;
            void Show(string k) => _btn[k].Visible = true;
            switch (m)
            {
                case ControlMode.PreSnapOffense: Show("snap"); break;
                case ControlMode.PreSnapDefense: Show("switch"); break;
                case ControlMode.Quarterback: Show("t1"); Show("t2"); Show("t3"); Show("turbo"); break;
                case ControlMode.Carrier: Show("juke"); Show("spin"); Show("turbo"); break;
                case ControlMode.Defense: Show("action"); Show("switch"); Show("turbo"); break;
                case ControlMode.OffenseNoBall: Show("turbo"); break;
            }
            if (targetLabels != null)
                for (int i = 0; i < 3 && i < targetLabels.Length; i++) _btn["t" + (i + 1)].Label.text = targetLabels[i];
            foreach (var b in _btn.Values) b.Rt.gameObject.SetActive(b.Visible);
            if (m == ControlMode.Hidden || m == ControlMode.PreSnapOffense || m == ControlMode.PreSnapDefense) { _stickFinger = -1; }
        }

        void Update()
        {
            float radiusPx = StickRadius * Screen.height;
            Layout(radiusPx);
            Vector2 raw = Vector2.zero;
            bool turbo = false, stickSeen = false;
            foreach (var b in _btn.Values) b.Held = false;

            foreach (var t in Touch.activeTouches)
            {
                Vector2 p = t.screenPosition;
                int f = t.finger.index;
                bool began = t.phase == UnityEngine.InputSystem.TouchPhase.Began;
                if (began)
                {
                    var hit = HitButton(p);
                    if (hit != null) { _btnFingers.Add(f); Press(hit); }
                    else if (p.x < Screen.width * 0.5f && _stickFinger < 0 && Mode != ControlMode.Hidden) { _stickFinger = f; _stickOrigin = p; }
                }
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled) _btnFingers.Remove(f);
                if (f == _stickFinger)
                {
                    stickSeen = true;
                    Vector2 d = p - _stickOrigin;
                    if (d.magnitude > radiusPx) { _stickOrigin = p - d.normalized * radiusPx; d = p - _stickOrigin; }
                    raw = d / radiusPx;
                }
                else if (_btnFingers.Contains(f))
                {
                    var held = HitButton(p);
                    if (held != null) held.Held = true;
                }
            }
            if (!stickSeen) _stickFinger = -1;

            var kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 k = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) k.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) k.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) k.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) k.x -= 1;
                if (k != Vector2.zero) raw = k.normalized;
                if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) turbo = true;
                if (kb.digit1Key.wasPressedThisFrame) _p.Pass1 = true;
                if (kb.digit2Key.wasPressedThisFrame) _p.Pass2 = true;
                if (kb.digit3Key.wasPressedThisFrame) _p.Pass3 = true;
                if (kb.spaceKey.wasPressedThisFrame) _p.Action = true;
                if (kb.eKey.wasPressedThisFrame) _p.Spin = true;
                if (kb.qKey.wasPressedThisFrame) _p.Switch = true;
                if (kb.enterKey.wasPressedThisFrame) _p.Snap = true;
            }
            if (_btn["turbo"].Held) turbo = true;
            Stick = Mode == ControlMode.Hidden ? Vector2.zero : Shape(raw);
            Turbo = turbo && Mode != ControlMode.Hidden;
            Draw(radiusPx);
        }

        void Press(Btn b)
        {
            foreach (var kv in _btn)
            {
                if (kv.Value != b) continue;
                switch (kv.Key)
                {
                    case "t1": _p.Pass1 = true; break;
                    case "t2": _p.Pass2 = true; break;
                    case "t3": _p.Pass3 = true; break;
                    case "juke": case "action": _p.Action = true; break;
                    case "spin": _p.Spin = true; break;
                    case "switch": _p.Switch = true; break;
                    case "snap": _p.Snap = true; break;
                }
            }
            b.Held = true;
        }

        Btn HitButton(Vector2 p)
        {
            foreach (var b in _btn.Values)
            {
                if (!b.Visible) continue;
                Vector2 c = b.Rt.position; float r = b.Rt.sizeDelta.x * 0.5f * 1.12f; // a little generous for thumbs
                if ((p - c).sqrMagnitude <= r * r) return b;
            }
            return null;
        }

        Vector2 Shape(Vector2 raw)
        {
            float m = Mathf.Min(1f, raw.magnitude);
            if (m < DeadZone) return Vector2.zero;
            return raw.normalized * Mathf.Pow((m - DeadZone) / (1f - DeadZone), ResponseCurve);
        }

        // ------------------------------------------------------------ UI

        void BuildUi()
        {
            var go = new GameObject("MatchControlsCanvas", typeof(Canvas));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 90;
            _circle = UiKit.Circle(128);
            _base = UiKit.Img(_canvas.transform, "StickBase", _circle, new Color(1, 1, 1, 0.16f));
            _knob = UiKit.Img(_canvas.transform, "StickKnob", _circle, new Color(1, 1, 1, 0.5f));
            Add("turbo", "TURBO", new Color(1f, 0.5f, 0.1f));
            Add("t1", "1", TargetColors[0]);
            Add("t2", "2", TargetColors[1]);
            Add("t3", "RB", TargetColors[2]);
            Add("juke", "JUKE", new Color(0.25f, 0.75f, 1f));
            Add("spin", "SPIN", new Color(0.65f, 0.45f, 1f));
            Add("action", "TACKLE", new Color(0.95f, 0.25f, 0.25f));
            Add("switch", "SWITCH", new Color(0.85f, 0.85f, 0.85f));
            Add("snap", "SNAP", new Color(0.2f, 0.8f, 0.35f));
            SetMode(ControlMode.Hidden);
        }

        void Add(string key, string label, Color c)
        {
            var rt = UiKit.Img(_canvas.transform, key, _circle, c);
            var t = UiKit.Label(rt, label, 30, Color.white);
            _btn[key] = new Btn { Rt = rt, Img = rt.GetComponent<Image>(), Label = t, Color = c };
        }

        void Layout(float radiusPx)
        {
            float H = Screen.height, W = Screen.width;
            float big = H * 0.2f, mid = H * 0.16f;
            Place("turbo", W - big * 0.75f, H * 0.2f, big);
            Place("snap", W - big * 0.85f, H * 0.3f, big * 1.1f);
            // receivers in an arc above-left of turbo
            Place("t1", W - big * 1.85f, H * 0.17f, mid);
            Place("t2", W - big * 1.6f, H * 0.4f, mid);
            Place("t3", W - big * 0.75f, H * 0.47f, mid);
            Place("juke", W - big * 1.85f, H * 0.17f, mid);
            Place("spin", W - big * 1.6f, H * 0.4f, mid);
            Place("action", W - big * 1.85f, H * 0.2f, big * 0.95f);
            Place("switch", W - big * 0.95f, H * 0.47f, mid);
        }

        void Place(string k, float x, float y, float size)
        {
            var b = _btn[k];
            b.Rt.position = new Vector2(x, y);
            b.Rt.sizeDelta = Vector2.one * size;
        }

        void Draw(float radiusPx)
        {
            bool showStick = Mode != ControlMode.Hidden && Mode != ControlMode.PreSnapOffense;
            _base.gameObject.SetActive(showStick); _knob.gameObject.SetActive(showStick);
            Vector2 origin = _stickFinger >= 0 ? _stickOrigin : new Vector2(Screen.width * 0.15f, Screen.height * 0.24f);
            _base.sizeDelta = Vector2.one * radiusPx * 2f; _base.position = origin;
            _knob.sizeDelta = Vector2.one * radiusPx * 0.9f; _knob.position = origin + Stick * radiusPx;
            foreach (var b in _btn.Values)
            {
                if (!b.Visible) continue;
                var c = b.Color; c.a = b.Held ? 0.95f : 0.55f;
                b.Img.color = c;
                b.Rt.localScale = Vector3.one * (b.Held ? 0.93f : 1f);
            }
        }
    }
}
