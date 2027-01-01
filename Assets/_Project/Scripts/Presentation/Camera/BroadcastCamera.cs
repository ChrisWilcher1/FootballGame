using UnityEngine;

namespace FootballGame.Presentation.CameraRig
{
    /// <summary>
    /// Behind-the-offense game camera, high enough to read the coverage. Follows a focus point with smoothing
    /// and leads it in the direction it moves; Zoom pulls it in before the snap and out for deep balls and
    /// long runs; Shake adds a short, decaying jolt on big hits. Yaw turns it to face whichever way the offense attacks.
    /// </summary>
    public sealed class BroadcastCamera : MonoBehaviour
    {
        public Transform Target;
        public float Height = 9f;
        public float Back = 13f;
        public float LookAhead = 6f;
        public float Smooth = 4f;
        [Range(20f, 70f)] public float FieldOfView = 45f;

        /// <summary>Which way the camera looks down the field: 0 = toward +Z, 180 = toward -Z (behind the offense).</summary>
        public float Yaw;
        /// <summary>Distance multiplier the camera eases toward (1 = normal, below 1 closer, above 1 wider).</summary>
        public float Zoom = 1f;
        /// <summary>Extra height to look at, e.g. a ball in the air (meters).</summary>
        public float LookUp;
        /// <summary>Height multiplier the camera eases toward (1 = normal; above 1 looks down more steeply, e.g. the coach cam).</summary>
        public float Lift = 1f;
        /// <summary>How fast zoom and lift ease (per second).</summary>
        public float ZoomRate = 2.2f;

        float _yaw, _zoom = 1f, _lookUp, _shake, _lift = 1f;
        /// <summary>The yaw the camera is showing right now (it eases toward Yaw), so the stick can follow the screen mid-swing.</summary>
        public float CurrentYaw => _yaw;
        Vector3 _focus, _lastTarget;
        Camera _cam;

        void Start()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null) _cam.fieldOfView = FieldOfView;
            Cut();
        }

        public void Shake(float amount) { _shake = Mathf.Max(_shake, amount); }

        // a close-up shot (a touchdown dance) that takes over from the broadcast view while it is set each frame
        Vector3 _shotPos, _shotLook; float _shotW, _shotLens; bool _shotOn;

        /// <summary>Hold this shot this frame (call every frame). cut = jump straight to it instead of easing in. lens = its field of view (0 = the broadcast one).</summary>
        public void Shot(Vector3 pos, Vector3 look, bool cut, float lens = 0f)
        {
            _shotLens = lens > 0f ? lens : FieldOfView;
            _shotPos = pos; _shotLook = look; _shotOn = true;
            if (cut) _shotW = 1f;
        }

        void LateUpdate()
        {
            if (Target == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 vel = (Target.position - _lastTarget) / dt;
            _lastTarget = Target.position;
            Vector3 lead = new Vector3(vel.x, 0f, vel.z) * 0.35f;
            if (lead.magnitude > LookAhead) lead = lead.normalized * LookAhead;
            if (lead.magnitude > 30f) lead = Vector3.zero; // a teleport (new play), not motion
            Vector3 want = Target.position + lead;
            _focus = Vector3.Lerp(_focus, want, 1f - Mathf.Exp(-Smooth * dt));
            _yaw = Mathf.LerpAngle(_yaw, Yaw, 1f - Mathf.Exp(-5f * dt));
            _zoom = Mathf.Lerp(_zoom, Zoom, 1f - Mathf.Exp(-ZoomRate * dt));
            _lookUp = Mathf.Lerp(_lookUp, LookUp, 1f - Mathf.Exp(-4f * dt));
            _lift = Mathf.Lerp(_lift, Lift, 1f - Mathf.Exp(-Mathf.Max(3f, ZoomRate) * dt));
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.6f);
            _shotW = Mathf.MoveTowards(_shotW, _shotOn ? 1f : 0f, dt * (_shotOn ? 2f : 1.2f));
            _shotOn = false;
            Place();
        }

        /// <summary>Jump to the target with no smoothing (new play).</summary>
        public void Cut()
        {
            if (Target == null) return;
            _focus = Target.position; _lastTarget = Target.position; _yaw = Yaw; _zoom = Zoom; _lookUp = LookUp; _lift = Lift;
            Place();
        }

        void Place()
        {
            var rot = Quaternion.Euler(0f, _yaw, 0f);
            transform.position = _focus + rot * new Vector3(0f, Height * _zoom * _lift, -Back * _zoom);
            transform.LookAt(_focus + Vector3.up * (1f + _lookUp * 0.5f) + rot * Vector3.forward * 2f);
            if (_cam != null && _cam.fieldOfView != FieldOfView) _cam.fieldOfView = FieldOfView;
            if (_shotW > 0f)
            {
                float w = _shotW * _shotW * (3f - 2f * _shotW);
                Vector3 look = Vector3.Lerp(_focus + Vector3.up * (1f + _lookUp * 0.5f) + rot * Vector3.forward * 2f, _shotLook, w);
                transform.position = Vector3.Lerp(transform.position, _shotPos, w);
                transform.LookAt(look);
                if (_cam != null) _cam.fieldOfView = Mathf.Lerp(FieldOfView, _shotLens, w);
            }
            if (_shake > 0f)
            {
                float t = Time.time * 40f;
                transform.position += new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, t) - 0.5f, 0f) * _shake * 0.6f;
            }
        }
    }
}
