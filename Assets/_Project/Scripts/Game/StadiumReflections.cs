using UnityEngine;
using UnityEngine.Rendering;

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 21 graphics pass: the venue itself as the reflection on everything shiny. One realtime reflection probe
    /// over midfield covers the whole stadium; it renders once, a frame after the stadium is built (so it sees the
    /// stands, the light banks, the sky or roof), and never again: helmets, face masks and the ball pick up the
    /// lamps at night and the sky by day, instead of a flat gray. Cost: six small renders at kickoff.
    /// </summary>
    public sealed class StadiumReflections : MonoBehaviour
    {
        ReflectionProbe _probe;
        int _wait = 2;

        public static StadiumReflections Add(Transform parent, Vector3 midfield, Color background)
        {
            var go = new GameObject("StadiumReflections");
            go.transform.SetParent(parent, false);
            go.transform.position = midfield + Vector3.up * 9f;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            p.resolution = 128;
            p.hdr = true;
            p.size = new Vector3(900f, 400f, 900f);   // every renderer in the venue is inside it
            p.boxProjection = false;
            p.importance = 10;
            p.intensity = 1f;
            p.nearClipPlane = 0.5f;
            p.farClipPlane = 800f;
            p.clearFlags = ReflectionProbeClearFlags.SolidColor;
            p.backgroundColor = background;
            p.cullingMask = ~((1 << 5) | (1 << 30));   // no UI, no career preview stage
            p.shadowDistance = 0f;
            var s = go.AddComponent<StadiumReflections>();
            s._probe = p;
            return s;
        }

        void LateUpdate()
        {
            if (_wait-- > 0) return;
            _probe.RenderProbe();
            enabled = false;
        }
    }
}

namespace FootballGame.Game
{
    /// <summary>
    /// Dec 21 review: from the broadcast camera, the team on the far side of the key light read as near-black
    /// silhouettes at night and indoors. TV crews light for the camera, so a soft fill without shadows follows the game
    /// camera's heading (from behind and above it) and lights the side of the players we see. Stronger under the lights
    /// and roofs, faint in daylight.
    /// </summary>
    public sealed class BroadcastFill : MonoBehaviour
    {
        Light _light;
        Camera _cam;

        public static BroadcastFill Add(Transform parent, Camera cam, Sim.Teams.VenueStyle v)
        {
            var go = new GameObject("BroadcastFill");
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.shadows = LightShadows.None;
            bool roofed = v.Roof == Sim.Teams.RoofKind.Dome || v.Roof == Sim.Teams.RoofKind.Translucent;
            l.intensity = v.Sky == Sim.Teams.SkyKind.Night || v.Roof == Sim.Teams.RoofKind.Dome ? 0.5f
                        : roofed ? 0.38f : v.Sky == Sim.Teams.SkyKind.Dusk ? 0.32f : v.Sky == Sim.Teams.SkyKind.Overcast ? 0.25f : 0.18f;
            l.color = v.Sky == Sim.Teams.SkyKind.Night ? new Color(0.9f, 0.94f, 1f) : new Color(1f, 0.98f, 0.95f);
            var f = go.AddComponent<BroadcastFill>();
            f._light = l; f._cam = cam;
            f.LateUpdate();
            return f;
        }

        void LateUpdate()
        {
            if (_cam == null) return;
            var fwd = _cam.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.Euler(28f, Quaternion.LookRotation(fwd).eulerAngles.y + 12f, 0f);
        }
    }
}
