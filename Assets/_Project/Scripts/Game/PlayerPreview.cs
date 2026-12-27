using FootballGame.Presentation.Players;
using FootballGame.Sim.Career;
using FootballGame.Sim.Teams;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 21: the created player in 3D for the create-a-player screens. A model in your dream team's home uniform
    /// stands on a dark stage far below the field, on its own layer, filmed by its own camera into a texture that the
    /// screens show on a card. It breathes (the game's own idle animation), turns slowly, and can be spun with a drag.
    /// Body changes (height, weight, skin tone, number, team) rebuild it straight away.
    /// </summary>
    public sealed class PlayerPreview : MonoBehaviour
    {
        const int Layer = 30;
        static readonly Vector3 Stage = new Vector3(0f, -1000f, 0f);

        public RenderTexture Texture { get; private set; }

        Camera _cam;
        GameObject _model;
        PlayerRig _rig;
        PlayerAnimator _anim;
        Light _key, _rim;
        float _yaw = 20f, _spin = 12f, _dragHold;
        string _built;

        public static PlayerPreview Create(Transform parent)
        {
            var go = new GameObject("PlayerPreview");
            go.transform.SetParent(parent, false);
            return go.AddComponent<PlayerPreview>();
        }

        void Awake()
        {
            Texture = new RenderTexture(720, 960, 24, RenderTextureFormat.ARGB32) { name = "PlayerPreviewRT", antiAliasing = 4 };
            Texture.Create();
            var cg = new GameObject("PreviewCamera");
            cg.transform.SetParent(transform, false);
            _cam = cg.AddComponent<Camera>();
            _cam.targetTexture = Texture;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.cullingMask = 1 << Layer;
            _cam.fieldOfView = 24f;
            _cam.nearClipPlane = 0.3f; _cam.farClipPlane = 30f;
            _cam.depth = -50;
            _cam.transform.position = Stage + new Vector3(0f, 1.18f, 6.4f);
            _cam.transform.LookAt(Stage + new Vector3(0f, 1.02f, 0f));
            // keep every other camera off the stage
            foreach (var c in Camera.allCameras) if (c != _cam) c.cullingMask &= ~(1 << Layer);

            _key = MakeLight("KeyLight", LightType.Spot, new Vector3(2.4f, 4.2f, 4.2f), new Color(1f, 0.96f, 0.9f), 6f);
            _rim = MakeLight("RimLight", LightType.Spot, new Vector3(-2.6f, 3.4f, -3.6f), new Color(1f, 0.82f, 0.35f), 7f);
        }

        Light MakeLight(string name, LightType type, Vector3 offset, Color c, float intensity)
        {
            var lg = new GameObject(name);
            lg.transform.SetParent(transform, false);
            lg.transform.position = Stage + offset;
            lg.transform.LookAt(Stage + new Vector3(0f, 1f, 0f));
            var l = lg.AddComponent<Light>();
            l.type = type; l.color = c; l.intensity = intensity; l.range = 14f; l.spotAngle = 48f;
            l.cullingMask = 1 << Layer;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>Build (or rebuild) the model for this player in this team's home uniform.</summary>
        public void Show(CreatedPlayer p, TeamStyle team)
        {
            _cam.enabled = true;
            string key = p.Pos + "|" + p.Skin + "|" + p.Number + "|" + p.Height + "|" + p.Weight + "|" + team.City + team.Name;
            if (key == _built && _model != null) return;
            _built = key;
            if (_model != null) Destroy(_model);
            var template = FindTemplate();
            var u = Uniform.ForTeam(template, team, true);
            bool big = p.Pos == CareerPos.DL || p.Pos == CareerPos.TE || p.Pos == CareerPos.LB;
            _model = PlayerModelBuilder.Create("Preview", u, p.Number, big ? 1.1f : 1f, 0, p.Skin,
                p.Pos == CareerPos.DL ? PlayerBuild.Line : p.Pos == CareerPos.WR || p.Pos == CareerPos.CB || p.Pos == CareerPos.S ? PlayerBuild.Lean : PlayerBuild.Middle);
            _model.transform.SetParent(transform, false);
            _model.transform.position = Stage;
            var (tall, wide) = CareerBody.Scale(p);
            _model.transform.localScale = new Vector3((float)wide, (float)tall, (float)wide);
            SetLayer(_model.transform);
            _rig = _model.GetComponent<PlayerRig>();
            _anim = _rig != null ? new PlayerAnimator(_rig) : null;
            Tick(0.02f);
        }

        /// <summary>Films him standing still from the hips up, or whole and turning.</summary>
        public void Frame(bool close)
        {
            _cam.transform.position = Stage + (close ? new Vector3(0f, 1.42f, 3.1f) : new Vector3(0f, 1.18f, 6.4f));
            _cam.transform.LookAt(Stage + new Vector3(0f, close ? 1.38f : 1.02f, 0f));
            if (close) _yaw = 16f;
            _spin = close ? 0f : 12f;
        }

        /// <summary>No page shows him now: the last picture stays, and nothing is drawn until he is shown again.</summary>
        public void Rest() => _cam.enabled = false;

        static Material FindTemplate()
        {
            var runner = FindFirstObjectByType<MatchRunner>();
            if (runner != null && runner.HomeMaterial != null) return runner.HomeMaterial;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            return new Material(sh != null ? sh : Shader.Find("Standard"));
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            foreach (Transform c in t) SetLayer(c);
            var r = t.GetComponent<Renderer>();
            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Spin by a drag (degrees); the slow turn waits a moment after a drag.</summary>
        public void Spin(float deg) { _yaw += deg; _dragHold = 1.6f; }

        void Update() => Tick(Time.unscaledDeltaTime);

        void Tick(float dt)
        {
            if (_model == null) return;
            if (_dragHold > 0f) _dragHold -= dt; else _yaw += _spin * dt;
            _model.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_anim != null)
            {
                var ctx = new AnimCtx { Variation = 0.37f, Look = new Vector3(0f, 1.6f, 4f) };
                _anim.Tick(Mathf.Min(dt, 0.05f), Vector3.zero, FootballGame.Presentation.Players.Pose.Normal, 0f, 0, ctx);
            }
            if (_rig != null && _rig.Skin != null) _rig.Skin.Apply();
        }

        void OnDestroy()
        {
            if (_model != null) Destroy(_model);
            if (Texture != null) { Texture.Release(); Destroy(Texture); }
        }

        /// <summary>A RawImage that shows the preview and spins it when dragged.</summary>
        public RawImage View(RectTransform parent, Vector2 size)
        {
            var raw = UiKit.Raw(parent, "PreviewView", Texture);
            var rt = raw.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            raw.raycastTarget = true;
            raw.gameObject.AddComponent<Dragger>().Preview = this;
            return raw;
        }

        sealed class Dragger : MonoBehaviour, IDragHandler
        {
            public PlayerPreview Preview;
            public void OnDrag(PointerEventData e) { if (Preview != null) Preview.Spin(-e.delta.x * 0.45f); }
        }
    }
}
