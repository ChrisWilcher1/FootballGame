using System;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Practice from the title screen: pick a drill (passing, running or tackling) and run ten reps on the real field
    /// with the team picked on the title screen, against the other card's team as the scout team. Nothing is at
    /// stake; each drill keeps your best score on this phone.
    /// </summary>
    public sealed class PracticeScreen : MonoBehaviour
    {
        public const int Reps = 10;
        static readonly Color Gold = new Color(1f, 0.8f, 0.18f);
        static readonly Color Ink = new Color(0.035f, 0.045f, 0.075f, 0.94f);
        static readonly Color Panel = new Color(0.06f, 0.075f, 0.12f, 0.97f);
        static readonly Color Btn = new Color(0.12f, 0.15f, 0.22f, 0.95f);
        static readonly Color Soft = new Color(0.78f, 0.84f, 0.95f);

        public Action OnClose;
        public int Home, Away;

        Canvas _canvas;
        Sprite _round, _slant, _fade;

        static string Key(DrillKind k) => "fg.practice.best." + (int)k;
        /// <summary>Your best number of good reps in this drill (-1 if never run).</summary>
        public static int Best(DrillKind k) => PlayerPrefs.GetInt(Key(k), -1);
        /// <summary>Keeps a finished practice's score; true when it is a new best.</summary>
        public static bool Record(DrillKind k, int good)
        {
            if (good <= Best(k)) return false;
            PlayerPrefs.SetInt(Key(k), good); PlayerPrefs.Save();
            return true;
        }

        static readonly (DrillKind kind, string blurb)[] Drills =
        {
            (DrillKind.Pass, "YOU'RE THE QUARTERBACK\nPASS PLAYS ONLY"),
            (DrillKind.Run, "HAND IT OFF AND HIT THE HOLE\nRUN PLAYS ONLY"),
            (DrillKind.Tackle, "YOU'RE ON DEFENSE\nTHEY ONLY RUN THE BALL"),
        };

        void Start()
        {
            var go = new GameObject("PracticeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 95;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            _round = UiKit.RoundRect(64, 16); _slant = UiKit.Slant(512, 96, 0.35f); _fade = UiKit.Fade(64, false);
            var p = go.GetComponent<RectTransform>();
            UiKit.Fill(Img(p, "Dim", _fade, new Color(0.01f, 0.02f, 0.04f, 0.95f)));
            UiKit.Fill(Img(p, "Dim2", null, new Color(0.01f, 0.02f, 0.04f, 0.6f)));
            p = UiKit.SetupCanvas(go);   // everything else stays inside the safe area

            var h = League.Teams[Home]; var a = League.Teams[Away];
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -95), new Vector2(1400, 120), 96, "PRACTICE", Color.white, FontStyle.BoldAndItalic);
            var bar = Img(p, "Bar", _slant, Gold); UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(520, 8));
            Label(p, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(1500, 40), 28,
                $"{h.City} {h.Name} against the {a.Name} scout team  ·  {Reps} reps  ·  nothing on the line".ToUpperInvariant(), Soft, FontStyle.BoldAndItalic);

            for (int i = 0; i < Drills.Length; i++)
            {
                var (kind, blurb) = Drills[i];
                var d = new DrillMode { Kind = kind };
                var box = Img(p, "Drill" + i, _round, Panel); UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 560, -30), new Vector2(520, 520));
                var edge = Img(box, "Edge", _round, Gold); UiKit.Place(edge, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(520, 6));
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(480, 56), 48, d.Name, Gold, FontStyle.BoldAndItalic);
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(480, 80), 26, blurb, Color.white);
                Label(box, new Vector2(0.5f, 1f), new Vector2(0, -230), new Vector2(480, 40), 24, ("GOOD REP: " + d.Goal).ToUpperInvariant(), Soft);
                int best = Best(kind);
                Label(box, new Vector2(0.5f, 0f), new Vector2(0, 170), new Vector2(480, 40), 28, best < 0 ? "NOT RUN YET" : $"BEST  {best} OF {Reps}", best < 0 ? Soft : Color.white, FontStyle.BoldAndItalic);
                Button(box, new Vector2(0.5f, 0f), new Vector2(0, 75), new Vector2(380, 100), "START", 54, Gold, () => Begin(kind), Ink);
            }
            Button(p, new Vector2(0f, 0f), new Vector2(230, 72), new Vector2(300, 84), "BACK", 38, Btn, Close);
        }

        /// <summary>Starts a practice drill: the scene reloads into the drill (MatchRunner reads <see cref="GameSetup.Practice"/>).</summary>
        public void Begin(DrillKind kind)
        {
            GameSetup.Home = Home; GameSetup.Away = Away;
            GameSetup.Started = true; GameSetup.Career = false; GameSetup.Drill = false; GameSetup.Online = false;
            GameSetup.Practice = (int)kind;
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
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
