using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The wrap tackle (Dec 25): the hit carries both men a step the way their weight was going, the tackler gets his
    /// shoulder into the runner's hip with his arms closed round him, and both drive with feet that stay where they are
    /// put down. A square hit stops the runner and folds him over the shoulder; a glancing one spins him, with the tackler
    /// dragged along behind. The match has already decided all of it; this only draws it.
    /// </summary>
    public sealed partial class ContactDirector
    {
        /// <summary>One wrap, from the hit until he is down or free.</summary>
        sealed class Grip
        {
            public int Tackler = -1, Runner = -1; public float T;
            public float Glance;                    // 0 square on, 1 caught him with an arm going by
            public float Hand = 1f;                 // which way his head goes (+1: to his right of the runner)
            public Vector3 Push;                    // the way the tackler was moving (flat, length 0 to 1)
            public Vector3 Slip, SlipV;             // how far the pair has been carried by the hit, and how fast
            public readonly float[] Round = { -1f, -1f }; public float Dt;   // how far round the runner each arm is, in degrees
            public readonly Walker TacklerFeet = new Walker(), RunnerFeet = new Walker();
        }

        Grip _grip, _held;
        Vector3[] _free = new Vector3[0];           // every man's speed before he was in a wrap

        /// <summary>Two feet that carry a man wherever contact takes him: one stays exactly where it stands while the other steps.</summary>
        sealed class Walker
        {
            public bool On; readonly Vector3[] _at = new Vector3[2], _from = new Vector3[2]; readonly float[] _step = { 1f, 1f }; float _since, _len = 0.15f;
            const float Floor = 0.1f;               // ankle over the grass with the shoe flat

            public void Begin(Vector3 left, Vector3 right)
            {
                On = true; _since = 1f;
                for (int s = 0; s < 2; s++) { _at[s] = _from[s] = s == 0 ? left : right; _step[s] = 1f; }
                // the lower foot has his weight; the other is on its way down
                int up = left.y > right.y ? 0 : 1;
                if (_at[up].y > Floor + 0.05f) _step[up] = 0.35f;
                _at[1 - up].y = Floor;
            }

            /// <param name="under">where he is standing (between his feet)</param>
            /// <param name="vel">how fast he is really being moved</param>
            /// <param name="wide">half the distance between his feet</param>
            /// <param name="pump">seconds a foot stays down at most: driving legs never rest</param>
            public void Tick(PlayerRig r, Vector3 under, Vector3 vel, Vector3 fwd, float wide, float stagger, float pump, float weight, float dt)
            {
                Vector3 right = Vector3.Cross(Vector3.up, fwd); float speed = vel.magnitude;
                _since += dt;
                for (int pass = 0; pass < 2; pass++)
                {
                    float late = 0f; int next = -1;
                    for (int s = 0; s < 2; s++)
                    {
                        if (_step[s] < 1f) { next = -1; late = 9f; continue; }
                        Vector3 off = Ground(Home(s) - _at[s]); off += right * (Vector3.Dot(off, right) * 0.6f);   // feet drifting together or apart sideways are put right first
                        float m = off.magnitude + (_since > pump ? 0.05f : 0f) * (s == _last ? 0f : 1f);
                        if (late < 9f && m > late) { late = m; next = s; }
                    }
                    // a step: when a foot is left behind, or it's simply time for the next one
                    if (next >= 0 && (late > 0.2f + 0.02f * speed || _since > pump && next != _last)) { _from[next] = _at[next]; _step[next] = 0f; _last = next; _since = 0f; _len = Mathf.Lerp(0.17f, 0.11f, Mathf.Clamp01(speed / 5f)); }
                }
                for (int s = 0; s < 2; s++)
                {
                    Vector3 ankle;
                    if (_step[s] < 1f)
                    {
                        _step[s] = Mathf.Min(1f, _step[s] + dt / _len);
                        // it comes down ahead of him by what he will cover while he stands on it
                        Vector3 to = Home(s) + vel * ((1f - _step[s]) * _len + 0.07f); to.y = Floor;
                        // never across the other leg
                        float o = s == 0 ? -1f : 1f, gap = Vector3.Dot(to - _at[1 - s], right) * o;
                        if (gap < 0.16f) to += right * (o * (0.16f - gap));
                        float k = Ease(_step[s]); ankle = Vector3.Lerp(_from[s], to, k);
                        ankle.y = Mathf.Lerp(_from[s].y, Floor, k) + Mathf.Sin(Mathf.PI * _step[s]) * (0.09f + 0.03f * Mathf.Min(speed, 4f));
                        if (_step[s] >= 1f) { ankle = to; _at[s] = to; }
                        else _at[s] = Ground(ankle) + Vector3.up * Floor;
                    }
                    else ankle = _at[s];
                    // the heel comes up when the leg can't reach, instead of the foot dragging
                    Transform hip = s == 0 ? r.ThighL : r.ThighR; Vector3 d = ankle - hip.position; float reach = 0.83f;
                    if (d.magnitude > reach) { float h = Mathf.Sqrt(Mathf.Max(0f, reach * reach - Ground(d).sqrMagnitude)); ankle.y = Mathf.Clamp(hip.position.y - h, ankle.y, ankle.y + 0.14f); }
                    ContactIK.Leg(r, s == 0, ankle, fwd + right * (s == 0 ? -0.12f : 0.12f), weight);
                    float heel = Mathf.Clamp((ankle.y - Floor) * 260f, 0f, 38f) * weight;
                    if (s == 0) r.AnkleL = Mathf.Lerp(r.AnkleL, heel, weight); else r.AnkleR = Mathf.Lerp(r.AnkleR, heel, weight);
                }

                Vector3 Home(int s) => under + right * (s == 0 ? -wide : wide) + fwd * (s == 0 ? stagger : -stagger);
            }
            int _last = -1;
        }

        void Wraps(Match m, MatchPlayerView[] views, float dt)
        {
            int n = m.All.Count;
            if (_free.Length != n) _free = new Vector3[n];
            int c = -1, t = -1;
            for (int i = 0; i < n && c < 0; i++)
            {
                var tk = m.All[i].WrapBy;
                if (tk == null || m.All[i].B.Down || views[i] == null || views[i].Rig == null) continue;
                int j = m.All.IndexOf(tk);
                if (j >= 0 && views[j] != null && views[j].Rig != null) { c = i; t = j; }
            }
            _held = c < 0 ? _grip : null;           // it ended just now: if they go down, his arms are still round him
            if (c < 0) _grip = null;
            else
            {
                if (_grip == null || _grip.Runner != c || _grip.Tackler != t) _grip = Grab(m, views, t, c);
                _grip.T += dt; _grip.Dt = dt;
                // the speed the hit left them with wears off over a stride, and stays where it took them
                _grip.Slip += _grip.SlipV * dt; _grip.SlipV *= Mathf.Exp(-11f * dt);
                views[c].transform.position += _grip.Slip; views[t].transform.position += _grip.Slip;
                PoseWrap(views[t], views[c], (float)(m.All[c].WrapT / System.Math.Max(0.05, m.All[c].WrapDur)), _grip);
            }
            for (int i = 0; i < n; i++) if (i != c && i != t && views[i] != null) _free[i] = views[i].Velocity;
        }

        Grip Grab(Match m, MatchPlayerView[] views, int t, int c)
        {
            var g = new Grip { Tackler = t, Runner = c };
            Vector3 vt = Ground(_free[t]), vc = Ground(_free[c]), to = Ground(views[t].transform.position - views[c].transform.position), rel = vt - vc;
            g.Glance = (float)Sim.Contact.ContactGeometry.Glance(to.x / 0.9144f, to.z / 0.9144f, rel.x / 0.9144f, rel.z / 0.9144f);
            g.Push = Vector3.ClampMagnitude(vt / 6f, 1f);
            // his head goes in front of the runner, the way it's taught; straight on (or from behind) it goes the way he was already going by
            Vector3 dir = to.sqrMagnitude > 1e-4f ? to.normalized : views[c].transform.forward, side = Vector3.Cross(Vector3.up, dir), cf = views[c].transform.forward;
            float bow = Vector3.Dot(side, cf);
            g.Hand = Mathf.Abs(bow) > 0.35f ? Mathf.Sign(bow) : Mathf.Sign(Vector3.Dot(rel, side) + 0.001f);
            // both men go on the way their weight takes them, whatever the match makes of the speed that is left
            float mt = Mass(m.All[t]), mc = Mass(m.All[c]);
            Vector3 both = (vt * mt + vc * mc) / (mt + mc);
            g.SlipV = Vector3.ClampMagnitude(both - Ground(views[c].Velocity), 4.5f) * (1f - 0.35f * g.Glance);
            return g;
        }

        static void Turn(Transform t, Vector3 axis, float degrees) { if (axis.sqrMagnitude > 1e-6f) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation; }

        static void PoseWrap(MatchPlayerView tkv, MatchPlayerView carv, float u, Grip g)
        {
            Rig(tkv, out var k); Rig(carv, out var c);
            float w = g.Runner < 0 ? Seg(u, 0f, 0.25f) : Seg(g.T, 0f, 0.11f), late = Seg(u, 0.35f, 1f);
            Vector3 up = Vector3.up, dir = Ground(tkv.transform.position - carv.transform.position);     // runner -> tackler
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : carv.transform.right;
            // caught with an arm going by, he swings round behind and is towed
            Vector3 run = Ground(carv.Velocity); run = run.sqrMagnitude > 0.2f ? run.normalized : carv.transform.forward;
            float drag = g.Glance * Seg(g.T, 0.05f, 0.4f);
            dir = Vector3.RotateTowards(dir, -run, drag * 45f * Mathf.Deg2Rad, 0f).normalized;
            Vector3 side = Vector3.Cross(up, dir);

            // ---- the runner: hips knocked the way he was hit, chest over the shoulder in his ribs, still running
            float hit = Mathf.Exp(-g.T * 7f) * w, square = 1f - g.Glance;
            Vector3 lean = carv.transform.forward * 0.55f + dir * (0.25f + 0.5f * hit * square) - side * (0.3f * g.Hand);   // over the shoulder, so away from the head
            float spin = Mathf.Sign(Vector3.Dot(dir, carv.transform.right) + 0.001f) * g.Glance * Seg(g.T, 0f, 0.25f);
            c.Pelvis.position += (-dir * (0.05f + 0.07f * hit) * square + Vector3.down * (0.09f + 0.05f * late)) * w;
            Turn(c.Pelvis, up, spin * 24f * w); Turn(c.Torso, up, spin * 16f * w);
            Turn(c.Pelvis, Vector3.Cross(up, lean), 11f * w);
            Turn(c.Torso, Vector3.Cross(up, lean), (22f + 14f * hit * square + 6f * late) * w);
            Turn(c.Head, Vector3.Cross(up, lean), -18f * w);

            // ---- the tackler: hips down, back flat, driving up through the runner's hip (or strung out behind it)
            tkv.transform.rotation = Quaternion.Slerp(tkv.transform.rotation, Quaternion.LookRotation(-dir), w);
            Vector3 into = Vector3.Cross(up, -dir);
            k.Pelvis.position += Vector3.down * ((0.11f + 0.04f * drag + 0.03f * late) * w);
            // whatever the animator had him doing, his chest ends up this far over
            float over = 52f + 6f * drag, now = Vector3.SignedAngle(up, k.Torso.up, into);
            Turn(k.Pelvis, into, Mathf.Clamp(over - now, -30f, 60f) * 0.4f * w);
            now = Vector3.SignedAngle(up, k.Torso.up, into);
            Turn(k.Torso, into, Mathf.Clamp(over - now, -30f, 60f) * w);
            Turn(k.Torso, k.Torso.up, g.Hand * -14f * w);           // the shoulder leads, the head is beside him
            Turn(k.Head, into, -44f * w);
            // shoulders tight against him, wherever the lean has put them
            Vector3 waist = Vector3.Lerp(c.Pelvis.position, c.Torso.position, 0.6f), chest = (k.ArmL.position + k.ArmR.position) * 0.5f;
            Vector3 want = waist + dir * 0.27f + side * (g.Hand * 0.13f);
            tkv.transform.position += Ground(want - chest) * w;
            // his helmet goes beside the runner's ribs, not into them
            Vector3 skull = k.Head.position + k.Head.up * 0.14f, spine = Vector3.Lerp(c.Pelvis.position, c.Torso.position + c.Torso.up * 0.4f, Mathf.InverseLerp(c.Pelvis.position.y, c.Torso.position.y + c.Torso.up.y * 0.4f, skull.y));
            Vector3 clear = Ground(skull - spine); float across = Vector3.Dot(clear, side) * g.Hand, along = Vector3.Dot(clear, dir);
            float room = Mathf.Sqrt(Mathf.Max(0f, 0.25f * 0.25f - along * along)) - across;
            if (room > 0f) tkv.transform.position += side * (g.Hand * Mathf.Min(room, 0.2f) * w);

            // ---- arms right round him, elbows wide, the hands meeting on the far side
            bool lSide = Vector3.Dot(k.ArmL.position - k.ArmR.position, side) > 0f;
            Vector3 low = c.Pelvis.position, high = c.Torso.position + c.Torso.up * 0.25f;
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0; float sd = left == lSide ? 1f : -1f;
                Vector3 hold = Vector3.Lerp(low, high, 0.48f) + up * (left ? 0.04f : -0.04f), pole = side * sd + dir * 0.1f + Vector3.down * 0.3f;
                float round = Round(k, left, hold, dir, side * sd, pole, low, high);
                g.Round[s] = g.Round[s] < 0f ? round : Mathf.MoveTowards(g.Round[s], round, 400f * g.Dt);
                ContactIK.Arm(k, left, OnHim(hold, dir, side * sd, g.Round[s]), pole, w);
            }
            // his free hand (the other has the ball) pushes down on the helmet when he can get to it
            Vector3 helmet = k.Head.position + k.Head.up * 0.14f - dir * 0.02f;
            float can = 1f - Seg((helmet - c.ArmL.position).magnitude, 0.5f, 0.62f);
            ContactIK.Arm(c, true, helmet, c.Torso.rotation * new Vector3(-1f, -0.4f, -0.5f), can * Seg(g.T, 0.06f, 0.2f) * 0.85f * w);
        }

        const float Trunk = 0.17f;              // from a man's spine to the outside of his jersey, with a hand on it

        /// <summary>The spot on his jersey this many degrees round him (0 faces the tackler, 180 is the far side).</summary>
        static Vector3 OnHim(Vector3 middle, Vector3 dir, Vector3 side, float degrees) =>
            middle + (dir * Mathf.Cos(degrees * Mathf.Deg2Rad) + side * Mathf.Sin(degrees * Mathf.Deg2Rad)) * Trunk;

        /// <summary>How far round the runner this arm goes (degrees) lying against him: as far as it can reach without the forearm cutting through him.</summary>
        static float Round(PlayerRig k, bool left, Vector3 middle, Vector3 dir, Vector3 side, Vector3 pole, Vector3 low, Vector3 high)
        {
            float best = 90f, most = -1f; Vector3 shoulder = (left ? k.ArmL : k.ArmR).position;
            for (float a = 170f; a >= 50f; a -= 5f)
            {
                Vector3 hand = OnHim(middle, dir, side, a);
                if ((hand - shoulder).magnitude > ContactIK.Reach(k, left)) continue;
                Vector3 elbow = ContactIK.Elbow(k, left, hand, pole);
                float clear = 9f;
                for (int i = 1; i <= 5; i++) clear = Mathf.Min(clear, FromSpine(Vector3.Lerp(elbow, hand, i / 5f), low, high));
                clear = Mathf.Min(clear, FromSpine(Vector3.Lerp(shoulder, elbow, 0.6f), low, high));
                if (clear >= Trunk - 0.02f) return a;
                if (clear > most) { most = clear; best = a; }
            }
            return best;
        }

        static float FromSpine(Vector3 p, Vector3 low, Vector3 high) => (p - Vector3.Lerp(low, high, Mathf.Clamp01(Vector3.Dot(p - low, high - low) / (high - low).sqrMagnitude))).magnitude;

        /// <summary>After everything else has moved them: both men stand on feet that don't slide.</summary>
        void WrapFeet(MatchPlayerView[] views, float dt)
        {
            if (_grip == null) return;
            for (int q = 0; q < 2; q++)
            {
                bool tk = q == 0; int i = tk ? _grip.Tackler : _grip.Runner; var feet = tk ? _grip.TacklerFeet : _grip.RunnerFeet;
                if (FallOf(i) != null) { feet.On = false; continue; }   // still getting up: Rise has his legs
                var v = views[i]; var r = v.Rig;
                Vector3 at = Ground(r.Pelvis.position), fwd = Ground(r.Pelvis.forward).normalized;
                if (!feet.On)
                {
                    feet.Begin(i < _drawn.Length && _drawn[i] ? _ankleWas[i * 2] : ContactIK.Ankle(r, true), i < _drawn.Length && _drawn[i] ? _ankleWas[i * 2 + 1] : ContactIK.Ankle(r, false));
                    _wrapAt[q] = at; _wrapV[q] = Vector3.zero;
                    if (i < _drawn.Length && _drawn[i]) _wrapAt[q] = Ground(_hipWas[i]);
                }
                // (while the picture is held still, his feet hold too)
                if (dt > 0f) { _wrapV[q] = Vector3.Lerp(_wrapV[q], Vector3.ClampMagnitude((at - _wrapAt[q]) / dt, 8f), 1f - Mathf.Exp(-25f * dt)); _wrapAt[q] = at; }
                Vector3 vel = _wrapV[q];
                // the tackler pushes from behind his hips; the runner's feet are under him
                feet.Tick(r, at - fwd * (tk ? 0.32f : 0.02f), vel, fwd, tk ? 0.17f : 0.14f, tk ? 0.14f : 0.12f, tk ? 0.2f : 0.17f, 1f, dt);
                Joints(r, _j);
                for (int k = 4; k < 8; k++) _limbWas[i * 8 + k] = _j[k + 3].localRotation;
            }
        }
        /// <summary>A tackler who grabbed the runner before he was off the turf himself: he hangs on to whatever he can reach,
        /// a leg first and the waist as he comes up, instead of getting to his feet with his arms in the air.</summary>
        void GrabFromTheTurf(MatchPlayerView[] views)
        {
            if (_grip == null || FallOf(_grip.Tackler) == null) return;
            var k = views[_grip.Tackler].Rig; var c = views[_grip.Runner].Rig;
            Vector3 sh = (k.ArmL.position + k.ArmR.position) * 0.5f, dir = Ground(sh - c.Pelvis.position);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : -Ground(c.Pelvis.forward).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir), waist = Vector3.Lerp(c.Pelvis.position, c.Torso.position, 0.6f);
            Transform thigh = (c.ShinL.position - sh).sqrMagnitude < (c.ShinR.position - sh).sqrMagnitude ? c.ThighL : c.ThighR, knee = thigh == c.ThighL ? c.ShinL : c.ShinR;
            float up = Mathf.InverseLerp(knee.position.y, waist.y, sh.y + 0.1f);
            Vector3 on = up < 0.6f ? Vector3.Lerp(knee.position, thigh.position, up / 0.6f) : Vector3.Lerp(thigh.position, waist, (up - 0.6f) / 0.4f);
            float w = Seg(_grip.T, 0f, 0.15f), round = Mathf.Lerp(0.08f, 0.15f, up);
            bool lSide = Vector3.Dot(k.ArmL.position - k.ArmR.position, side) > 0f;
            for (int s = 0; s < 2; s++)
            {
                float sd = (s == 0) == lSide ? 1f : -1f;
                ContactIK.Arm(k, s == 0, on - dir * round + side * (sd * 0.07f), side * sd + Vector3.down * 0.3f, w);
            }
        }

        readonly Vector3[] _wrapAt = new Vector3[2], _wrapV = new Vector3[2];
        Vector3[] _ankleWas = new Vector3[0];
    }
}
