using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>
    /// Touchdown dances as full-body poses on the rig pivots, ported from the approved preview: the floss and the
    /// C-walk (8 counts from Chris's reference video). Feet are planted with two-bone leg IK so they never slide,
    /// whatever the hips do. Applied after <see cref="PlayerAnimator"/> with a blend weight, so the dance eases in
    /// from whatever he was doing and back out.
    /// </summary>
    public static class Dances
    {
        public enum Kind { None, Floss, CWalk }

        /// <summary>How long each dance runs, seconds (the C-walk includes its 1.1 s camera opening).</summary>
        public static float Length(Kind k) => k == Kind.CWalk ? 5.2f : k == Kind.Floss ? 4.4f : 0f;

        const float SH = 0.41f, ANK = 0.169f;
        const float D = Mathf.Deg2Rad;

        struct P
        {
            public Vector3 PelPos;
            public Quaternion Pel, Torso, Head, ArmL, ArmR, ForeL, ForeR, ThighL, ThighR, ShinL, ShinR;
        }

        static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);
        static float Smooth(float x) => x * x * (3f - 2f * x);

        /// <summary>Rotation whose up is y exactly and whose forward is zHint made perpendicular to it.</summary>
        static Quaternion Basis(Vector3 y, Vector3 zHint)
        {
            y.Normalize();
            var z = (zHint - y * Vector3.Dot(zHint, y)).normalized;
            return Quaternion.LookRotation(z, y);
        }

        /// <summary>Thigh and shin locals that put the ankle on target, knee bending toward where the foot points.</summary>
        static void LegIK(Quaternion pelW, Vector3 hip, Vector3 ankle, float yaw, float th, out Quaternion thigh, out Quaternion shin)
        {
            var d = ankle - hip;
            float L = Mathf.Min(d.magnitude, th + SH - 0.002f);
            var dir = d.normalized;
            var fwd = new Vector3(Mathf.Sin(yaw * D), 0f, Mathf.Cos(yaw * D));
            float a = Mathf.Acos(Mathf.Clamp((th * th + L * L - SH * SH) / (2f * th * L), -1f, 1f)) * Mathf.Rad2Deg;
            var side = Vector3.Cross(dir, fwd).normalized;
            var tdir = Quaternion.AngleAxis(-a, side) * dir;
            if (Vector3.Dot(tdir, fwd) < Vector3.Dot(dir, fwd)) tdir = Quaternion.AngleAxis(a, side) * dir;
            var knee = hip + tdir * th;
            var sdir = (ankle - knee).normalized;
            var tW = Basis(-tdir, fwd);
            var sW = Basis(-sdir, fwd);
            thigh = Quaternion.Inverse(pelW) * tW;
            shin = Quaternion.Inverse(tW) * sW;
        }

        // foot = (x, z, yaw, lift) in the player's own frame
        static void Legs(PlayerRig r, ref P p, Vector4 fL, Vector4 fR)
        {
            float th = r.ShinL.localPosition.magnitude;
            Vector3 hipL = p.PelPos + p.Pel * r.ThighL.localPosition, hipR = p.PelPos + p.Pel * r.ThighR.localPosition;
            LegIK(p.Pel, hipL, new Vector3(fL.x, ANK + fL.w, fL.y), fL.z, th, out p.ThighL, out p.ShinL);
            LegIK(p.Pel, hipR, new Vector3(fR.x, ANK + fR.w, fR.y), fR.z, th, out p.ThighR, out p.ShinR);
        }

        static P Idle(PlayerRig r)
        {
            var q = Quaternion.identity;
            return new P { PelPos = new Vector3(0, r.HipHeight, 0), Pel = q, Torso = q, Head = q, ArmL = q, ArmR = q, ForeL = q, ForeR = q, ThighL = q, ThighR = q, ShinL = q, ShinR = q };
        }

        static P Floss(PlayerRig r, float t)
        {
            float f = Mathf.Min(1f, t / 0.4f);
            float ph = 2f * Mathf.PI * 1.4f * t;
            float s = Mathf.Sin(ph);
            var p = Idle(r);
            // arms straight and low, swinging side to side at hip height, in front on one side and behind on the other
            float roll = 30f * s * f, pitch = -36f * s * f;
            p.ArmL = E(pitch, 0, roll - 6f * f); p.ArmR = E(pitch, 0, roll + 6f * f);
            p.ForeL = E(-32f * f, 0, 0); p.ForeR = E(-32f * f, 0, 0);
            // hips pop hard the other way, knees soft, wide stance with the feet planted
            float hs = Mathf.Sin(ph + 0.3f);
            p.PelPos = new Vector3(-0.3f * hs * f, r.HipHeight - (0.10f + 0.03f * Mathf.Abs(Mathf.Sin(2f * ph))) * f, 0);
            p.Pel = E(0, -16f * hs * f, -20f * hs * f);
            p.Torso = E(4f * f, 14f * hs * f, 18f * hs * f);
            p.Head = E(-2f * f, -6f * hs * f, -10f * hs * f);
            Legs(r, ref p, new Vector4(-0.26f, 0.02f, -10f, 0), new Vector4(0.26f, 0.02f, 10f, 0));
            return p;
        }

        static P CWalk(PlayerRig r, float t0)
        {
            float t = Mathf.Max(0f, t0 - 1.1f);
            float f = Mathf.Min(1f, t / 0.5f);
            const float beat = 0.5f;
            float u = t / beat;
            int k = (int)Mathf.Floor(u) % 8;
            float e0 = u - Mathf.Floor(u), e = Smooth(e0);
            float bb = Mathf.Sin(e0 * Mathf.PI);
            // 8 counts: swivel right, back, left knee lift across, left heel tap out, swivel left, back, right knee lift, right heel tap
            const float Y = 40f;
            float yaw = 0f;
            if (k == 0) yaw = Y * e; else if (k == 1) yaw = Y * (1f - e); else if (k == 4) yaw = -Y * e; else if (k == 5) yaw = -Y * (1f - e);
            yaw *= f;
            float rr = yaw * D;
            const float toe = 0.16f, heel = -0.06f;
            bool right = k < 2;
            // swivel on the toe of one foot and the heel of the other
            Vector4 Sw(float x0, float pz) => new Vector4(x0 - pz * Mathf.Sin(rr), pz - pz * Mathf.Cos(rr), yaw, 0f);
            var fR = Sw(0.11f, right ? toe : heel);
            var fL = Sw(-0.11f, right ? heel : toe);
            Vector4 Lift(int side) => new Vector4(side * 0.11f - side * 0.13f * bb, 0.06f * bb, -side * 25f * bb, 0.30f * bb);   // knee up, foot across the other shin
            Vector4 Tap(int side) => new Vector4(side * 0.11f + side * 0.36f * bb, 0.04f * bb, side * 45f * bb, 0.03f * bb);     // heel out to the side, toe up
            float sway = Mathf.Sin(rr) * 0.05f, lean = 0f;
            if (k == 2) { fL = Lift(-1); fR = new Vector4(0.11f, 0, 0, 0); sway = 0.04f * bb; lean = 6f * bb; }
            if (k == 3) { fL = Tap(-1); fR = new Vector4(0.11f, 0, 0, 0); sway = 0.06f * bb; lean = -8f * bb; }
            if (k == 6) { fR = Lift(1); fL = new Vector4(-0.11f, 0, 0, 0); sway = -0.04f * bb; lean = -6f * bb; }
            if (k == 7) { fR = Tap(1); fL = new Vector4(-0.11f, 0, 0, 0); sway = -0.06f * bb; lean = 8f * bb; }
            var p = Idle(r);
            p.PelPos = new Vector3(sway * f, r.HipHeight - (0.13f + 0.03f * bb) * f, -0.04f * f);
            p.Pel = E(10f * f, yaw * 0.35f, (-sway * 60f + lean) * f);
            p.Torso = E((20f + 4f * bb) * f, -yaw * 0.3f, (sway * 40f - lean * 0.6f) * f);
            p.Head = E(28f * f, -yaw * 0.1f, 0);   // leaning in, head down watching his feet
            // elbows out, forearms bent in, fists together in front of the belly, bouncing on each count
            float ab = (30f + 5f * bb) * f, pi = (-18f - 6f * bb) * f, tw = 55f * f;
            p.ArmL = E(pi, 0, -ab) * E(0, tw, 0); p.ArmR = E(pi, 0, ab) * E(0, -tw, 0);
            p.ForeL = E((-92f - 10f * bb) * f, 0, 0); p.ForeR = E((-92f - 10f * bb) * f, 0, 0);
            Legs(r, ref p, fL, fR);
            return p;
        }

        /// <summary>Pose the rig in the dance at time t, blended over what the animator did by weight w (0..1).</summary>
        public static void Apply(PlayerRig r, Kind kind, float t, float w)
        {
            if (r == null || kind == Kind.None || w <= 0f) return;
            var p = kind == Kind.Floss ? Floss(r, t) : CWalk(r, t);
            Quaternion S(Quaternion a, Quaternion b) => Quaternion.Slerp(a, b, w);
            r.Root.localRotation = S(r.Root.localRotation, Quaternion.identity);
            r.Root.localPosition = Vector3.Lerp(r.Root.localPosition, Vector3.zero, w);
            r.Pelvis.localPosition = Vector3.Lerp(r.Pelvis.localPosition, p.PelPos, w);
            r.Pelvis.localRotation = S(r.Pelvis.localRotation, p.Pel);
            r.Torso.localRotation = S(r.Torso.localRotation, p.Torso);
            r.Head.localRotation = S(r.Head.localRotation, p.Head);
            r.ArmL.localRotation = S(r.ArmL.localRotation, p.ArmL);
            r.ArmR.localRotation = S(r.ArmR.localRotation, p.ArmR);
            r.ForearmL.localRotation = S(r.ForearmL.localRotation, p.ForeL);
            r.ForearmR.localRotation = S(r.ForearmR.localRotation, p.ForeR);
            r.ThighL.localRotation = S(r.ThighL.localRotation, p.ThighL);
            r.ThighR.localRotation = S(r.ThighR.localRotation, p.ThighR);
            r.ShinL.localRotation = S(r.ShinL.localRotation, p.ShinL);
            r.ShinR.localRotation = S(r.ShinR.localRotation, p.ShinR);
            if (r.Skin != null) r.Skin.Apply();
        }

        /// <summary>
        /// The camera for a dance, in the dancer's own frame (x right, z in front of him): the C-walk opens close on
        /// his face and swings out and round to his side as he starts; the floss is a fixed three-quarter front shot.
        /// </summary>
        public static void Shot(Kind kind, float t, out Vector3 pos, out Vector3 look)
        {
            float g = Open(t);
            if (kind == Kind.CWalk)
            {
                float u = Mathf.Min(1f, t / 2.2f), e = Smooth(u);
                float ang = (-12f + 42f * e) * D, dist = 1.35f + 2.4f * e;
                pos = Vector3.Lerp(Face, new Vector3(-Mathf.Sin(ang) * dist, 1.6f - 0.1f * e, Mathf.Cos(ang) * dist), g);
                look = Vector3.Lerp(FaceLook, new Vector3(0, 1.55f - 0.6f * e, 0), g);
                return;
            }
            pos = Vector3.Lerp(Face, new Vector3(-1.5f, 1.35f, 3.1f), g);
            look = Vector3.Lerp(FaceLook, new Vector3(0, 0.95f, 0), g);
        }

        /// <summary>Every celebration opens on his face, this close, before the camera goes back to take in the dance (or the team).</summary>
        public static readonly Vector3 Face = new Vector3(-0.25f, 1.68f, 1.05f), FaceLook = new Vector3(0, 1.64f, 0);
        /// <summary>The lens on his face (degrees): a long one, so the helmet fills the picture and a raised hand or the ball isn't blown up.</summary>
        public const float FaceLens = 33f;
        /// <summary>0 on his face, 1 at the full shot.</summary>
        public static float Open(float t) => Smooth(Mathf.Clamp01((t - 0.7f) / 1.1f));
    }
}
