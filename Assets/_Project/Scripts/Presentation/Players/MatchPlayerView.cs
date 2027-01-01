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
        float _prevYaw, _currYaw, _rawYaw, _turn, _accel, _lastSpeed;
        Pose _pose;
        float _poseT;
        int _dir;
        bool _carrying, _passer, _hasLook, _wasCoasting;
        float _coastYaw;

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
            // the match can turn a man right around in one tick (a beaten blocker picking his rusher up again); a body takes a few steps
            _rawYaw = yawDeg; _curr = pos; _currYaw = Mathf.MoveTowardsAngle(_currYaw, yawDeg, 900f * tick); _vel = vel;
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
        public void Snap() { _prev = _curr; _prevYaw = _currYaw = _rawYaw; _turn = 0; _accel = 0; }

        /// <summary>Foot plants since the last call (for footstep sounds).</summary>
        public int TakeSteps() { if (_anim == null) return 0; int n = _anim.Steps; _anim.Steps = 0; return n; }

        /// <summary>World velocity from the last tick (m/s).</summary>
        public Vector3 Velocity => _vel;
        /// <summary>Set by the contact director: play the fall even though the sim still has him up (a tackler going down with the carrier).</summary>
        public bool ForceDown;
        /// <summary>Set by the contact director: he is getting up though the match still has him down (the play is over).</summary>
        public bool ForceUp;
        /// <summary>Which way he falls, in his own frame (x right, y forward); used so two men in a tackle fall the same way.</summary>
        public void OverrideFall(Vector2 localDir) { _anim?.OverrideFall(localDir); }
        /// <summary>A falling body came to rest face down (or on his back): he gets up from that.</summary>
        public void LieAs(bool faceDown) { _anim?.LieAs(faceDown); }
        /// <summary>What he is doing right now (the last pose pushed).</summary>
        public Pose CurrentPose => _pose;

        /// <summary>
        /// After the whistle the match stops every man within a stride. On screen he runs it out: he keeps the speed he
        /// had and eases up over a second or so. Only while the ball is dead; the next play puts him back in his spot.
        /// </summary>
        public bool Coasting { get; private set; }
        public Vector3 CoastPos, CoastVel;
        public void Coast(Vector3 vel) { Coasting = true; CoastPos = transform.position; CoastPos.y = 0f; CoastVel = vel; }
        /// <summary>Stay where he is drawn, facing this way (degrees): he got up here.</summary>
        public void Coast(Vector3 vel, float yaw) { Coast(vel); _coastYaw = yaw; _wasCoasting = true; }
        public void StopCoast() { Coasting = false; }

        /// <summary>Copy the rig onto the skinned body again after the contact director moved pivots.</summary>
        public void ApplySkin() { if (Rig != null && Rig.Skin != null) Rig.Skin.Apply(); }

        /// <summary>
        /// Presentation-only movement (a team rally after a touchdown): while set, the view ignores the sim's pushes and
        /// runs to <see cref="PuppetTarget"/> with a real run cycle, then turns to face <see cref="PuppetFace"/> and
        /// celebrates. Cleared by the director before the next play.
        /// </summary>
        public bool Puppet;
        public Vector3 PuppetTarget, PuppetFace;
        public float PuppetDelay;
        Vector3 _pp, _pvel; float _pyaw; bool _pInit;

        public void SetControlled(bool on) { if (Ring != null && Ring.activeSelf != on) Ring.SetActive(on); }

        public void Draw(float alpha)
        {
            if (Puppet) { DrawPuppet(); return; }
            _pInit = false;
            transform.position = Vector3.LerpUnclamped(_prev, _curr, alpha);
            float yaw = Mathf.LerpAngle(_prevYaw, _currYaw, alpha);
            Vector3 vel = _vel;
            if (Coasting)
            {
                CoastVel *= Mathf.Exp(-Time.deltaTime * (CoastVel.magnitude > 2.5f ? 1.7f : 3f));
                CoastPos += CoastVel * Time.deltaTime;
                transform.position = CoastPos; vel = CoastVel;
                if (vel.sqrMagnitude > 0.5f) _coastYaw = Mathf.MoveTowardsAngle(_wasCoasting ? _coastYaw : yaw, Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg, 300f * Time.deltaTime);
                else if (!_wasCoasting) _coastYaw = yaw;
                yaw = _coastYaw;
            }
            _wasCoasting = Coasting;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Rig == null) return;
            if (_anim == null) _anim = new PlayerAnimator(Rig);
            var inv = Quaternion.Euler(0f, -yaw, 0f);
            Vector3 local = inv * vel;
            var ctx = new AnimCtx
            {
                Carrying = _carrying, Passer = _passer, Stance = StanceKind, TurnRate = _turn, Accel = _accel,
                Look = _hasLook ? inv * (_lookWorld - transform.position) : Vector3.zero, Variation = Variation
            };
            _anim.Tick(Time.deltaTime, local, ForceDown ? Pose.Down : ForceUp && (_pose == Pose.Down || _pose == Pose.Dive) ? Pose.Normal : _pose, _poseT, _dir, ctx);
            if (Rig.Face != null) Rig.Face.Tick(Time.deltaTime, _pose == Pose.Celebrate);
        }

        void DrawPuppet()
        {
            float dt = Time.deltaTime;
            if (!_pInit) { _pp = transform.position; _pyaw = transform.eulerAngles.y; _pvel = Vector3.zero; _pInit = true; }
            Vector3 d = PuppetTarget - _pp; d.y = 0f;
            float dist = d.magnitude;
            PuppetDelay -= dt;
            Vector3 want = PuppetDelay > 0f || dist < 0.08f ? Vector3.zero : d / dist * Mathf.Min(6.5f, dist * 2.2f);
            _pvel = Vector3.MoveTowards(_pvel, want, 11f * dt);
            _pp += _pvel * dt;
            Vector3 look = _pvel.sqrMagnitude > 0.6f ? _pvel : PuppetFace - _pp;
            look.y = 0f;
            if (look.sqrMagnitude > 1e-4f)
                _pyaw = Mathf.MoveTowardsAngle(_pyaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 540f * dt);
            transform.position = _pp;
            transform.rotation = Quaternion.Euler(0f, _pyaw, 0f);
            if (Rig == null) return;
            if (_anim == null) _anim = new PlayerAnimator(Rig);
            var inv = Quaternion.Euler(0f, -_pyaw, 0f);
            var ctx = new AnimCtx { Variation = Variation, Look = inv * (PuppetFace + Vector3.up * 1.6f - _pp) };
            bool there = dist < 0.35f && _pvel.sqrMagnitude < 0.5f;
            _anim.Tick(dt, inv * _pvel, there ? Pose.Celebrate : Pose.Normal, 0f, 0, ctx);
            if (Rig.Face != null) Rig.Face.Tick(dt, true);   // yelling on the way in, too
        }
    }
}
