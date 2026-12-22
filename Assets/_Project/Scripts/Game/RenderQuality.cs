using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 21 graphics pass: the phone's render settings, set at runtime so they don't depend on the URP asset on disk.
    /// The Mobile URP asset had MSAA off and a 0.8 render scale, which made the field lines, face masks and the stands'
    /// edges soft and jagged. Matches now start at full resolution with 4x MSAA (SMAA off: MSAA covers the edges for
    /// less), 2048 shadows and realtime reflection probes on (<see cref="StadiumReflections"/>).
    /// To keep play smooth, <see cref="Governor"/> watches the frame rate during a match and, if the phone can't hold
    /// it, steps down: 2x MSAA, then 0.9 scale, then the old 0.8 scale with SMAA. It never steps back up in a session.
    /// In the editor the asset's original values are put back when play stops, so the project files don't change.
    /// </summary>
    public static class RenderQuality
    {
        /// <summary>0 = best (4x MSAA, full scale) .. 3 = the old settings (no MSAA, 0.8 scale, SMAA).</summary>
        public static int Level { get; private set; }
        public static string Report = "";

        const float ShadowDepth = 0.5f, ShadowNormal = 0.4f;
        struct Saved { public bool Valid; public int Msaa; public float Scale; public int ShadowRes; public float ShadowDist, DepthBias, NormalBias; }
        static Saved _saved;
        static bool _sharpShadows = true;   // the first thing to go when a phone can't keep up

        static UniversalRenderPipelineAsset Asset => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        public static void Apply(Camera cam)
        {
            var a = Asset;
            QualitySettings.realtimeReflectionProbes = true;
            if (a == null) { Report = "no URP asset"; return; }
            if (!_saved.Valid)
            {
                _saved = new Saved { Valid = true, Msaa = a.msaaSampleCount, Scale = a.renderScale, ShadowRes = a.mainLightShadowmapResolution, ShadowDist = a.shadowDistance, DepthBias = a.shadowDepthBias, NormalBias = a.shadowNormalBias };
                Report = $"URP asset was: msaa {a.msaaSampleCount}, scale {a.renderScale:0.00}, shadow res {a.mainLightShadowmapResolution}, shadow dist {a.shadowDistance:0}, cascades {a.shadowCascadeCount}, soft {a.supportsSoftShadows}, hdr {a.supportsHDR}";
#if UNITY_EDITOR
                UnityEditor.EditorApplication.playModeStateChanged += s => { if (s == UnityEditor.PlayModeStateChange.ExitingPlayMode) Restore(); };
#endif
                Debug.Log("[FootballGame] " + Report);
            }
            // sharp enough that a leg's shadow joins the shoe. (Two cascades would do it too, but the asset has one, so a phone build leaves their shaders out.)
            a.mainLightShadowmapResolution = _sharpShadows ? 4096 : 2048;
            if (a.shadowDistance < 90f) a.shadowDistance = 90f;
            // a man's shadow starts at his shoes: the stock offsets left a gap that made him look like he was floating
            a.shadowDepthBias = Mathf.Min(a.shadowDepthBias, ShadowDepth); a.shadowNormalBias = Mathf.Min(a.shadowNormalBias, ShadowNormal);
            SetLevel(Level, cam);
        }

        static void SetLevel(int level, Camera cam)
        {
            Level = Mathf.Clamp(level, 0, 3);
            var a = Asset;
            if (a == null) return;
            a.msaaSampleCount = Level == 0 ? 4 : Level <= 2 ? 2 : 1;
            a.renderScale = Level <= 1 ? 1f : Level == 2 ? 0.9f : 0.8f;
            if (cam != null)
            {
                cam.allowMSAA = true;
                var data = cam.GetUniversalAdditionalCameraData();
                data.antialiasing = Level == 3 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
                data.antialiasingQuality = AntialiasingQuality.Medium;
            }
        }

        /// <summary>Puts the URP asset back as it was (editor only; on the phone the settings live for the session).</summary>
        public static void Restore()
        {
            var a = Asset;
            if (a == null || !_saved.Valid) return;
            a.msaaSampleCount = _saved.Msaa; a.renderScale = _saved.Scale;
            a.mainLightShadowmapResolution = _saved.ShadowRes; a.shadowDistance = _saved.ShadowDist; a.shadowDepthBias = _saved.DepthBias; a.shadowNormalBias = _saved.NormalBias;
            _saved.Valid = false;
        }

        /// <summary>Frame-rate watchdog for a match: steps quality down when frames run long for a few seconds.</summary>
        public sealed class Governor : MonoBehaviour
        {
            public Camera Cam;
            float _avg = -1f, _slow, _settle = 3f;

            void Update()
            {
                float dt = Time.unscaledDeltaTime;
                if (dt <= 0f || dt > 0.25f) return;   // loading hitches and pauses don't count
                if (_settle > 0f) { _settle -= dt; return; }
                _avg = _avg < 0f ? dt : Mathf.Lerp(_avg, dt, 0.05f);
                int target = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60;
                // 120 Hz phones count as smooth from about 90 fps; 60 Hz ones from about 54
                float limit = 1f / (target * (target > 60 ? 0.75f : 0.9f));
                _slow = _avg > limit ? _slow + dt : Mathf.Max(0f, _slow - dt * 0.5f);
                if (_slow > 4f && _sharpShadows)
                {
                    _sharpShadows = false;
                    if (Asset != null) Asset.mainLightShadowmapResolution = 2048;
                    Report += $" | shadows down to 2048 at {1f / _avg:0} fps";
                    Debug.Log("[FootballGame] render quality: shadows 2048 (" + (1f / _avg).ToString("0") + " fps)");
                    _slow = 0f; _avg = -1f; _settle = 2f;
                }
                else if (_slow > 4f && Level < 3)
                {
                    SetLevel(Level + 1, Cam);
                    Report += $" | stepped down to {Level} at {1f / _avg:0} fps";
                    Debug.Log("[FootballGame] render quality " + Level + " (" + (1f / _avg).ToString("0") + " fps)");
                    _slow = 0f; _avg = -1f; _settle = 2f;
                }
            }
        }
    }
}
