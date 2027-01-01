using System;
using System.Threading.Tasks;
using FootballGame.Sim.Net;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Does this phone play the same game as every other device? (Dec 29, before Ranked.) Runs <see cref="DeviceCheck"/>
    /// as soon as it opens and says it in one line, green or red. SEND RESULT shares the details as text.
    /// </summary>
    public sealed class DeviceCheckScreen : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Green = new Color(0.3f, 0.9f, 0.45f);
        static readonly Color Red = new Color(1f, 0.45f, 0.4f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);
        static readonly Color Panel = new Color(0.06f, 0.075f, 0.12f, 0.97f);
        static readonly Color Btn = new Color(0.12f, 0.15f, 0.22f, 0.95f);
        static readonly Color Soft = new Color(0.78f, 0.84f, 0.95f);
        const float BarWidth = 1100;

        public Action OnClose;
        public DeviceCheck Check { get; private set; }
        /// <summary>The check has ended and the result is on the screen.</summary>
        public bool Finished { get; private set; }

        Canvas _canvas;
        Sprite _round, _slant;
        Task _task;
        float _started, _took;
        Text _head, _line, _code;
        RectTransform _bar, _again, _send;
        Image _edge;

        void Start()
        {
            var go = new GameObject("DeviceCheckCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 96;   // over the head-to-head page it opens from
            _round = UiKit.RoundRect(64, 16); _slant = UiKit.Slant(512, 96, 0.35f);
            var dim = UiKit.Bleed(Img(go.transform, "Dim", null, new Color(0.012f, 0.022f, 0.045f, 1f)));
            dim.GetComponent<Image>().raycastTarget = true;   // nothing underneath can be tapped
            var p = UiKit.SetupCanvas(go);

            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(1400, 120), 96, "DEVICE CHECK", Color.white, FontStyle.BoldAndItalic);
            UiKit.Place(Img(p, "Rule", _slant, Gold), new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(520, 8));
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(1600, 40), 28, "BOTH DEVICES IN AN ONLINE GAME MUST WORK OUT EXACTLY THE SAME PLAYS", Soft, FontStyle.BoldAndItalic);

            var box = Img(p, "Box", _round, Panel); UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1300, 440));
            var edge = Img(box, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(1300, 8)); _edge = edge.GetComponent<Image>();
            _head = Label(box, new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(1200, 100), 76, "", Color.white, FontStyle.BoldAndItalic);
            _line = Label(box, new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(1200, 50), 34, "", Color.white);
            var track = Img(box, "Track", null, new Color(0.02f, 0.03f, 0.05f, 1f)); UiKit.Place(track, new Vector2(0.5f, 0.5f), new Vector2(0, -45), new Vector2(BarWidth, 14));
            _bar = Img(track, "Bar", null, Gold); UiKit.Place(_bar, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0, 14), new Vector2(0f, 0.5f));
            _code = Label(box, new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(1200, 60), 48, "", Gold, FontStyle.BoldAndItalic);
            Label(box, new Vector2(0.5f, 0f), new Vector2(0, 48), new Vector2(1200, 36), 24, Device(), Soft);

            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, Close);
            _again = Button(p, new Vector2(0.5f, 0f), new Vector2(0, 72), new Vector2(480, 84), "RUN AGAIN", 38, Btn, Run);
            _send = Button(p, new Vector2(1f, 0f), new Vector2(-260, 72), new Vector2(400, 84), "SEND RESULT", 38, Gold, Send, Ink);
            Run();
        }

        void Run()
        {
            if (_task != null && !_task.IsCompleted) return;
            Finished = false;
            _again.gameObject.SetActive(false); _send.gameObject.SetActive(false);
            _head.color = Color.white; _edge.color = _bar.GetComponent<Image>().color = Gold;
            _head.text = "CHECKING THIS DEVICE"; _code.text = "";
            _started = Time.realtimeSinceStartup;
            OnlineSession.KeepAwake(true);
            var c = Check = new DeviceCheck();
            _task = Task.Run(() => c.Run());   // off the main thread, so the bar moves
        }

        void Update()
        {
            if (_task == null || Finished) return;
            _bar.sizeDelta = new Vector2(BarWidth * Check.Done / DeviceCheck.Count, 14);
            _line.text = $"TEST GAME {Mathf.Min(Check.Done + 1, DeviceCheck.Count)} OF {DeviceCheck.Count}";
            if (_task.IsCompleted) Show();
        }

        void Show()
        {
            Finished = true;
            _took = Time.realtimeSinceStartup - _started;
            OnlineSession.KeepAwake(false);
            bool broke = Check.Error != null || Check.Done < DeviceCheck.Count, ok = Check.Matches;
            var c = ok ? Green : Red;
            _head.text = broke ? "THE CHECK DIDN'T FINISH" : ok ? "THIS DEVICE MATCHES" : "THIS DEVICE DOESN'T MATCH";
            _line.text = broke ? "RUN IT AGAIN, THEN SEND THE RESULT" : $"{Check.Same} OF {DeviceCheck.Count} TEST GAMES CAME OUT THE SAME";
            _head.color = _edge.color = _bar.GetComponent<Image>().color = c;
            _code.text = "CODE  " + Check.Code;
            _again.gameObject.SetActive(true); _send.gameObject.SetActive(true);
            Debug.Log(Report());
        }

        static string Device() => $"{SystemInfo.deviceModel}  ·  {SystemInfo.operatingSystem}  ·  {Build()}".ToUpperInvariant();

        static string Build()
        {
            var stamp = Resources.Load<TextAsset>("build_stamp");
            return stamp != null ? stamp.text.Trim() : "dev build";
        }

        /// <summary>The whole result as text, for a message or a bug report.</summary>
        public string Report()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Device check: {_head.text}");
            sb.AppendLine($"{SystemInfo.deviceModel}, {SystemInfo.operatingSystem}, {Build()}, rules {Sim.Matches.Match.RulesVersion}");
            sb.AppendLine($"Code {Check.Code}, games {Check.Same} of {DeviceCheck.Count} the same, math {(Check.MathSame ? "same" : "different")}, {_took:0.0} s");
            if (Check.Error != null) sb.AppendLine(Check.Error);
            if (!Check.Matches)
                for (int i = 0; i < Check.Done; i++) sb.AppendLine($"{i + 1}: {Check.Games[i]:x16}");
            return sb.ToString();
        }

        void Send()
        {
            if (!Share.Text(Report())) _line.text = "RESULT COPIED  ·  PASTE IT IN A MESSAGE";
        }

        void Close()
        {
            OnClose?.Invoke();
            Destroy(_canvas.gameObject);
            Destroy(this);
        }

        void OnDestroy()
        {
            Check?.Stop();
            if (!Finished) OnlineSession.KeepAwake(false);
        }

        RectTransform Button(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, int fontSize, Color bg, Action click, Color? fg = null)
        {
            var b = Img(parent, "Btn", _slant, bg);
            UiKit.Place(b, anchor, pos, size);
            b.GetComponent<Image>().raycastTarget = true;
            b.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => click());
            var t = Label(b, new Vector2(0.5f, 0.5f), new Vector2(0, 2), size - new Vector2(30, 10), fontSize, text, fg ?? Color.white, FontStyle.BoldAndItalic);
            if (fg != null) t.GetComponent<Shadow>().enabled = false;
            return b;
        }

        static RectTransform Img(Transform parent, string name, Sprite sprite, Color c)
        {
            var rt = UiKit.Img(parent, name, sprite, c);
            var img = rt.GetComponent<Image>();
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return rt;
        }

        static Text Label(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, string text, Color color, FontStyle style = FontStyle.Bold)
        {
            var holder = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(parent, false);
            UiKit.Place(holder, anchor, pos, size);
            return UiKit.Label(holder, text, fontSize, color, TextAnchor.MiddleCenter, style);
        }
    }
}
