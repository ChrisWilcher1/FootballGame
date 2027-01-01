using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using FootballGame.Sim.Matches;
using FootballGame.Sim.Teams;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 18 (Chris: "on defense, it would be good to be able to zoom out to see what your players are supposed to do"):
    /// the coach cam's drawing. Before the snap every defender's job is painted on the grass and named over his head:
    /// a blue area for a deep zone, a yellow one underneath, a red line to the man he covers, an orange line to the
    /// quarterback for a rusher, purple for a spy. The man you control reads YOU in gold. Presentation only.
    /// </summary>
    public sealed class CoverageView
    {
        static readonly Color DeepC = new Color(0.25f, 0.6f, 1f), UnderC = new Color(1f, 0.82f, 0.2f),
            ManC = new Color(1f, 0.3f, 0.38f), RushC = new Color(1f, 0.5f, 0.15f), SpyC = new Color(0.75f, 0.45f, 1f),
            Gold = new Color(1f, 0.8f, 0.18f);

        sealed class Mark
        {
            public Transform Line, Disc; public Material LineMat, DiscMat;
            public RectTransform Plate; public Image PlateImg; public Text Text;
        }

        readonly Transform _root;
        readonly Canvas _canvas;
        readonly Mark[] _marks = new Mark[Roles.Count];
        readonly Func<double, double, double, Vector3> _world;
        readonly RectTransform _legend;
        readonly List<(RectTransform dot, Text text)> _legendRows = new List<(RectTransform, Text)>();
        readonly float _y;   // meters per yard
        bool _shown;

        public CoverageView(Transform parent, Material baseMat, Func<double, double, double, Vector3> world, float yardsToMeters)
        {
            _world = world; _y = yardsToMeters;
            _root = new GameObject("CoverageView").transform;
            _root.SetParent(parent, false);
            var cgo = new GameObject("CoverageLabels", typeof(Canvas));
            cgo.transform.SetParent(parent, false);
            _canvas = cgo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 70;   // under the touch controls (90)
            for (int i = 0; i < _marks.Length; i++)
            {
                var m = new Mark();
                m.Line = Prim(PrimitiveType.Quad, "Job" + i, baseMat, out m.LineMat);
                m.Line.localRotation = Quaternion.Euler(90f, 0f, 0f);
                m.Disc = Prim(PrimitiveType.Cylinder, "Zone" + i, baseMat, out m.DiscMat);
                m.Plate = UiKit.Img(_canvas.transform, "JobTag" + i, null, new Color(0f, 0f, 0f, 0.62f));
                m.PlateImg = m.Plate.GetComponent<Image>();
                m.Text = Menu.MenuStyle.Dress(UiKit.Label(m.Plate, "", 26, Color.white), FontStyle.Bold);
                _marks[i] = m;
            }
            // the colour key, small, down the left edge (the coach tip box sat on top of the defense)
            _legend = UiKit.Img(_canvas.transform, "CoverageKey", null, new Color(0f, 0f, 0f, 0.55f));
            foreach (var (txt, col) in new[] { ("DEEP ZONE", DeepC), ("SHORT ZONE", UnderC), ("MAN", ManC), ("RUSH", RushC), ("SPY", SpyC) })
            {
                var dot = UiKit.Img(_legend, "Dot", UiKit.Circle(32), col);
                var lab = UiKit.Img(_legend, "Key", null, new Color(0, 0, 0, 0));
                var t = Menu.MenuStyle.Dress(UiKit.Label(lab, txt, 20, Color.white, TextAnchor.MiddleLeft), FontStyle.Bold);
                _legendRows.Add((dot, t));
            }
            // Dec 21: _shown starts false, so a plain Show(false) returned early and left everything up: seven unscaled
            // blue zone cylinders stacked on the goal line (Chris saw it in career games) and an empty tag plate in the
            // bottom-left corner, until the first ZOOM OUT. Hide it for real.
            _shown = true;
            Show(false);
        }

        Transform Prim(PrimitiveType t, string name, Material baseMat, out Material mat)
        {
            var go = GameObject.CreatePrimitive(t);
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(_root, false);
            // the saved transparent material (Editor/CoverageMaterial) keeps its shader variant in the phone build
            var zone = Resources.Load<Material>("CoverageZone");
            if (zone != null) mat = new Material(zone);
            else { mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Unlit")); MakeTransparent(mat); }
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>The ring material is opaque; the zone areas must see the grass through them (URP Lit/Unlit surface switch).</summary>
        public static void MakeTransparent(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        static void Tint(Material m, Color c)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        public void Show(bool on)
        {
            if (on == _shown) return;
            _shown = on;
            _root.gameObject.SetActive(on);
            _canvas.gameObject.SetActive(on);
        }

        /// <summary>What a defender's job reads as on his tag.</summary>
        public static string JobText(in Job j, bool tightEnd = false)
        {
            switch (j.Type)
            {
                case JobType.Rush:
                    if (j.Lane == RushLane.Edge) return j.Delay ? "DELAY · EDGE" : "BLITZ · EDGE";
                    if (j.Lane == RushLane.Gap) return (j.Delay ? "DELAY · " : "BLITZ · ") + (j.Side == ZoneSide.M ? "A GAP" : "B GAP");
                    if (j.Delay) return "DELAY BLITZ";
                    return j.Contain ? "RUSH · CONTAIN" : "RUSH";
                case JobType.Spy: return "QB SPY";
                case JobType.Man:
                    string who = j.On == OffRole.X ? "WR 1" : j.On == OffRole.Z ? tightEnd ? "TE" : "WR 2" : j.On == OffRole.RB ? "RB" : Roles.ShortName(j.On);
                    return (j.Press ? "PRESS " : "MAN ") + who;
            }
            switch (j.Zone)
            {
                case ZoneSpot.Deep3: return "DEEP THIRD";
                case ZoneSpot.DeepM: return "DEEP MIDDLE";
                case ZoneSpot.Half: return "DEEP HALF";
                case ZoneSpot.Quarter: case ZoneSpot.QuarterIn: return "DEEP QUARTER";
                case ZoneSpot.Flat: return "FLAT ZONE";
                case ZoneSpot.Curl: return "CURL ZONE";
                default: return "HOOK ZONE";
            }
        }

        void LayoutLegend(float pt)
        {
            var safe = Screen.safeArea;
            if (safe.width < 10) safe = new Rect(0, 0, Screen.width, Screen.height);
            float row = 15f * pt, w = 96f * pt, h = row * _legendRows.Count + 8f * pt;
            _legend.anchoredPosition = new Vector2(safe.xMin + 10f * pt + w * 0.5f, safe.yMin + safe.height * 0.62f);
            _legend.sizeDelta = new Vector2(w, h);
            for (int i = 0; i < _legendRows.Count; i++)
            {
                var (dot, t) = _legendRows[i];
                float y = h * 0.5f - 4f * pt - row * (i + 0.5f);
                dot.anchorMin = dot.anchorMax = new Vector2(0.5f, 0.5f);
                dot.sizeDelta = Vector2.one * 9f * pt;
                dot.anchoredPosition = new Vector2(-w * 0.5f + 11f * pt, y);
                var lr = (RectTransform)t.transform.parent;
                lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f);
                lr.sizeDelta = new Vector2(w - 26f * pt, row);
                lr.anchoredPosition = new Vector2(-w * 0.5f + 22f * pt + (w - 26f * pt) * 0.5f, y);
                t.fontSize = t.resizeTextMaxSize = Mathf.RoundToInt(10f * pt);
            }
        }

        static readonly List<Rect> Placed = new List<Rect>(), Blocks = new List<Rect>();

        /// <summary>Draw this frame. views[i] is the model of m.All[i]; pt = pixels per point.</summary>
        public void Draw(Match m, Camera cam, IList<Component> views, float pt, List<Rect> blockers = null)
        {
            if (!_shown || m == null || cam == null) return;
            var ctx = new AlignCtx { Bx = m.Bx, L = m.Los, S = m.Flip, Xx = m.O(OffRole.X).B.X, Zx = m.O(OffRole.Z).B.X, Te = m.Play != null && Playbook.NeedsTe(m.Play) };
            var mine = m.Human >= 0 ? m.CtrlOf(m.Human) : null;
            var qb = m.QB.B;
            Placed.Clear();
            Blocks.Clear();
            if (blockers != null) Blocks.AddRange(blockers);   // the touch buttons: tags step out from under them
            LayoutLegend(pt);
            for (int i = 0; i < _marks.Length; i++)
            {
                var d = m.Def[i]; var mk = _marks[i];
                if (d == null) { mk.Line.gameObject.SetActive(false); mk.Disc.gameObject.SetActive(false); mk.Plate.gameObject.SetActive(false); continue; }
                var job = d.Job;
                double tx, tz; Color c; bool disc = false; double rad = 0;
                switch (job.Type)
                {
                    case JobType.Rush:
                        tx = qb.X; tz = qb.Z; c = RushC;
                        // Dec 18: a blitzer's line points down his lane (the gap, or the corner he bends around)
                        if (job.Blitz && job.Lane != RushLane.Straight && !d.LaneDone)
                        {
                            var rp = DefenseCalls.RushPoint(job, d.LaneX, m.Los, qb.Z);
                            tx = rp.X; tz = rp.Z;
                        }
                        break;
                    case JobType.Spy: tx = qb.X; tz = qb.Z; c = SpyC; break;
                    case JobType.Man: { var w = m.O(job.On).B; tx = w.X; tz = w.Z; c = ManC; break; }
                    default:
                    {
                        var lm = DefenseCalls.Landmark(job, ctx, m.Call);
                        tx = lm.X; tz = lm.Z; c = job.Deep ? DeepC : UnderC; disc = true;
                        rad = job.Deep ? (job.Zone == ZoneSpot.DeepM ? 7.5 : 6.5) : 4.5;
                        break;
                    }
                }
                // the line runs from his feet to the job, stopping short of a man so it doesn't sit under him
                double fx = d.B.X, fz = d.B.Z, dx = tx - fx, dz = tz - fz, len = Math.Sqrt(dx * dx + dz * dz);
                double stop = disc ? 0 : 1.0;
                if (len > stop + 0.3)
                {
                    double ex = tx - dx / len * stop, ez = tz - dz / len * stop;
                    Vector3 a = _world(fx, fz, 0), b = _world(ex, ez, 0);
                    Vector3 mid = (a + b) * 0.5f; mid.y = 0.03f;
                    Vector3 dir = b - a;
                    mk.Line.position = mid;
                    mk.Line.rotation = Quaternion.Euler(90f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
                    mk.Line.localScale = new Vector3(0.32f * _y, dir.magnitude, 1f);
                    var lc = c; lc.a = 0.85f; Tint(mk.LineMat, lc);
                    mk.Line.gameObject.SetActive(true);
                }
                else mk.Line.gameObject.SetActive(false);
                if (disc)
                {
                    var p = _world(tx, tz, 0); p.y = 0.02f;
                    mk.Disc.position = p;
                    float s = (float)(rad * 2) * _y;
                    mk.Disc.localScale = new Vector3(s, 0.004f, s);
                    var dc = c; dc.a = 0.28f; Tint(mk.DiscMat, dc);
                    mk.Disc.gameObject.SetActive(true);
                }
                else mk.Disc.gameObject.SetActive(false);

                // his tag, over his head, nudged up out of any tag already placed
                int vi = m.All.IndexOf(d);
                Vector3 head = vi >= 0 && vi < views.Count && views[vi] != null ? views[vi].transform.position : _world(fx, fz, 0);
                var sp = cam.WorldToScreenPoint(head + Vector3.up * 2.3f);
                bool you = d == mine;
                if (sp.z <= 0) { mk.Plate.gameObject.SetActive(false); continue; }
                mk.Plate.gameObject.SetActive(true);
                mk.Text.text = (you ? "YOU · " : Roles.ShortName(d.DRole) + " · ") + JobText(job, ctx.Te);
                mk.Text.color = you ? Gold : Color.white;
                mk.Text.fontSize = mk.Text.resizeTextMaxSize = Mathf.RoundToInt(12f * pt);
                var tc = c; tc.a = 0.9f;
                mk.PlateImg.color = you ? new Color(0.25f, 0.18f, 0f, 0.85f) : new Color(tc.r * 0.25f, tc.g * 0.25f, tc.b * 0.25f, 0.78f);
                Vector2 size = new Vector2(Mathf.Max(96f, 7.2f * mk.Text.text.Length + 14f) * pt, 20f * pt);
                Vector2 pos = new Vector2(sp.x, sp.y);
                var r = new Rect(pos - size * 0.5f, size);
                for (int guard = 0; guard < 8; guard++)
                {
                    bool hit = false;
                    foreach (var q in Placed) if (q.Overlaps(r)) { hit = true; r.y = q.yMax + 2f * pt; break; }
                    if (!hit) foreach (var q in Blocks) if (q.Overlaps(r)) { hit = true; r.x = q.center.x > Screen.width * 0.5f ? q.xMin - r.width - 4f * pt : q.xMax + 4f * pt; break; }   // step away from the buttons, toward the middle
                    if (!hit) break;
                }
                Placed.Add(r);
                mk.Plate.sizeDelta = size;
                mk.Plate.anchoredPosition = r.center;
            }
        }
    }
}
