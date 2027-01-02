using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>
    /// Cards that turn over one after the other: a pack shakes and bursts, the cards fly out of it with their backs up, and
    /// each one flips in its own light. The rarer he is, the longer it holds its breath. A tap anywhere shows them all.
    /// The page puts its finished look underneath; <see cref="Done"/> shows exactly that.
    /// </summary>
    public sealed class MenuReveal
    {
        sealed class One { public RectTransform Card, Back, Burst; public CanvasGroup Glow, Light; public MenuRays Rays; public CardMetal Metal; public MenuShine Shine; public readonly List<CanvasGroup> Labels = new List<CanvasGroup>(); public Vector2 Home; }

        readonly List<One> _all = new List<One>(); readonly List<CanvasGroup> _after = new List<CanvasGroup>();
        readonly RectTransform _stage; readonly MenuStyle _style;
        RectTransform _pack, _over; CanvasGroup _flash, _packed; Action<CardMetal> _felt; GameObject _tap, _flashed;

        public MenuReveal(MenuStyle style, RectTransform stage) { _style = style; _stage = stage; }

        /// <summary>The light behind a card. Call it before the card is drawn.</summary>
        public void Light(float x, float y, float w, float h, CardMetal metal)
        {
            var o = new One { Metal = metal, Rays = _style.Burst(_stage, x + w * 0.5f, y + h * 0.5f, h * (1.5f + 0.16f * (int)metal), metal) };
            o.Burst = o.Rays.rectTransform; o.Light = o.Burst.gameObject.AddComponent<CanvasGroup>(); o.Light.blocksRaycasts = false;
            _all.Add(o);
        }

        /// <summary>The card itself, in the order of the lights.</summary>
        public void Card(int i, RectTransform card, params Component[] labels)
        {
            var o = _all[i]; o.Card = card; o.Home = card.anchoredPosition; o.Shine = card.GetComponentInChildren<MenuShine>();
            foreach (var l in labels) o.Labels.Add(l.GetComponent<CanvasGroup>());
        }

        /// <summary>What only shows once every card is open.</summary>
        public void After(Component piece) => _after.Add(piece.GetComponent<CanvasGroup>());

        /// <summary>Puts the backs, and the closed pack when there is one, over the finished page.</summary>
        public void Close(RectTransform root, Sprite logo, string pack, Action skip, Action<CardMetal> felt)
        {
            _felt = felt;
            _over = UiKit.Fill(MenuPage.NewRect(_stage, "Reveal"));
            foreach (var o in _all)
            {
                var s = o.Card.sizeDelta;
                o.Back = _style.CardBack(_over, o.Home.x - s.x * 0.5f, -o.Home.y - s.y * 0.5f, s.x, s.y, logo, o.Metal);
                o.Glow = o.Back.GetComponentInChildren<CanvasGroup>();
            }
            if (pack != null) { _pack = _style.Pack(_over, MenuPage.Width * 0.5f - 165, 110, 330, 470, pack, logo); _packed = _pack.gameObject.AddComponent<CanvasGroup>(); }
            var flash = _style.Flash(root); _flash = flash.GetComponent<CanvasGroup>();
            var tap = _style.Anywhere(root, skip);
            _tap = tap.gameObject; _flashed = flash.gameObject;
        }

        /// <summary>Everything open, as the page was laid out.</summary>
        public void Done()
        {
            if (_over == null) return;
            _over.gameObject.SetActive(false); _tap.SetActive(false); _flashed.SetActive(false);
            foreach (var o in _all) { Put(o.Card, o.Home, 1f, 1f); Alpha(o.Card, 1f); foreach (var l in o.Labels) l.alpha = 1f; o.Light.alpha = 1f; o.Burst.localScale = Vector3.one; }
            foreach (var a in _after) a.alpha = 1f;
        }

        static void Alpha(RectTransform r, float a) { var g = r.GetComponent<CanvasGroup>(); if (g != null) g.alpha = a; }
        static void Put(RectTransform r, Vector2 at, float sx, float sy) { r.anchoredPosition = at; r.localScale = new Vector3(sx, sy, 1f); }

        public IEnumerator Play()
        {
            var middle = new Vector2(MenuPage.Width * 0.5f, -345f);
            foreach (var o in _all) { Alpha(o.Card, 0f); o.Light.alpha = 0f; o.Glow.alpha = 0f; foreach (var l in o.Labels) l.alpha = 0f; if (_pack != null) o.Back.localScale = Vector3.zero; }
            foreach (var a in _after) a.alpha = 0f;
            yield return null;

            if (_pack != null)
            {
                for (float t = 0f; t < 0.4f; t += MenuMotion.Step) { float s = Mathf.LerpUnclamped(0.3f, 1f, MenuMotion.Bounce(t / 0.4f)); Put(_pack, middle, s, s); yield return null; }
                for (float t = 0f; t < 0.85f; t += MenuMotion.Step)
                {
                    float k = t / 0.85f, shake = 16f * k * k;
                    Put(_pack, middle + new Vector2(Mathf.Sin(t * 74f), Mathf.Cos(t * 61f) * 0.6f) * shake, 1f + 0.12f * k, 1f + 0.12f * k);
                    yield return null;
                }
                _felt?.Invoke(CardMetal.Emerald);
            }
            // out of the burst, or dealt from below
            const float fly = 0.42f;
            for (float t = 0f; t < fly; t += MenuMotion.Step)
            {
                float k = MenuMotion.EaseOut(t / fly);
                if (_pack != null) { float s = 1.12f + 0.8f * k; Put(_pack, middle, s, s); _flash.alpha = 0.45f * (1f - Mathf.Clamp01(t / 0.34f)); _packed.alpha = 1f - Mathf.Clamp01(t / 0.16f); }
                foreach (var o in _all) { float s = Mathf.Lerp(_pack != null ? 0.5f : 0.9f, 1f, k); Put(o.Back, Vector2.Lerp(_pack != null ? middle : o.Home + new Vector2(0f, -620f), o.Home, k), s, s); }
                yield return null;
            }
            _flash.alpha = 0f;
            foreach (var o in _all) Put(o.Back, o.Home, 1f, 1f);

            foreach (var o in _all)
            {
                int rank = (int)o.Metal; float hold = 0.18f + 0.3f * rank;
                for (float t = 0f; t < hold; t += MenuMotion.Step)
                {
                    float k = t / hold, s = 1f + 0.05f * k;
                    if (rank > 0) { o.Glow.alpha = k; o.Light.alpha = 0.35f * k; o.Burst.localScale = Vector3.one * Mathf.Lerp(0.5f, 0.8f, k); o.Rays.Turned = t * 40f; }
                    Put(o.Back, o.Home + new Vector2(Mathf.Sin(t * 70f), 0f) * (rank * 1.6f * k), s, s);
                    yield return null;
                }
                const float half = 0.11f;
                for (float t = 0f; t < half; t += MenuMotion.Step) { Put(o.Back, o.Home, 1.05f * (1f - MenuMotion.EaseIn(t / half)), 1.05f); yield return null; }
                o.Back.gameObject.SetActive(false); Alpha(o.Card, 1f); _felt?.Invoke(o.Metal);
                if (o.Shine != null) o.Shine.Now();
                const float land = 0.34f;
                for (float t = 0f; t < land; t += MenuMotion.Step)
                {
                    float k = t / land, s = 1f + (0.1f + 0.05f * rank) * (1f - MenuMotion.EaseOut(k));
                    Put(o.Card, o.Home, s * Mathf.Lerp(0.05f, 1f, Mathf.Clamp01(t / half)), s);
                    o.Light.alpha = Mathf.Min(1f, 4f * k); o.Burst.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, MenuMotion.Bounce(k));
                    if (rank == 3) _flash.alpha = 0.3f * (1f - k);
                    foreach (var l in o.Labels) l.alpha = k;
                    yield return null;
                }
                _flash.alpha = 0f; Put(o.Card, o.Home, 1f, 1f);
            }
            for (float t = 0f; t < 0.2f; t += MenuMotion.Step) { foreach (var a in _after) a.alpha = t / 0.2f; yield return null; }
        }

        /// <summary>The beams keep turning slowly behind the open cards.</summary>
        public void Tick(float dt) { foreach (var o in _all) o.Rays.Turned += dt * (3f + 2f * (int)o.Metal); }
    }
}
