using System.Collections.Generic;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Makes contact between two men look like contact. The simulation decides who blocks, sheds, tackles and
    /// catches; this runs after the views are drawn each frame and fits the two bodies together: hands solved
    /// onto the other man's body (<see cref="ContactIK"/>), a tackler pulled onto the carrier and falling with
    /// him, linemen leaning into each other at a believable spacing, a rusher's swim / rip / bull-rush hands
    /// working the blocker's arms as he sheds, a receiver's hands on the ball, a defender's hand at the ball in a
    /// contested catch or breakup. Presentation only: nothing here feeds back into the simulation.
    /// </summary>
    public sealed class ContactDirector
    {
        enum Kind { Tackle, Broken, Shed, Swat }
        sealed class Pair { public Kind K; public int A, B; public float T; public int Move; public float Side; public Vector3 Anchor; }

        readonly List<Pair> _pairs = new List<Pair>();
        readonly Dictionary<long, float> _engT = new Dictionary<long, float>();
        readonly HashSet<long> _seen = new HashSet<long>();
        bool[] _wasDown = new bool[0];
        Player[] _wasEng = new Player[0];
        bool _wasFlight;
        int _shedCount;

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        static float Seg(float t, float a, float b) => Ease((t - a) / (b - a));
        static long Key(int a, int b) => ((long)a << 32) | (uint)b;

        /// <summary>A new play (or a change of possession): drop every contact in progress.</summary>
        public void Reset()
        {
            foreach (var v in _forced) if (v != null) v.ForceDown = false;
            _forced.Clear(); _pairs.Clear(); _engT.Clear();
        }

        readonly List<MatchPlayerView> _forced = new List<MatchPlayerView>();

        public void Tick(Match m, MatchPlayerView[] views, Transform ball, float dt)
        {
            int n = m.All.Count;
            if (m.Phase != Phase.Live && m.Phase != Phase.Dead) { if (_pairs.Count > 0 || _forced.Count > 0) Reset(); _wasFlight = false; return; }
            if (_wasDown.Length != n) { _wasDown = new bool[n]; _wasEng = new Player[n]; }
            Detect(m, views, ball);

            // ---- engaged blocks: spacing first (moves the views), then hands
            _seen.Clear();
            for (int i = 0; i < n; i++)
            {
                var man = m.All[i];
                if (man.Eng == null || man.Eng.BlockOn != man || man.B.Down || man.Eng.B.Down) continue;
                int j = m.All.IndexOf(man.Eng);
                if (j < 0) continue;
                long key = Key(j, i);
                _seen.Add(key);
                _engT.TryGetValue(key, out float et);
                et += dt; _engT[key] = et;
                Block(views[j], views[i], et);
            }
            if (_engT.Count > _seen.Count)
            {
                var gone = new List<long>();
                foreach (var k in _engT.Keys) if (!_seen.Contains(k)) gone.Add(k);
                foreach (var k in gone) _engT.Remove(k);
            }

            // ---- timed contacts
            for (int k = _pairs.Count - 1; k >= 0; k--)
            {
                var p = _pairs[k];
                p.T += dt;
                bool done;
                switch (p.K)
                {
                    case Kind.Tackle: done = Tackle(p, views[p.A], views[p.B]); break;
                    case Kind.Broken: done = Broken(p, views[p.A], views[p.B]); break;
                    case Kind.Shed: done = Shed(p, views[p.A], views[p.B]); break;
                    default: done = Swat(p, views[p.A], ball); break;
                }
                if (done) _pairs.RemoveAt(k);
            }

            Catch(m, views, ball);
            foreach (var v in views) if (v != null) v.ApplySkin();

            for (int i = 0; i < n; i++) { _wasDown[i] = m.All[i].B.Down; _wasEng[i] = m.All[i].Eng; }
            _wasFlight = m.Ball.Fl != null;
        }

        bool Busy(int idx) { foreach (var p in _pairs) if (p.A == idx || p.B == idx) return true; return false; }

        void Detect(Match m, MatchPlayerView[] views, Transform ball)
        {
            if (m.Phase != Phase.Live && m.Phase != Phase.Dead) return;
            int n = m.All.Count;
            var holder = m.Ball.Holder;
            for (int i = 0; i < n; i++)
            {
                var p = m.All[i];
                // the carrier just went down: find the man who wrapped him
                if (p.B.Down && !_wasDown[i] && (p == holder || p.B.Carrying) && !Busy(i))
                {
                    int best = -1; float bd = 2.4f;
                    for (int j = 0; j < n; j++)
                    {
                        var d = m.All[j];
                        if (d.Offense == p.Offense || !d.IsAct(Act.Tackle) || Busy(j)) continue;
                        float dd = Vector3.Distance(views[i].transform.position, views[j].transform.position);
                        if (dd < bd) { bd = dd; best = j; }
                    }
                    if (best >= 0) _pairs.Add(new Pair { K = Kind.Tackle, A = best, B = i });
                }
                // a tackler went down but the carrier is still up and just bounced off: a broken tackle
                if (p.B.Down && !_wasDown[i] && holder != null && !holder.B.Down && holder.Offense != p.Offense && holder.Imm > 0.3 && !Busy(i))
                {
                    int h = m.All.IndexOf(holder);
                    if (h >= 0 && Vector3.Distance(views[i].transform.position, views[h].transform.position) < 2.6f)
                        _pairs.Add(new Pair { K = Kind.Broken, A = i, B = h });
                }
                // a rusher just shed his blocker
                var was = _wasEng[i];
                if (was != null && p.Eng == null && p.Shed > 0.5 && !p.Offense && !Busy(i))
                {
                    int bl = m.All.IndexOf(was);
                    if (bl >= 0)
                    {
                        var rv = views[i].Velocity; var bt = views[bl].transform;
                        float side = Mathf.Sign(Vector3.Dot(rv, bt.right) + 0.001f);
                        if (Mathf.Abs(Vector3.Dot(rv, bt.right)) < 0.2f) side = Mathf.Sign(Vector3.Dot(views[i].transform.position - bt.position, bt.right) + 0.001f);
                        _pairs.Add(new Pair { K = Kind.Shed, A = i, B = bl, Move = (_shedCount++ * 7 + i * 3 + bl) % 3, Side = side });
                    }
                }
            }
            // a pass knocked loose at the catch point: the nearest defender's hand is the one that did it
            if (_wasFlight && m.Ball.Fl == null && m.Ball.Loose)
            {
                int best = -1; float bd = 2.4f;
                for (int j = 0; j < n; j++)
                {
                    var d = m.All[j];
                    if (d.Offense || d.B.Down || Busy(j)) continue;
                    float dd = Vector3.Distance(views[j].transform.position + Vector3.up * 1.4f, ball.position);
                    if (dd < bd) { bd = dd; best = j; }
                }
                if (best >= 0) _pairs.Add(new Pair { K = Kind.Swat, A = best, B = -1, Anchor = ball.position });
            }
        }

        // ------------------------------------------------------------ blocking

        /// <summary>Blocker low with inside hands up under the rusher's chest, elbows bent and tight; the rusher's
        /// hands on the blocker's pads. The two lean into each other at a spacing where bent arms reach.</summary>
        static void Block(MatchPlayerView ol, MatchPlayerView dl, float t)
        {
            if (ol == null || dl == null || ol.Rig == null || dl.Rig == null) return;
            float w = Seg(t, 0f, 0.15f);
            Rig(ol, out var o); Rig(dl, out var d);
            // spacing: chests about 0.7 m apart, so bent arms reach and helmets don't meet
            Vector3 ab = dl.transform.position - ol.transform.position; ab.y = 0f;
            float dist = ab.magnitude;
            if (dist > 0.05f)
            {
                Vector3 u = ab / dist;
                float corr = Mathf.Clamp(dist - 0.95f, -0.25f, 0.25f) * w;
                ol.transform.position += u * (corr * 0.5f);
                dl.transform.position -= u * (corr * 0.5f);
            }
            // pad level: the blocker sinks a little lower and leans in more than the rusher
            o.Pelvis.localPosition += Vector3.down * (0.05f * w);
            o.Torso.localRotation = o.Torso.localRotation * Quaternion.Euler(10f * w, 0f, 0f);
            float punchO = Mathf.Max(0f, Mathf.Sin(t * 4.1f)) * 0.08f, punchD = Mathf.Max(0f, Mathf.Sin(t * 3.6f + 1.7f)) * 0.08f;
            Vector3 dChest = ContactIK.Chest(d, 0.42f, 0.16f), oPads = ContactIK.Chest(o, 0.8f, 0.13f);
            Vector3 oF = o.Torso.forward, dF = d.Torso.forward;
            ContactIK.Arm(o, true, dChest + d.Torso.right * 0.10f - oF * punchO, o.Torso.rotation * new Vector3(-0.3f, -1f, -0.25f), w);
            ContactIK.Arm(o, false, dChest - d.Torso.right * 0.10f - oF * punchO, o.Torso.rotation * new Vector3(0.3f, -1f, -0.25f), w);
            ContactIK.Arm(d, true, oPads + o.Torso.right * 0.15f - dF * punchD, d.Torso.rotation * new Vector3(-0.5f, -1f, -0.3f), w);
            ContactIK.Arm(d, false, oPads - o.Torso.right * 0.15f - dF * punchD, d.Torso.rotation * new Vector3(0.5f, -1f, -0.3f), w);
        }

        /// <summary>The rusher beats the block: swim (chop the arm, swing over the shoulder), rip (dip, rip up under the
        /// armpit) or bull rush (shuck him aside by the far shoulder pad). The blocker's near hand gets knocked off and
        /// his other hand reaches for the rusher's back.</summary>
        static bool Shed(Pair p, MatchPlayerView rusher, MatchPlayerView blocker)
        {
            float t = p.T;
            if (t > 0.75f || rusher == null || blocker == null || rusher.Rig == null || blocker.Rig == null) return true;
            Rig(rusher, out var d); Rig(blocker, out var o);
            float s = p.Side;                    // +1: he goes by on the blocker's right
            float rel = 1f - Seg(t, 0.4f, 0.65f);
            Transform oNear = s > 0 ? o.ArmR : o.ArmL, oNearFore = s > 0 ? o.ForearmR : o.ForearmL;
            Transform oFar = s > 0 ? o.ArmL : o.ArmR;
            bool rNearLeft = Vector3.Dot(d.ArmL.position - d.ArmR.position, o.Torso.right) * s > 0f;   // the rusher's arm on the pass side
            Vector3 up = Vector3.up, oF = o.Torso.forward;
            Vector3 dPoleNear = d.Torso.rotation * new Vector3(rNearLeft ? -0.6f : 0.6f, -0.8f, -0.5f), dPoleFar = d.Torso.rotation * new Vector3(rNearLeft ? 0.6f : -0.6f, -0.8f, -0.5f);
            switch (p.Move)
            {
                case 0:   // swim
                {
                    Vector3 chop = oNearFore.position + Vector3.down * 0.15f;
                    Vector3 top = oNear.position + up * 0.38f + oF * 0.05f, behind = oNear.position - oF * 0.32f + up * 0.05f;
                    Vector3 over = Vector3.Lerp(top, behind, Seg(t, 0.2f, 0.45f));
                    ContactIK.Arm(d, rNearLeft, chop, dPoleNear, Seg(t, 0f, 0.1f) * (1f - Seg(t, 0.25f, 0.4f)));
                    ContactIK.Arm(d, !rNearLeft, over, Vector3.Lerp(dPoleFar, up, Seg(t, 0.05f, 0.2f)), Seg(t, 0f, 0.12f) * rel);
                    d.Torso.localRotation = d.Torso.localRotation * Quaternion.Euler(0f, 0f, -12f * s * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.6f)));
                    break;
                }
                case 1:   // rip
                {
                    Vector3 lo = o.Pelvis.position + o.Torso.right * (0.24f * s) + oF * 0.05f, hi = oNear.position + up * 0.32f - oF * 0.15f;
                    Vector3 rip = Vector3.Lerp(lo, hi, Seg(t, 0.05f, 0.3f));
                    ContactIK.Arm(d, rNearLeft, rip, Vector3.Lerp(dPoleNear, d.Torso.rotation * new Vector3(rNearLeft ? -0.6f : 0.6f, -0.6f, -1f), Seg(t, 0.05f, 0.3f)), Seg(t, 0f, 0.1f) * rel);
                    float dip = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.55f));
                    d.Torso.localRotation = d.Torso.localRotation * Quaternion.Euler(14f * dip, -14f * s * dip, -14f * s * dip);
                    break;
                }
                default:  // bull rush and shuck
                {
                    Vector3 farPad = oFar.position + oF * 0.05f;
                    ContactIK.Arm(d, !rNearLeft, farPad, dPoleFar, Seg(t, 0f, 0.1f) * rel);
                    float shove = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.5f));
                    blocker.transform.position += -o.Torso.right * (0.25f * s * shove);
                    o.Root.localRotation = o.Root.localRotation * Quaternion.Euler(-8f * shove, 0f, 14f * s * shove);
                    break;
                }
            }
            // blocker: near hand knocked down to his hip, the other reaches for the rusher's back
            Vector3 hip = o.Pelvis.position + o.Torso.right * (0.35f * s) + Vector3.down * 0.15f;
            ContactIK.Arm(o, s < 0, hip, o.Torso.rotation * new Vector3(s < 0 ? -0.3f : 0.3f, -1f, -0.25f), Seg(t, 0.02f, 0.15f) * (1f - Seg(t, 0.45f, 0.7f)));
            Vector3 back = Vector3.Lerp(d.Pelvis.position, d.Head.position, 0.55f) - d.Torso.forward * 0.16f;
            ContactIK.Arm(o, s > 0, back, o.Torso.rotation * new Vector3(s > 0 ? -0.3f : 0.3f, -1f, -0.25f), Seg(t, 0.15f, 0.3f) * (1f - Seg(t, 0.5f, 0.75f)));
            return false;
        }

        // ------------------------------------------------------------ tackles

        /// <summary>Wrap tackle from any angle: the tackler's near shoulder is pulled onto the carrier's waist, his
        /// body pitched to meet it, both arms wrap the far side, and the two fall the same way together.</summary>
        List<MatchPlayerView> Forced => _forced;

        bool Tackle(Pair p, MatchPlayerView tk, MatchPlayerView car)
        {
            float t = p.T;
            if (tk == null || car == null || tk.Rig == null || car.Rig == null) return true;
            if (t > 1.6f) { tk.ForceDown = false; return true; }
            Rig(tk, out var k); Rig(car, out var c);
            Vector3 toT = tk.transform.position - car.transform.position; toT.y = 0f;
            if (toT.sqrMagnitude < 1e-4f) toT = -car.transform.forward;
            Vector3 dir = toT.normalized;     // carrier -> tackler
            // both fall the way the tackler drives
            Vector3 push = -dir;
            car.OverrideFall(Flat(car.transform.InverseTransformDirection(push)));
            tk.ForceDown = t > 0.06f;
            if (tk.ForceDown && !Forced.Contains(tk)) Forced.Add(tk);
            tk.OverrideFall(new Vector2(0f, 1f));
            float w = Seg(t, 0f, 0.08f) * (1f - Seg(t, 1.0f, 1.4f));
            Vector3 waist = Vector3.Lerp(c.Pelvis.position, c.Torso.position, 0.4f);
            Vector3 contact = waist + dir * 0.19f;
            // pitch him so his shoulder comes down to the carrier's waist (only ever further forward)
            bool leftNear = (k.ArmL.position - waist).sqrMagnitude < (k.ArmR.position - waist).sqrMagnitude;
            Transform sh = leftNear ? k.ArmL : k.ArmR;
            float hs = sh.position.y - tk.transform.position.y, hc = contact.y - tk.transform.position.y;
            float a0 = Mathf.Acos(Mathf.Clamp(hs / 1.45f, -1f, 1f)) * Mathf.Rad2Deg, a1 = Mathf.Acos(Mathf.Clamp(hc / 1.45f, -1f, 1f)) * Mathf.Rad2Deg;
            float extra = Mathf.Clamp(a1 - a0, 0f, 50f) * w;
            if (extra > 0.01f) k.Root.localRotation = k.Root.localRotation * Quaternion.Euler(extra, 0f, 0f);
            Vector3 off = contact - sh.position; off.y = 0f;
            tk.transform.position += Vector3.ClampMagnitude(off, 0.9f) * w;
            // wrap: both hands to the far side of his waist
            Vector3 back = waist - dir * 0.16f + Vector3.up * 0.05f, side = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 h1 = back + side * 0.13f, h2 = back - side * 0.13f;
            bool lFirst = (k.ArmL.position - h1).sqrMagnitude < (k.ArmL.position - h2).sqrMagnitude;
            ContactIK.Arm(k, true, lFirst ? h1 : h2, k.Torso.rotation * new Vector3(-1f, 0.2f, -0.4f), w);
            ContactIK.Arm(k, false, lFirst ? h2 : h1, k.Torso.rotation * new Vector3(1f, 0.2f, -0.4f), w);
            return false;
        }

        /// <summary>Broken tackle: the hit lands, the carrier lurches and keeps his feet; the tackler's hands slide down
        /// his legs and come off as he goes down.</summary>
        static bool Broken(Pair p, MatchPlayerView tk, MatchPlayerView car)
        {
            float t = p.T;
            if (t > 0.6f || tk == null || car == null || tk.Rig == null || car.Rig == null) return true;
            Rig(tk, out var k); Rig(car, out var c);
            float j = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.45f));
            c.Pelvis.localPosition += Vector3.down * (0.08f * j);
            c.Torso.localRotation = c.Torso.localRotation * Quaternion.Euler(12f * j, 0f, -14f * j);
            float slip = Seg(t, 0.05f, 0.4f), w = Seg(t, 0f, 0.06f) * (1f - Seg(t, 0.35f, 0.55f));
            Vector3 l = Vector3.Lerp(Vector3.Lerp(c.ThighL.position, c.ShinL.position, 0.2f), c.ShinL.position + Vector3.down * 0.25f, slip);
            Vector3 r = Vector3.Lerp(Vector3.Lerp(c.ThighR.position, c.ShinR.position, 0.2f), c.ShinR.position + Vector3.down * 0.25f, slip);
            bool lFirst = (k.ArmL.position - l).sqrMagnitude < (k.ArmL.position - r).sqrMagnitude;
            ContactIK.Arm(k, true, lFirst ? l : r, k.Torso.rotation * new Vector3(-1f, 0.2f, -0.4f), w);
            ContactIK.Arm(k, false, lFirst ? r : l, k.Torso.rotation * new Vector3(1f, 0.2f, -0.4f), w);
            return false;
        }

        // ------------------------------------------------------------ the ball

        /// <summary>Hands meet the ball: the target's two hands on it as it arrives and while he secures it; a defender
        /// close by gets the near hand in, a beat behind the ball.</summary>
        void Catch(Match m, MatchPlayerView[] views, Transform ball)
        {
            var f = m.Ball.Fl;
            Player rec = null; float w = 0f;
            if (f != null && f.Tgt != null)
            {
                rec = f.Tgt;
                int ri = m.All.IndexOf(rec);
                if (ri < 0 || views[ri] == null || views[ri].Rig == null) return;
                Rig(views[ri], out var r);
                Vector3 reachPt = Vector3.Lerp(r.Pelvis.position, r.Head.position, 0.8f) + r.Torso.forward * 0.3f;
                float d = Vector3.Distance(reachPt, ball.position);
                w = 1f - Mathf.Clamp01((d - 0.5f) / 1.3f);
                if (w > 0f) Hands(r, ball.position, w);
                Contest(m, views, ri, ball, w);
            }
            else if (m.Ball.Holder != null && m.Ball.Holder.IsAct(Act.Catch))
            {
                int ri = m.All.IndexOf(m.Ball.Holder);
                if (ri < 0 || views[ri] == null || views[ri].Rig == null) return;
                Rig(views[ri], out var r);
                w = Mathf.Clamp01((float)(m.Ball.Holder.ActT / System.Math.Max(0.01, m.Ball.Holder.ActDur)));
                Hands(r, ball.position, w);
            }
        }

        static void Hands(PlayerRig r, Vector3 ball, float w)
        {
            Vector3 side = r.Torso.right;
            ContactIK.Arm(r, true, ball - side * 0.09f, r.Torso.rotation * new Vector3(-1f, -0.4f, -0.4f), w);
            ContactIK.Arm(r, false, ball + side * 0.09f, r.Torso.rotation * new Vector3(1f, -0.4f, -0.4f), w);
        }

        void Contest(Match m, MatchPlayerView[] views, int ri, Transform ball, float w)
        {
            if (w <= 0f) return;
            int best = -1; float bd = 1.8f;
            for (int j = 0; j < m.All.Count; j++)
            {
                var d = m.All[j];
                if (d.Offense || d.B.Down || Busy(j) || views[j] == null) continue;
                float dd = Vector3.Distance(views[j].transform.position, views[ri].transform.position);
                if (dd < bd) { bd = dd; best = j; }
            }
            if (best < 0 || views[best].Rig == null) return;
            Rig(views[best], out var k);
            bool left = (k.ArmL.position - ball.position).sqrMagnitude < (k.ArmR.position - ball.position).sqrMagnitude;
            Vector3 toward = ball.position - k.Torso.position;
            Vector3 late = ball.position - toward.normalized * 0.12f;     // a beat behind the ball
            ContactIK.Arm(k, left, late, k.Torso.rotation * new Vector3(left ? -1f : 1f, -0.3f, -0.5f), w * 0.9f);
        }

        /// <summary>Breakup: the defender's hand goes through the spot where the ball was knocked loose and follows through.</summary>
        static bool Swat(Pair p, MatchPlayerView dv, Transform ball)
        {
            float t = p.T;
            if (t > 0.45f || dv == null || dv.Rig == null) return true;
            Rig(dv, out var k);
            bool left = (k.ArmL.position - p.Anchor).sqrMagnitude < (k.ArmR.position - p.Anchor).sqrMagnitude;
            Vector3 through = p.Anchor + (p.Anchor - k.Torso.position).normalized * 0.2f + Vector3.down * 0.35f;
            Vector3 tgt = Vector3.Lerp(p.Anchor, through, Seg(t, 0f, 0.25f));
            ContactIK.Arm(k, left, tgt, k.Torso.rotation * new Vector3(left ? -1f : 1f, -0.3f, -0.5f), 1f - Seg(t, 0.25f, 0.45f));
            return false;
        }

        // ---- entry points for the editor's contact sheet (Editor/ContactSnapshots), which poses two bodies without a match
        public static void PoseBlock(MatchPlayerView ol, MatchPlayerView dl, float t) => Block(ol, dl, t);
        public static void PoseShed(MatchPlayerView rusher, MatchPlayerView blocker, int move, float side, float t) => Shed(new Pair { K = Kind.Shed, T = t, Move = move, Side = side }, rusher, blocker);
        public bool PoseTackle(MatchPlayerView tk, MatchPlayerView car, float t) => Tackle(new Pair { K = Kind.Tackle, T = t }, tk, car);
        public static void PoseBroken(MatchPlayerView tk, MatchPlayerView car, float t) => Broken(new Pair { K = Kind.Broken, T = t }, tk, car);

        static void Rig(MatchPlayerView v, out PlayerRig r) => r = v.Rig;
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
    }
}
