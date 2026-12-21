using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FootballGame.Game
{
    /// <summary>
    /// The TV look: a global post-processing volume (neutral tonemapping, a little contrast and saturation,
    /// soft bloom on the stadium lights, a light vignette) and SMAA on the game camera so the thin field lines
    /// and face masks don't crawl. Built at runtime so it doesn't depend on scene assets.
    /// </summary>
    public sealed class BroadcastLook : MonoBehaviour
    {
        public static void Apply(Transform parent, Camera cam, Sim.Teams.Weather weather = default)
        {
            var go = new GameObject("BroadcastLook");
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.6f);
            var color = profile.Add<ColorAdjustments>(true);
            // a gray day: less color and less punch
            color.contrast.Override(weather.Falling ? 9f : 14f);
            color.saturation.Override(weather.Falling ? 2f : 12f);
            color.postExposure.Override(0.15f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.2f);
            vig.smoothness.Override(0.45f);
            vol.sharedProfile = profile;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.Medium;
            }
        }
    }
}
