using FootballGame.Game.Art;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// The details that make a field read as a real pro venue: orange pylons on the goal and end lines, the
    /// team areas, the chain crew's down marker and first-down sticks that follow the ball on
    /// the far sideline, and two end zone video boards with both logos, the score, the clock and the down.
    /// </summary>
    public sealed class StadiumDressing : MonoBehaviour
    {
        const float Y = PlayerView.YardsToMeters;
        /// <summary>Yards behind each goal line where the end zone boards stand.</summary>
        const float EndBoardZ = 33f;
        Transform _downPole, _stickA, _stickB;
        Material _downMat;
        int _shownDown = -1;
        Material _template;
        readonly Text[] _boardScore = new Text[6], _boardClock = new Text[6], _boardDown = new Text[6];
        readonly GameObject[] _endBoards = new GameObject[2];
        readonly Image[] _boardPossH = new Image[6], _boardPossA = new Image[6];

        Material _glow;

        public void Build(Material template, Material glow, TeamStyle home, TeamStyle away)
        {
            _template = template;
            _glow = glow;
            if (glow != null) Signage(glow, home, away);
            float hw = (float)Field.HalfWidth;
            var orange = Mat(new Color(1f, 0.42f, 0.05f), 0.3f);
            // pylons: inside corners of both end zones (goal line and end line)
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in new[] { -10f, 0f, 100f, 110f })
                    Box("Pylon", new Vector3(sx * (hw + 0.17f), 0.5f, z + (z <= 0 ? -0.17f : 0.17f)), new Vector3(0.33f, 1f, 0.33f), orange);

            // team areas: a team-colored apron between the 30s on each sideline (benches, gear and people: SidelineLife)
            for (int k = 0; k < 2; k++)
            {
                var st = k == 0 ? home : away;
                float sx = k == 0 ? -1f : 1f;   // home bench on the near (camera-left) side
                var tc = Mat(Color.Lerp(LogoPainter.C(st.Primary), Color.black, 0.25f), 0.1f);
                Box("TeamArea", new Vector3(sx * (hw + 6.5f), 0.01f, 50f), new Vector3(6f, 0.02f, 40f), tc);
                // coaches' box line
                Box("CoachLine", new Vector3(sx * (hw + 3.2f), 0.012f, 50f), new Vector3(0.12f, 0.02f, 40f), Mat(Color.white, 0.1f));
            }

            // chain crew on the far sideline
            _downMat = Mat(Color.white, 0.2f);
            var poleMat = Mat(new Color(1f, 0.5f, 0.08f), 0.3f);
            _downPole = new GameObject("DownMarker").transform;
            _downPole.SetParent(transform, false);
            Box("Pole", new Vector3(0, 1.4f, 0), new Vector3(0.065f, 2.8f, 0.065f), poleMat, _downPole);
            // the down number on all four sides, so it reads from the broadcast camera and from across the field (each
            // side its own quad: a cube's built-in texture layout turns some sides upside down)
            Box("Plate", new Vector3(0, 2.95f, 0), new Vector3(0.64f, 0.7f, 0.64f), poleMat, _downPole);
            for (int k = 0; k < 4; k++)
            {
                var rot = Quaternion.Euler(0f, k * 90f, 0f);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Down";
                Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(_downPole, false);
                q.transform.localPosition = (new Vector3(0, 2.95f, 0) + rot * new Vector3(0, 0, -0.33f)) * Y;   // a quad shows its -z side
                q.transform.localRotation = rot;
                q.transform.localScale = new Vector3(0.6f, 0.66f, 1f) * Y;
                var qr = q.GetComponent<MeshRenderer>();
                qr.sharedMaterial = _downMat;
                qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _stickA = Stick(poleMat); _stickB = Stick(poleMat);

            // end zone video boards (high above each end, facing the field)
            Board(0, new Vector3(0, 38f, -EndBoardZ), 0f, home, away);
            Board(1, new Vector3(0, 38f, 100f + EndBoardZ), 180f, home, away);
        }

        /// <summary>
        /// Lit LED boards along the field-level wall: the home logo and name repeating on the sidelines, both
        /// teams behind the end zones. Unlit, so they glow under the post-processing bloom like real ribbons.
        /// </summary>
        void Signage(Material glow, TeamStyle home, TeamStyle away)
        {
            float hw = (float)Field.HalfWidth, sideX = hw + 12f - 0.35f;
            var side = new Material(glow);
            SetTex(side, Ribbon(home, home));
            var ends = new Material(glow);
            SetTex(ends, Ribbon(home, away));
            float sideLen = 190f, endLen = (sideX) * 2f;
            Quad("LedL", new Vector3(-sideX, 0.85f, 50f), Quaternion.Euler(0, -90, 0), new Vector2(sideLen, 1.1f), side, sideLen / 22f);
            Quad("LedR", new Vector3(sideX, 0.85f, 50f), Quaternion.Euler(0, 90, 0), new Vector2(sideLen, 1.1f), side, sideLen / 22f);
            Quad("LedN", new Vector3(0, 0.85f, -22f + 0.35f), Quaternion.Euler(0, 180, 0), new Vector2(endLen, 1.1f), ends, endLen / 22f);
            Quad("LedS", new Vector3(0, 0.85f, 122f - 0.35f), Quaternion.Euler(0, 0, 0), new Vector2(endLen, 1.1f), ends, endLen / 22f);
        }

        static void SetTex(Material m, Texture2D t)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        }

        void Quad(string name, Vector3 posYd, Quaternion rot, Vector2 sizeYd, Material m, float tiles)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = posYd * Y;
            q.transform.localRotation = rot;
            q.transform.localScale = new Vector3(sizeYd.x * Y, sizeYd.y * Y, 1);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pb = new MaterialPropertyBlock();
            pb.SetVector("_BaseMap_ST", new Vector4(tiles, 1, 0, 0));
            r.SetPropertyBlock(pb);
        }

        /// <summary>One tile of LED ribbon (repeats): logo, city and name, logo of the second team, team-color bars.</summary>
        static Texture2D Ribbon(TeamStyle a, TeamStyle b)
        {
            const int W = 1024, H = 52;
            var px = new Color[W * H];
            var pa = LogoPainter.Colors(a); var pb = LogoPainter.Colors(b);
            Color bg = new Color(0.02f, 0.025f, 0.05f);
            string text = (a.City + " " + a.Name).ToUpperInvariant();
            float th = 30f, tw = th * BlockFont.Aspect(text);
            float tx0 = 80f, ty0 = (H - th) * 0.5f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c = bg;
                    // accent bars top and bottom in team colors
                    if (y < 3) c = LogoPainter.C(a.Primary) * 1.3f;
                    if (y >= H - 3) c = LogoPainter.C(b.Secondary) * 1.3f;
                    // logos at both ends of the tile
                    foreach (var (cx, st, pal) in new[] { (36f, a, pa), (W - 36f, b, pb) })
                    {
                        float lx = (x + 0.5f - cx) / 22f, ly = (y + 0.5f - H * 0.5f) / 22f;
                        if (Mathf.Abs(lx) < 1.05f && Mathf.Abs(ly) < 1.05f)
                        {
                            var lc = LogoPainter.Sample(st, pal, lx, ly, 1f / 22f);
                            c = Color.Lerp(c, new Color(lc.r, lc.g, lc.b), lc.a);
                        }
                    }
                    if (x >= tx0 && x < tx0 + tw && y >= ty0 && y < ty0 + th)
                    {
                        float cov = BlockFont.TextCoverage(text, (x + 0.5f - tx0) / tw, (y + 0.5f - ty0) / th, 1f / tw, 1f / th);
                        c = Color.Lerp(c, Color.Lerp(Color.white, LogoPainter.C(a.Secondary), 0.25f) * 1.4f, cov);
                    }
                    px[y * W + x] = c;
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "LedRibbon" };
            t.SetPixels(px);
            t.Apply(true, true);
            return t;
        }

        float _fdZ = float.NaN, _seriesZ, _downV, _backV, _frontV;

        /// <summary>The down box, the back stick (start of the series) and the front stick (line to gain).</summary>
        public Transform DownBox => _downPole;
        public Transform BackStick => _stickA;
        public Transform FrontStick => _stickB;

        /// <summary>Moves a pole to its spot in about a second and a half; a long way off (a change of possession) it is just there.</summary>
        static void Carry(Transform t, float x, float z, ref float speed)
        {
            float d = Mathf.Abs(t.position.z - z);
            if (d < 0.01f || d > 32f || t.position.x == 0f) { t.position = new Vector3(x, 0f, z); speed = 0f; return; }
            speed = Mathf.Max(speed, Mathf.Clamp(d / 1.4f, 2.5f, 14f));
            t.position = new Vector3(x, 0f, Mathf.MoveTowards(t.position.z, z, speed * Time.deltaTime));
        }

        Transform Stick(Material m)
        {
            var t = new GameObject("Stick").transform;
            t.SetParent(transform, false);
            Box("Pole", new Vector3(0, 1.5f, 0), new Vector3(0.065f, 3f, 0.065f), m, t);
            Box("Flag", new Vector3(0, 3f, 0), new Vector3(0.1f, 0.3f, 0.5f), m, t);
            return t;
        }

        /// <summary>Per frame: where the line to gain and the ball are (world, meters), the down and the scoreboard.</summary>
        public void UpdateState(Vector3 losWorld, Vector3 fdWorld, bool showFd, int down, int scoreH, int scoreA, int poss, string clock, string downText)
        {
            float x = ((float)Field.HalfWidth + 1.6f) * Y;
            // Dec 21: men carry these now, so they move at a run instead of jumping: a new series starts where the ball
            // is when the line to gain changes; the back stick waits there while the box follows the ball
            if (showFd && !(Mathf.Abs(fdWorld.z - _fdZ) < 0.05f)) { _fdZ = fdWorld.z; _seriesZ = losWorld.z; }
            Carry(_downPole, x, losWorld.z, ref _downV);
            _stickA.gameObject.SetActive(showFd); _stickB.gameObject.SetActive(showFd);
            if (showFd)
            {
                Carry(_stickA, x + 0.9f * Y, _seriesZ, ref _backV);
                Carry(_stickB, x, fdWorld.z, ref _frontV);
                // the line-to-gain stick always stands (the 7-on-7 line to gain is often 20-30 yards away, not 10)
            }
            if (down != _shownDown && down >= 1 && down <= 4)
            {
                _shownDown = down;
                var tex = BlockDigits.NumberTexture(down.ToString(), new Color(0.05f, 0.05f, 0.05f), new Color(1f, 0.55f, 0.1f), 64);
                if (_downMat.HasProperty("_BaseMap")) _downMat.SetTexture("_BaseMap", tex);
                if (_downMat.HasProperty("_MainTex")) _downMat.SetTexture("_MainTex", tex);
                // a block "1" is only the right-hand stroke of its box: slide it to the middle
                if (_downMat.HasProperty("_BaseMap")) _downMat.SetTextureOffset("_BaseMap", new Vector2(down == 1 ? 0.27f : 0f, 0f));
            }
            for (int i = 0; i < _boardScore.Length; i++)
            {
                if (_boardScore[i] == null) continue;
                _boardScore[i].text = $"{scoreH}   -   {scoreA}";
                _boardClock[i].text = clock;
                _boardDown[i].text = downText;
                _boardPossH[i].enabled = poss == 0; _boardPossA[i].enabled = poss == 1;
            }
        }

        /// <summary>
        /// An end zone board seen from behind is a black wall over the field (the opening shot starts back there), so it
        /// only stands while the camera is on its screen side.
        /// </summary>
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float z = transform.InverseTransformPoint(cam.transform.position).z / Y;
            Stand(_endBoards[0], z > -EndBoardZ); Stand(_endBoards[1], z < 100f + EndBoardZ);
        }
        static void Stand(GameObject g, bool on) { if (g != null && g.activeSelf != on) g.SetActive(on); }

        /// <summary>
        /// A center-hung "halo" over midfield: four boards in a 44-yard square, one facing each side of the bowl,
        /// showing the same score, clock and down as the end zone boards, hung on cables from the roof.
        /// </summary>
        public void Halo(float yYd, float roofYd, TeamStyle home, TeamStyle away)
        {
            Board(2, new Vector3(22.6f, yYd, 50f), 90f, home, away, false);
            Board(3, new Vector3(-22.6f, yYd, 50f), -90f, home, away, false);
            Board(4, new Vector3(0f, yYd, 72.6f), 0f, home, away, false);
            Board(5, new Vector3(0f, yYd, 27.4f), 180f, home, away, false);
            var trim = Mat(new Color(0.05f, 0.05f, 0.06f), 0.4f);
            Box("HaloCap", new Vector3(0f, yYd + 8.6f, 50f), new Vector3(46f, 1.2f, 46f), trim);
            Box("HaloBase", new Vector3(0f, yYd - 8.6f, 50f), new Vector3(46f, 1.2f, 46f), trim);
            // LED ring around the bottom of the halo, logos and names scrolling round
            if (_glow != null)
            {
                var ring = new Material(_glow);
                SetTex(ring, Ribbon(home, away));
                float ry = yYd - 10.4f;
                Quad("HaloRingE", new Vector3(23.05f, ry, 50f), Quaternion.Euler(0, -90, 0), new Vector2(46f, 2.4f), ring, 2f);
                Quad("HaloRingW", new Vector3(-23.05f, ry, 50f), Quaternion.Euler(0, 90, 0), new Vector2(46f, 2.4f), ring, 2f);
                Quad("HaloRingN", new Vector3(0f, ry, 73.05f), Quaternion.Euler(0, 180, 0), new Vector2(46f, 2.4f), ring, 2f);
                Quad("HaloRingS", new Vector3(0f, ry, 26.95f), Quaternion.Euler(0, 0, 0), new Vector2(46f, 2.4f), ring, 2f);
                Box("HaloRingBack", new Vector3(0f, ry, 50f), new Vector3(46f, 2.4f, 46f), Mat(new Color(0.05f, 0.05f, 0.06f), 0.4f));
            }
            float cable = roofYd - (yYd + 9f);
            if (cable > 0.5f)
                foreach (float sx in new[] { -18f, 18f })
                    foreach (float sz in new[] { -18f, 18f })
                        Box("HaloCable", new Vector3(sx, yYd + 9f + cable * 0.5f, 50f + sz), new Vector3(0.25f, cable, 0.25f), trim);
        }

        void Board(int i, Vector3 posYd, float yaw, TeamStyle home, TeamStyle away, bool legs = true)
        {
            var board = new GameObject("Board" + i).transform;
            board.SetParent(transform, false);
            if (i < _endBoards.Length) _endBoards[i] = board.gameObject;
            var frame = Box("BoardFrame", posYd, new Vector3(44f, 16f, 1.5f), Mat(new Color(0.05f, 0.05f, 0.06f), 0.4f), board);
            frame.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            // supports
            if (legs)
                foreach (float sx in new[] { -14f, 14f })
                    Box("BoardLeg", new Vector3(posYd.x + sx, posYd.y * 0.5f - 4f, posYd.z + (yaw == 0 ? -1f : 1f)), new Vector3(1.2f, posYd.y - 8f, 1.2f), Mat(new Color(0.15f, 0.15f, 0.17f), 0.3f), board);

            var go = new GameObject("VideoBoard", typeof(Canvas));
            go.transform.SetParent(board, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1640, 580);
            float k = 42f * Y / 1640f;
            rt.localScale = new Vector3(k, k, k);
            Vector3 face = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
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
