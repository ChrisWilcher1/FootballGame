using FootballGame.Game.Art;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// The details that make a field read as a real pro venue: orange pylons on the goal and end lines, team
    /// benches and sideline areas, the chain crew's down marker and first-down sticks that follow the ball on
    /// the far sideline, and two end zone video boards with both logos, the score, the clock and the down.
    /// </summary>
    public sealed class StadiumDressing : MonoBehaviour
    {
        const float Y = PlayerView.YardsToMeters;
        Transform _downPole, _stickA, _stickB;
        Material _downMat;
        int _shownDown = -1;
        Material _template;
        readonly Text[] _boardScore = new Text[2], _boardClock = new Text[2], _boardDown = new Text[2];
        readonly Image[] _boardPossH = new Image[2], _boardPossA = new Image[2];

        public void Build(Material template, TeamStyle home, TeamStyle away)
        {
            _template = template;
            float hw = (float)Field.HalfWidth;
            var orange = Mat(new Color(1f, 0.42f, 0.05f), 0.3f);
            // pylons: inside corners of both end zones (goal line and end line)
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in new[] { -10f, 0f, 100f, 110f })
                    Box("Pylon", new Vector3(sx * (hw + 0.17f), 0.5f, z + (z <= 0 ? -0.17f : 0.17f)), new Vector3(0.33f, 1f, 0.33f), orange);

            // team areas: benches and a team-colored apron between the 30s on each sideline
            for (int k = 0; k < 2; k++)
            {
                var st = k == 0 ? home : away;
                float sx = k == 0 ? -1f : 1f;   // home bench on the near (camera-left) side
                var tc = Mat(Color.Lerp(LogoPainter.C(st.Primary), Color.black, 0.25f), 0.1f);
                var bench = Mat(LogoPainter.C(st.Secondary) * 0.9f, 0.4f);
                Box("TeamArea", new Vector3(sx * (hw + 6.5f), 0.01f, 50f), new Vector3(6f, 0.02f, 40f), tc);
                for (int b = 0; b < 4; b++)
                    Box("Bench", new Vector3(sx * (hw + 8.2f), 0.45f, 35f + b * 10f), new Vector3(0.6f, 0.9f, 8f), bench);
                // coaches' box line
                Box("CoachLine", new Vector3(sx * (hw + 3.2f), 0.012f, 50f), new Vector3(0.12f, 0.02f, 40f), Mat(Color.white, 0.1f));
            }

            // chain crew on the far sideline
            _downMat = Mat(Color.white, 0.2f);
            var poleMat = Mat(new Color(1f, 0.5f, 0.08f), 0.3f);
            _downPole = new GameObject("DownMarker").transform;
            _downPole.SetParent(transform, false);
            Box("Pole", new Vector3(0, 1.4f, 0), new Vector3(0.12f, 2.8f, 0.12f), poleMat, _downPole);
            var plate = Box("Plate", new Vector3(0, 2.9f, 0), new Vector3(0.8f, 0.8f, 0.12f), _downMat, _downPole);
            plate.transform.localRotation = Quaternion.Euler(0, 90, 0);
            _stickA = Stick(poleMat); _stickB = Stick(poleMat);

            // end zone video boards (high above each end, facing the field)
            Board(0, new Vector3(0, 38f, -33f), 0f, home, away);
            Board(1, new Vector3(0, 38f, 133f), 180f, home, away);
        }

        Transform Stick(Material m)
        {
            var t = new GameObject("Stick").transform;
            t.SetParent(transform, false);
            Box("Pole", new Vector3(0, 1.5f, 0), new Vector3(0.12f, 3f, 0.12f), m, t);
            Box("Flag", new Vector3(0, 3f, 0), new Vector3(0.1f, 0.3f, 0.5f), m, t);
            return t;
        }

        /// <summary>Per frame: where the line to gain and the ball are (world, meters), the down and the scoreboard.</summary>
        public void UpdateState(Vector3 losWorld, Vector3 fdWorld, bool showFd, int down, int scoreH, int scoreA, int poss, string clock, string downText)
        {
            float x = ((float)Field.HalfWidth + 1.6f) * Y;
            _downPole.position = new Vector3(x, 0, losWorld.z);
            _stickA.gameObject.SetActive(showFd); _stickB.gameObject.SetActive(showFd);
            if (showFd)
            {
                _stickA.position = new Vector3(x, 0, losWorld.z);
                _stickB.position = new Vector3(x, 0, fdWorld.z);
                _stickA.gameObject.SetActive(Mathf.Abs(fdWorld.z - losWorld.z) < 10f * Y + 0.01f);
                _stickB.gameObject.SetActive(_stickA.gameObject.activeSelf);
            }
            if (down != _shownDown && down >= 1 && down <= 4)
            {
                _shownDown = down;
                var tex = BlockDigits.NumberTexture(down.ToString(), new Color(0.05f, 0.05f, 0.05f), new Color(1f, 0.55f, 0.1f), 64);
                if (_downMat.HasProperty("_BaseMap")) _downMat.SetTexture("_BaseMap", tex);
                if (_downMat.HasProperty("_MainTex")) _downMat.SetTexture("_MainTex", tex);
            }
            for (int i = 0; i < 2; i++)
            {
                if (_boardScore[i] == null) continue;
                _boardScore[i].text = $"{scoreH}   -   {scoreA}";
                _boardClock[i].text = clock;
                _boardDown[i].text = downText;
                _boardPossH[i].enabled = poss == 0; _boardPossA[i].enabled = poss == 1;
            }
        }

        void Board(int i, Vector3 posYd, float yaw, TeamStyle home, TeamStyle away)
        {
            var frame = Box("BoardFrame", posYd, new Vector3(44f, 16f, 1.5f), Mat(new Color(0.05f, 0.05f, 0.06f), 0.4f));
            frame.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            // supports
            foreach (float sx in new[] { -14f, 14f })
                Box("BoardLeg", new Vector3(posYd.x + sx, posYd.y * 0.5f - 4f, posYd.z + (yaw == 0 ? -1f : 1f)), new Vector3(1.2f, posYd.y - 8f, 1.2f), Mat(new Color(0.15f, 0.15f, 0.17f), 0.3f));

            var go = new GameObject("VideoBoard", typeof(Canvas));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1640, 580);
            float k = 42f * Y / 1640f;
            rt.localScale = new Vector3(k, k, k);
            Vector3 face = yaw == 0f ? Vector3.forward : Vector3.back;
            rt.localPosition = posYd * Y + face * 0.8f * Y;
            rt.localRotation = Quaternion.Euler(0, yaw + 180f, 0);   // UI faces -z of its transform

            var bg = UiKit.Img(rt, "Screen", null, new Color(0.02f, 0.03f, 0.07f));
            UiKit.Fill(bg);
            var stripe = UiKit.Img(rt, "Stripe", null, new Color(1f, 0.8f, 0.18f)); UiKit.Place(stripe, new Vector2(0.5f, 0f), new Vector2(0, 130), new Vector2(1640, 8));
            for (int s = 0; s < 2; s++)
            {
                var st = s == 0 ? home : away;
                float sx = s == 0 ? -1 : 1;
                var panel = UiKit.Img(rt, "Team", null, LogoPainter.C(st.Primary)); UiKit.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(sx * 560, 70), new Vector2(500, 420));
                var logo = UiKit.Img(rt, "Logo", LogoPainter.Sprite(st, 256), Color.white); UiKit.Place(logo, new Vector2(0.5f, 0.5f), new Vector2(sx * 560, 110), new Vector2(300, 300));
                logo.GetComponent<Image>().preserveAspect = true;
                var nameHolder = new GameObject("Name", typeof(RectTransform)).GetComponent<RectTransform>(); nameHolder.SetParent(rt, false);
                UiKit.Place(nameHolder, new Vector2(0.5f, 0.5f), new Vector2(sx * 560, -100), new Vector2(480, 80));
                UiKit.Label(nameHolder, st.Name.ToUpperInvariant(), 64, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
                var poss = UiKit.Img(rt, "Poss", UiKit.Circle(32), new Color(1f, 0.8f, 0.18f)); UiKit.Place(poss, new Vector2(0.5f, 0.5f), new Vector2(sx * 250, 200), new Vector2(40, 40));
                if (s == 0) _boardPossH[i] = poss.GetComponent<Image>(); else _boardPossA[i] = poss.GetComponent<Image>();
            }
            _boardScore[i] = Label(rt, new Vector2(0, 120), new Vector2(560, 240), 200);
            _boardClock[i] = Label(rt, new Vector2(0, -60), new Vector2(560, 110), 96);
            _boardClock[i].color = new Color(1f, 0.82f, 0.25f);
            _boardDown[i] = Label(rt, new Vector2(0, -215), new Vector2(1500, 80), 60);
        }

        static Text Label(RectTransform parent, Vector2 pos, Vector2 size, int fontSize)
        {
            var h = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            h.SetParent(parent, false);
            UiKit.Place(h, new Vector2(0.5f, 0.5f), pos, size);
            return UiKit.Label(h, "", fontSize, Color.white);
        }

        Material Mat(Color c, float smooth)
        {
            var m = new Material(_template);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        GameObject Box(string name, Vector3 posYd, Vector3 sizeYd, Material m, Transform parent = null)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = name;
            Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(parent != null ? parent : transform, false);
            c.transform.localPosition = posYd * Y;
            c.transform.localScale = sizeYd * Y;
            var r = c.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return c;
        }
    }
}
