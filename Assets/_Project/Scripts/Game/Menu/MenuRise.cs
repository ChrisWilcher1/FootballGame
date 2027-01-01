using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game.Menu
{
    /// <summary>
    /// The moment a number goes up: it rolls to its new value while its row flashes, how much it was floats off it, and the
    /// player's card springs up in a burst of its own light. The page is laid out as it ends; <see cref="Done"/> shows that.
    /// </summary>
    public sealed class MenuRise
    {
        const float Time = 0.95f, Roll = 0.6f;
        sealed class Number { public Text Words; public double From, To; public string Format, Last; }

        readonly List<Number> _numbers = new List<Number>(); readonly List<CanvasGroup> _flash = new List<CanvasGroup>();
        readonly List<RectTransform> _float = new List<RectTransform>(); readonly List<Vector2> _floatHome = new List<Vector2>();
        RectTransform _card; MenuRays _burst;

        /// <summary>This number rolls. <paramref name="format"/> is how string.Format writes it.</summary>
        public void Count(Text words, double from, double to, string format = "{0:0}") { if (words != null) _numbers.Add(new Number { Words = words, From = from, To = to, Format = format, Last = words.text }); }

        /// <summary>A light over a row or a number, which fades.</summary>
        public void Flash(Component over) { var g = over.gameObject.AddComponent<CanvasGroup>(); g.blocksRaycasts = false; g.alpha = 0f; _flash.Add(g); }

        /// <summary>Words that float up and fade, such as "+2".</summary>
        public void Float(Text words) { var g = words.gameObject.AddComponent<CanvasGroup>(); g.blocksRaycasts = false; g.alpha = 0f; _float.Add(words.rectTransform); _floatHome.Add(words.rectTransform.anchoredPosition); }

        public void Card(RectTransform card, MenuRays burst) { _card = card; _burst = burst; }

        public IEnumerator Play()
        {
            var shine = _card != null ? _card.GetComponentInChildren<MenuShine>() : null;
            if (shine != null) shine.Now();
            for (float t = 0f; t < Time; t += MenuMotion.Step) { Pose(t); yield return null; }
        }

        void Pose(float t)
        {
            float roll = MenuMotion.EaseOut(t / Roll), k = Mathf.Clamp01(t / Time);
            foreach (var n in _numbers) { string s = string.Format(n.Format, n.From + (n.To - n.From) * roll); if (n.Words.text != s) n.Words.text = s; }
            foreach (var g in _flash) g.alpha = 1f - MenuMotion.EaseOut(k);
            for (int i = 0; i < _float.Count; i++) { _float[i].anchoredPosition = _floatHome[i] + new Vector2(0f, 30f + 44f * MenuMotion.EaseOut(k)); _float[i].GetComponent<CanvasGroup>().alpha = Mathf.Clamp01((1f - k) * 2.4f); }
            if (_card == null) return;
            float pop = 1f + 0.085f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.38f));
            _card.localScale = new Vector3(pop, pop, 1f);
            _burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.15f, MenuMotion.EaseOut(k)); _burst.Turned = 25f * k;
            _burst.color = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - k) * 1.8f));
        }

        public void Done()
        {
            foreach (var n in _numbers) n.Words.text = n.Last;
            foreach (var g in _flash) g.alpha = 0f;
            foreach (var f in _float) f.GetComponent<CanvasGroup>().alpha = 0f;
            if (_card != null) { _card.localScale = Vector3.one; _burst.color = Color.clear; }
        }
    }
}
