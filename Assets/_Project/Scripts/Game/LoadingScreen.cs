using System;
using FootballGame.Sim.Career;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 28 (Chris): coach tips belong on the way into a game, not in the middle of it. Covers the reload that builds
    /// the stadium, and adds no wait: the cover is drawn in the frame that asks for the load and goes as soon as the
    /// match is ready. The tip stays along the bottom through the opening flyover, so there's time to read it.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        const float FadeSec = 0.25f;
        const int ReadyFrames = 2, GiveUpFrames = 30;

        static LoadingScreen _live;
        static readonly Color Ink = new Color(0.03f, 0.045f, 0.08f, 1f), Gold = new Color(1f, 0.8f, 0.25f);

        CanvasGroup _cover, _card;
        Func<bool> _keepTip;
        bool _loaded, _ready;
        int _frames;

        /// <summary>The tip on screen now, or null.</summary>
        public static string Tip { get; private set; }
        /// <summary>The cover hides the whole screen.</summary>
        public static bool Covering => _live != null && _live._cover != null && _live._cover.alpha >= 1f;

        /// <summary>Loads the game that <see cref="GameSetup"/> describes. Lessons and drills coach on the field, so they get no tip.</summary>
        public static void Load(string scene)
        {
            Begin(true);
            SceneManager.LoadScene(scene);
        }

        /// <summary>Kick-off doors hide this load themselves: only the tip, which they open on.</summary>
        public static void TipBehindDoors() => Begin(false);

        static void Begin(bool cover)
        {
            if (_live != null) Destroy(_live.gameObject);
            Tip = GameSetup.Tutorial >= 0 || GameSetup.Practice >= 0 || GameSetup.Drill ? null : Tips.NextForLoading(Playing());
            var go = new GameObject("LoadingScreen");
            DontDestroyOnLoad(go);
            _live = go.AddComponent<LoadingScreen>();
            _live.Build(Tip);
            if (!cover) { _live._cover.alpha = 0f; _live._cover.blocksRaycasts = false; }
            SceneManager.sceneLoaded += _live.OnLoaded;
        }

        /// <summary>The match is built: uncover it. The tip stays while <paramref name="keepTip"/> says so.</summary>
        public static void MatchReady(Func<bool> keepTip)
        {
            if (_live == null) return;
            _live._keepTip = keepTip;
            _live._ready = true;
            _live._frames = 0;
        }

        static Tips.Who Playing()
        {
            var save = GameSetup.Career ? CareerSession.Save : null;
            if (save == null) return Tips.Who.Everyone;
            var pos = save.Player.Pos;
            return CareerRules.IsDefense(pos) ? Tips.Who.Defender : pos == CareerPos.QB ? Tips.Who.Quarterback : Tips.Who.Runner;
        }

        void OnLoaded(Scene s, LoadSceneMode m) { _loaded = true; _frames = 0; }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            if (_live == this) { _live = null; Tip = null; }
        }

        void Build(string tip)
        {
            var go = new GameObject("LoadingCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;   // over every other screen
            UiKit.SetupCanvas(go);

            var cover = UiKit.Bleed(UiKit.Img(go.transform, "Cover", null, Ink));
            cover.SetAsFirstSibling();
            cover.GetComponent<Image>().raycastTarget = true;   // no second tap on PLAY
            _cover = cover.gameObject.AddComponent<CanvasGroup>();
            var glow = UiKit.Img(cover, "Glow", UiKit.Fade(), new Color(0.16f, 0.25f, 0.42f, 0.55f)); UiKit.Fill(glow);
            var word = UiKit.Place(UiKit.Img(cover, "Word", null, Color.clear), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(900, 120));
            UiKit.Label(word, "LOADING", 84, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            UiKit.Place(UiKit.Img(cover, "Rule", null, Gold), new Vector2(0.5f, 0.55f), new Vector2(0, -74), new Vector2(220, 6));

            if (tip == null) return;
            var card = UiKit.Img(go.transform, "TipCard", UiKit.RoundRect(64, 14), new Color(0.05f, 0.07f, 0.12f, 0.93f));
            card.GetComponent<Image>().type = Image.Type.Sliced;
            UiKit.Place(card, new Vector2(0.5f, 0f), new Vector2(0, 140), new Vector2(1080, 160), new Vector2(0.5f, 0f));   // between the scorebug and the matchup card
            _card = card.gameObject.AddComponent<CanvasGroup>();
            _card.blocksRaycasts = false;
            UiKit.Place(UiKit.Img(card, "Edge", null, Gold), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8, 132), new Vector2(0f, 0.5f));
            var head = UiKit.Img(card, "Head", null, Color.clear); UiKit.Fill(head, 40, 112, 40, 12);
            UiKit.Label(head, "COACH TIP", 26, Gold, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var body = UiKit.Img(card, "Body", null, Color.clear); UiKit.Fill(body, 40, 14, 40, 50);
            UiKit.Label(body, tip, 36, Color.white, TextAnchor.MiddleLeft);
        }

        void Update()
        {
            if (!_loaded) return;
            _frames++;
            // the first frames of a match are slow ones; if it never reports in, don't leave the screen covered
            if (_frames < (_ready ? ReadyFrames : GiveUpFrames)) return;
            float step = Time.unscaledDeltaTime / FadeSec;
            _cover.blocksRaycasts = false;
            _cover.alpha -= step;
            if (_card != null && (_keepTip == null || !_keepTip())) _card.alpha -= step;
            if (_cover.alpha <= 0f && (_card == null || _card.alpha <= 0f)) Destroy(gameObject);
        }
    }
}
