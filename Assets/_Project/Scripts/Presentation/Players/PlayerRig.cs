using UnityEngine;

namespace FootballGame.Presentation.Players
{
    public enum Pose { Normal, Stance, Throw, Catch, Lunge, Dive, Block, Down, Juke, Spin }

    /// <summary>
    /// Joint pivots of a player body. Built by the player model builder (procedural placeholder now, the rigged
    /// model later) and posed by <see cref="PlayerAnimator"/>. All pivots rotate around their local X for swing.
    /// </summary>
    public sealed class PlayerRig : MonoBehaviour
    {
        public Transform Root;      // lean/fall pivot at the feet
        public Transform Pelvis;    // height of the hips
        public Transform Torso;
        public Transform Head;
        public Transform ThighL, ShinL, ThighR, ShinR;
        public Transform ArmL, ForearmL, ArmR, ForearmR;
        public float HipHeight = 0.98f;
    }

    /// <summary>
    /// Procedural animation for the placeholder bodies: a run cycle whose stride follows speed, backpedal and
    /// shuffle, a three-point stance, blocking, throwing, catching, tackle lunges and dives, jukes, spins and
    /// going to the ground. Smoothly blends between poses. Replaced by authored clips with the rigged model.
    /// </summary>
    public sealed class PlayerAnimator
    {
        readonly PlayerRig _r;
        float _phase, _down, _lean, _crouch, _throw, _catch, _lunge, _block, _spinYaw;
        public PlayerAnimator(PlayerRig r) { _r = r; }

        static float Damp(float a, float b, float rate, float dt) => Mathf.Lerp(a, b, 1f - Mathf.Exp(-rate * dt));

        /// <param name="localVel">velocity in the player's own frame (x right, z forward), meters/sec</param>
        public void Tick(float dt, Vector3 localVel, Pose pose, float poseT, int dir)
        {
            var r = _r;
            float speed = new Vector2(localVel.x, localVel.z).magnitude;
            float fwd = speed > 0.2f ? localVel.z / speed : 1f;        // 1 forward, -1 backpedal
            float side = speed > 0.2f ? localVel.x / speed : 0f;
            float gait = Mathf.Clamp01(speed / 7.5f);

            _down = Damp(_down, pose == Pose.Down ? 1f : 0f, pose == Pose.Down ? 9f : 4f, dt);
            _crouch = Damp(_crouch, pose == Pose.Stance ? 1f : pose == Pose.Block ? 0.55f : 0f, 10f, dt);
            _throw = Damp(_throw, pose == Pose.Throw ? 1f : 0f, 14f, dt);
            _catch = Damp(_catch, pose == Pose.Catch ? 1f : 0f, 14f, dt);
            _lunge = Damp(_lunge, pose == Pose.Lunge ? 0.7f : pose == Pose.Dive ? 1f : 0f, 12f, dt);
            _block = Damp(_block, pose == Pose.Block ? 1f : 0f, 10f, dt);
            float leanTarget = gait * 14f * Mathf.Max(0f, fwd) - gait * 6f * Mathf.Max(0f, -fwd);
            _lean = Damp(_lean, leanTarget, 6f, dt);
            _spinYaw = pose == Pose.Spin ? 360f * Mathf.Clamp01(poseT) : Damp(_spinYaw, 0f, 20f, dt);

            // stride: about 2.4 steps a second at a jog up to 4.5 at full speed
            float freq = Mathf.Lerp(1.6f, 4.6f, gait) * Mathf.PI;
            _phase += dt * freq * (speed > 0.3f ? 1f : 0f);
            float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
            float amp = Mathf.Lerp(8f, 48f, gait) * (speed > 0.3f ? 1f : 0f);
            if (fwd < -0.3f) amp *= 0.55f; // backpedal: short quick steps

            // legs
            float thighL = s * amp, thighR = -s * amp;
            float kneeL = Mathf.Max(0f, -c) * amp * 1.3f + 6f, kneeR = Mathf.Max(0f, c) * amp * 1.3f + 6f;
            if (fwd < -0.3f) { thighL = -thighL; thighR = -thighR; }
            // stance: knees bent, hips low
            thighL = Mathf.Lerp(thighL, -55f, _crouch); thighR = Mathf.Lerp(thighR, -35f, _crouch);
            kneeL = Mathf.Lerp(kneeL, 80f, _crouch); kneeR = Mathf.Lerp(kneeR, 70f, _crouch);
            // lunge/dive: legs trail behind
            thighL = Mathf.Lerp(thighL, 25f, _lunge); thighR = Mathf.Lerp(thighR, 35f, _lunge);
            kneeL = Mathf.Lerp(kneeL, 30f, _lunge); kneeR = Mathf.Lerp(kneeR, 20f, _lunge);
            r.ThighL.localRotation = Quaternion.Euler(thighL, 0, side * 6f);
            r.ThighR.localRotation = Quaternion.Euler(thighR, 0, side * 6f);
            r.ShinL.localRotation = Quaternion.Euler(kneeL, 0, 0);
            r.ShinR.localRotation = Quaternion.Euler(kneeR, 0, 0);

            // arms swing opposite the legs; blockers punch out, a passer cocks the right arm, catchers reach up
            float armAmp = amp * 0.9f;
            float armL = -s * armAmp, armR = s * armAmp;
            float elbow = 70f * gait + 15f;
            armL = Mathf.Lerp(armL, -75f, _block); armR = Mathf.Lerp(armR, -75f, _block);
            armR = Mathf.Lerp(armR, -150f, _throw);
            armL = Mathf.Lerp(armL, -160f, _catch); armR = Mathf.Lerp(armR, -160f, _catch);
            armL = Mathf.Lerp(armL, -100f, _lunge); armR = Mathf.Lerp(armR, -100f, _lunge);
            armL = Mathf.Lerp(armL, -60f, _crouch * (1f - _block));
            float elbowL = Mathf.Lerp(elbow, 10f, Mathf.Max(_catch, _lunge));
            float elbowR = Mathf.Lerp(Mathf.Lerp(elbow, 10f, Mathf.Max(_catch, _lunge)), 95f, _throw);
            r.ArmL.localRotation = Quaternion.Euler(armL, 0, -8f);
            r.ArmR.localRotation = Quaternion.Euler(armR, 0, 8f);
            r.ForearmL.localRotation = Quaternion.Euler(-elbowL, 0, 0);
            r.ForearmR.localRotation = Quaternion.Euler(-elbowR, 0, 0);

            // body: lean with speed, bob with the stride, crouch, lunge forward, fall to the ground
            float bob = Mathf.Abs(s) * 0.06f * gait;
            float hip = r.HipHeight - _crouch * 0.38f - _lunge * 0.35f + bob;
            r.Pelvis.localPosition = new Vector3(0, hip, 0);
            r.Torso.localRotation = Quaternion.Euler(_lean + _crouch * 40f + _lunge * 45f, s * 6f * gait - _throw * 20f, 0);
            float jukeRoll = pose == Pose.Juke ? Mathf.Sin(Mathf.Clamp01(poseT) * Mathf.PI) * 18f * dir : 0f;
            float fallPitch = _down * 84f;
            r.Root.localRotation = Quaternion.Euler(fallPitch + _lunge * 20f, _spinYaw, -jukeRoll);
            r.Root.localPosition = new Vector3(0, -_down * 0.05f, 0);
        }
    }
}
