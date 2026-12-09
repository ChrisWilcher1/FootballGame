using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>
    /// Draws one man in a match. The match runner pushes his world pose after each simulation tick; the view
    /// interpolates between the last two ticks and the animator poses the body (run cycle, stance, tackle, fall).
    /// Turn rate and acceleration are measured here from the pushes so the body banks and leans naturally.
    /// </summary>
    public sealed class MatchPlayerView : MonoBehaviour
    {
        public GameObject Ring;         // the "you" ring under the controlled player
        public PlayerRig Rig;

        /// <summary>Stance style (0 three-point, 1 two-point, 2 shotgun) and a per-player variation 0..1.</summary>
        public int StanceKind = 1;
        public float Variation;

        PlayerAnimator _anim;
        Vector3 _prev, _curr, _vel, _lookWorld;
        float _prevYaw, _currYaw, _turn, _accel, _lastSpeed;
        Pose _pose;
        float _poseT;
        int _dir;
        bool _carrying, _passer, _hasLook;

        void Awake() { if (Rig == null) Rig = GetComponent<PlayerRig>(); }

        /// <summary>World pose after a tick. vel: world velocity (m/s). poseT: 0..1 progress of a timed action.</summary>
        public void Push(Vector3 pos, float yawDeg, Vector3 vel, Pose pose, float poseT, int dir)
        {
            const float tick = 1f / 60f;
            float turn = Mathf.DeltaAngle(_currYaw, yawDeg) / tick;
            float spd = new Vector2(vel.x, vel.z).magnitude;
            _turn = Mathf.Lerp(_turn, Mathf.Clamp(turn, -720f, 720f), 0.25f);
            _accel = Mathf.Lerp(_accel, (spd - _lastSpeed) / tick, 0.15f);
            _lastSpeed = spd;
            _prev = _curr; _prevYaw = _currYaw;
            _curr = pos; _currYaw = yawDeg; _vel = vel;
            _pose = pose; _poseT = poseT; _dir = dir;
        }

        /// <summary>Ball state and where to look (world position; null = straight ahead).</summary>
        public void SetContext(bool carrying, bool passer, Vector3? look)
        {
            _carrying = carrying; _passer = passer;
            _hasLook = look.HasValue;
            if (look.HasValue) _lookWorld = look.Value;
        }

        /// <summary>Jump straight to the current pose (a new play, or a change of possession).</summary>
        public void Snap() { _prev = _curr; _prevYaw = _currYaw; _turn = 0; _accel = 0; }

        /// <summary>Foot plants since the last call (for footstep sounds).</summary>
        public int TakeSteps() { if (_anim == null) return 0; int n = _anim.Steps; _anim.Steps = 0; return n; }

        /// <summary>World velocity from the last tick (m/s).</summary>
        public Vector3 Velocity => _vel;
        /// <summary>Set by the contact director: play the fall even though the sim still has him up (a tackler going down with the carrier).</summary>
        public bool ForceDown;
        /// <summary>Which way he falls, in his own frame (x right, y forward); used so two men in a tackle fall the same way.</summary>
        public void OverrideFall(Vector2 localDir) { _anim?.OverrideFall(localDir); }
        /// <summary>Copy the rig onto the skinned body again after the contact director moved pivots.</summary>
        public void ApplySkin() { if (Rig != null && Rig.Skin != null) Rig.Skin.Apply(); }

        public void SetControlled(bool on) { if (Ring != null && Ring.activeSelf != on) Ring.SetActive(on); }

        public void Draw(float alpha)
        {
            transform.position = Vector3.LerpUnclamped(_prev, _curr, alpha);
            float yaw = Mathf.LerpAngle(_prevYaw, _currYaw, alpha);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Rig == null) return;
            if (_anim == null) _anim = new PlayerAnimator(Rig);
            var inv = Quaternion.Euler(0f, -yaw, 0f);
            Vector3 local = inv * _vel;
            var ctx = new AnimCtx
            {
                Carrying = _carrying, Passer = _passer, Stance = StanceKind, TurnRate = _turn, Accel = _accel,
                Look = _hasLook ? inv * (_lookWorld - transform.position) : Vector3.zero, Variation = Variation
            };
            _anim.Tick(Time.deltaTime, local, ForceDown ? Pose.Down : _pose, _poseT, _dir, ctx);
        }
    }
}
