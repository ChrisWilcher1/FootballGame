using System;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// The tutorial's lesson list (title screen TUTORIAL, the first-launch offer, ALL LESSONS after a lesson): four
    /// lessons in order, each played on the real field with your team. A tick marks the ones you've finished; the
    /// next one to do is highlighted.
    /// </summary>
    public sealed class TutorialScreen : MonoBehaviour
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Green = new Color(0.3f, 0.9f, 0.45f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);
        static readonly Color Panel = new Color(0.06f, 0.075f, 0.12f, 0.97f);
        static readonly Color Btn = new Color(0.12f, 0.15f, 0.22f, 0.95f);
        static readonly Color Soft = new Color(0.78f, 0.84f, 0.95f);

        public Action OnClose;
        public int Home, Away;

        Canvas _canvas;
        Sprite _round, _slant, _fade;

        /// <summary>The first lesson not yet done (0 when all are).</summary>
        public static int NextLesson()
        {
            for (int i = 0; i < Tutorial.Lessons.Length; i++) if (!Tutorial.IsDone(i)) return i;
            return 0;
        }

        void Start()
        {
            var go = new GameObject("TutorialCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 95;
            _round = UiKit.RoundRect(64, 16); _slant = UiKit.Slant(512, 96, 0.35f); _fade = UiKit.Fade(64, false);
            var p = go.GetComponent<RectTransform>();
            UiKit.Fill(Img(p, "Dim", _fade, new Color(0.01f, 0.02f, 0.04f, 0.95f)));
            UiKit.Fill(Img(p, "Dim2", null, new Color(0.01f, 0.02f, 0.04f, 0.6f)));
            p = UiKit.SetupCanvas(go);   // everything else stays inside the safe area

            var h = League.Teams[Home];
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(1400, 120), 96, "TUTORIAL", Color.white, FontStyle.BoldAndItalic);
            var bar = Img(p, "Bar", _slant, Gold); UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(520, 8));
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(1600, 40), 28,
                $"LEARN THE CONTROLS ON THE FIELD WITH THE {h.City} {h.Name}  ·  ONE MOVE AT A TIME  ·  ABOUT 2 MINUTES A LESSON".ToUpperInvariant(), Soft, FontStyle.BoldAndItalic);

            int n = Tutorial.Lessons.Length, next = NextLesson();
            bool allDone = true; for (int i = 0; i < n; i++) allDone &= Tutorial.IsDone(i);
            for (int i = 0; i < n; i++)
            {
                int k = i;
                var l = Tutorial.Lessons[i];
                bool done = Tutorial.IsDone(i), up = !allDone && i == next;
                var box = Img(p, "Lesson" + i, _round, Panel); UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2((i - (n - 1) * 0.5f) * 450, -30), new Vector2(420, 500));
                var edge = Img(box, "Edge", _round, done ? Green : Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(420, 6));
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -44), new Vector2(380, 34), 26, $"LESSON {i + 1}", Soft, FontStyle.BoldAndItalic);
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -96), new Vector2(380, 56), 48, l.Name, done ? Green : Gold, FontStyle.BoldAndItalic);
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -178), new Vector2(380, 80), 26, l.Blurb, Color.white);
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -250), new Vector2(380, 36), 22, $"{l.Steps.Length} MOVES", Soft);
                Label(box, new Vector2(0.5f, 0f), new Vector2(0, 160), new Vector2(380, 40), 28, done ? "COMPLETED" : up ? "UP NEXT" : "NOT DONE YET", done ? Green : up ? Gold : Soft, FontStyle.BoldAndItalic);
                Button(box, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(330, 96), done ? "AGAIN" : "START", 50, up || (allDone && i == 0) ? Gold : Btn, () => Tutorial.Begin(k, Home, Away), up || (allDone && i == 0) ? Ink : (Color?)null);
            }
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, Close);
        }

        void Close()
        {
            OnClose?.Invoke();
            Destroy(_canvas.gameObject);
            Destroy(this);
        }

        void Button(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, int fontSize, Color bg, Action click, Color? fg = null)
        {
            var b = Img(parent, "Btn", _slant, bg);
            UiKit.Place(b, anchor, pos, size);
            b.GetComponent<Image>().raycastTarget = true;
            b.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => click());
            Label(b, new Vector2(0.5f, 0.5f), new Vector2(0, 2), size - new Vector2(30, 10), fontSize, text, fg ?? Color.white, FontStyle.BoldAndItalic);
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
