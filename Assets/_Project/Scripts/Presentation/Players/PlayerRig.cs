using UnityEngine;

namespace FootballGame.Presentation.Players
{
    public enum Pose { Normal, Stance, Throw, Catch, Lunge, Dive, Block, Down, Juke, Spin, Celebrate, Dejected, Fake, Pitch, Kick, Hold, Slide }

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
        /// <summary>Ankle angle in degrees off square to the shin (+ = toes pointed), and how far the toes bend back at the ball of the foot.</summary>
        public float AnkleL, AnkleR, ToeL, ToeR;
        /// <summary>Elbow to wrist, and how much deeper than the standard build the chest and belly are, meters.</summary>
        public float Forearm = ContactIK.Forearm, Girth;
        public PlayerSkin Skin;     // the rigged body that follows these pivots (null for the procedural body)
        public PlayerFace Face;     // expressions; null on the old body and the stand-in
        public int Tone = -1;       // skin tone index (0..6, see Uniform.SkinTones); picks the player's voice
    }

    /// <summary>Per-frame context for the animator beyond pose and velocity.</summary>
    public struct AnimCtx
    {
        public bool Carrying;       // has the ball (tucks it on the right side, or holds it at the chest as a passer)
        public bool Passer;         // the QB before the throw: two hands on the ball
        public int Stance;          // 0 three-point (linemen), 1 two-point (skill players, backers, DBs), 2 shotgun QB
        public float TurnRate;      // deg/s, + = turning right
        public float Accel;         // forward acceleration, m/s^2
        public Vector3 Look;        // where to look, in the player's local frame (zero = straight ahead)
        public float Variation;     // 0..1, a per-player constant so a group never moves in lockstep
    }

    /// <summary>
    /// Procedural animation for the procedural bodies, built to read from every camera angle:
    /// a run cycle with knee drive, hip/shoulder counter-rotation, lateral weight shift and banking into cuts;
    /// a tucked carry; backpedal and shuffle; three-point, two-point and shotgun stances; blocking with hand
    /// punches; a full throwing motion (load, whip, follow-through); catch reach and secure; wrap tackles,
    /// dives; jukes with a plant, spins; falling with per-player variety; celebrations and dejection; idle
    /// breathing; and a head that tracks the ball. All channels blend smoothly.
    /// </summary>
    public sealed class PlayerAnimator
    {
        readonly PlayerRig _r;
        float _diveT; float _phase, _down, _lean, _bank, _crouch, _throw, _catch, _lunge, _dive, _block, _spinYaw, _carry, _passer, _cele, _sad, _idleT;
        float _stance0, _stance1, _stance2, _headYaw, _headPitch, _juke, _pedal, _run, _fake, _pitch, _kick, _hold, _slide, _slideUp;
        // falls and get-ups: a real fall accelerates (gravity) toward the side he was moving, lands with a small
        // bounce, and getting up goes through a knee instead of a plank swinging upright
        bool _wasDown, _diveLanded; float _diveZ; float _fallT, _riseT = 9f, _fallPitchDir = 1f, _fallRollDir, _lieAngle, _jolt;
        public PlayerAnimator(PlayerRig r) { _r = r; }

        /// <summary>Fall toward this direction in his own frame (x right, y forward) instead of the way his momentum took him.</summary>
        public void OverrideFall(Vector2 localDir)
        {
            if (localDir.sqrMagnitude < 1e-4f || _diveLanded) return;   // out of a dive he is already flat on his chest
            localDir.Normalize();
            _fallPitchDir = localDir.y; _fallRollDir = -localDir.x;
        }

        /// <summary>He is lying flat now, face down or on his back (a falling body has come to rest): getting up starts from there.</summary>
        public void LieAs(bool faceDown)
        {
            _wasDown = true; _fallT = 2f; _fallPitchDir = faceDown ? 1f : -1f; _fallRollDir = 0f; _diveLanded = false; _dive = 0f; _diveZ = 0f; _lunge = 0f; _jolt = 0f;
        }

        /// <summary>Foot plants since the last read (each half cycle of the run is one step); read and cleared by the view.</summary>
        public int Steps;

        static float Damp(float a, float b, float rate, float dt) => Mathf.Lerp(a, b, 1f - Mathf.Exp(-rate * dt));
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        static float Seg(float t, float a, float b) => Ease((t - a) / (b - a));

        // One stride of a sprint, by how far through the stride the leg is (0 = the foot lands, 0.22 = it leaves the
        // ground, then the heel comes up under the hips, the knee drives through, and the leg reaches for the turf).
        static readonly float[] StrideT = { 0f, 0.10f, 0.22f, 0.34f, 0.50f, 0.64f, 0.77f, 0.90f, 1f };
        static readonly float[] StrideHip = { 33f, 8f, -29f, -23f, 20f, 60f, 69f, 50f, 33f };        // thigh forward of straight down
        static readonly float[] StrideKnee = { 20f, 32f, 9f, 66f, 118f, 104f, 66f, 24f, 20f };      // knee bend
        static readonly float[] StrideAnkle = { 4f, -16f, 30f, 32f, 12f, -4f, -8f, -2f, 4f };        // + toes pointed

        /// <summary>A smooth closed curve through the stride keys (Catmull-Rom on uneven keys).</summary>
        static float Stride(float[] v, float u)
        {
            u -= Mathf.Floor(u);
            int n = StrideT.Length - 1, i = 0;
            while (i < n - 1 && u >= StrideT[i + 1]) i++;
            float t0 = StrideT[i], t1 = StrideT[i + 1], h = t1 - t0, k = (u - t0) / h;
            float tp = i > 0 ? StrideT[i - 1] : StrideT[n - 1] - 1f, vp = i > 0 ? v[i - 1] : v[n - 1];
            float tn = i + 2 <= n ? StrideT[i + 2] : 1f + StrideT[1], vn = i + 2 <= n ? v[i + 2] : v[1];
            float m0 = (v[i + 1] - vp) / (t1 - tp) * h, m1 = (vn - v[i]) / (tn - t0) * h, k2 = k * k, k3 = k2 * k;
            return (2f * k3 - 3f * k2 + 1f) * v[i] + (k3 - 2f * k2 + k) * m0 + (3f * k2 - 2f * k3) * v[i + 1] + (k3 - k2) * m1;
        }

        /// <summary>Fall angle (degrees from upright) t seconds after going down: accelerates like a falling body,
        /// lands at about 0.42 s, bounces once and settles.</summary>
        static float FallAngle(float t, float vr)
        {
            const float land = 0.42f;
            float full = 84f + vr * 6f;
            if (t < land) { float u = t / land; return full * u * u; }
            float k = t - land;
            return full - 7f * Mathf.Exp(-k * 9f) * Mathf.Abs(Mathf.Sin(k * 16f));
        }

        public void Tick(float dt, Vector3 localVel, Pose pose, float poseT, int dir) => Tick(dt, localVel, pose, poseT, dir, default);

        /// <param name="localVel">velocity in the player's own frame (x right, z forward), meters/sec</param>
        public void Tick(float dt, Vector3 localVel, Pose pose, float poseT, int dir, in AnimCtx ctx)
        {
            var r = _r;
            float vr = ctx.Variation;
            float speed = new Vector2(localVel.x, localVel.z).magnitude;
            bool moving = speed > 0.3f;
            float fwd = speed > 0.2f ? localVel.z / speed : 1f;        // 1 forward, -1 backpedal
            float side = speed > 0.2f ? localVel.x / speed : 0f;
            float gait = Mathf.Clamp01(speed / 7.5f);
            _idleT += dt;

            bool stance = pose == Pose.Stance;
            bool isDown = pose == Pose.Down;
            if (isDown && !_wasDown && _dive > 0.4f)
            {
                // Dec 18: out of a dive he's already laid out: land flat on the chest, skid, no second fall
                _fallPitchDir = 1f; _fallRollDir = 0f; _fallT = 0.42f; _jolt = 0.8f; _diveLanded = true;
            }
            else if (isDown && !_wasDown)
            {
                // fall the way his momentum carries him; standing still, each man goes his own way
                float sp = new Vector2(localVel.x, localVel.z).magnitude;
                Vector2 d = sp > 1.2f ? new Vector2(localVel.x, localVel.z) / sp : new Vector2(vr - 0.5f, vr > 0.35f ? 1f : -1f).normalized;
                _fallPitchDir = d.y; _fallRollDir = -d.x; _fallT = 0f; _jolt = Mathf.Clamp01(sp / 6f);
            }
            if (!isDown) _diveLanded = false;
            if (!isDown && _wasDown) { _riseT = 0f; _lieAngle = FallAngle(_fallT, vr); }
            if (stance) _riseT = 9f;   // a new play: he's already up
            _wasDown = isDown;
            if (isDown) _fallT += dt; else _riseT += dt;
            _jolt = Damp(_jolt, 0f, 6f, dt);
            float fallA = isDown ? FallAngle(_fallT, vr) : _lieAngle * (1f - Seg(_riseT, 0.05f, 0.45f));
            float rising = isDown ? 0f : (1f - Seg(_riseT, 0.25f, 0.75f)) * (1f - Mathf.Clamp01(fallA / 70f));   // folds onto a knee only as the body comes up off the turf
            float buckle = isDown ? Mathf.Clamp01(_fallT / 0.2f) * (1f - Seg(_fallT, 0.5f, 0.9f)) : 0f;
            _down = isDown ? Mathf.Clamp01(fallA / 88f) : Mathf.Clamp01(fallA / 88f);
            _crouch = Damp(_crouch, stance ? 1f : pose == Pose.Block ? 0.55f : 0f, 10f, dt);
            _stance0 = Damp(_stance0, stance && ctx.Stance == 0 ? 1f : 0f, 10f, dt);
            _stance1 = Damp(_stance1, stance && ctx.Stance == 1 ? 1f : 0f, 10f, dt);
            _stance2 = Damp(_stance2, stance && ctx.Stance == 2 ? 1f : 0f, 10f, dt);
            _throw = Damp(_throw, pose == Pose.Throw ? 1f : 0f, 18f, dt);
            _catch = Damp(_catch, pose == Pose.Catch ? 1f : 0f, 16f, dt);
            _lunge = Damp(_lunge, pose == Pose.Lunge ? 1f : 0f, 14f, dt);
            _dive = Damp(_dive, pose == Pose.Dive ? 1f : 0f, 12f, dt);
            _diveZ = Damp(_diveZ, Mathf.Max(_dive, _diveLanded ? 1f : 0f), _diveLanded || pose == Pose.Dive ? 20f : 3f, dt);   // the slide forward out of a dive stays where he landed
            _diveT = pose == Pose.Dive ? _diveT + dt : 0f;
            float diveFlat = Seg(_diveT, 0.05f, 0.3f), diveLand = Seg(_diveT, 0.22f, 0.48f);   // stretch out, then come down
            _block = Damp(_block, pose == Pose.Block ? 1f : 0f, 10f, dt);
            _carry = Damp(_carry, ctx.Carrying && !ctx.Passer && pose != Pose.Throw ? 1f : 0f, 12f, dt);
            _passer = Damp(_passer, ctx.Passer && pose != Pose.Throw ? 1f : 0f, 12f, dt);
            _cele = Damp(_cele, pose == Pose.Celebrate ? 1f : 0f, 6f, dt);
            _fake = Damp(_fake, pose == Pose.Fake ? 1f : 0f, 16f, dt);
            _pitch = Damp(_pitch, pose == Pose.Pitch ? 1f : 0f, 20f, dt);
            _kick = Damp(_kick, pose == Pose.Kick ? 1f : 0f, 22f, dt);
            _hold = Damp(_hold, pose == Pose.Hold ? 1f : 0f, 9f, dt);
            if (pose == Pose.Slide) { _slide = Damp(_slide, 1f, 14f, dt); _slideUp = _slide; }
            else if (_slideUp > 0f) { _slideUp = Mathf.Max(0f, _slideUp - dt / 0.75f); _slide = Ease(_slideUp); }   // up off the turf in three quarters of a second
            else _slide = 0f;
            _sad = Damp(_sad, pose == Pose.Dejected ? 1f : 0f, 3f, dt);
            _juke = Damp(_juke, pose == Pose.Juke ? Mathf.Sin(Mathf.Clamp01(poseT) * Mathf.PI) * dir : 0f, 25f, dt);
            float accelLean = Mathf.Clamp(ctx.Accel * 1.6f, -8f, 10f);
            float leanTarget = gait * 17f * Mathf.Max(0f, fwd) - gait * 2f * Mathf.Max(0f, -fwd) + accelLean * (moving ? 1f : 0f);
            _lean = Damp(_lean, leanTarget, 6f, dt);
            float bankTarget = moving ? Mathf.Clamp(-ctx.TurnRate * 0.045f * gait, -16f, 16f) : 0f;
            _bank = Damp(_bank, bankTarget, 8f, dt);
            if (pose != Pose.Spin) _spinYaw = Mathf.DeltaAngle(0f, _spinYaw);   // all the way round is facing forward again: carry on, don't unwind the whole turn
            _spinYaw = pose == Pose.Spin ? 360f * Ease(poseT) * (dir < 0 ? -1f : 1f) : Damp(_spinYaw, 0f, 20f, dt);

            // stride: about 1.6 steps a second at a walk up to 4.6 at full speed, a touch quicker for small men
            float stepLen = Mathf.Lerp(0.55f, 1.75f, gait) * (1f - vr * 0.06f);      // meters per step
            float freq = Mathf.Clamp(speed / stepLen, 1.4f, 4.8f) * Mathf.PI;          // half a cycle per step
            if (moving)
            {
                float before = _phase;
                _phase += dt * freq;
                // a foot lands each time the cycle passes a half turn (only on a real stride, not a shuffle in place)
                if (speed > 1.5f && pose != Pose.Down && pose != Pose.Dive && Mathf.Floor(_phase / Mathf.PI) != Mathf.Floor(before / Mathf.PI)) Steps++;
            }
            float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
            float amp = moving ? Mathf.Lerp(10f, 50f, gait) : 0f;
            bool back = fwd < -0.3f, shuffle = Mathf.Abs(side) > 0.7f;
            if (back) amp *= 0.55f;                       // backpedal: short quick steps
            if (shuffle) amp *= 0.5f;                     // side shuffle

            // ---- legs: knee drive in front, push-off behind; the swing leg folds
            float thighL = s * amp, thighR = -s * amp;
            thighL *= thighL < 0 ? 1.15f : 0.8f; thighR *= thighR < 0 ? 1.15f : 0.8f;
            // knee: flexion peaks early in the swing, just after toe-off (the heel kicks up behind), and the
            // support leg keeps a soft bend instead of locking; at a jog the stride is short, so no splits
            float swingL = Mathf.Max(0f, -Mathf.Cos(_phase - 0.7f)), swingR = Mathf.Max(0f, Mathf.Cos(_phase - 0.7f));
            float kneeL = swingL * amp * 1.9f + 12f * gait + 6f, kneeR = swingR * amp * 1.9f + 12f * gait + 6f;
            // running forward: the real stride, knee drive and a working ankle, scaled down for a jog
            _run = Damp(_run, moving && !back && !shuffle ? Mathf.Clamp01((speed - 1.2f) / 2.5f) : 0f, 10f, dt);
            float uL = _phase / (2f * Mathf.PI), uR = uL + 0.5f, big = Mathf.Lerp(0.5f, 1f, gait);
            float tilt = 7f * gait * _run;   // the hips tip forward with the chest; the thighs are measured from the ground
            if (_run > 0.001f)
            {
                thighL = Mathf.Lerp(thighL, -Stride(StrideHip, uL) * big, _run); thighR = Mathf.Lerp(thighR, -Stride(StrideHip, uR) * big, _run);
                kneeL = Mathf.Lerp(kneeL, Stride(StrideKnee, uL) * Mathf.Lerp(0.65f, 1f, gait), _run); kneeR = Mathf.Lerp(kneeR, Stride(StrideKnee, uR) * Mathf.Lerp(0.65f, 1f, gait), _run);
            }
            if (back)
            {
                // backpedal: sit low, chest over the toes, short quick steps under the hips
                thighL = -38f + s * 24f; thighR = -38f - s * 24f;
                kneeL = 62f + Mathf.Max(0f, c) * amp * 0.8f; kneeR = 62f + Mathf.Max(0f, -c) * amp * 0.8f;
            }
            _pedal = Damp(_pedal, back && moving ? 1f : 0f, 10f, dt);
            float splay = shuffle ? s * 14f * Mathf.Sign(side) : side * 6f;
            // stances
            thighL = Mathf.Lerp(thighL, -70f, _stance0); thighR = Mathf.Lerp(thighR, -45f, _stance0);
            kneeL = Mathf.Lerp(kneeL, 115f, _stance0); kneeR = Mathf.Lerp(kneeR, 110f, _stance0);
            thighL = Mathf.Lerp(thighL, -38f, _stance1); thighR = Mathf.Lerp(thighR, -18f, _stance1);
            kneeL = Mathf.Lerp(kneeL, 55f, _stance1); kneeR = Mathf.Lerp(kneeR, 40f, _stance1);
            thighL = Mathf.Lerp(thighL, -22f, _stance2); thighR = Mathf.Lerp(thighR, -22f, _stance2);
            kneeL = Mathf.Lerp(kneeL, 35f, _stance2); kneeR = Mathf.Lerp(kneeR, 35f, _stance2);
            // block: wide base, knees bent, short choppy steps
            float chop = Mathf.Sin(_idleT * 14f + vr * 6f) * 10f * _block;
            thighL = Mathf.Lerp(thighL, -30f + chop, _block * (1f - _crouch * 0.5f)); thighR = Mathf.Lerp(thighR, -10f - chop, _block * (1f - _crouch * 0.5f));
            kneeL = Mathf.Lerp(kneeL, 50f, _block); kneeR = Mathf.Lerp(kneeR, 45f, _block);
            // lunge / dive: legs drive then trail
            float drive = Mathf.Sin(_idleT * 17f + vr * 3f);
            thighL = Mathf.Lerp(thighL, 15f + drive * 22f, _lunge); thighR = Mathf.Lerp(thighR, -35f - drive * 22f, _lunge);
            kneeL = Mathf.Lerp(kneeL, 35f + Mathf.Max(0, drive) * 40f, _lunge); kneeR = Mathf.Lerp(kneeR, 55f + Mathf.Max(0, -drive) * 40f, _lunge);
            thighL = Mathf.Lerp(thighL, 30f, _dive); thighR = Mathf.Lerp(thighR, 40f, _dive);
            kneeL = Mathf.Lerp(kneeL, 25f, _dive); kneeR = Mathf.Lerp(kneeR, 15f, _dive);
            // juke: plant the outside foot wide
            float plant = _juke * 22f;
            // celebrate: knees pump with the hop
            float hop = _cele * Mathf.Abs(Mathf.Sin(_idleT * (7f + vr * 2f)));
            thighL = Mathf.Lerp(thighL, -20f * hop, _cele); thighR = Mathf.Lerp(thighR, -20f * hop, _cele);
            kneeL = Mathf.Lerp(kneeL, 35f * hop, _cele); kneeR = Mathf.Lerp(kneeR, 35f * hop, _cele);
            // throw: stride toward the target with the front (left) foot, back leg pushes and turns over
            {
                float ld = Seg(poseT, 0f, 0.3f), wh = Seg(poseT, 0.3f, 0.6f), fo = Seg(poseT, 0.6f, 1f);
                float tL = Mathf.Lerp(Mathf.Lerp(-10f, -32f, ld), -22f, wh), kL = Mathf.Lerp(Mathf.Lerp(10f, 25f, ld), 18f, wh);
                float tR = Mathf.Lerp(Mathf.Lerp(5f, 12f, ld), 25f, wh) - fo * 20f, kR = Mathf.Lerp(Mathf.Lerp(20f, 30f, ld), 45f, wh) + fo * 20f;
                thighL = Mathf.Lerp(thighL, tL, _throw); kneeL = Mathf.Lerp(kneeL, kL, _throw);
                thighR = Mathf.Lerp(thighR, tR, _throw); kneeR = Mathf.Lerp(kneeR, kR, _throw);
            }
            // lying on the turf: legs lie out long (no scorpion fold), a little knee bend
            thighL = Mathf.Lerp(thighL, -4f + (vr - 0.5f) * 10f, _down); thighR = Mathf.Lerp(thighR, 6f, _down);
            float lieKnee = _fallPitchDir >= 0f ? 4f : 0f;   // face down a hint of bend; face up, straight (a bend would dig in)
            kneeL = Mathf.Lerp(kneeL, lieKnee, _down); kneeR = Mathf.Lerp(kneeR, lieKnee * 2f, _down);
            // standing: an athletic soft knee
            float ready = !moving && !stance ? 1f - _down : 0f;
            kneeL += 34f * ready; kneeR += 34f * ready; thighL -= 17f * ready; thighR -= 17f * ready;
            // the knees give as he goes down; on the way up one knee is on the ground and the other foot plants
            kneeL += buckle * 40f * (1f - _down); kneeR += buckle * 28f * (1f - _down); thighL -= buckle * 18f * (1f - _down);
            thighL = Mathf.Lerp(thighL, -85f, rising); kneeL = Mathf.Lerp(kneeL, 90f, rising);
            thighR = Mathf.Lerp(thighR, 10f, rising); kneeR = Mathf.Lerp(kneeR, 100f, rising);
            // kick (right foot): the last step plants the left foot beside the ball, the right leg cocks back with the
            // heel up, whips through straight at contact and follows through high
            if (_kick > 0.001f)
            {
                // dir 1 = punt: contact higher (about hip height off a dropped ball) and a bigger follow-through;
                // kickoff / field goal: contact low off the tee or the hold, driving through it
                bool punt = dir == 1;
                float kp = Seg(poseT, 0f, 0.35f), ks = Seg(poseT, 0.35f, 0.6f), kf = Seg(poseT, 0.6f, 1f);
                float tK = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(-5f, punt ? 25f : 42f, kp), punt ? -95f : -62f, ks), punt ? -135f : -100f, kf);
                float kK = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(20f, punt ? 70f : 105f, kp), punt ? 2f : 10f, ks), punt ? 8f : 25f, kf);
                thighR = Mathf.Lerp(thighR, tK, _kick); kneeR = Mathf.Lerp(kneeR, kK, _kick);
                thighL = Mathf.Lerp(thighL, -14f, _kick); kneeL = Mathf.Lerp(kneeL, 24f, _kick);
            }
            // holder: down on the right knee, the left foot planted in front
            thighL = Mathf.Lerp(thighL, -80f, _hold); kneeL = Mathf.Lerp(kneeL, 85f, _hold);
            thighR = Mathf.Lerp(thighR, 8f, _hold); kneeR = Mathf.Lerp(kneeR, 98f, _hold);
            // QB slide, feet first: the body leans back about 55 degrees off the turf, the lead leg out straight along the
            // ground, the trail leg tucked under it (the angles are relative to the tilted root)
            thighL = Mathf.Lerp(thighL, -22f, _slide); kneeL = Mathf.Lerp(kneeL, 6f, _slide);
            thighR = Mathf.Lerp(thighR, -12f, _slide); kneeR = Mathf.Lerp(kneeR, 105f, _slide);
            // the ankles work through the stride: flat under the body, pushing off the toes, cocked as the knee drives
            float runOnly = _run * (1f - _down) * (1f - _dive) * (1f - _lunge) * (1f - _block) * (1f - _slide) * (1f - _kick) * (1f - _hold) * (1f - _throw) * (1f - Mathf.Clamp01(_stance0 + _stance1 + _stance2)) * (1f - rising);
            r.AnkleL = Stride(StrideAnkle, uL) * big * runOnly; r.AnkleR = Stride(StrideAnkle, uR) * big * runOnly;
            thighL -= tilt; thighR -= tilt;
            // how low the lowest shoe hangs under the hips: the hips ride exactly that high, so a planted shoe is on the
            // turf (never through it or over it), plus the short flight between steps
            float Drop(float thigh, float knee, float ankle, Transform shin, out float toe)
            {
                float lt = -shin.localPosition.y, ls = r.Skin != null ? r.Skin.ShinLength : 0.42f, th = (thigh + tilt) * Mathf.Deg2Rad, sh = th + knee * Mathf.Deg2Rad, ft = sh + ankle * Mathf.Deg2Rad;
                float sole = r.Skin != null ? r.Skin.SoleHeight : 0.165f;
                const float ball = 0.18f, heel = 0.08f;
                toe = Mathf.Clamp(ft * Mathf.Rad2Deg, 0f, 40f);
                return lt * Mathf.Cos(th) + ls * Mathf.Cos(sh) + sole * Mathf.Cos(ft) + Mathf.Max(ball * Mathf.Sin(ft), -heel * Mathf.Sin(ft));
            }
            float dropL = Drop(thighL, kneeL, r.AnkleL, r.ShinL, out float toeL), dropR = Drop(thighR, kneeR, r.AnkleR, r.ShinR, out float toeR);
            float uStep = uL * 2f - Mathf.Floor(uL * 2f);
            float strideHip = Mathf.Max(dropL, dropR) - r.ThighL.localPosition.y + 0.06f * gait * Mathf.Sin(Mathf.PI * Mathf.Clamp01((uStep - 0.4f) / 0.6f));
            r.ToeL = toeL * runOnly * (uL - Mathf.Floor(uL) < 0.24f ? 1f : 0f); r.ToeR = toeR * runOnly * (uR - Mathf.Floor(uR) < 0.24f ? 1f : 0f);
            r.ThighL.localRotation = Quaternion.Euler(thighL, 0, -splay - Mathf.Max(0, -plant) - 4f * _block);
            r.ThighR.localRotation = Quaternion.Euler(thighR, 0, -splay + Mathf.Max(0, plant) + 4f * _block);
            r.ShinL.localRotation = Quaternion.Euler(kneeL, 0, 0);
            r.ShinR.localRotation = Quaternion.Euler(kneeR, 0, 0);

            // ---- arms
            float armAmp = moving ? Mathf.Lerp(36f, 50f, gait) * (back ? 0.5f : shuffle ? 0.4f : 1f) : 0f;   // arms drive hip to chin
            float armL = -s * armAmp, armR = s * armAmp;
            armL *= armL < 0 ? 1.15f : 0.75f; armR *= armR < 0 ? 1.15f : 0.75f;   // hand to the chin in front, short behind
            float elbow = Mathf.Lerp(70f, 88f, gait);
            float elbowL = elbow + s * 8f, elbowR = elbow - s * 8f,   // the elbow holds near 90 and the whole arm swings from the shoulder
                  rollL = -8f, rollR = 8f;
            // idle: hang loose, breathe
            float breath = Mathf.Sin(_idleT * 1.7f + vr * 5f);
            if (!moving) { armL += -10f + breath * 2f; armR += -10f - breath * 2f; elbowL = 30f; elbowR = 30f; rollL = -12f; rollR = 12f; }
            // carry: ball tucked high and tight on the right; the left arm still pumps
            armR = Mathf.Lerp(armR, 6f - s * 5f * gait, _carry); elbowR = Mathf.Lerp(elbowR, 112f, _carry); rollR = Mathf.Lerp(rollR, 5f, _carry);   // low at the side, not high on the chest
            // passer: ball at the chest in both hands
            armL = Mathf.Lerp(armL, -38f, _passer); armR = Mathf.Lerp(armR, -38f, _passer);
            elbowL = Mathf.Lerp(elbowL, 105f, _passer); elbowR = Mathf.Lerp(elbowR, 105f, _passer);
            rollL = Mathf.Lerp(rollL, 18f, _passer); rollR = Mathf.Lerp(rollR, -18f, _passer);
            // stances: lineman's hand in the dirt, skill hands on the thighs ready, QB hands out for the snap
            armR = Mathf.Lerp(armR, -88f, _stance0); elbowR = Mathf.Lerp(elbowR, 2f, _stance0);
            armL = Mathf.Lerp(armL, -30f, _stance0); elbowL = Mathf.Lerp(elbowL, 70f, _stance0);
            armL = Mathf.Lerp(armL, -22f, _stance1); armR = Mathf.Lerp(armR, -22f, _stance1);
            elbowL = Mathf.Lerp(elbowL, 35f, _stance1); elbowR = Mathf.Lerp(elbowR, 35f, _stance1);
            armL = Mathf.Lerp(armL, -55f, _stance2); armR = Mathf.Lerp(armR, -55f, _stance2);
            elbowL = Mathf.Lerp(elbowL, 60f, _stance2); elbowR = Mathf.Lerp(elbowR, 60f, _stance2);
            rollL = Mathf.Lerp(rollL, 12f, _stance2); rollR = Mathf.Lerp(rollR, -12f, _stance2);
            // block: alternating hand punches into the chest of the man across
            float punch = 0.5f + 0.5f * Mathf.Sin(_idleT * 9f + vr * 4f);
            armL = Mathf.Lerp(armL, -80f - punch * 10f, _block); armR = Mathf.Lerp(armR, -80f - (1 - punch) * 10f, _block);
            elbowL = Mathf.Lerp(elbowL, 30f + (1 - punch) * 40f, _block); elbowR = Mathf.Lerp(elbowR, 30f + punch * 40f, _block);
            rollL = Mathf.Lerp(rollL, 14f, _block); rollR = Mathf.Lerp(rollR, -14f, _block);
            // throw: load (ball back by the ear), whip, follow through across the body
            float load = Seg(poseT, 0f, 0.3f), whip = Seg(poseT, 0.3f, 0.6f), follow = Seg(poseT, 0.6f, 1f);
            float tArm = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(-40f, -150f, load), -95f, whip), -45f, follow);
            float tElbow = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(105f, 100f, load), 10f, whip), 15f, follow);
            float tRoll = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(-10f, 25f, load), 5f, whip), -12f, follow);
            armR = Mathf.Lerp(armR, tArm, _throw); elbowR = Mathf.Lerp(elbowR, tElbow, _throw); rollR = Mathf.Lerp(rollR, tRoll, _throw);
            armL = Mathf.Lerp(armL, Mathf.Lerp(-80f, -20f, whip), _throw); elbowL = Mathf.Lerp(elbowL, 40f, _throw); rollL = Mathf.Lerp(rollL, -10f, _throw);
            // catch: reach up and out toward the ball, then pull it in
            float secure = Seg(poseT, 0.65f, 1f);
            armL = Mathf.Lerp(armL, Mathf.Lerp(-125f, -45f, secure), _catch); armR = Mathf.Lerp(armR, Mathf.Lerp(-125f, -45f, secure), _catch);
            elbowL = Mathf.Lerp(elbowL, Mathf.Lerp(12f, 110f, secure), _catch); elbowR = Mathf.Lerp(elbowR, Mathf.Lerp(12f, 110f, secure), _catch);
            rollL = Mathf.Lerp(rollL, Mathf.Lerp(14f, 15f, secure), _catch); rollR = Mathf.Lerp(rollR, Mathf.Lerp(-14f, -15f, secure), _catch);
            // tackle: arms out wide to wrap, then close
            float wrap = Seg(poseT, 0.4f, 0.9f);
            armL = Mathf.Lerp(armL, -95f, _lunge); armR = Mathf.Lerp(armR, -95f, _lunge);
            elbowL = Mathf.Lerp(elbowL, Mathf.Lerp(15f, 105f, wrap), _lunge); elbowR = Mathf.Lerp(elbowR, Mathf.Lerp(15f, 105f, wrap), _lunge);
            rollL = Mathf.Lerp(rollL, Mathf.Lerp(-40f, 50f, wrap), _lunge); rollR = Mathf.Lerp(rollR, Mathf.Lerp(40f, -50f, wrap), _lunge);
            armL = Mathf.Lerp(armL, -170f, _dive); armR = Mathf.Lerp(armR, -170f, _dive);
            elbowL = Mathf.Lerp(elbowL, 8f, _dive); elbowR = Mathf.Lerp(elbowR, 8f, _dive);
            // juke: arms fly out for balance
            rollL = Mathf.Lerp(rollL, 12f, Mathf.Abs(_juke)); rollR = Mathf.Lerp(rollR, -12f, Mathf.Abs(_juke) * (1f - _carry));   // elbows in, tight to the body
            armL = Mathf.Lerp(armL, -35f, Mathf.Abs(_juke)); elbowL = Mathf.Lerp(elbowL, 80f, Mathf.Abs(_juke));
            // down: brace with the hands
            // brace with the hands toward the ground he's falling to (forward: out in front; backward: behind)
            bool fwdFall = _fallPitchDir >= 0f;
            float brace = fwdFall ? -150f : -20f, braceRoll = fwdFall ? 22f : 70f;
            armL = Mathf.Lerp(armL, brace, _down); armR = Mathf.Lerp(armR, _carry > 0.5f ? -30f : brace, _down);
            elbowL = Mathf.Lerp(elbowL, fwdFall ? 40f : 5f, _down); elbowR = Mathf.Lerp(elbowR, _carry > 0.5f ? 115f : (fwdFall ? 40f : 5f), _down);
            rollL = Mathf.Lerp(rollL, -braceRoll, _down); rollR = Mathf.Lerp(rollR, _carry > 0.5f ? -6f : braceRoll, _down);
            // out of a dive he stays stretched out where he landed: arms reaching ahead along the turf (the ball out in
            // front for a carrier), not a raised hand that reads as a man standing
            if (_diveLanded)
            {
                armL = Mathf.Lerp(armL, -165f, _down); armR = Mathf.Lerp(armR, -165f, _down);
                elbowL = Mathf.Lerp(elbowL, 10f, _down); elbowR = Mathf.Lerp(elbowR, 10f, _down);
                rollL = Mathf.Lerp(rollL, -8f, _down); rollR = Mathf.Lerp(rollR, 8f, _down);
            }
            // getting up: a hand pushes off the front knee
            armL = Mathf.Lerp(armL, -40f, rising); elbowL = Mathf.Lerp(elbowL, 20f, rising);
            // celebrate: both arms up (the scorer points at the sky)
            float wave = Mathf.Sin(_idleT * 6f + vr * 3f) * 12f;
            armL = Mathf.Lerp(armL, -128f + wave, _cele); armR = Mathf.Lerp(armR, -125f - wave, _cele);
            elbowL = Mathf.Lerp(elbowL, 38f, _cele); elbowR = Mathf.Lerp(elbowR, 38f, _cele);
            rollL = Mathf.Lerp(rollL, -38f, _cele); rollR = Mathf.Lerp(rollR, 38f, _cele);
            // play-action fake. The passer rides the ball out with both hands into the back's belly (on his right)
            // and pulls it back to the chest; the back forms the pocket, one arm over, one under, and closes on air.
            if (_fake > 0.001f)
            {
                float ride = Mathf.Sin(Mathf.Clamp01(poseT) * Mathf.PI);   // out and back
                if (ctx.Passer || ctx.Carrying)
                {
                    armR = Mathf.Lerp(armR, Mathf.Lerp(-38f, -62f, ride), _fake); elbowR = Mathf.Lerp(elbowR, Mathf.Lerp(105f, 25f, ride), _fake); rollR = Mathf.Lerp(rollR, Mathf.Lerp(-18f, 28f, ride), _fake);
                    armL = Mathf.Lerp(armL, Mathf.Lerp(-38f, -55f, ride), _fake); elbowL = Mathf.Lerp(elbowL, Mathf.Lerp(105f, 60f, ride), _fake); rollL = Mathf.Lerp(rollL, Mathf.Lerp(18f, 45f, ride), _fake);
                }
                else
                {
                    float close = Seg(poseT, 0.45f, 0.7f);
                    armL = Mathf.Lerp(armL, -75f, _fake); elbowL = Mathf.Lerp(elbowL, Mathf.Lerp(80f, 110f, close), _fake); rollL = Mathf.Lerp(rollL, 35f, _fake);
                    armR = Mathf.Lerp(armR, -25f, _fake); elbowR = Mathf.Lerp(elbowR, Mathf.Lerp(70f, 105f, close), _fake); rollR = Mathf.Lerp(rollR, -30f, _fake);
                }
            }
            // pitch: both hands swing the ball underhand from the hip out toward the back, and follow through
            if (_pitch > 0.001f)
            {
                float sw = Seg(poseT, 0.1f, 0.55f);
                float pitchSide = dir >= 0 ? 1f : -1f;
                float a = Mathf.Lerp(5f, -75f, sw);
                armL = Mathf.Lerp(armL, a, _pitch); armR = Mathf.Lerp(armR, a, _pitch);
                elbowL = Mathf.Lerp(elbowL, 20f, _pitch); elbowR = Mathf.Lerp(elbowR, 20f, _pitch);
                rollL = Mathf.Lerp(rollL, pitchSide > 0 ? 25f : -10f, _pitch); rollR = Mathf.Lerp(rollR, pitchSide > 0 ? 10f : -25f, _pitch);
            }
            // kick: the arms swing out wide for balance, the left one across as the leg comes through
            if (_kick > 0.001f)
            {
                float ks = Seg(poseT, 0.3f, 0.7f);
                if (dir == 1)
                {
                    // punter: the ball held out at arm's length, then dropped as the leg comes through, arms going wide
                    float drop = Seg(poseT, 0.3f, 0.5f);
                    armL = Mathf.Lerp(armL, Mathf.Lerp(-75f, -55f, drop), _kick); elbowL = Mathf.Lerp(elbowL, Mathf.Lerp(15f, 10f, drop), _kick); rollL = Mathf.Lerp(rollL, Mathf.Lerp(10f, -70f, drop), _kick);
                    armR = Mathf.Lerp(armR, Mathf.Lerp(-75f, -10f, drop), _kick); elbowR = Mathf.Lerp(elbowR, Mathf.Lerp(15f, 10f, drop), _kick); rollR = Mathf.Lerp(rollR, Mathf.Lerp(-10f, 65f, drop), _kick);
                }
                else
                {
                    armL = Mathf.Lerp(armL, Mathf.Lerp(-40f, -75f, ks), _kick); rollL = Mathf.Lerp(rollL, Mathf.Lerp(-55f, -20f, ks), _kick); elbowL = Mathf.Lerp(elbowL, 20f, _kick);
                    armR = Mathf.Lerp(armR, Mathf.Lerp(-20f, 10f, ks), _kick); rollR = Mathf.Lerp(rollR, 60f, _kick); elbowR = Mathf.Lerp(elbowR, 15f, _kick);
                }
            }
            // holder: both hands low and out in front, fingertip on top of the ball
            armL = Mathf.Lerp(armL, -58f, _hold); elbowL = Mathf.Lerp(elbowL, 25f, _hold); rollL = Mathf.Lerp(rollL, 12f, _hold);
            armR = Mathf.Lerp(armR, -52f, _hold); elbowR = Mathf.Lerp(elbowR, 30f, _hold); rollR = Mathf.Lerp(rollR, -12f, _hold);
            // dejected: hands on hips
            armL = Mathf.Lerp(armL, 10f, _sad); armR = Mathf.Lerp(armR, 10f, _sad);
            elbowL = Mathf.Lerp(elbowL, 95f, _sad); elbowR = Mathf.Lerp(elbowR, 95f, _sad);
            rollL = Mathf.Lerp(rollL, -42f, _sad); rollR = Mathf.Lerp(rollR, 42f, _sad);
            // slide: the free hand goes back to the turf behind him; the ball stays tucked
            armL = Mathf.Lerp(armL, 35f, _slide); elbowL = Mathf.Lerp(elbowL, 15f, _slide); rollL = Mathf.Lerp(rollL, -30f, _slide);
            r.ArmL.localRotation = Quaternion.Euler(armL, 0, rollL);
            // high and tight: the forearm turns in across the ribs so the ball rides against the body, not out in front
            float tuck = _carry * (1f - _down) * (1f - _dive) * (1f - _catch) * (1f - _fake) * (1f - _pitch) * (1f - _slide);
            r.ArmR.localRotation = Quaternion.Euler(armR, 0, rollR) * Quaternion.Euler(0, -26f * tuck, 0);
            r.ForearmL.localRotation = Quaternion.Euler(-elbowL, 0, 0);
            r.ForearmR.localRotation = Quaternion.Euler(-elbowR, 0, 0);

            // ---- body
            float bob = (Mathf.Abs(s) * 0.07f - 0.035f) * gait;
            float sway = c * 0.03f * gait * (shuffle ? 0.3f : 1f);
            float hip = r.HipHeight + bob
                - _stance0 * 0.31f - _stance1 * 0.22f - _stance2 * 0.12f - _pedal * 0.2f
                - _block * 0.2f * (1f - _crouch) - _lunge * 0.3f - _dive * 0.2f
                + _cele * hop * 0.18f - _sad * 0.02f + (moving ? 0f : breath * 0.006f)
                - rising * 0.5f - _hold * 0.48f - buckle * 0.15f - _slide * 0.55f + (dir == 1 ? _kick * 0.07f * Seg(poseT, 0.5f, 0.7f) * (1f - Seg(poseT, 0.8f, 1f)) : 0f) - (!moving && !stance ? 0.06f * (1f - _down) : 0f);
            hip = Mathf.Lerp(hip, strideHip, runOnly);
            r.Pelvis.localPosition = new Vector3(sway + _juke * 0.12f, hip, 0);
            float hipTwist = s * 9f * gait;
            r.Pelvis.localRotation = Quaternion.Euler(_stance0 * 60f + tilt, hipTwist + Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0f, -25f, load), 15f, whip), 25f, follow) * _throw, -sway * 120f);
            float torsoPitch = _lean - tilt * 0.6f + _fake * (ctx.Passer || ctx.Carrying ? 8f : 22f) + _stance0 * 40f + _stance1 * 30f + _pedal * 24f + _catch * Seg(poseT, 0.6f, 1f) * 10f + _stance2 * 18f + _block * 28f * (1f - _crouch)
                + _lunge * 40f + _dive * 25f + _carry * 6f + _sad * 22f - _cele * 8f + (moving ? 0f : 3f + breath * 1.5f)
                + _hold * 22f - _kick * 14f * Seg(poseT, 0.3f, 0.7f) + _slide * 20f;
            float throwTwist = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(0f, -35f, load), 25f, whip), 30f, follow) * _throw;
            float torsoYaw = -hipTwist * 1.6f + throwTwist + _pitch * (dir >= 0 ? 30f : -30f) * Seg(poseT, 0f, 0.5f) + _catch * 0f;
            float torsoRoll = _bank * 0.4f + _juke * -10f;
            r.Torso.localRotation = Quaternion.Euler(torsoPitch + _throw * whip * 12f, torsoYaw, torsoRoll);

            // head: keep the eyes level and on the ball, within what a neck can do
            float hy = 0f, hp = 0f;
            if (ctx.Look.sqrMagnitude > 0.01f)
            {
                hy = Mathf.Clamp(Mathf.Atan2(ctx.Look.x, ctx.Look.z) * Mathf.Rad2Deg - torsoYaw, -70f, 70f);
                float flat = new Vector2(ctx.Look.x, ctx.Look.z).magnitude;
                hp = Mathf.Clamp(-Mathf.Atan2(ctx.Look.y - 1.7f, Mathf.Max(flat, 0.5f)) * Mathf.Rad2Deg, -45f, 35f);
            }
            hp -= (torsoPitch + _lean * 0f) * 0.6f * (1f - _down);   // look up the field from a crouch
            hp += _sad * 35f - _jolt * 25f;   // the head snaps back on a hard hit
            _headYaw = Damp(_headYaw, hy * (1f - _down) * (1f - _cele), 10f, dt);
            _headPitch = Damp(_headPitch, hp, 10f, dt);
            r.Head.localRotation = Quaternion.Euler(_headPitch, _headYaw, 0);

            // root: bank into cuts, lunge forward, dive out, fall the way he was going (each man a little differently)
            float fallPitch = fallA * _fallPitchDir;
            float fallRoll = fallA * _fallRollDir * 0.9f + _down * (vr - 0.5f) * 12f;
            float jukeRoll = _juke * 16f;
            r.Root.localRotation = Quaternion.Euler(fallPitch + _lunge * 18f + _dive * (55f + 27f * diveFlat) * (1f - _down) - _slide * 55f, _spinYaw + _down * (vr - 0.5f) * 30f, _bank - jukeRoll + fallRoll);
            r.Root.localPosition = new Vector3(0, Mathf.Sin(fallA * Mathf.Deg2Rad) * 0.15f + _dive * (0.25f - 0.11f * diveLand) * (1f - _down), _diveZ * 0.3f);
            // three-point stance: hips at about knee height above it with a flat back, feet planted shoulder-width
            // with the down hand's side staggered back (leg IK so it reads as a stance, not a deep squat)
            if (_stance0 > 0.01f && _down < 0.01f)
            {
                ContactIK.Leg(r, true, r.Root.TransformPoint(new Vector3(-0.21f, 0.169f, 0.08f)), r.Root.forward, _stance0);
                ContactIK.Leg(r, false, r.Root.TransformPoint(new Vector3(0.23f, 0.169f, -0.22f)), r.Root.forward, _stance0);
                // flat back (hips and chest share the pitch), head up looking at the man across, down hand on the turf
                // in front of the front foot, the other forearm resting across the thigh
                r.Head.localRotation = Quaternion.Slerp(r.Head.localRotation, Quaternion.Euler(-72f, _headYaw * 0.3f, 0f), _stance0);
                ContactIK.Arm(r, false, r.Root.TransformPoint(new Vector3(0.16f, -0.02f, 0.48f)), r.Root.rotation * new Vector3(0.2f, 0f, -1f), _stance0);
                ContactIK.Arm(r, true, r.ShinL.position + r.Root.forward * 0.05f + Vector3.up * 0.06f, r.Root.rotation * new Vector3(-1f, 0.2f, -0.3f), _stance0);
            }
            if (r.Skin != null) r.Skin.Apply();
        }
    }
}
