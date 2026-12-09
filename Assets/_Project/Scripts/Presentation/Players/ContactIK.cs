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
        public const float Forearm = 0.30f;     // elbow to wrist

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
            float ua = Mathf.Max(0.2f, fore.localPosition.magnitude), fa = Forearm;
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

        /// <summary>Point on the front of a player's chest (fraction 0 = hips, 1 = neck), pushed out from the spine.</summary>
        public static Vector3 Chest(PlayerRig r, float up, float outward)
        {
            Vector3 c = Vector3.Lerp(r.Pelvis.position, r.Head.position, up);
            return c + r.Torso.forward * outward;
        }
    }
}
