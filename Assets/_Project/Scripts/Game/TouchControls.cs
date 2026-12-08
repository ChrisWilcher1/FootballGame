using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace FootballGame.Game
{
    /// <summary>
    /// Mobile controls for the labs: a floating stick that appears wherever the left thumb lands, and a
    /// TURBO button held with the right thumb. In the editor, WASD or the arrow keys steer and Shift is turbo.
    /// The stick has a small dead zone and a gentle response curve so small thumb moves give fine control.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        [Tooltip("Stick radius as a share of screen height.")]
        public float StickRadius = 0.11f;
        [Range(0f, 0.3f)] public float DeadZone = 0.08f;
        [Range(1f, 2f)] public float ResponseCurve = 1.25f;

        /// <summary>Stick direction in field terms: x across the field, y down the field. Length 0..1.</summary>
        public Vector2 Stick { get; private set; }
        public bool Turbo { get; private set; }

        private int _stickFinger = -1;
        private Vector2 _stickOrigin;
        private RectTransform _base, _knob, _turbo;
        private Image _turboImage;
        private Canvas _canvas;

        private void OnEnable() { EnhancedTouchSupport.Enable(); }
        private void OnDisable() { EnhancedTouchSupport.Disable(); }

        private void Start() { BuildUi(); }

        private void Update()
        {
            float radiusPx = StickRadius * Screen.height;
            Vector2 raw = Vector2.zero;
            bool turbo = false;
            bool stickSeen = false;

            foreach (var t in Touch.activeTouches)
            {
                Vector2 p = t.screenPosition;
                bool leftHalf = p.x < Screen.width * 0.5f;
                if (t.phase == UnityEngine.InputSystem.TouchPhase.Began && leftHalf && _stickFinger < 0)
                {
                    _stickFinger = t.finger.index;
                    _stickOrigin = p;
                }
                if (t.finger.index == _stickFinger)
                {
                    stickSeen = true;
                    Vector2 d = p - _stickOrigin;
                    if (d.magnitude > radiusPx) { _stickOrigin = p - d.normalized * radiusPx; d = p - _stickOrigin; } // the base follows a thumb that slides past the edge
                    raw = d / radiusPx;
                }
                else if (!leftHalf) turbo = true;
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
            }

            Stick = Shape(raw);
            Turbo = turbo;
            DrawUi(radiusPx);
        }

        private Vector2 Shape(Vector2 raw)
        {
            float m = Mathf.Min(1f, raw.magnitude);
            if (m < DeadZone) return Vector2.zero;
            float s = Mathf.Pow((m - DeadZone) / (1f - DeadZone), ResponseCurve);
            return raw.normalized * s;
        }

        // ---------- simple runtime UI (final controls come with the HUD in Phase 2) ----------
        private void BuildUi()
        {
            var go = new GameObject("TouchControlsCanvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            var circle = MakeCircleSprite(128);
            _base = MakeImage("StickBase", circle, new Color(1, 1, 1, 0.18f));
            _knob = MakeImage("StickKnob", circle, new Color(1, 1, 1, 0.55f));
            _turbo = MakeImage("Turbo", circle, new Color(1f, 0.55f, 0.1f, 0.35f));
            _turboImage = _turbo.GetComponent<Image>();
            var label = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(_turbo, false);
            label.text = "TURBO";
            label.alignment = TextAnchor.MiddleCenter;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontStyle = FontStyle.Bold;
            label.resizeTextForBestFit = true;
            label.color = Color.white;
            var lr = label.rectTransform;
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        }

        private RectTransform MakeImage(string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(Image));
            go.transform.SetParent(_canvas.transform, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        private void DrawUi(float radiusPx)
        {
            if (_base == null) return;
            bool active = _stickFinger >= 0;
            Vector2 origin = active ? _stickOrigin : new Vector2(Screen.width * 0.16f, Screen.height * 0.24f);
            _base.sizeDelta = Vector2.one * radiusPx * 2f;
            _base.position = origin;
            _knob.sizeDelta = Vector2.one * radiusPx * 0.9f;
            _knob.position = origin + Stick * radiusPx;
            float tb = Screen.height * 0.17f;
            _turbo.sizeDelta = Vector2.one * tb;
            _turbo.position = new Vector2(Screen.width - tb * 0.9f, Screen.height * 0.24f);
            _turboImage.color = Turbo ? new Color(1f, 0.55f, 0.1f, 0.8f) : new Color(1f, 0.55f, 0.1f, 0.35f);
        }

        private static Sprite MakeCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    byte a = (byte)(Mathf.Clamp01(r - d) * 255);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
