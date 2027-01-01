using System.Collections;
using System.Collections.Generic;
using FootballGame.Franchise;
using FootballGame.FranchiseMatch;
using FootballGame.Game;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Teams;
using UnityEngine;

namespace FootballGame.FranchiseUI
{
    /// <summary>
    /// Card portraits: the game's own 3D player in the team's home uniform (the other owner's men in their away one), filmed once each (the team first, then whoever a pack or an offer shows) on a stage far below the
    /// field (the layer <see cref="PlayerPreview"/> uses), one player at a time so the screen never waits for them.
    /// </summary>
    public sealed class PortraitStudio : MonoBehaviour
    {
        const int Layer = 30, Width = 640, Height = 704;
        /// <summary>A portrait's width over its height.</summary>
        public const float Aspect = (float)Width / Height;
        /// <summary>Each studio has a stage of its own, so two teams can be filmed at once.</summary>
        Vector3 Stage;
        static int _stages;
        Light _rim;

        readonly Queue<PlayerTemplate> _queue = new Queue<PlayerTemplate>();
        TeamIdentity _id; bool _home;
        readonly Dictionary<string, RenderTexture> _shots = new Dictionary<string, RenderTexture>();
        /// <summary>Who was only filmed small, for a card in the collection book.</summary>
        readonly HashSet<string> _small = new HashSet<string>();
        /// <summary>The one smoothed target everybody is filmed on; the finished shots are plain copies, which take a fifth of the memory.</summary>
        RenderTexture _film;
        Camera _cam;
        static Uniform _uniform;
        static string _uniformKey;

        public bool Done { get; private set; } = true;

        /// <summary>The portrait of this player (template id). Clear until he has been filmed, null when nobody asked for him.</summary>
        public Texture Of(string template) => _shots.TryGetValue(template, out var t) ? t : null;

        public static PortraitStudio Create(Transform parent, TeamIdentity id, bool home = true)
        {
            var go = new GameObject("PortraitStudio");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<PortraitStudio>();
            s._id = id; s._home = home;
            s.Build();
            return s;
        }

        /// <summary>Films this player too, unless he has been. <paramref name="small"/> takes a quarter of the memory; asked for again at full size, he is filmed again.</summary>
        public void Want(PlayerTemplate t, bool small = false)
        {
            if (_shots.TryGetValue(t.Id, out var old))
            {
                if (small || !_small.Remove(t.Id)) return;
                old.Release(); Destroy(old);
            }
            else if (small) _small.Add(t.Id);
            int half = small ? 2 : 1;
            var rt = new RenderTexture(Width / half, Height / half, 0, RenderTextureFormat.ARGB32) { name = "Portrait " + t.Name, wrapMode = TextureWrapMode.Clamp };
            rt.Create();
            var was = RenderTexture.active; RenderTexture.active = rt; GL.Clear(false, true, Color.clear); RenderTexture.active = was;
            _shots[t.Id] = rt; _queue.Enqueue(t);
            if (Done) { Done = false; StartCoroutine(Film()); }
        }

        void Build()
        {
            Stage = new Vector3(60f + 40f * (_stages++ % 8), -1000f, 0f);
            var cg = new GameObject("PortraitCamera");
            cg.transform.SetParent(transform, false);
            _cam = cg.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.clear;
            _cam.cullingMask = 1 << Layer;
            _cam.fieldOfView = 20f;
            _cam.nearClipPlane = 0.3f; _cam.farClipPlane = 12f;
            _film = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "Portrait film", antiAliasing = 4 };
            _cam.targetTexture = _film;
            _cam.depth = -50;
            _cam.transform.position = Stage + new Vector3(0f, 1.5f, 3.8f);
            _cam.transform.LookAt(Stage + new Vector3(0f, 1.41f, 0f));
            foreach (var c in Camera.allCameras) if (c != _cam) c.cullingMask &= ~(1 << Layer);
            Lamp(new Vector3(1.8f, 3.2f, 3.4f), new Color(1f, 0.96f, 0.9f), 13f);
            _rim = Lamp(new Vector3(-2.2f, 3f, -2.8f), new Color(0.65f, 0.8f, 1f), 14f);
            Lamp(new Vector3(2.4f, 2.4f, -2.4f), new Color(0.8f, 0.88f, 1f), 8f);
            Lamp(new Vector3(-0.9f, 1.5f, 3.4f), new Color(1f, 0.97f, 0.94f), 6f);   // from the front and low, so the face shows behind the mask
        }

        Light Lamp(Vector3 offset, Color c, float intensity)
        {
            var l = new GameObject("Lamp").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.position = Stage + offset;
            l.transform.LookAt(Stage + new Vector3(0f, 1.4f, 0f));
            l.type = LightType.Spot; l.color = c; l.intensity = intensity; l.range = 12f; l.spotAngle = 50f;
            l.cullingMask = 1 << Layer;
            l.shadows = LightShadows.None;
            return l;
        }

        IEnumerator Film()
        {
            var id = _id;
            var runner = FindAnyObjectByType<MatchRunner>();
            var template = runner != null ? runner.HomeMaterial : null;
            if (template != null)
            {
                string key = id.Mono + id.Badge + "/" + id.Primary + "/" + id.Secondary + "/" + id.Accent;
                var uniform = _uniform;   // its own while it films: another studio may put the other team's here meanwhile
                if (uniform == null || _uniformKey != key || uniform.Template != template) { uniform = Uniform.ForTeam(template, SnapshotToTeam.StyleOf(id), _home); if (_home) { _uniform = uniform; _uniformKey = key; } }
                while (_queue.Count > 0)
                {
                    var t = _queue.Dequeue();
                    _rim.color = t.Tier switch { Rarity.Uncommon => new Color(0.45f, 1f, 0.78f), Rarity.Rare => new Color(0.45f, 0.68f, 1f), Rarity.Elite => new Color(1f, 0.8f, 0.4f), _ => new Color(0.75f, 0.86f, 1f) };   // the light of his card falls on him
                    var model = PlayerModelBuilder.Create("Portrait", uniform, t.Number, 1f, 0, t.Skin, PlayerModelBuilder.BuildFor(SimRatingBook.GroupOf(t.Pos)));
                    model.transform.SetParent(transform, false);
                    model.transform.position = Stage;
                    model.transform.rotation = Quaternion.Euler(0f, 16f, 0f);
                    SetLayer(model.transform);
                    var rig = model.GetComponent<PlayerRig>();
                    new PlayerAnimator(rig).Tick(0.02f, Vector3.zero, FootballGame.Presentation.Players.Pose.Normal, 0f, 0, new AnimCtx { Variation = 0.37f, Look = new Vector3(0f, 1.6f, 4f) });
                    if (rig.Skin != null) rig.Skin.Apply();
                    _cam.enabled = true;
                    yield return null;   // drawn at the end of this frame
                    yield return null;
                    _cam.enabled = false;
                    var was = RenderTexture.active; Graphics.Blit(_film, _shots[t.Id]); RenderTexture.active = was;
                    model.SetActive(false);
                    Destroy(model);
                }
            }
            _queue.Clear();
            Done = true;
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            foreach (Transform c in t) SetLayer(c);
            var r = t.GetComponent<Renderer>();
            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (_cam != null) _cam.targetTexture = null;
            if (_film != null) { _film.Release(); Destroy(_film); }
            foreach (var t in _shots.Values) { t.Release(); Destroy(t); }
        }
    }
}
