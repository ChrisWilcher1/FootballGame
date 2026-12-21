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
