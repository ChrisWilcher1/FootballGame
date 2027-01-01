using System.Collections.Generic;
using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>
    /// A player's body as a jointed, weighted thing (Dec 21): fifteen point masses at the joints held together at their
    /// real lengths, with joint limits, muscle tone, gravity and turf friction. It takes over from the animator when a
    /// man is knocked off his feet, starting from the exact pose and speed he had, so every fall follows from how he was
    /// hit: a runner at full speed pitches forward and skids, a man caught high goes over backward with his feet
    /// still running, a slow one is dragged down. Drawing only: nothing here feeds back into the match, so it can never
    /// change a result or put two phones out of step.
    /// </summary>
    public sealed class FallingBody
    {
        public const int HipL = 0, HipR = 1, Spine = 2, ShL = 3, ShR = 4, Neck = 5, Head = 6, ElL = 7, ElR = 8, HaL = 9, HaR = 10, KnL = 11, KnR = 12, AnL = 13, AnR = 14, N = 15;

        public readonly Vector3[] P = new Vector3[N];
        internal readonly Vector3[] Prev = new Vector3[N];
        /// <summary>1 / kilograms at each joint (0 = a man still on his feet: he pushes others, nothing here pushes him).</summary>
        internal readonly float[] W = new float[N];
        static readonly float[] Kg = { 10, 10, 15, 8, 8, 7, 5, 2.6f, 2.6f, 1.5f, 1.5f, 6, 6, 3.2f, 3.2f };
        internal static readonly float[] Radius = { 0.12f, 0.12f, 0.13f, 0.11f, 0.11f, 0.11f, 0.13f, 0.055f, 0.055f, 0.045f, 0.045f, 0.075f, 0.075f, 0.075f, 0.075f };

        struct Link { public int A, B; public float Min, Max; }
        readonly List<Link> _links = new List<Link>();
        struct Muscle { public int Joint; public bool Chest; public Vector3 Local; }
        readonly Muscle[] _muscles = new Muscle[8];
        readonly float[] _torso = new float[4];   // shoulder to hip lengths standing straight: same side L, R, crossed L, R

        PlayerRig _rig;
        Vector3 _spineLocal;
        float _headUp = 0.18f, _var, _down, _long, _stride, _run;
        public float T { get; private set; }
        /// <summary>He has the ball: that arm stays locked over it all the way down.</summary>
        public bool Ball; bool _bothHands;
        /// <summary>How much body tone he keeps (1 = braced, 0 = out cold).</summary>
        public float Tone = 1f;
        /// <summary>0 as he hits the turf, 1 once he has been on it a moment: a man standing over the pile no longer props his legs up.</summary>
        internal float Settled => 0.9f * Mathf.Clamp01((_down - 0.15f) / 0.3f);
        /// <summary>Hardest landing since last read, m/s (for the thud), and whether he has hit the turf yet.</summary>
        public float Landing; public bool Landed;
        /// <summary>The ball may not be seen to cross this line after he was ruled down short of it (world z; +1/-1 the way he was going, 0 = none).</summary>
        public float PlaneZ; public int PlaneDir;
        /// <summary>Where the match has him: the body settles within reach of it.</summary>
        public Vector3 Home; public float Leash = 1.3f;

        static Vector3 Hand(Transform fore, float length) => fore.position + fore.rotation * new Vector3(0f, -length, 0f);

        /// <summary>Joint positions of a posed rig.</summary>
        public static void Read(PlayerRig r, Vector3[] p)
        {
            p[HipL] = r.ThighL.position; p[HipR] = r.ThighR.position; p[Spine] = r.Torso.position;
            p[ShL] = r.ArmL.position; p[ShR] = r.ArmR.position; p[Neck] = r.Head.position; p[Head] = r.Head.position + r.Head.up * 0.18f;
            p[ElL] = r.ForearmL.position; p[ElR] = r.ForearmR.position; p[HaL] = Hand(r.ForearmL, r.Forearm); p[HaR] = Hand(r.ForearmR, r.Forearm);
            p[KnL] = r.ShinL.position; p[KnR] = r.ShinR.position; p[AnL] = ContactIK.Ankle(r, true); p[AnR] = ContactIK.Ankle(r, false);
        }

        /// <summary>Start from the rig's pose now. vel: his speed over the ground (m/s).</summary>
        public void Begin(PlayerRig r, Vector3 vel, float variation, bool ball)
        {
            _rig = r; _var = variation; _hug = null; Ball = ball; T = 0f; Tone = 1f; Landing = 0f; Landed = false; _down = 0f; PlaneDir = 0; Leash = 1.3f;
            Read(r, P);
            _spineLocal = r.Torso.localPosition;
            for (int i = 0; i < N; i++) { W[i] = 1f / Kg[i]; if (P[i].y < Radius[i]) P[i].y = Radius[i]; Prev[i] = P[i] - vel * BodyWorld.H; }
            _links.Clear();
            void Fix(int a, int b) { float d = Rest(a, b); _links.Add(new Link { A = a, B = b, Min = d, Max = d }); }
            void Lim(int a, int b, float lo, float hi) => _links.Add(new Link { A = a, B = b, Min = lo, Max = hi });
            Fix(HipL, HipR); Fix(HipL, Spine); Fix(HipR, Spine);
            Fix(Spine, ShL); Fix(Spine, ShR); Fix(Spine, Neck); Fix(ShL, ShR); Fix(ShL, Neck); Fix(ShR, Neck); Fix(Neck, Head);
            Fix(ShL, ElL); Fix(ShR, ElR); Fix(ElL, HaL); Fix(ElR, HaR); Fix(HipL, KnL); Fix(HipR, KnR); Fix(KnL, AnL); Fix(KnR, AnR);
            _long = Rest(ShL, KnL); float sd = Rest(ShL, HipL), cr = Rest(ShL, HipR);
            _torso[0] = _torso[1] = sd; _torso[2] = _torso[3] = cr;
            Lim(ShL, HipL, sd * 0.78f, sd * 1.05f); Lim(ShR, HipR, sd * 0.78f, sd * 1.05f); Lim(ShL, HipR, cr * 0.8f, cr * 1.05f); Lim(ShR, HipL, cr * 0.8f, cr * 1.05f);
            float hs = Rest(Head, ShL); Lim(Head, ShL, hs * 0.8f, hs * 1.22f); Lim(Head, ShR, hs * 0.8f, hs * 1.22f);
            float hsp = Rest(Head, Spine); Lim(Head, Spine, hsp * 0.945f, 9f);   // a neck bends about 45 degrees, no further: his helmet never folds out of sight
            Lim(ShL, HaL, 0.24f, 9f); Lim(ShR, HaR, 0.24f, 9f); Lim(HipL, AnL, 0.45f, 9f); Lim(HipR, AnR, 0.45f, 9f);
            Lim(KnL, KnR, 0.17f, 0.8f); Lim(AnL, AnR, 0.17f, 1.1f);
            Lim(ElL, Spine, 0.24f, 9f); Lim(ElR, Spine, 0.24f, 9f); Lim(HaL, Spine, 0.2f, 9f); Lim(HaR, Spine, 0.2f, 9f); Lim(KnL, Spine, 0.4f, 9f); Lim(KnR, Spine, 0.4f, 9f);

            Frames(out var hipQ, out var chestQ, out var hipO, out var chestO);
            void Mus(int k, int joint, bool chest) => _muscles[k] = new Muscle { Joint = joint, Chest = chest, Local = Quaternion.Inverse(chest ? chestQ : hipQ) * (P[joint] - (chest ? chestO : hipO)) };
            Mus(0, ElL, true); Mus(1, HaL, true); Mus(2, ElR, true); Mus(3, HaR, true); Mus(4, KnL, false); Mus(5, AnL, false); Mus(6, KnR, false); Mus(7, AnR, false);
            _stride = _muscles[4].Local.z >= _muscles[6].Local.z ? 1f : -1f;   // the leg in front stays the leg in front
            _run = Mathf.Clamp01((new Vector2(vel.x, vel.z).magnitude - 1.5f) / 4f);
            if (ball)
            {
                // tucked: elbow back at the ribs, fist up at the front of the pads, the ball clamped between
                _muscles[2].Local = new Vector3(0.27f, 0.12f, -0.03f);
                _muscles[3].Local = new Vector3(0.18f, 0.2f, 0.24f);
            }
        }

        // the man he has his arms round, and where on him they are
        FallingBody _hug; internal bool Holds(FallingBody man) => _hug == man; readonly Vector3[] _hugAt = new Vector3[4];

        /// <summary>He goes down with both arms still locked round this man: they stay where they are on him until the two land or are torn apart.</summary>
        public void Hug(FallingBody man)
        {
            _hug = man; man.Frames(out _, out var q, out _, out var o); q = Quaternion.Inverse(q);
            for (int i = 0; i < 4; i++) _hugAt[i] = q * (P[_muscles[i].Joint] - o);
        }

        /// <summary>A man on his feet, for the falling ones to hit.</summary>
        public void Stand(PlayerRig r, float dt)
        {
            _rig = r;
            for (int i = 0; i < N; i++) { Prev[i] = P[i]; W[i] = 0f; }
            Read(r, P);
        }

        float Rest(int a, int b)
        {
            // lengths from the rig itself (never from the pose: a bent pose would freeze its bend into the bone)
            Vector3 L(int j)
            {
                var r = _rig; Vector3 t = r.Torso.localPosition;
                switch (j)
                {
                    case HipL: return r.ThighL.localPosition; case HipR: return r.ThighR.localPosition; case Spine: return t;
                    case ShL: return t + r.ArmL.localPosition; case ShR: return t + r.ArmR.localPosition; case Neck: return t + r.Head.localPosition;
                    case Head: return t + r.Head.localPosition + Vector3.up * _headUp;
                    case ElL: return L(ShL) + r.ForearmL.localPosition; case ElR: return L(ShR) + r.ForearmR.localPosition;
                    case HaL: return L(ElL) + Vector3.down * r.Forearm; case HaR: return L(ElR) + Vector3.down * r.Forearm;
                    case KnL: return L(HipL) + r.ShinL.localPosition; case KnR: return L(HipR) + r.ShinR.localPosition;
                    case AnL: return L(KnL) + Vector3.down * ContactIK.Shin; default: return L(KnR) + Vector3.down * ContactIK.Shin;
                }
            }
            return (L(a) - L(b)).magnitude;
        }

        void Frames(out Quaternion hip, out Quaternion chest, out Vector3 hipO, out Vector3 chestO)
        {
            hipO = (P[HipL] + P[HipR]) * 0.5f; chestO = P[Spine];
            hip = Frame(P[HipR] - P[HipL], P[Spine] - hipO);
            chest = Frame(P[ShR] - P[ShL], P[Neck] - P[Spine]);
        }

        static Quaternion Frame(Vector3 right, Vector3 up)
        {
            Vector3 f = Vector3.Cross(right, up);
            return f.sqrMagnitude < 1e-10f ? Quaternion.identity : Quaternion.LookRotation(f.normalized, up.normalized);
        }

        public Vector3 Pelvis => (P[HipL] + P[HipR]) * 0.5f;
        public Vector3 Velocity => ((P[HipL] - Prev[HipL]) + (P[Spine] - Prev[Spine]) + (P[Neck] - Prev[Neck])) / (3f * BodyWorld.H);
        /// <summary>Chest toward the sky (+1) or the turf (-1).</summary>
        public float ChestUp => Vector3.Cross(P[ShR] - P[ShL], P[Neck] - P[Spine]).normalized.y;
        /// <summary>From the hips to the head, over the ground.</summary>
        public Vector3 Along { get { var a = P[Neck] - Pelvis; a.y = 0f; return a.sqrMagnitude > 1e-4f ? a.normalized : Vector3.forward; } }

        /// <summary>Change the speed of part of him (0 = keep his own, 1 = take v): the blow itself.</summary>
        public void Hit(Vector3 v, float hips, float upper, float legs, float arms)
        {
            for (int i = 0; i < N; i++)
            {
                float k = i <= Spine ? hips : i <= Head ? upper : i <= HaR ? arms : legs;
                Vector3 own = (P[i] - Prev[i]) / BodyWorld.H;
                Prev[i] = P[i] - Vector3.Lerp(own, v, k) * BodyWorld.H;
            }
        }

        // ------------------------------------------------------------------ one small step

        internal void Integrate(float h)
        {
            T += h;
            // the turf and the pads soak up the energy: once he has landed he rolls to a stop, he doesn't tumble on
            if (Landed) _down += h;
            float low = 1f - (Landed ? Mathf.Lerp(1.5f, 10f, _down / 0.75f) : 0.35f) * h, high = 1f - (Landed ? 0.8f : 0.35f) * h, max = (Landed ? Mathf.Lerp(11f, 1.8f, (_down - 0.15f) / 0.6f) : 11f) * h, neck = Mathf.Max(P[Neck].y, 0.3f);
            for (int i = 0; i < N; i++)
            {
                Vector3 v = Vector3.ClampMagnitude(P[i] - Prev[i], max);
                // only what lies on the turf is held by it: legs still in the air must be free to swing down
                float drag = Mathf.Lerp(low, high, (P[i].y - 0.22f) / 0.25f);
                v.x *= drag; v.z *= drag; v.y *= v.y > 0f ? low : high;
                // men don't somersault: legs swinging up past the shoulders are heavy and lose their swing
                if ((i <= HipR || i >= KnL) && P[i].y > neck)
                {
                    float past = Mathf.Clamp01((P[i].y - neck) * 5f);
                    if (v.y > 0f) v.y *= 1f - 90f * past * h;
                    v.y -= 38f * past * h * h;
                }
                Prev[i] = P[i];
                P[i] += v + Vector3.down * (9.81f * h * h);
            }
            // never far from where the match has him
            Vector3 off = Pelvis - Home; off.y = 0f; float m = off.magnitude;
            if (m > Leash) { Vector3 pull = off * (Mathf.Min(1f, (m - Leash) * 10f) * 3f * h / m * 0.35f); for (int i = 0; i < N; i++) Prev[i] += pull; }
            Muscles(h);
        }

        void Muscles(float h)
        {
            Frames(out var hipQ, out var chestQ, out var hipO, out var chestO);
            // Dec 21 (Chris: "sometimes it looks like the player just goes limp"): he is awake the whole way. Hard through the
            // hit, working through the fall, and once he's down he covers up, draws a knee under him and gets his head up.
            float tone = Mathf.Lerp(26f, 15f, (T - 0.12f) / 0.5f) * Tone * Mathf.Lerp(1f, 0.55f, (_down - 0.2f) / 0.6f), relax = Mathf.SmoothStep(0f, 1f, (T - 0.08f) / 0.3f);
            float back = Mathf.Clamp01(ChestUp * 2.5f + 0.2f), lying = Mathf.SmoothStep(0f, 1f, _down / 0.35f) * (1f - Mathf.Clamp01((hipO.y - 0.4f) * 4f)), stir = Mathf.SmoothStep(0f, 1f, (_down - 0.12f - 0.15f * _var) / 0.45f);
            float k = 1f - Mathf.Exp(-tone * h);
            // the free hands go out toward the turf to break the fall
            float brace = Landed ? 0f : Mathf.Clamp01((T - 0.06f) / 0.12f) * Mathf.Clamp01((0.75f - P[Neck].y / 1.45f) * 4f) * Tone;
            // hit with the ball, he clamps down on it until he lands, then lets the left one go
            if (T <= h * 1.5f) _bothHands = Ball;
            float clamp = _bothHands ? 1f - Mathf.SmoothStep(0f, 1f, (T - 0.55f) / 0.2f) : 0f;
            Quaternion hugQ = Quaternion.identity; Vector3 hugO = Vector3.zero; float hug = 0f;
            if (_hug != null)
            {
                _hug.Frames(out _, out hugQ, out _, out hugO);
                hug = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Max((T - 0.45f) / 0.2f, _down / 0.12f));
                if (hug <= 0f) _hug = null;
            }
            for (int i = 0; i < _muscles.Length; i++)
            {
                var m = _muscles[i];
                Vector3 local = Vector3.Lerp(m.Local, Goal(i, back, lying, stir), relax);
                Vector3 want = m.Chest ? chestO + chestQ * local : hipO + hipQ * local;
                float kk = k;
                bool ballArm = Ball && (i == 2 || i == 3);
                float brc = i < 2 ? brace * (1f - clamp) : brace;
                if (ballArm) kk = 1f - Mathf.Exp(-Mathf.Lerp(60f, 20f, _down * 3f) * h);
                else if (m.Joint == ElL && clamp > 0.5f) { want = (P[ShL] + P[HaR]) * 0.5f - chestQ * Vector3.right * 0.06f - chestQ * Vector3.up * 0.14f; kk = 1f - Mathf.Exp(-45f * h); }
                else if (m.Joint == HaL && clamp > 0.5f) { want = P[HaR] - chestQ * Vector3.right * 0.1f + chestQ * Vector3.forward * 0.06f; kk = 1f - Mathf.Exp(-45f * h); }
                else if (m.Chest && brc > 0f)
                {
                    Vector3 fall = Along; int sh = i < 2 ? ShL : ShR;
                    float reach = m.Joint == HaL || m.Joint == HaR ? 0.42f : 0.2f;
                    want = Vector3.Lerp(want, P[sh] + fall * (reach * 0.6f) + Vector3.down * reach, brc);
                    if (want.y < 0.06f) want.y = 0.06f;      // to the turf, never pushing himself up off it
                    kk = 1f - Mathf.Exp(-Mathf.Lerp(tone, 26f, brc) * h);
                }
                if (hug > 0f && i < 4)
                {
                    Vector3 at = hugO + hugQ * _hugAt[i], hand = hugO + hugQ * _hugAt[i | 1];
                    float on = hug * (1f - Mathf.Clamp01(((hand - P[i < 2 ? ShL : ShR]).magnitude - 0.62f) / 0.15f));   // pulled out of reach, he lets go
                    want = Vector3.Lerp(want, at, on); kk = Mathf.Lerp(kk, 1f - Mathf.Exp(-60f * h), on);
                }
                if (!ballArm) want.y = Mathf.Max(want.y, Radius[m.Joint]);   // nobody pushes a hand or a knee into the turf
                Vector3 d = (want - P[m.Joint]) * kk;
                Nudge(m.Joint, d);
                // the pull is felt by the trunk too, or he would swim
                float share = W[ShL] > 0f ? 1f / (W[m.Joint] * 36f) : 0f;
                Vector3 react = d * -share;
                if (m.Chest) { Nudge(Spine, react); Nudge(ShL, react); Nudge(ShR, react); Nudge(Neck, react); }
                else { Nudge(HipL, react); Nudge(HipR, react); Nudge(Spine, react); }
            }
            // back and belly: a trunk, not a hinge
            float s = 1f - Mathf.Exp(-(tone + 22f * Tone) * h);
            Spring(ShL, HipL, _torso[0], s); Spring(ShR, HipR, _torso[1], s); Spring(ShL, HipR, _torso[2], s); Spring(ShR, HipL, _torso[3], s);
            // down and done: he straightens out instead of lying balled up with his hips in the air
            float ease = 1f - Mathf.Exp(-6f * Mathf.Clamp01((_down - 0.1f) / 0.3f) * h);
            if (ease > 0f)
            {
                float eL = _var > 0.5f ? ease : ease * (1f - stir), eR = _var > 0.5f ? ease * (1f - stir) : ease;   // (not the knee he is drawing up)
                Unfold(ShL, KnL, _long * 0.86f, eL); Unfold(ShR, KnR, _long * 0.86f, eR); Unfold(HipL, AnL, 0.62f, eL); Unfold(HipR, AnR, 0.62f, eR);
            }
            // neck: going down on his chest he keeps his eyes up, going over on his back he tucks his chin
            Vector3 hw = P[Neck] + chestQ * (new Vector3(0f, 0.93f, Mathf.Lerp(-0.3f, 0.42f, back) * relax).normalized * _headUp);
            Nudge(Head, (hw - P[Head]) * (1f - Mathf.Exp(-24f * Tone * h)));
            // up on his elbows (or his head and shoulders off the turf) as he gathers himself; anybody lying on him holds him down
            if (stir > 0f)
            {
                float up = stir * Tone * (Ball ? 0.7f : 1f);
                Lift(ShL, Mathf.Lerp(0.27f, 0.15f, back), up); Lift(ShR, Mathf.Lerp(0.27f, 0.15f, back), up); Lift(Neck, Mathf.Lerp(0.33f, 0.2f, back), up);
            }
            // joints that only bend one way
            Vector3 hf = hipQ * Vector3.forward, cf = chestQ * Vector3.forward;
            Hinge(HipL, KnL, AnL, hf); Hinge(HipR, KnR, AnR, hf);
            Hinge(ShL, ElL, HaL, -cf, 1f - hug); Hinge(ShR, ElR, HaR, -cf, 1f - hug);   // (round another man his elbows point out to the sides)
            // a spine folds forward a long way and back only a little
            float lean = Vector3.Dot(P[Neck] - P[Spine], hf), len = (P[Neck] - P[Spine]).magnitude;
            float over = lean < -0.3f * len ? lean + 0.3f * len : lean > 0.6f * len ? lean - 0.6f * len : 0f;
            if (over != 0f)
            {
                // three-point bend: shoulders and hips one way, the small of the back the other, so it bends him without throwing him
                float down = (P[Spine] - hipO).magnitude; Vector3 j = hf * (over * 0.35f * 9f);
                Vector3 hips = j * (len / Mathf.Max(0.05f, down));
                Nudge(Neck, j * -W[Neck] * 0.34f); Nudge(ShL, j * -W[ShL] * 0.33f); Nudge(ShR, j * -W[ShR] * 0.33f);
                Nudge(HipL, hips * -W[HipL] * 0.5f); Nudge(HipR, hips * -W[HipR] * 0.5f); Nudge(Spine, (j + hips) * W[Spine]);
            }
        }

        /// <summary>Where a man who is awake wants this joint: running on through the hit, feet out in front of him going over backward, and on
        /// the turf the runner wraps up the ball while the others get their hands and a knee under them.</summary>
        Vector3 Goal(int i, float back, float lying, float stir)
        {
            float side = i < 2 || i == 4 || i == 5 ? -1f : 1f;
            if (i >= 4)
            {
                bool knee = i == 4 || i == 6;
                // still running: each leg swings through, folding at the knee as it comes forward
                float ph = T * 11f, lead = -side * _stride, work = Mathf.Lerp(0.35f, 1f, _run);
                float hip = 0.25f + 0.7f * work * lead * Mathf.Cos(ph), bend = 0.45f + 0.75f * work * Mathf.Clamp01(lead * Mathf.Sin(ph));
                hip = Mathf.Lerp(hip, 0.75f + 0.2f * lead, back); bend = Mathf.Lerp(bend, 0.85f - 0.25f * lead, back);
                // hips over his head: the legs drop to the turf under him, they don't follow the trunk up into the air
                float over = Mathf.Clamp01((Pelvis.y - P[Neck].y - 0.02f) * 6f) * (1f - back);
                hip = Mathf.Lerp(hip, 1.35f + 0.15f * lead, over); bend = Mathf.Lerp(bend, 0.7f, over);
                Vector3 kn = new Vector3(side * 0.13f, -0.03f - 0.4f * Mathf.Cos(hip), 0.4f * Mathf.Sin(hip));
                Vector3 air = knee ? kn : kn + new Vector3(side * 0.02f, -0.4f * Mathf.Cos(hip - bend), 0.4f * Mathf.Sin(hip - bend));
                bool draws = (_var > 0.5f) == (side > 0f);   // one knee comes up, the other leg stays long
                float dr = draws ? stir : 0.15f * stir;
                Vector3 prone = knee ? Vector3.Lerp(new Vector3(side * 0.13f, -0.42f, 0.03f), new Vector3(side * 0.36f, -0.24f, 0.1f), dr)
                                     : Vector3.Lerp(new Vector3(side * 0.16f, -0.8f, -0.05f), new Vector3(side * 0.33f, -0.6f, -0.05f), dr);
                Vector3 supine = knee ? Vector3.Lerp(new Vector3(side * 0.14f, -0.4f, 0.1f), new Vector3(side * 0.15f, -0.29f, 0.29f), dr)
                                      : Vector3.Lerp(new Vector3(side * 0.17f, -0.78f, 0.02f), new Vector3(side * 0.17f, -0.61f, 0.06f), dr);
                return Vector3.Lerp(air, Vector3.Lerp(prone, supine, back), lying * (1f - over));
            }
            bool elbow = i == 0 || i == 2;
            if (Ball)
            {
                if (i >= 2) return _muscles[i].Local;
                // the free arm: out for balance on the way down, then over the ball
                return Vector3.Lerp(elbow ? new Vector3(-0.42f, 0.2f, 0.02f) : new Vector3(-0.5f, 0.24f, 0.24f), elbow ? new Vector3(-0.25f, 0.1f, 0.15f) : new Vector3(Mathf.Lerp(-0.2f, -0.02f, back), Mathf.Lerp(0.24f, 0.14f, back), Mathf.Lerp(0.16f, 0.27f, back)), lying);
            }
            Vector3 reach = elbow ? new Vector3(side * 0.33f, 0.2f, 0.16f) : new Vector3(side * 0.26f, 0.24f, 0.4f);
            Vector3 plant = elbow ? new Vector3(side * 0.37f, 0.2f, 0.1f) : new Vector3(side * 0.3f, 0.4f, 0.24f);      // on his chest: hands down beside his helmet
            Vector3 prop = elbow ? new Vector3(side * 0.34f, 0.12f, -0.06f) : new Vector3(side * 0.3f, -0.08f, 0.06f);   // on his back: elbows under him
            return Vector3.Lerp(reach, Vector3.Lerp(plant, prop, back), lying);
        }

        /// <summary>Raise a joint gently toward a height: too weak to lift a man lying on top of him.</summary>
        void Lift(int i, float y, float k)
        {
            float gap = y - P[i].y;
            if (gap <= 0f) return;
            float vy = P[i].y - Prev[i].y, want = Mathf.Min(gap * 5f, 0.6f) * BodyWorld.H;
            if (vy < want) Prev[i].y -= Mathf.Min((want - vy) * k, 14f * BodyWorld.H * BodyWorld.H * k);
        }

        /// <summary>Shift all of him over the ground without giving him speed.</summary>
        public void Slide(Vector3 d) { for (int i = 0; i < N; i++) Nudge(i, d); }

        /// <summary>Move a joint without giving it speed: muscles place limbs, they never throw the body.</summary>
        void Nudge(int i, Vector3 d) { P[i] += d; Prev[i] += d; }

        void Spring(int a, int b, float len, float k)
        {
            Vector3 d = P[b] - P[a]; float m = d.magnitude;
            if (m < 1e-6f) return;
            d *= (m - len) / (m * (W[a] + W[b])) * k;
            Nudge(a, d * W[a]); Nudge(b, d * -W[b]);
        }

        void Unfold(int a, int b, float len, float k) { if ((P[b] - P[a]).sqrMagnitude < len * len) Spring(a, b, len, k); }

        void Pull(int a, int b, float len, float k)
        {
            Vector3 d = P[b] - P[a]; float m = d.magnitude, w = W[a] + W[b];
            if (m < 1e-6f || w <= 0f) return;
            d *= (m - len) / (m * w) * k;
            P[a] += d * W[a]; P[b] -= d * W[b];
        }

        void Hinge(int a, int j, int b, Vector3 outward, float strength = 1f)
        {
            Vector3 mid = (P[a] + P[b]) * 0.5f; float s = Vector3.Dot(P[j] - mid, outward);
            if (s >= 0.01f) return;
            Vector3 c = outward * ((0.01f - s) * 0.5f * strength / (W[j] + 0.25f * (W[a] + W[b])));
            Nudge(j, c * W[j]); Nudge(a, c * (-0.5f * W[a])); Nudge(b, c * (-0.5f * W[b]));
        }

        internal void Solve()
        {
            for (int i = 0; i < _links.Count; i++)
            {
                var l = _links[i]; float m = (P[l.B] - P[l.A]).magnitude;
                if (m < l.Min) Pull(l.A, l.B, l.Min, 1f); else if (m > l.Max) Pull(l.A, l.B, l.Max, 1f);
            }
        }

        internal void Ground(float h)
        {
            for (int i = 0; i < N; i++)
            {
                float pen = Radius[i] - P[i].y;
                if (pen <= 0f) continue;
                float vy = (Prev[i].y - P[i].y) / h;
                if (i <= Head && vy > 1.2f) { if (vy > Landing) Landing = vy; Landed = true; }
                P[i].y = Radius[i];
                if (vy > 0f) Prev[i].y = P[i].y - 0.1f * Mathf.Min(vy, 5f) * h;   // the turf gives back very little
                else Prev[i].y += pen;
                // turf drags on cloth and pads: friction in proportion to how hard he's pressed into it
                Vector3 d = P[i] - Prev[i]; d.y = 0f; float m = d.magnitude;
                if (m > 1e-7f) { float grip = Mathf.Min(1f, (0.55f * pen + 0.012f * h) / m); Prev[i] += d * grip; }
            }
            if (PlaneDir != 0)
            {
                // the whole body is held up at the line, as one: stopping joints one by one would stand him on his head against it
                float over = 0f, go = 0f;
                for (int i = 0; i < N; i++) { over = Mathf.Max(over, (P[i].z - PlaneZ) * PlaneDir); go += (P[i].z - Prev[i].z) * PlaneDir / N; }
                if (over > 0f)
                {
                    float back = Mathf.Min(over * 0.2f, 0.01f) * PlaneDir, brake = Mathf.Max(0f, go) * 0.25f * PlaneDir;
                    for (int i = 0; i < N; i++) { P[i].z -= back; Prev[i].z -= back - brake; }
                }
            }
        }

        // ------------------------------------------------------------------ back onto the player

        /// <summary>Pose the rig from the body.</summary>
        public void Write(PlayerRig r)
        {
            Frames(out var hipQ, out var chestQ, out _, out _);
            r.Pelvis.rotation = hipQ;
            r.Pelvis.position = P[Spine] - hipQ * _spineLocal;
            r.Torso.rotation = chestQ;
            Vector3 up = P[Head] - P[Neck], f = chestQ * Vector3.forward;
            Vector3 fp = f - up * (Vector3.Dot(f, up) / Mathf.Max(1e-6f, up.sqrMagnitude));
            if (fp.sqrMagnitude > 1e-6f) r.Head.rotation = Quaternion.LookRotation(fp.normalized, up.normalized);
            ContactIK.ArmTo(r, true, P[ElL], P[HaL]); ContactIK.ArmTo(r, false, P[ElR], P[HaR]);
            Vector3 hf = hipQ * Vector3.forward;
            ContactIK.LegTo(r, true, P[KnL], P[AnL], hf); ContactIK.LegTo(r, false, P[KnR], P[AnR], hf);
        }
    }

    /// <summary>All the falling bodies of one play, and the men still standing that they can run into.</summary>
    public sealed class BodyWorld
    {
        public const float H = 1f / 240f;
        struct Cap { public int A, B; public float R, Half; public Cap(int a, int b, float r) { A = a; B = b; R = r; Half = a == FallingBody.Spine ? 0.24f : a == FallingBody.Neck ? 0.12f : 0.25f; } }
        static readonly Cap[] Caps =
        {
            new Cap(FallingBody.HipL, FallingBody.HipR, 0.13f), new Cap(FallingBody.Spine, FallingBody.Neck, 0.15f), new Cap(FallingBody.ShL, FallingBody.ShR, 0.12f),
            new Cap(FallingBody.Neck, FallingBody.Head, 0.13f), new Cap(FallingBody.HipL, FallingBody.KnL, 0.085f), new Cap(FallingBody.HipR, FallingBody.KnR, 0.085f),
            new Cap(FallingBody.KnL, FallingBody.AnL, 0.06f), new Cap(FallingBody.KnR, FallingBody.AnR, 0.06f), new Cap(FallingBody.ShL, FallingBody.ElL, 0.06f),
            new Cap(FallingBody.ShR, FallingBody.ElR, 0.06f), new Cap(FallingBody.ElL, FallingBody.HaL, 0.05f), new Cap(FallingBody.ElR, FallingBody.HaR, 0.05f),
        };

        const int Arms = 8;          // the first of the four arm capsules

        public readonly List<FallingBody> Falling = new List<FallingBody>();
        public readonly List<FallingBody> Standing = new List<FallingBody>();
        /// <summary>A hand (or shoulder) holding on to a point of another man: joint of A held near joint of B.</summary>
        public sealed class Grip { public FallingBody A, B; public int JointA, JointB; public Vector3 Offset; public float Until, Reach = 0.14f, Strength = 1f, Within = 9f; }
        public readonly List<Grip> Grips = new List<Grip>();
        float _acc;

        public void Clear() { Falling.Clear(); Standing.Clear(); Grips.Clear(); _acc = 0f; }

        public void Remove(FallingBody b) { Falling.Remove(b); for (int i = Grips.Count - 1; i >= 0; i--) if (Grips[i].A == b || Grips[i].B == b) Grips.RemoveAt(i); }

        public void Step(float dt)
        {
            if (Falling.Count == 0) { _acc = 0f; return; }
            _acc = Mathf.Min(_acc + dt, 0.05f);   // a hitch slows the fall a little rather than exploding it
            while (_acc >= H)
            {
                _acc -= H;
                for (int i = 0; i < Falling.Count; i++) Falling[i].Integrate(H);
                for (int i = Grips.Count - 1; i >= 0; i--) if (!Hold(Grips[i])) Grips.RemoveAt(i);
                for (int it = 0; it < 4; it++) for (int i = 0; i < Falling.Count; i++) Falling[i].Solve();
                for (int i = 0; i < Falling.Count; i++)
                {
                    for (int j = i + 1; j < Falling.Count; j++) Collide(Falling[i], Falling[j]);
                    for (int j = 0; j < Standing.Count; j++) Collide(Falling[i], Standing[j], Falling[i].Settled);
                }
                for (int i = 0; i < Falling.Count; i++) Falling[i].Ground(H);
            }
        }

        bool Hold(Grip g)
        {
            if (g.A.T > g.Until) return false;
            Vector3 d = g.B.P[g.JointB] + g.Offset - g.A.P[g.JointA]; float m = d.magnitude;
            if (m > 1.2f) return false;   // torn loose
            if (m <= g.Reach || m > g.Within) return true;   // holding, or not there yet
            float wa = g.A.W[g.JointA], wb = g.B.W[g.JointB] * 0.6f;
            Vector3 c = d * (Mathf.Min((m - g.Reach) * 0.2f, 0.012f) * g.Strength / (m * (wa + wb)));
            g.A.P[g.JointA] += c * wa; g.B.P[g.JointB] -= c * wb;
            return true;
        }

        static void Collide(FallingBody a, FallingBody b, float give = 0f)
        {
            if ((a.P[FallingBody.Spine] - b.P[FallingBody.Spine]).sqrMagnitude > 4.4f) return;
            bool aHolds = a.Holds(b), bHolds = b.Holds(a);   // arms lying round a man aren't pushed off his jersey
            for (int i = 0; i < Caps.Length; i++)
                for (int j = 0; j < Caps.Length; j++)
                {
                    var ca = Caps[i]; var cb = Caps[j]; float r = ca.R + cb.R - (aHolds && i >= Arms || bHolds && j >= Arms ? 0.05f : 0f);
                    Vector3 a0 = a.P[ca.A], a1 = a.P[ca.B], b0 = b.P[cb.A], b1 = b.P[cb.B];
                    // quick reject before the exact test
                    float reach = r + ca.Half + cb.Half; Vector3 mid = (a0 + a1 - b0 - b1) * 0.5f;
                    if (mid.sqrMagnitude > reach * reach) continue;
                    Closest(a0, a1, b0, b1, out float s, out float t);
                    Vector3 d = Vector3.LerpUnclamped(a0, a1, s) - Vector3.LerpUnclamped(b0, b1, t); float m2 = d.sqrMagnitude;
                    if (m2 >= r * r || m2 < 1e-10f) continue;
                    float m = Mathf.Sqrt(m2), pen = Mathf.Min((r - m) * 0.35f, 0.012f) * (1f - give); d /= m;
                    float wa0 = a.W[ca.A] * (1 - s), wa1 = a.W[ca.B] * s, wb0 = b.W[cb.A] * (1 - t), wb1 = b.W[cb.B] * t;
                    float sum = wa0 * (1 - s) + wa1 * s + wb0 * (1 - t) + wb1 * t;
                    if (sum <= 1e-9f) continue;
                    Vector3 c = d * (pen / sum);
                    // most of the overlap is taken out without adding speed, so two men who start inside each other ease apart
                    Shift(a, ca.A, c * wa0); Shift(a, ca.B, c * wa1); Shift(b, cb.A, c * -wb0); Shift(b, cb.B, c * -wb1);
                }
        }

        static void Shift(FallingBody b, int i, Vector3 c) { b.P[i] += c; b.Prev[i] += c * 0.8f; }

        static void Closest(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out float s, out float t)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r), c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), den = a * e - b * b;
            s = den > 1e-9f ? Mathf.Clamp01((b * f - c * e) / den) : 0.5f;
            t = e > 1e-9f ? (b * s + f) / e : 0f;
            if (t < 0f) { t = 0f; s = a > 1e-9f ? Mathf.Clamp01(-c / a) : 0f; }
            else if (t > 1f) { t = 1f; s = a > 1e-9f ? Mathf.Clamp01((b - c) / a) : 0f; }
        }
    }
}
