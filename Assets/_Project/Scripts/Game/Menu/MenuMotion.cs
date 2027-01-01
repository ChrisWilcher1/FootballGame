using System;
using System.Collections;
using FootballGame.Game.Art;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>
    /// How one page gives way to the next: a camera pan. The backdrop slides a little, the panels more and the player most,
    /// so the pages seem to stand side by side in one stadium. Cards pop in and bounce when they land.
    /// </summary>
    public sealed class MenuMotion
    {
        const float OutTime = 0.26f, InTime = 0.5f, InDelay = 0.12f, Stagger = 0.03f, MostStagger = 0.24f;

        static float Travel(PieceKind k) => k == PieceKind.Backdrop ? 90f : k == PieceKind.Hero ? 1100f : k == PieceKind.Card ? 260f : 620f;

        /// <summary>
        /// Moves <paramref name="from"/> out and <paramref name="to"/> in; either can be null. <paramref name="dir"/> is 1
        /// going deeper and -1 coming back. The caller may stop it at any point and call <see cref="Settle"/>.
        /// </summary>
        public IEnumerator Turn(MenuPage from, MenuPage to, int dir)
        {
            for (float t = 0f; t < InDelay + MostStagger + InTime; t += Step)
            {
                if (from != null) Out(from, t, dir);
                if (to != null) In(to, t, dir);
                yield return null;
            }
        }

        /// <summary>This frame's time; a slow frame never skips the move.</summary>
        public static float Step => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        static void Out(MenuPage page, float t, int dir)
        {
            float k = EaseIn(t / OutTime);
            foreach (var p in page.Pieces) Pose(p, new Vector2(-dir * Travel(p.Kind) * 0.7f * k, 0f), 1f, 1f - k);
        }

        static void In(MenuPage page, float t, int dir)
        {
            int n = 0;
            foreach (var p in page.Pieces)
            {
                bool still = p.Kind == PieceKind.Backdrop || p.Kind == PieceKind.Hero;
                float u = (t - InDelay - (still ? 0f : Mathf.Min(n++ * Stagger, MostStagger))) / InTime;
                In(p, u, dir);
            }
        }

        static void In(MenuPiece p, float u, int dir)
        {
            float scale = p.Kind == PieceKind.Card ? Mathf.LerpUnclamped(0.55f, 1f, Bounce(u)) : 1f;
            Pose(p, new Vector2(dir * Travel(p.Kind) * (1f - EaseOut(u)), 0f), scale, Mathf.Clamp01(u * 3f));
        }

        /// <summary>Only the page's cards come in, for another set of them on the same page.</summary>
        public IEnumerator Deal(MenuPage page, int dir)
        {
            var cards = page.Pieces.FindAll(p => p.Kind == PieceKind.Card);
            for (float t = 0f; t < MostStagger + InTime; t += Step)
            {
                for (int i = 0; i < cards.Count; i++) In(cards[i], (t - Mathf.Min(i * Stagger, MostStagger)) / InTime, dir);
                yield return null;
            }
        }

        /// <summary>One card springs up where it is.</summary>
        public IEnumerator Pop(MenuPage page, RectTransform card)
        {
            var piece = page.Pieces.Find(p => p.Rect == card);
            for (float t = 0f; piece != null && t < 0.3f; t += Step) { Pose(piece, Vector2.zero, Mathf.LerpUnclamped(0.9f, 1f, Bounce(t / 0.3f)), 1f); yield return null; }
        }

        /// <summary>Every piece back where it belongs, fully visible.</summary>
        public static void Settle(MenuPage page)
        {
            if (page == null || page.Root == null) return;
            foreach (var p in page.Pieces) Pose(p, Vector2.zero, 1f, 1f);
            page.Landed();
        }

        static void Pose(MenuPiece p, Vector2 offset, float scale, float alpha)
        {
            if (p.Rect == null) return;
            p.Rect.anchoredPosition = p.Home + offset;
            p.Rect.localScale = new Vector3(scale, scale, 1f);
            p.Group.alpha = alpha;
        }

        public static float EaseIn(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float EaseOut(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t * t; }
        /// <summary>From 0 to 1, past it by a tenth on the way, and back.</summary>
        public static float Bounce(float t) { t = Mathf.Clamp01(t) - 1f; const float k = 1.9f; return 1f + (k + 1f) * t * t * t + k * t * t; }
    }

    /// <summary>
    /// KICK OFF: two steel doors slam shut, the words land with a shake, the game loads behind them, and they open on the
    /// field. It lives on its own canvas that survives the scene load.
    /// </summary>
    public sealed class KickoffDoors : MonoBehaviour
    {
        const float Slam = 0.22f, Hold = 0.55f, Open = 0.45f;
        RectTransform _all, _left, _right, _words, _streak;
        CanvasGroup _wordsGroup;
        float _half;

        /// <summary>
        /// Shuts the doors, runs <paramref name="set"/>, and loads the scene if it says so; otherwise opens them again and
        /// runs <paramref name="stayed"/>.
        /// </summary>
        public static void Run(MenuStyle style, string words, TeamStyle home, TeamStyle away, string scene, Func<bool> set, Action stayed)
        {
            var go = new GameObject("KickoffDoors", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 500;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var k = go.AddComponent<KickoffDoors>();
            k.Build(style, words, home, away);
            k.StartCoroutine(k.Play(scene, set, stayed));
        }

        void Build(MenuStyle style, string words, TeamStyle home, TeamStyle away)
        {
            var block = UiKit.Fill(UiKit.Img(transform, "Block", null, Color.clear));
            block.GetComponent<Image>().raycastTarget = true;
            _all = UiKit.Fill(MenuPage.NewRect(transform, "Doors"));
            const float w = 1800, h = 1700;   // half of the widest screen and all of the tallest, with room for the shake
            _half = w * 0.5f - 5f;
            _left = Center(style.Door(_all, w, h, home), -_half, 0); _right = Center(style.Door(_all, w, h, away), _half, 0);
            float y = 0f;
            if (home != null && away != null)
            {
                y = -190f;   // the words go under the two logos
                Logo(_left, home, _half - 440f); Logo(_right, away, 440f - _half);
            }
            _streak = Center(style.Streak(_all, 2600, 26), 0, y - 165f);
            _words = Center(MenuPage.NewRect(_all, "Words"), 0, y); _words.sizeDelta = new Vector2(1800, 400);
            _wordsGroup = _words.gameObject.AddComponent<CanvasGroup>();
            Center(style.Shout(_words, words, 330).rectTransform, 0, 0);
            Pose(0f, 0f, 0f);
        }

        static void Logo(RectTransform door, TeamStyle team, float x)
        {
            var img = UiKit.Img(door, "Logo", LogoPainter.Sprite(team, 256), Color.white);
            img.GetComponent<Image>().preserveAspect = true;
            UiKit.Place(img, new Vector2(0.5f, 0.5f), new Vector2(x, 190f), new Vector2(460, 460));
        }

        static RectTransform Center(RectTransform rt, float x, float y) => UiKit.Place(rt, new Vector2(0.5f, 0.5f), new Vector2(x, y), rt.sizeDelta);

        /// <summary>How far the doors are shut (0 open, 1 shut), how far the words have landed, how much they have gone again.</summary>
        void Pose(float shut, float landed, float gone)
        {
            float off = 1900f * (1f - shut);
            _left.anchoredPosition = new Vector2(-_half - off, 0); _right.anchoredPosition = new Vector2(_half + off, 0);
            float s = Mathf.LerpUnclamped(2.6f, 1f, MenuMotion.Bounce(landed)) * (1f + 0.7f * gone);
            _words.localScale = new Vector3(s, s, 1f);
            _wordsGroup.alpha = Mathf.Clamp01(landed * 4f) * (1f - gone);
            _streak.localScale = new Vector3(landed * (1f - gone), 1f, 1f);
        }

        IEnumerator Play(string scene, Func<bool> set, Action stayed)
        {
            for (float t = 0f; t < Slam; t += MenuMotion.Step) { Pose(MenuMotion.EaseIn(t / Slam), 0f, 0f); yield return null; }
            for (float t = 0f; t < Hold; t += MenuMotion.Step)
            {
                Pose(1f, t / 0.3f, 0f);
                float shake = 22f * Mathf.Exp(-t * 9f);
                _all.anchoredPosition = new Vector2(Mathf.Sin(t * 95f), Mathf.Cos(t * 80f)) * shake;
                yield return null;
            }
            Pose(1f, 1f, 0f); _all.anchoredPosition = Vector2.zero;
            bool go = set();
            if (go)
            {
                LoadingScreen.TipBehindDoors();
                yield return SceneManager.LoadSceneAsync(scene);
                for (int i = 0; i < 3; i++) yield return null;   // the stadium's first frames, unseen
            }
            for (float t = 0f; t < Open; t += MenuMotion.Step)
            {
                float k = MenuMotion.EaseIn(t / Open);
                Pose(1f - k, 1f, Mathf.Clamp01(t / 0.2f));
                yield return null;
            }
            if (!go) stayed?.Invoke();
            Destroy(gameObject);
        }
    }
}
