using System;
using System.Collections.Generic;
using FootballGame.Game.Controls;
using UnityEngine;

namespace FootballGame.Game.Menu
{
    /// <summary>Every setting, from the main menu or a paused game (which has a few of its own). A change is saved right away.</summary>
    public sealed class SettingsPage : MenuPage
    {
        public override string Name => "Settings";
        public override int Depth => 2;
        const float RowH = 78f;
        readonly List<Action> _show = new List<Action>();
        readonly Action _back, _changed;
        readonly bool _career;

        public SettingsPage() { }
        /// <summary>In a match: what BACK and a change do, and whether it is a career game.</summary>
        public SettingsPage(Action back, Action changed, bool career) { _back = back; _changed = changed; _career = career; }

        protected override void GoBack() { if (_back != null) _back(); else base.GoBack(); }

        protected override void Build()
        {
            ControlSettings.EnsureLoaded();
            Behind();
            Head("SETTINGS");
            var l = Piece(Style.Panel(Stage, 0, 120, 664, 7 * RowH + 12));
            Choice(l, 0, "Control help", () => ControlSettings.Assist.ToString(), d => ControlSettings.Assist = (AssistLevel)Around((int)ControlSettings.Assist + d, 3));
            Choice(l, 1, "Button layout", () => ControlSettings.Scheme.ToString(), d => ControlSettings.Scheme = (ControlScheme)Around((int)ControlSettings.Scheme + d, 2));
            Choice(l, 2, "Button size", () => Percent(ControlSettings.ButtonScale), d => ControlSettings.ButtonScale = Step(ControlSettings.ButtonScale, d, 0.85f, 1.3f));
            Choice(l, 3, "Button opacity", () => Percent(ControlSettings.Opacity), d => ControlSettings.Opacity = Step(ControlSettings.Opacity, d, 0.4f, 1f));
            Choice(l, 4, "Buttons on", () => ControlSettings.LeftHanded ? "Left" : "Right", d => ControlSettings.LeftHanded = !ControlSettings.LeftHanded);
            Toggle(l, 5, "Vibration", () => ControlSettings.HapticsOn, v => ControlSettings.HapticsOn = v);
            Toggle(l, 6, "Swipe moves", () => ControlSettings.Gestures, v => ControlSettings.Gestures = v);
            int rows = _back == null ? 4 : _career ? 6 : 5;
            var r = Piece(Style.Panel(Stage, 684, 120, 656, rows * RowH + 12));
            Toggle(r, 0, "Defense flicks", () => ControlSettings.DefenseFlicks, v => ControlSettings.DefenseFlicks = v);
            Toggle(r, 1, "Instant replays", () => MatchRunner.ReplaysOn, v => MatchRunner.ReplaysOn = v);
            Toggle(r, 2, "Coach tips", () => Tips.On, v => { Tips.On = v; if (v) Tips.Reset(); });
            Toggle(r, 3, "Pass target", () => PassTargetView.On, v => PassTargetView.On = v);
            if (rows > 4) Toggle(r, 4, "Ratings before the snap", () => MatchRunner.RatingTagsOn, v => MatchRunner.RatingTagsOn = v);
            if (rows > 5) Choice(r, 5, "Your other unit", () => MatchRunner.WatchLive ? "Live" : "Tracker", d => MatchRunner.WatchLive = !MatchRunner.WatchLive);
            if (_back != null) return;
            var stamp = Resources.Load<TextAsset>("build_stamp");
            Piece(Style.Words(Stage, 688, 466, 640, 60, "To report a problem, pause a game and tap REPORT A PROBLEM.", 24, MenuTone.Soft));
            Piece(Style.Words(Stage, 688, 526, 640, 32, stamp != null ? stamp.text.Trim() : "Development build", 22, MenuTone.Soft));
        }

        public static int Around(int v, int n) => (v % n + n) % n;

        /// <summary>One 15% step up or down, from one end round to the other.</summary>
        public static float Step(float v, int dir, float low, float high)
        {
            int n = Mathf.RoundToInt((high - low) / 0.15f) + 1;
            return low + 0.15f * Around(Mathf.RoundToInt((v - low) / 0.15f) + dir, n);
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100) + "%";

        void Label(RectTransform panel, int row, string text) => Style.Words(panel, 28, 6 + row * RowH, 330, RowH, text, 28);

        void Choice(RectTransform panel, int row, string text, Func<string> value, Action<int> change)
        {
            Label(panel, row, text);
            float y = 6 + row * RowH, w = panel.sizeDelta.x;
            var v = Style.Words(panel, w - 270, y, 150, RowH, "", 28, MenuTone.Plain, TextAnchor.MiddleCenter, true);
            Style.Arrow(panel, w - 346, y + 3, RowH - 6, -1, () => { change(-1); Keep(); }).name = "Prev " + text;
            Style.Arrow(panel, w - 98, y + 3, RowH - 6, 1, () => { change(1); Keep(); }).name = "Next " + text;
            _show.Add(() => v.text = value());
        }

        void Toggle(RectTransform panel, int row, string text, Func<bool> value, Action<bool> change)
        {
            Label(panel, row, text);
            var set = Style.Switch(panel, panel.sizeDelta.x - 126, 6 + row * RowH + (RowH - 48) * 0.5f, () => { change(!value()); Keep(); });
            _show.Add(() => set(value()));
        }

        void Keep() { ControlSettings.Save(); _changed?.Invoke(); Refresh(); }
        public override void Refresh() { foreach (var s in _show) s(); }
    }
}
