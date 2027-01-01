using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>
    /// Two-bone arm IK on the rig pivots, so a player's hands land on another body (a wrap, a punch to the chest,
    /// a hand on the ball). Runs after the animator has posed the rig; the result is blended over the animated arm.
    /// The arm pivot at identity hangs straight down with a slight outward tilt (the rigged body's rest), and the
    /// forearm bends forward around its local X, the same conventions the animator uses.
    /// </summary>
    public static class ContactIK
    {
        public const float Forearm = 0.30f;     // elbow to wrist on the standard build (each rig has its own)

        /// <summary>Rotation whose up axis is exactly <paramref name="y"/> and whose forward is as close to <paramref name="zHint"/> as allowed.</summary>
        static Quaternion Basis(Vector3 y, Vector3 zHint)
        {
            y.Normalize();
            Vector3 z = zHint - y * Vector3.Dot(zHint, y);
            if (z.sqrMagnitude < 1e-6f) z = Vector3.Cross(y, Vector3.right);
            return Quaternion.LookRotation(z.normalized, y);
        }

        /// <param name="left">left arm (else right)</param>
        /// <param name="target">world position for the wrist</param>
        /// <param name="pole">world direction the elbow should point (down and out for a wrap, down and in for a punch)</param>
        /// <param name="weight">0 keeps the animated arm, 1 is fully solved</param>
        public static void Arm(PlayerRig r, bool left, Vector3 target, Vector3 pole, float weight)
        {
            if (weight <= 0.001f) return;
            Transform arm = left ? r.ArmL : r.ArmR, fore = left ? r.ForearmL : r.ForearmR;
            if (arm == null || fore == null) return;
            float ua = Mathf.Max(0.2f, fore.localPosition.magnitude), fa = r.Forearm;
            Vector3 s = arm.position, d = target - s;
            float len = Mathf.Clamp(d.magnitude, 0.08f, ua + fa - 0.01f);
            Vector3 dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            float cosA = Mathf.Clamp((ua * ua + len * len - fa * fa) / (2f * ua * len), -1f, 1f);
            float a = Mathf.Acos(cosA);
            Vector3 n = pole - dir * Vector3.Dot(pole, dir);
            n = n.sqrMagnitude < 1e-6f ? Vector3.down : n.normalized;
            Vector3 e = s + dir * (Mathf.Cos(a) * ua) + n * (Mathf.Sin(a) * ua);
            Vector3 h = s + dir * len;
            Vector3 d1 = (e - s).normalized, d2 = (h - e).normalized;
            Vector3 zp = d2 - d1 * Vector3.Dot(d2, d1);
            if (zp.sqrMagnitude < 1e-6f) zp = arm.parent.forward;
            Vector3 rest = Quaternion.Euler(0f, 0f, left ? -9f : 9f) * Vector3.down;
            Quaternion world = Basis(-d1, zp) * Quaternion.Inverse(Basis(-rest, Vector3.forward));
            float bend = Vector3.Angle(d1, d2);
            Quaternion armLocal = Quaternion.Inverse(arm.parent.rotation) * world;
            arm.localRotation = Quaternion.Slerp(arm.localRotation, armLocal, weight);
            fore.localRotation = Quaternion.Slerp(fore.localRotation, Quaternion.Euler(-bend, 0f, 0f), weight);
        }

        /// <summary>How far his wrist gets from his shoulder.</summary>
        public static float Reach(PlayerRig r, bool left) => Mathf.Max(0.2f, (left ? r.ForearmL : r.ForearmR).localPosition.magnitude) + r.Forearm - 0.01f;

        /// <summary>Where <see cref="Arm"/> puts the elbow for this wrist and pole.</summary>
        public static Vector3 Elbow(PlayerRig r, bool left, Vector3 target, Vector3 pole)
        {
            Vector3 s = (left ? r.ArmL : r.ArmR).position, d = target - s;
            float ua = Mathf.Max(0.2f, (left ? r.ForearmL : r.ForearmR).localPosition.magnitude), len = Mathf.Clamp(d.magnitude, 0.08f, ua + r.Forearm - 0.01f);
            Vector3 dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down, n = pole - dir * Vector3.Dot(pole, dir);
            n = n.sqrMagnitude < 1e-6f ? Vector3.down : n.normalized;
            float cos = Mathf.Clamp((ua * ua + len * len - r.Forearm * r.Forearm) / (2f * ua * len), -1f, 1f);
            return s + (dir * cos + n * Mathf.Sqrt(1f - cos * cos)) * ua;
        }

        public const float Shin = 0.41f;        // knee to ankle

        /// <summary>The ball under his right arm: nose in the palm, the back point in the crook of the elbow, against the ribs. Before
        /// he has it there (inCrook 0: hit as he was about to throw) or with the arm stretched out, it's gripped in the hand and comes in with it.</summary>
        public static void Tucked(PlayerRig r, float inCrook, out Vector3 pos, out Quaternion rot)
        {
            Vector3 elbow = r.ForearmR.position, hand = elbow + r.ForearmR.rotation * new Vector3(0f, 0.03f - r.Forearm, 0f), along = hand - elbow;
            Vector3 chest = r.Torso.position + r.Torso.up * 0.2f;
            float outAt = Mathf.Max(1f - inCrook, Mathf.InverseLerp(0.48f, 0.6f, Vector3.Distance(hand, chest)));   // running with it his hand is 0.4 from his chest
            Vector3 palm = r.ForearmR.rotation * Vector3.left;   // the way his right palm faces
            pos = Vector3.Lerp(Vector3.Lerp(elbow, hand, 0.62f) - r.Torso.right * 0.03f, hand + along.normalized * 0.05f + palm * 0.09f, outAt);
            rot = Quaternion.LookRotation(along.normalized, r.Torso.up);
        }

        /// <summary>World position of a player's ankle as the rig stands now.</summary>
        public static Vector3 Ankle(PlayerRig r, bool left)
        {
            Transform shin = left ? r.ShinL : r.ShinR;
            return shin.position + shin.rotation * new Vector3(0f, -Shin, 0f);
        }

        /// <summary>Two-bone leg IK: thigh and shin turned so the ankle lands on <paramref name="ankle"/> (world), the
        /// knee bending toward <paramref name="kneeFwd"/>. Used to keep the feet planted when the hips drop or move.</summary>
        public static void Leg(PlayerRig r, bool left, Vector3 ankle, Vector3 kneeFwd, float weight)
        {
            if (weight <= 0.001f) return;
            Transform thigh = left ? r.ThighL : r.ThighR, shin = left ? r.ShinL : r.ShinR;
            if (thigh == null || shin == null) return;
            float th = Mathf.Max(0.2f, shin.localPosition.magnitude);
            Vector3 hip = thigh.position, d = ankle - hip;
            float L = Mathf.Clamp(d.magnitude, 0.1f, th + Shin - 0.002f);
            Vector3 dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            Vector3 fwd = kneeFwd - dir * Vector3.Dot(kneeFwd, dir);
            fwd = fwd.sqrMagnitude < 1e-6f ? Vector3.forward : fwd.normalized;
            float a = Mathf.Acos(Mathf.Clamp((th * th + L * L - Shin * Shin) / (2f * th * L), -1f, 1f));
            Vector3 knee = hip + (dir * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * th;
            Vector3 tdir = (knee - hip).normalized, sdir = (hip + dir * L - knee).normalized;
            Quaternion tW = Basis(-tdir, kneeFwd), sW = Basis(-sdir, kneeFwd);
            thigh.localRotation = Quaternion.Slerp(thigh.localRotation, Quaternion.Inverse(thigh.parent.rotation) * tW, weight);
            shin.localRotation = Quaternion.Slerp(shin.localRotation, Quaternion.Inverse(tW) * sW, weight);
        }

        /// <summary>Turn an arm so its elbow and wrist lie along two given points (a falling body's joints).</summary>
        public static void ArmTo(PlayerRig r, bool left, Vector3 elbow, Vector3 wrist)
        {
            Transform arm = left ? r.ArmL : r.ArmR, fore = left ? r.ForearmL : r.ForearmR;
            Vector3 d1 = elbow - arm.position, d2 = wrist - elbow;
            if (d1.sqrMagnitude < 1e-6f || d2.sqrMagnitude < 1e-6f) return;
            d1.Normalize(); d2.Normalize();
            // nearly straight there is no bend to read the twist from: lean on the chest's forward so it never flips
            Vector3 zp = d2 - d1 * Vector3.Dot(d2, d1) + (r.Torso.forward - d1 * Vector3.Dot(r.Torso.forward, d1)) * 0.12f;
            Vector3 rest = Quaternion.Euler(0f, 0f, left ? -9f : 9f) * Vector3.down;
            arm.rotation = Basis(-d1, zp) * Quaternion.Inverse(Basis(-rest, Vector3.forward));
            fore.localRotation = Quaternion.Euler(-Vector3.Angle(d1, d2), 0f, 0f);
        }

        /// <summary>Turn a leg so its knee and ankle lie along two given points.</summary>
        public static void LegTo(PlayerRig r, bool left, Vector3 knee, Vector3 ankle, Vector3 hipsFwd)
        {
            Transform thigh = left ? r.ThighL : r.ThighR, shin = left ? r.ShinL : r.ShinR;
            Vector3 d1 = knee - thigh.position, d2 = ankle - knee;
            if (d1.sqrMagnitude < 1e-6f || d2.sqrMagnitude < 1e-6f) return;
            d1.Normalize(); d2.Normalize();
            Vector3 f = d1 * Vector3.Dot(d2, d1) - d2 + (hipsFwd - d1 * Vector3.Dot(hipsFwd, d1)) * 0.25f;   // the knee points away from the bend
            if (f.sqrMagnitude < 1e-6f) f = hipsFwd;
            thigh.rotation = Basis(-d1, f); shin.rotation = Basis(-d2, f);
        }

        /// <summary>Re-plant both feet where they were before the body above them was moved.</summary>
        public static void Plant(PlayerRig r, Vector3 ankleL, Vector3 ankleR, float weight)
        {
            Vector3 f = r.Root.forward;
            Leg(r, true, ankleL, f, weight);
            Leg(r, false, ankleR, f, weight);
        }

        /// <summary>Point on the front of a player's chest (fraction 0 = hips, 1 = neck), pushed out from the spine.</summary>
        public static Vector3 Chest(PlayerRig r, float up, float outward)
        {
            Vector3 c = Vector3.Lerp(r.Pelvis.position, r.Head.position, up);
            return c + r.Torso.forward * (outward + r.Girth);
        }
    }
}
