using UnityEngine;

namespace FootballGame.Presentation.CameraRig
{
    /// <summary>
    /// A high camera behind the play, looking down the field, that follows a target smoothly and leads it
    /// in the direction it runs. Placeholder until the Cinemachine rig in Phase 2.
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
        private float _yaw;
        private Vector3 _focus;
        private Vector3 _lastTarget;

        private void Start()
        {
            if (Target != null) { _focus = Target.position; _lastTarget = Target.position; }
            _yaw = Yaw;
            var cam = GetComponent<Camera>();
            if (cam != null) cam.fieldOfView = FieldOfView;
            Snap();
        }

        private void LateUpdate()
        {
            if (Target == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 vel = (Target.position - _lastTarget) / dt;
            _lastTarget = Target.position;
            Vector3 lead = new Vector3(vel.x, 0f, vel.z) * 0.35f;
            if (lead.magnitude > LookAhead) lead = lead.normalized * LookAhead;
            Vector3 want = Target.position + lead;
            _focus = Vector3.Lerp(_focus, want, 1f - Mathf.Exp(-Smooth * dt));
            _yaw = Mathf.LerpAngle(_yaw, Yaw, 1f - Mathf.Exp(-5f * dt));
            Snap();
        }

        /// <summary>Jump to the target with no smoothing (new play).</summary>
        public void Cut()
        {
            if (Target == null) return;
            _focus = Target.position; _lastTarget = Target.position; _yaw = Yaw;
            Snap();
        }

        private void Snap()
        {
            transform.position = _focus + Quaternion.Euler(0f, _yaw, 0f) * new Vector3(0f, Height, -Back);
            transform.LookAt(_focus + Vector3.up * 1f);
        }
    }
}
