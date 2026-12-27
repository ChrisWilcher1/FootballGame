using System.Collections;
using FootballGame.Game.Art;
using FootballGame.Game.Menu;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    // The two moments that take the whole screen: the teams meeting before kickoff, and a touchdown.
    public sealed partial class MatchHud
    {
        // ------------------------------------------------------------------ before kickoff

        RectTransform _intro;

        /// <summary>The two teams slam together before kickoff with a line about the game, hold, and part again.</summary>
        public void ShowMatchup(TeamStyle home, TeamStyle away, string line)
        {
            EndMatchup();
            _intro = Layer("Matchup", 0.55f);
            var sides = new RectTransform[2];
            for (int k = 0; k < 2; k++)
            {
                var st = k == 0 ? home : away; float dir = k == 0 ? -1f : 1f;
                var band = sides[k] = MenuStyle.Steel(_intro, k == 0 ? "HomeBand" : "AwayBand", 34, 6);
                UiKit.Place(band, new Vector2(0.5f, 0.5f), new Vector2(dir * 420, 0), new Vector2(826, 250));
                MenuStyle.Wear(band.GetComponent<Graphic>(), st, 34, 6);
                var logo = Img(band, "Logo", LogoPainter.Sprite(st, 256), Color.white);
                logo.GetComponent<Image>().preserveAspect = true;
                UiKit.Place(logo, new Vector2(0.5f, 0.5f), new Vector2(dir * 262, 0), new Vector2(270, 270));
                float x = dir * -110;
                TextAt(band, new Vector2(0.5f, 0.5f), new Vector2(x, 66), new Vector2(440, 40), 32, TextAnchor.MiddleCenter).text = st.City;
                TextAt(band, new Vector2(0.5f, 0.5f), new Vector2(x, 6), new Vector2(450, 84), 76, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic).text = st.Name.ToUpperInvariant();
                int ti = League.IndexOf(st); var g = ti >= 0 ? League.Grades(ti) : (st.Overall, st.Overall, st.Overall);
                TextAt(band, new Vector2(0.5f, 0.5f), new Vector2(x, -62), new Vector2(450, 36), 26, TextAnchor.MiddleCenter).text = $"Overall {g.Item1}     Offense {g.Item2}     Defense {g.Item3}";
            }
            var vs = MenuStyle.Steel(_intro, "Vs", 40, 7); UiKit.Place(vs, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170, 150));
            var word = TextAt(vs, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160, 120), 92, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            word.text = "VS"; MenuStyle.Brush(word);
            var plate = Chip(_intro, "Line", new Color(0.03f, 0.035f, 0.04f, 0.9f));
            var sub = TextAt(plate, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 44), 30, TextAnchor.MiddleCenter); sub.text = line;
            UiKit.Place(plate, new Vector2(0.5f, 0.5f), new Vector2(0, -166), new Vector2(sub.preferredWidth + 70, 52));
            StartCoroutine(Meet(_intro, sides, vs, plate));
        }

        void EndMatchup() { if (_intro != null) Destroy(_intro.gameObject); _intro = null; }

        IEnumerator Meet(RectTransform all, RectTransform[] sides, RectTransform vs, RectTransform line)
        {
            const float slam = 0.24f, hold = 2.9f, part = 0.35f;
            for (float t = 0f; t < slam + hold + part; t += MenuMotion.Step)   // the slow frames right after loading must not eat it
            {
                if (all == null) yield break;
                float off = 1500f * (1f - MenuMotion.EaseIn(t / slam)) + 1700f * MenuMotion.EaseIn((t - slam - hold) / part);
                sides[0].anchoredPosition = new Vector2(-420 - off, 0); sides[1].anchoredPosition = new Vector2(420 + off, 0);
                float gone = 1f - Mathf.Clamp01((t - slam - hold) / 0.15f), land = (t - slam) / 0.32f;
                vs.localScale = Vector3.one * (land <= 0f ? 0f : Mathf.LerpUnclamped(2.2f, 1f, MenuMotion.Bounce(land)) * gone);
                line.localScale = new Vector3(1f, Mathf.Clamp01(land - 0.6f) * gone, 1f);
                all.anchoredPosition = Shake(t - slam, 16f);
                yield return null;
            }
            if (all != null) Destroy(all.gameObject);
            if (_intro == all) _intro = null;
        }

        // ------------------------------------------------------------------ touchdown

        RectTransform _touchdown;

        /// <summary>
        /// The loudest thing in the game: two steel plates in the scoring team's colors slam shut across the screen, the word
        /// lands with a flash and a shake, and they tear apart again before the celebration needs the screen.
        /// </summary>
        public void Touchdown(TeamStyle team)
        {
            if (MenuOpen) return;
            ClearBanner();
            _touchdown = Layer("Touchdown", 0.5f);
            _touchdown.SetAsLastSibling();
            float wide = ((RectTransform)_canvas.transform).rect.width;
            var flash = Img(_touchdown, "Flash", null, Color.clear); UiKit.Place(flash, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(wide + 400, 3000));
            var streaks = new RectTransform[2]; var halves = new RectTransform[2];
            for (int k = 0; k < 2; k++)
            {
                streaks[k] = UiKit.Place(_style.Streak(_touchdown, wide * 1.3f, 22), new Vector2(0.5f, 0.5f), new Vector2(0, k == 0 ? 196 : -196), new Vector2(wide * 1.3f, 22));
                halves[k] = MenuStyle.Steel(_touchdown, "Half", 0, 0);   // the steel runs along the top and the bottom only, so the two halves close into one
                UiKit.Place(halves[k], new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(wide * 0.5f + 60, 340));
                MenuStyle.Wear(halves[k].GetComponent<Graphic>(), team, 0, 0);
                for (int e = 0; e < 2; e++)
                    UiKit.Place(Chip(halves[k], "Edge", new Color(0.8f, 0.82f, 0.85f), 0f), new Vector2(0.5f, e), new Vector2(0, e == 0 ? 4.5f : -4.5f), new Vector2(wide * 0.5f + 60, 9));
                var logo = Img(halves[k], "Logo", LogoPainter.Sprite(team, 256), Color.white);
                logo.GetComponent<Image>().preserveAspect = true;
                UiKit.Place(logo, new Vector2(k == 0 ? 0f : 1f, 0.5f), new Vector2(k == 0 ? 230 : -230, 0), new Vector2(270, 270));
            }
            var words = MenuPage.NewRect(_touchdown, "Words"); UiKit.Place(words, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 340));
            var big = TextAt(words, new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(1240, 240), 232, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic);
            big.text = "TOUCHDOWN!"; MenuStyle.Brush(big); big.GetComponent<Shadow>().effectDistance = new Vector2(6, -6);
            TextAt(words, new Vector2(0.5f, 0.5f), new Vector2(0, -112), new Vector2(1000, 60), 46, TextAnchor.MiddleCenter, null, FontStyle.BoldAndItalic).text = (team.City + " " + team.Name).ToUpperInvariant();
            StartCoroutine(Slam(_touchdown, halves, streaks, words, flash.GetComponent<Image>(), wide * 0.25f + 25f));
        }

        void EndTouchdown() { if (_touchdown != null) Destroy(_touchdown.gameObject); _touchdown = null; }

        IEnumerator Slam(RectTransform all, RectTransform[] halves, RectTransform[] streaks, RectTransform words, Image flash, float half)
        {
            const float slam = 0.17f, hold = 1.45f, tear = 0.3f;
            var group = words.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0f; t < slam + hold + tear; t += MenuMotion.Step)
            {
                if (all == null) yield break;
                float land = t - slam, gone = MenuMotion.EaseIn((land - hold) / tear), off = half * 4.4f * (1f - MenuMotion.EaseIn(t / slam) + gone);
                halves[0].anchoredPosition = new Vector2(-half - off, 0); halves[1].anchoredPosition = new Vector2(half + off, 0);
                float beat = 1f + 0.035f * Mathf.Max(0f, Mathf.Sin(land * 11f)) * Mathf.Clamp01(land - 0.3f);
                words.localScale = Vector3.one * (Mathf.LerpUnclamped(2.8f, 1f, MenuMotion.Bounce(land / 0.34f)) * beat * (1f + 0.6f * gone));
                group.alpha = Mathf.Clamp01(land * 14f) * (1f - gone);
                foreach (var s in streaks) s.localScale = new Vector3(MenuMotion.EaseOut(land / 0.4f) * (1f - gone), 1f, 1f);
                flash.color = new Color(1f, 1f, 1f, land < 0f ? 0f : 0.45f * Mathf.Exp(-land * 11f));   // once, and gone in a fifth of a second
                all.anchoredPosition = Shake(land, 34f);
                yield return null;
            }
            if (all != null) Destroy(all.gameObject);
            if (_touchdown == all) _touchdown = null;
        }

        // ------------------------------------------------------------------ both

        const int MomentOrder = 92;   // over the touch controls (90), under the menus (94)

        RectTransform Layer(string name, float height)
        {
            var rt = MenuPage.NewRect(_canvas.transform, name);
            UiKit.Place(rt, new Vector2(0.5f, height), Vector2.zero, new Vector2(1700, 400));
            rt.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var over = rt.gameObject.AddComponent<Canvas>(); over.overrideSorting = true; over.sortingOrder = MomentOrder;
            return rt;
        }

        static Vector2 Shake(float since, float size) => since < 0f || since > 0.6f ? Vector2.zero : new Vector2(Mathf.Sin(since * 95f), Mathf.Cos(since * 80f)) * (size * Mathf.Exp(-since * 9f));
    }
}
