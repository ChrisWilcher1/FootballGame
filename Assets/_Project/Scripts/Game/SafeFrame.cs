using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>Keeps a rect on the device safe area (anchors as fractions of the screen), re-applied if it changes.</summary>
    public sealed class SafeFrame : MonoBehaviour
    {
        /// <summary>Tests: pretend the safe area is this (fractions of the screen), e.g. an iPhone's Dynamic Island inset.</summary>
        public static Rect? Override;
        Rect _last;

        public static Rect Normalized()
        {
            if (Override.HasValue) return Override.Value;
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            var s = Screen.safeArea;
            if (s.width < 10 || s.height < 10) return new Rect(0, 0, 1, 1);
            // iOS reports landscape insets on both sides; keep them symmetric so centered layouts stay centered
            float side = Mathf.Max(s.xMin, w - s.xMax) / w;
            return new Rect(side, s.yMin / h, 1 - 2 * side, (s.yMax - s.yMin) / h);
        }

        public void Apply()
        {
            _last = Normalized();
            var rt = (RectTransform)transform;
            rt.anchorMin = _last.min; rt.anchorMax = _last.max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        void Update() { if (Normalized() != _last) Apply(); }
    }
}
