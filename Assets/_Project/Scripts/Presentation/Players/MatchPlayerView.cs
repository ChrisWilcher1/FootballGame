using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>
    /// Draws one man in a match. The match runner pushes his world pose after each simulation tick; the view
    /// interpolates between the last two ticks and the animator poses the body (run cycle, stance, tackle, fall).
    /// </summary>
    public sealed class MatchPlayerView : MonoBehaviour
    {
        public GameObject Ring;         // the "you" ring under the controlled player
        public PlayerRig Rig;

        PlayerAnimator _anim;
        Vector3 _prev, _curr, _vel;
        float _prevYaw, _currYaw;
        Pose _pose;
        float _poseT;
        int _dir;

        void Awake() { if (Rig == null) Rig = GetComponent<PlayerRig>(); }

        /// <summary>World pose after a tick. vel: world velocity (m/s). poseT: 0..1 progress of a timed action.</summary>
        public void Push(Vector3 pos, float yawDeg, Vector3 vel, Pose pose, float poseT, int dir)
        {
            _prev = _curr; _prevYaw = _currYaw;
            _curr = pos; _currYaw = yawDeg; _vel = vel;
            _pose = pose; _poseT = poseT; _dir = dir;
        }

        /// <summary>Jump straight to the current pose (a new play, or a change of possession).</summary>
        public void Snap() { _prev = _curr; _prevYaw = _currYaw; }

        public void SetControlled(bool on) { if (Ring != null && Ring.activeSelf != on) Ring.SetActive(on); }

        public void Draw(float alpha)
        {
            transform.position = Vector3.LerpUnclamped(_prev, _curr, alpha);
            float yaw = Mathf.LerpAngle(_prevYaw, _currYaw, alpha);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Rig == null) return;
            if (_anim == null) _anim = new PlayerAnimator(Rig);
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * _vel;
            _anim.Tick(Time.deltaTime, local, _pose, _poseT, _dir);
        }
    }
}
