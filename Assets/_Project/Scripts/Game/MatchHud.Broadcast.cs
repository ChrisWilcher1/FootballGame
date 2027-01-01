using System;
using System.Collections.Generic;
using FootballGame.Game.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>One play on the drive tracker, in the offense's yards (0 its own goal line, 100 the other).</summary>
    public sealed class DriveRow
    {
        public double From, To;
        public string Down, Text;
        public bool Big, Score, Turnover, Kick;
    }

    // The broadcast pieces (Dec 15): the drive tracker for the unit you don't play (S1), the REPLAY bug (O1),
    // a corner button (skip a replay, skip to your series), and coach tips (O3).
    public sealed partial class MatchHud
    {
        // ------------------------------------------------------------ REPLAY bug and the corner button

        RectTransform _replay, _action;
        Image _replayDot;
        Text _actionText;
        Action _actionClick;

        public void ReplayTag(bool show)
        {
            if (_replay == null)
            {
                _replay = MenuStyle.Steel(_canvas.transform, "ReplayTag", 18, 3);
                UiKit.Place(_replay, new Vector2(0f, 1f), new Vector2(40, -40), new Vector2(300, 74), new Vector2(0f, 1f));
                var dot = Img(_replay, "Dot", _circle, new Color(0.95f, 0.15f, 0.15f));
                UiKit.Place(dot, new Vector2(0f, 0.5f), new Vector2(46, 0), new Vector2(26, 26));
                _replayDot = dot.GetComponent<Image>();
                var t = TextAt(_replay, new Vector2(0f, 0.5f), new Vector2(78, 0), new Vector2(210, 56), 44, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), FontStyle.BoldAndItalic);
                t.text = "REPLAY";
            }
            if (_replay.gameObject.activeSelf != show) _replay.gameObject.SetActive(show);
            if (show) { var c = _replayDot.color; c.a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f); _replayDot.color = c; _replay.SetAsLastSibling(); }
        }

        /// <summary>A pill button in the lower right (SKIP, SKIP TO MY SERIES). Hidden when show is false.</summary>
        public void ActionButton(string label, bool show, Action click)
        {
            if (_action == null)
            {
                _action = MenuStyle.Steel(_canvas.transform, "ActionButton", 18, 3);
                UiKit.Place(_action, new Vector2(1f, 0f), new Vector2(-40, 150), new Vector2(380, 84), new Vector2(1f, 0f));
                _action.GetComponent<Graphic>().raycastTarget = true;
                _actionText = TextAt(_action, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(340, 70), 32, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
                _actionText.resizeTextForBestFit = true; _actionText.resizeTextMinSize = 18;
                _action.gameObject.AddComponent<Button>().onClick.AddListener(() => _actionClick?.Invoke());
            }
            _actionClick = click;
            if (show) { _actionText.text = label; _action.SetAsLastSibling(); }
            if (_action.gameObject.activeSelf != show) _action.gameObject.SetActive(show);
        }

        // ------------------------------------------------------------ coach tips

        RectTransform _tip;
        Text _tipHead, _tipText;
        float _tipT;

        /// <summary>A short coach tip over the bottom of the screen for a few seconds.</summary>
        public void Tip(string head, string text, float secs = 4.5f)
        {
            if (_tip == null)
            {
                _tip = MenuStyle.Steel(_canvas.transform, "CoachTip", 20, 3);
                UiKit.Place(_tip, new Vector2(0.5f, 0f), new Vector2(0, 440), new Vector2(1100, 118));   // above the hint line, the SKIP button (lower right, up to y 234) and the big action button
                _tipHead = TextAt(_tip, new Vector2(0f, 1f), new Vector2(34, -10), new Vector2(1040, 36), 24, TextAnchor.UpperLeft, new Vector2(0f, 1f), FontStyle.BoldAndItalic);
                _tipHead.color = Gold;
                _tipText = TextAt(_tip, new Vector2(0f, 0f), new Vector2(34, 12), new Vector2(1040, 64), 30, TextAnchor.MiddleLeft, new Vector2(0f, 0f));
                _tipText.resizeTextForBestFit = true; _tipText.resizeTextMinSize = 18;
            }
            // on an iPad the thumb buttons reach in further and there is room under the backs: the tip moves to the side
            // the buttons are not on, and down to just above the score, off the quarterback
            var room = ((RectTransform)_canvas.transform).rect;
            bool wide = room.width > room.height * 1.6f;
            _tip.anchoredPosition = wide ? new Vector2(0f, 440f) : new Vector2(FootballGame.Game.Controls.ControlSettings.LeftHanded ? 170f : -170f, 185f);
            _tipHead.text = head; _tipText.text = text;
            _tipT = secs;
            _tip.SetAsLastSibling();
            _tip.gameObject.SetActive(true);
        }

        public void HideTip() { if (_tip != null) _tip.gameObject.SetActive(false); }

        public bool TipShowing => _tip != null && _tip.gameObject.activeSelf;

        void LateUpdate()
        {
            if (_tip != null && _tip.gameObject.activeSelf)
            {
                _tipT -= Time.unscaledDeltaTime;
                if (_tipT <= 0 || MenuOpen) _tip.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------ the drive tracker

        RectTransform _drive, _driveRows, _driveSkip;
        Text _driveTitle, _driveSub, _driveScore;
        readonly List<GameObject> _driveBits = new List<GameObject>();
        Action _driveSkipClick;
        const float FieldW = 1380, FieldH = 320;

        public bool DriveShowing => _drive != null && _drive.gameObject.activeSelf;

        /// <summary>
        /// The drive chart: a field strip with one arrow per play (left to right toward the end zone the offense
        /// attacks), the last few plays as play-by-play lines, the score and a SKIP button. Shows the first
        /// <paramref name="shown"/> rows.
        /// </summary>
        public void ShowDrive(string title, string sub, Color offense, Color defense, List<DriveRow> rows, int shown, string score, Action skip)
        {
            if (_drive == null) BuildDrive();
            _driveSkipClick = skip;
            _drive.gameObject.SetActive(true);
            _drive.SetAsLastSibling();
            HideUnderMenu(true);
            _driveTitle.text = title; _driveSub.text = sub ?? ""; _driveScore.text = score ?? "";
            foreach (var g in _driveBits) Destroy(g);
            _driveBits.Clear();
            // end zones in the two teams' colors
            var ezL = Chip(_driveRows, "EzOwn", new Color(offense.r * 0.8f, offense.g * 0.8f, offense.b * 0.8f, 0.95f));
            UiKit.Place(ezL, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(FieldW / 12f, FieldH), new Vector2(0f, 0.5f)); _driveBits.Add(ezL.gameObject);
            var ezR = Chip(_driveRows, "EzTheirs", new Color(defense.r * 0.8f, defense.g * 0.8f, defense.b * 0.8f, 0.95f));
            UiKit.Place(ezR, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(FieldW / 12f, FieldH), new Vector2(1f, 0.5f)); _driveBits.Add(ezR.gameObject);
            for (int y = 10; y <= 90; y += 10)
            {
                var ln = Img(_driveRows, "Yd", null, new Color(1, 1, 1, y == 50 ? 0.55f : 0.28f));
                UiKit.Place(ln, new Vector2(0f, 0.5f), new Vector2(X(y), 0), new Vector2(3, FieldH), new Vector2(0.5f, 0.5f)); _driveBits.Add(ln.gameObject);
                var num = TextAt(_driveRows, new Vector2(0f, 0f), new Vector2(X(y), 6), new Vector2(60, 26), 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f));
                num.text = (y <= 50 ? y : 100 - y).ToString(); num.color = new Color(1, 1, 1, 0.5f); _driveBits.Add(num.transform.parent.gameObject);
            }
            int first = Math.Max(0, shown - 8);
            float rowH = (FieldH - 50) / 8f;
            for (int i = first; i < shown && i < rows.Count; i++)
            {
                var r = rows[i];
                float y = FieldH * 0.5f - 22 - (i - first) * rowH - rowH * 0.5f;
                float x0 = X(r.From), x1 = X(r.To);
                Color c = r.Turnover ? new Color(0.95f, 0.3f, 0.25f) : r.Score ? Gold : r.Big ? new Color(1f, 0.9f, 0.45f) : r.Kick ? new Color(0.75f, 0.8f, 0.9f) : new Color(0.85f, 0.95f, 1f);
                var bar = Chip(_driveRows, "Play", c);
                UiKit.Place(bar, new Vector2(0f, 0.5f), new Vector2(Mathf.Min(x0, x1), y), new Vector2(Mathf.Max(8, Mathf.Abs(x1 - x0)), 10), new Vector2(0f, 0.5f));
                _driveBits.Add(bar.gameObject);
                var tip = Img(_driveRows, "Head", _circle, c);
                UiKit.Place(tip, new Vector2(0f, 0.5f), new Vector2(x1, y), new Vector2(22, 22)); _driveBits.Add(tip.gameObject);
                var from = Img(_driveRows, "Start", _circle, new Color(1, 1, 1, 0.6f));
                UiKit.Place(from, new Vector2(0f, 0.5f), new Vector2(x0, y), new Vector2(10, 10)); _driveBits.Add(from.gameObject);
            }
            // play-by-play: the newest four lines, newest last
            var sb = new System.Text.StringBuilder();
            for (int i = Math.Max(0, shown - 4); i < shown && i < rows.Count; i++)
            {
                if (sb.Length > 0) sb.Append('\n');
                var r = rows[i];
                if (!string.IsNullOrEmpty(r.Down)) sb.Append(r.Down).Append("   ");
                sb.Append(r.Text);
            }
            var pbp = TextAt(_drive, new Vector2(0.5f, 0f), new Vector2(-200, 112), new Vector2(944, 176), 30, TextAnchor.LowerLeft);
            pbp.text = sb.ToString(); _driveBits.Add(pbp.transform.parent.gameObject);
        }

        public void HideDrive()
        {
            if (_drive == null || !_drive.gameObject.activeSelf) return;
            _drive.gameObject.SetActive(false);
            HideUnderMenu(false);
        }

        static float X(double yards) => (float)((10 + Math.Max(-5, Math.Min(105, yards))) / 120.0 * FieldW);

        void BuildDrive()
        {
            _drive = new GameObject("DriveTracker", typeof(RectTransform)).GetComponent<RectTransform>();
            _drive.SetParent(_canvas.transform, false);
            UiKit.Fill(_drive);
            UiKit.Bleed(Img(_drive, "Dim", null, new Color(0.027f, 0.031f, 0.039f, 0.84f)));
            var head = MenuStyle.Steel(_drive, "Header", 24, 4);
            UiKit.Place(head, new Vector2(0.5f, 1f), new Vector2(0, -78), new Vector2(1400, 92));
            _driveTitle = TextAt(head, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 60), 50, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            MenuStyle.Brush(_driveTitle);
            var subPlate = Chip(_drive, "SubPlate", new Color(0.03f, 0.04f, 0.08f, 0.88f));
            UiKit.Place(subPlate, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(1240, 42));
            _driveSub = TextAt(_drive, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(1300, 36), 26, TextAnchor.MiddleCenter);
            _driveSub.color = new Color(0.78f, 0.84f, 0.95f);
            var field = Chip(_drive, "Field", new Color(0.09f, 0.26f, 0.15f, 1f), 16);
            UiKit.Place(field, new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(FieldW + 24, FieldH + 24), new Vector2(0.5f, 1f));
            _driveRows = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
            _driveRows.SetParent(field, false);
            UiKit.Place(_driveRows, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(FieldW, FieldH));
            // the play-by-play sits over the field (the midfield logo): a dark panel behind it
            var pbpBg = MenuStyle.Steel(_drive, "PbpPlate", 20, 3);
            UiKit.Place(pbpBg, new Vector2(0.5f, 0f), new Vector2(-200, 112), new Vector2(1004, 200));
            var scoreBg = MenuStyle.Steel(_drive, "Score", 16, 3);
            UiKit.Place(scoreBg, new Vector2(0.5f, 0f), new Vector2(512, 177), new Vector2(380, 70));
            _driveScore = TextAt(scoreBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 60), 34, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            _driveSkip = MenuStyle.Steel(_drive, "Skip", 18, 3);
            UiKit.Place(_driveSkip, new Vector2(0.5f, 0f), new Vector2(512, 71), new Vector2(380, 118));
            _driveSkip.GetComponent<Graphic>().raycastTarget = true;
            var st = TextAt(_driveSkip, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 70), 34, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            st.text = "SKIP";
            _driveSkip.gameObject.AddComponent<Button>().onClick.AddListener(() => _driveSkipClick?.Invoke());
        }
    }
}
