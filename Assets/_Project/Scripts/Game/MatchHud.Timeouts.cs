using System;
using FootballGame.Game.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    // Timeouts (Dec 28): a light by each team on the scorebug and the TIMEOUT button: top left over the field, beside the title in the playbook.
    public sealed partial class MatchHud
    {
        static readonly Color TimeoutUsed = new Color(0f, 0f, 0f, 0.45f);
        Graphic _toH, _toA;

        /// <summary>The scorebug lights: lit while the team has its timeout. Hidden where there are none (practice, overtime).</summary>
        public void SetTimeouts(int home, int away, bool show)
        {
            if (_toH.enabled != show) _toH.enabled = _toA.enabled = show;
            _toH.color = home > 0 ? Gold : TimeoutUsed;
            _toA.color = away > 0 ? Gold : TimeoutUsed;
        }

        RectTransform _timeoutRoot, _timeoutBtn, _bookSlot;
        Text _timeoutText;
        /// <summary>Called when TIMEOUT is pressed.</summary>
        public Action OnTimeout;

        /// <summary>
        /// Shows the button when the player can stop the clock. <paramref name="called"/>: he just did, and it says so for a
        /// moment (instead of a toast, which would cover the name tags at the line).
        /// </summary>
        public void TimeoutButton(bool can, bool called)
        {
            bool show = can || called;
            if (_timeoutRoot == null)
            {
                if (!show) return;
                _timeoutRoot = UiKit.SafeChild(_canvas.transform);
                _timeoutRoot.name = "Timeout";
                var over = _timeoutRoot.gameObject.AddComponent<Canvas>(); over.overrideSorting = true; over.sortingOrder = MenuOrder + 1;   // the playbook is open for most of the time between plays
                _timeoutRoot.gameObject.AddComponent<GraphicRaycaster>();
                _timeoutBtn = MenuStyle.Steel(_timeoutRoot, "Button", 14, 3);
                var plate = _timeoutBtn.GetComponent<Graphic>();
                plate.raycastTarget = true; plate.raycastPadding = new Vector4(-14, -16, -14, -16);   // a thumb-sized target
                _timeoutText = TextAt(_timeoutBtn, new Vector2(0.5f, 0.5f), new Vector2(4, 0), new Vector2(212, 76), 34, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
                var btn = _timeoutBtn.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;   // the default fades a disabled button's plate: CLOCK STOPPED was unreadable on the crowd
                btn.onClick.AddListener(() => OnTimeout?.Invoke());
            }
            if (_timeoutRoot.gameObject.activeSelf != show) _timeoutRoot.gameObject.SetActive(show);
            if (!show) return;
            PlaceTimeout();
            _timeoutBtn.GetComponent<Button>().interactable = can && !called;
            string t = called ? "CLOCK\nSTOPPED" : "TIMEOUT";
            if (_timeoutText.text != t) { _timeoutText.text = t; _timeoutText.fontSize = called ? 26 : 34; }
            _timeoutText.color = called ? Gold : Color.white;
        }

        /// <summary>Top left over the field; on the playbook, the room its page keeps for it.</summary>
        void PlaceTimeout()
        {
            if (!MenuOpen || _bookSlot == null)
            {
                UiKit.Place(_timeoutBtn, new Vector2(0f, 1f), new Vector2(136, -76), new Vector2(236, 92));
                return;
            }
            // the page is on a canvas of its own, so the two meet in screen pixels
            var r = ScreenRect(_bookSlot);
            var cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_timeoutRoot, r.min, cam, out var lo);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_timeoutRoot, r.max, cam, out var hi);
            UiKit.Place(_timeoutBtn, new Vector2(0.5f, 0.5f), (lo + hi) * 0.5f - _timeoutRoot.rect.center, hi - lo);
        }

        public bool TimeoutButtonShowing => _timeoutRoot != null && _timeoutRoot.gameObject.activeSelf;

        /// <summary>Is this screen point (pixels) on the button?</summary>
        public bool OnTimeoutButton(Vector2 screen)
        {
            if (!TimeoutButtonShowing) return false;
            var cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(_timeoutBtn, screen, cam, new Vector4(-14, -16, -14, -16));
        }
    }
}
