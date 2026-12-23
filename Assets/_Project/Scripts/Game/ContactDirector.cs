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
    public sealed partial class ContactDirector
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

        /// <summary>What the falling bodies cost, in milliseconds (for the capture test's report).</summary>
        public static float WorstMs, TotalMs; public static int Frames, Slow;

        /// <summary>A new play (or a change of possession): drop every contact in progress.</summary>
        public void Reset()
        {
            foreach (var v in _forced) if (v != null) v.ForceDown = v.ForceUp = false;
            _forced.Clear(); _pairs.Clear(); _engT.Clear();
            ResetBodies();
            Cleared = true;
        }

        /// <summary>No play has run since the bodies were last cleared off the field.</summary>
        public bool Cleared { get; private set; } = true;

        readonly List<MatchPlayerView> _forced = new List<MatchPlayerView>();

        public void Tick(Match m, MatchPlayerView[] views, Transform ball, float dt)
        {
            int n = m.All.Count;
            if (Lingering(m, views))
            {
                // the play-call screen is up over the same field: nobody jumps to his next spot, they finish getting up where they are
                _viewsNow = views;
                NoJumps(views, dt); Bodies(m, views, dt); Record(views);
                foreach (var v in views) if (v != null) v.ApplySkin();
                LieFeet();
                for (int i = 0; i < n; i++) _wasDown[i] = m.All[i].B.Down;
                return;
            }
            if (m.Phase != Phase.Live && m.Phase != Phase.Dead) { if (_pairs.Count > 0 || _forced.Count > 0 || BodiesActive) Reset(); _wasFlight = false; return; }
            Cleared = false;
            if (_wasDown.Length != n) { _wasDown = new bool[n]; _wasEng = new Player[n]; }
            Detect(m, views, ball);
            Feel(m, views, dt);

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
                if (!_engT.TryGetValue(key, out float et)) GameplayLog.Note("block_engaged", views[i].transform, views[j].transform);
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
                    case Kind.Tackle: done = true; break;                 // the falling bodies take it from here (Bodies)
                    case Kind.Broken: done = Broken(p, views[p.A], views[p.B]); break;
                    case Kind.Shed: done = Shed(p, views[p.A], views[p.B]); break;
                    default: done = Swat(p, views[p.A], ball); break;
                }
                if (done) _pairs.RemoveAt(k);
            }

            Catch(m, views, ball);
            StiffArms(m, views);
            Wraps(m, views);
            Jams(m, views);
            foreach (var c in m.All)
            {
                if (c.IsAct(Act.StiffArm)) { if (_stiffNoted.Add(c)) GameplayLog.Note("stiff_arm", views[m.All.IndexOf(c)].transform); }
                else _stiffNoted.Remove(c);
                if (c.IsAct(Act.Slide)) { if (_slideNoted.Add(c)) GameplayLog.Note("qb_slide", views[m.All.IndexOf(c)].transform); }
                else _slideNoted.Remove(c);
                if (c.WrapBy != null) { if (_wrapNoted.Add(c)) GameplayLog.Note("tackle_wrap_drive", views[m.All.IndexOf(c)].transform); }
                else _wrapNoted.Remove(c);
                if (c.Offense && c.IsAct(Act.Jam)) { if (_jamNoted.Add(c)) GameplayLog.Note(c.JamKind == 1 ? "jam_whiff" : c.JamKind == 2 ? "jam_handfight" : "jam_reroute", views[m.All.IndexOf(c)].transform); }
                else _jamNoted.Remove(c);
            }
            _viewsNow = views;
            NoJumps(views, dt);
            double began = Time.realtimeSinceStartupAsDouble;
            Bodies(m, views, dt);
            float cost = (float)(Time.realtimeSinceStartupAsDouble - began) * 1000f;
            TotalMs += cost; Frames++; if (cost > 2f) Slow++; if (cost > WorstMs) WorstMs = cost;
            RememberPoses(views); Record(views);
            foreach (var v in views) if (v != null) v.ApplySkin();
            LieFeet();

            for (int i = 0; i < n; i++) { _wasDown[i] = m.All[i].B.Down; _wasEng[i] = m.All[i].Eng; }
            _wasFlight = m.Ball.Fl != null;
            if (_last.Length != n) _last = new MatchPlayerView[n];
            for (int i = 0; i < n; i++) _last[i] = views[i];
        }

        MatchPlayerView[] _last = new MatchPlayerView[0];

        /// <summary>Between the whistle and the next lineup, with the same men still on the field.</summary>
        bool Lingering(Match m, MatchPlayerView[] views)
        {
            if (m.Phase == Phase.Live || m.Phase == Phase.Dead || m.Phase == Phase.PreSnap || !_whistled || _last.Length != views.Length || _wasDown.Length != views.Length) return false;
            for (int i = 0; i < views.Length; i++) if (views[i] != _last[i]) return false;
            return true;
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
                    int best = -1; float bd = 1.7f;   // only the man who actually wrapped him (a dive out of bounds pairs no one)
                    for (int j = 0; j < n; j++)
                    {
                        var d = m.All[j];
                        if (d.Offense == p.Offense || !d.IsAct(Act.Tackle) || Busy(j)) continue;
                        float dd = Vector3.Distance(views[i].transform.position, views[j].transform.position);
                        if (dd < bd) { bd = dd; best = j; }
                    }
                    if (best >= 0) { _pairs.Add(new Pair { K = Kind.Tackle, A = best, B = i }); GameplayLog.Note("tackle_wrap", views[i].transform); }
                }
                // a tackler went down but the carrier is still up and just bounced off: a broken tackle
                if (p.B.Down && !_wasDown[i] && holder != null && !holder.B.Down && holder.Offense != p.Offense && holder.Imm > 0.3 && !Busy(i))
                {
                    int h = m.All.IndexOf(holder);
                    if (h >= 0 && Vector3.Distance(views[i].transform.position, views[h].transform.position) < 2.6f)
                    { _pairs.Add(new Pair { K = Kind.Broken, A = i, B = h }); GameplayLog.Note("tackle_broken", views[h].transform); }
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
                        int mv = (_shedCount++ * 7 + i * 3 + bl) % 3;
                        _pairs.Add(new Pair { K = Kind.Shed, A = i, B = bl, Move = mv, Side = side });
                        GameplayLog.Note(mv == 0 ? "shed_swim" : mv == 1 ? "shed_rip" : "shed_bull", views[i].transform, views[bl].transform);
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
                if (best >= 0) { _pairs.Add(new Pair { K = Kind.Swat, A = best, B = -1, Anchor = ball.position }); GameplayLog.Note("breakup_swat", views[best].transform); }
            }
        }

        // ------------------------------------------------------------ blocking

        /// <summary>Blocker low with his hips under him, inside hands punching up under the rusher's chest with the
        /// elbows bent and tight; the rusher's hands fighting on the blocker's pads. Both sink into a wide base with the
        /// feet planted (leg IK), lean into each other at a spacing where bent arms reach, and work: the blocker
        /// re-fires his hands and drives, the rusher hand-fights and gets stood up on each punch.</summary>
        static void Block(MatchPlayerView ol, MatchPlayerView dl, float t)
        {
            if (ol == null || dl == null || ol.Rig == null || dl.Rig == null) return;
            float w = Seg(t, 0f, 0.15f);
            Rig(ol, out var o); Rig(dl, out var d);
            Vector3 oaL = ContactIK.Ankle(o, true), oaR = ContactIK.Ankle(o, false), daL = ContactIK.Ankle(d, true), daR = ContactIK.Ankle(d, false);
            Vector3 ab = dl.transform.position - ol.transform.position; ab.y = 0f;
            float dist = ab.magnitude;
            Vector3 u = dist > 0.05f ? ab / dist : ol.transform.forward;
            // punch rhythm: the blocker re-fires his hands (strike, hold, reset), the rusher answers off the beat
            float po = Mathf.Repeat(t * 1.25f, 1f), pd = Mathf.Repeat(t * 1.1f + 0.45f, 1f);
            float strikeO = Seg(po, 0f, 0.18f) * (1f - Seg(po, 0.6f, 0.95f));      // 0 = hands loaded at his chest, 1 = arms locked into the rusher
            float strikeD = Seg(pd, 0f, 0.2f) * (1f - Seg(pd, 0.55f, 0.9f));
            float drive = Mathf.Sin(t * 2.2f) * 0.05f + (strikeO - strikeD) * 0.22f;   // leg drive, and each punch that lands knocks the other man back
            // spacing: about 0.85 m between their feet, so bent arms reach and helmets don't meet
            if (dist > 0.05f)
            {
                float corr = Mathf.Clamp(dist - 0.85f, -0.25f, 0.25f) * w;
                ol.transform.position += u * (corr * 0.5f + drive * w);
                dl.transform.position -= u * (corr * 0.5f - drive * w);
            }
            // pad level: the blocker sits low with his back flat and hips under him; the rusher is lower than standing
            // but gets stood up a little each time a punch lands
            o.Pelvis.localPosition += Vector3.down * (0.17f * w);
            o.Torso.localRotation = o.Torso.localRotation * Quaternion.Euler((20f + 4f * strikeO) * w, 0f, 0f);
            d.Pelvis.localPosition += Vector3.down * ((0.12f - 0.08f * strikeO) * w);
            d.Torso.localRotation = d.Torso.localRotation * Quaternion.Euler((20f - 36f * strikeO) * w, 0f, 0f);
            o.Head.localRotation = o.Head.localRotation * Quaternion.Euler(-18f * w, 0f, 0f);   // eyes up through the numbers
            d.Head.localRotation = d.Head.localRotation * Quaternion.Euler(-14f * w, 0f, 0f);
            ContactIK.Plant(o, oaL, oaR, w);
            ContactIK.Plant(d, daL, daR, w);

            Vector3 oF = o.Torso.forward, dF = d.Torso.forward;
            // blocker: inside hands under the rusher's chest plate, thumbs up, elbows in at his ribs; loaded hands sit
            // at his own chest and strike up and out
            Vector3 dChest = ContactIK.Chest(d, 0.48f, 0.15f) + Vector3.down * 0.04f;
            Vector3 loadO = ContactIK.Chest(o, 0.62f, 0.30f);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Vector3 hit = dChest - d.Torso.right * (0.10f * sd);
                Vector3 load = loadO + o.Torso.right * (0.09f * sd);
                ContactIK.Arm(o, sd < 0, Vector3.Lerp(load, hit, 0.35f + 0.65f * strikeO), o.Torso.rotation * new Vector3(0.25f * sd, -1f, -0.35f), w);
            }
            // rusher: hands on the blocker's pads and fighting for his wrists
            Vector3 oPads = ContactIK.Chest(o, 0.82f, 0.13f);
            Vector3 loadD = ContactIK.Chest(d, 0.66f, 0.30f);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                float lift = sd < 0 ? strikeD : 1f - strikeD;   // one hand up on the pad, the other swiping at the blocker's wrist
                Vector3 pad = oPads - o.Torso.right * (0.16f * sd);
                Vector3 wrist = Vector3.Lerp(o.ForearmL.position, o.ForearmR.position, sd < 0 ? 0.75f : 0.25f) + Vector3.down * 0.05f;
                Vector3 tgt = Vector3.Lerp(Vector3.Lerp(loadD + d.Torso.right * (0.09f * sd), pad, 0.5f + 0.5f * strikeD), wrist, 0.35f * (1f - lift));
                ContactIK.Arm(d, sd < 0, tgt, d.Torso.rotation * new Vector3(0.45f * sd, -1f, -0.3f), w);
            }
        }

        static float ShedLen(int move) => move == 2 ? 1.25f : move == 1 ? 0.95f : 0.8f;

        /// <summary>The rusher beats the block, three different ways, each with its own finish:
        /// swim (chop the near arm down, swing the other over the blocker's shoulder and clear it down past his back),
        /// rip (dip the shoulder, uppercut the inside arm up through the blocker's armpit and flatten to the passer),
        /// bull rush (lock out on the chest, drive him straight back, then shuck him aside by the far pad).
        /// The two bodies are kept apart the whole way, and the blocker reacts: near hand knocked off, the other
        /// grabbing at the rusher's back, shoulders turning to chase.</summary>
        static bool Shed(Pair p, MatchPlayerView rusher, MatchPlayerView blocker)
        {
            float t = p.T, len = ShedLen(p.Move);
            if (t > len || rusher == null || blocker == null || rusher.Rig == null || blocker.Rig == null) return true;
            Rig(rusher, out var d); Rig(blocker, out var o);
            float s = p.Side;                    // +1: he goes by on the blocker's right
            Vector3 up = Vector3.up;
            Vector3 oF0 = blocker.transform.forward; oF0.y = 0f; oF0 = oF0.sqrMagnitude > 1e-4f ? oF0.normalized : Vector3.forward;
            // driven back the way the move started: if he turns to chase, the pair must not be thrown to the other side of him
            if (p.Anchor == Vector3.zero) p.Anchor = oF0; else oF0 = p.Anchor;

            // bull rush: the pair is driven straight back, then the blocker is recovered as he gets shucked
            if (p.Move == 2)
            {
                Vector3 back = -oF0 * (1.1f * Seg(t, 0.05f, 0.7f) * (1f - Seg(t, 0.85f, 1.25f)));
                blocker.transform.position += back; rusher.transform.position += back;
            }
            // never through each other: feet at least 0.72 m apart, and the blocker's helmet out of the rusher's chest
            Vector3 ab = rusher.transform.position - blocker.transform.position; ab.y = 0f;
            float dist = ab.magnitude;
            Vector3 away = dist > 1e-3f ? ab / dist : blocker.transform.right * s;
            if (dist < 0.95f) rusher.transform.position += away * (0.95f - dist);
            Vector3 hc = d.Torso.position - o.Head.position; hc.y = 0f;
            if (hc.magnitude < 0.62f) rusher.transform.position += (hc.sqrMagnitude > 1e-6f ? hc.normalized : away) * (0.62f - hc.magnitude);

            Vector3 daL = ContactIK.Ankle(d, true), daR = ContactIK.Ankle(d, false);
            Vector3 oF = o.Torso.forward;
            float rel = 1f - Seg(t, len - 0.32f, len - 0.08f);   // the hands come off and the arms go back to running
            Transform oNear = s > 0 ? o.ArmR : o.ArmL, oNearFore = s > 0 ? o.ForearmR : o.ForearmL;
            Transform oFar = s > 0 ? o.ArmL : o.ArmR;
            bool rNearLeft = Vector3.Dot(d.ArmL.position - d.ArmR.position, o.Torso.right) * s > 0f;   // the rusher's arm on the pass side
            Vector3 dPoleNear = d.Torso.rotation * new Vector3(rNearLeft ? -0.6f : 0.6f, -0.8f, -0.5f), dPoleFar = d.Torso.rotation * new Vector3(rNearLeft ? 0.6f : -0.6f, -0.8f, -0.5f);
            Vector3 dLoad = ContactIK.Chest(d, 0.65f, 0.28f);
            switch (p.Move)
            {
                case 0:   // swim
                {
                    // near hand chops the blocker's near forearm down
                    Vector3 chop = Vector3.Lerp(oNearFore.position, oNearFore.position + Vector3.down * 0.3f, Seg(t, 0.05f, 0.25f));
                    ContactIK.Arm(d, rNearLeft, chop, dPoleNear, Seg(t, 0f, 0.08f) * (1f - Seg(t, 0.25f, 0.4f)));
                    // far arm: up, over the shoulder, then clears down past his back instead of staying in the air
                    Vector3 top = oNear.position + up * 0.38f + oF * 0.05f, behind = oNear.position - oF * 0.35f + up * 0.05f;
                    Vector3 clear = behind - oF * 0.12f + Vector3.down * 0.6f;
                    Vector3 tgt = t < 0.3f ? Vector3.Lerp(dLoad, top, Seg(t, 0.05f, 0.3f))
                                : t < 0.5f ? Vector3.Lerp(top, behind, Seg(t, 0.3f, 0.5f))
                                : Vector3.Lerp(behind, clear, Seg(t, 0.45f, 0.6f));
                    Vector3 pole = t < 0.5f ? Vector3.Lerp(dPoleFar, up, Seg(t, 0.05f, 0.25f)) : Vector3.Lerp(up, dPoleFar, Seg(t, 0.5f, 0.65f));
                    ContactIK.Arm(d, !rNearLeft, tgt, pole, Seg(t, 0f, 0.1f) * rel);
                    float bump = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.7f));
                    d.Torso.localRotation = d.Torso.localRotation * Quaternion.Euler(6f * bump, -22f * s * bump, -12f * s * bump);
                    break;
                }
                case 1:   // rip
                {
                    // dip the shoulder: hips down, chest low, leaning into the corner (feet stay planted)
                    float dip = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.85f));
                    d.Pelvis.localPosition += Vector3.down * (0.2f * dip);
                    d.Torso.localRotation = d.Torso.localRotation * Quaternion.Euler(32f * dip, -12f * s * dip, -24f * s * dip);
                    ContactIK.Plant(d, daL, daR, dip);
                    // far hand slaps the blocker's near wrist down first
                    ContactIK.Arm(d, !rNearLeft, oNearFore.position + Vector3.down * 0.2f, dPoleFar, Seg(t, 0f, 0.08f) * (1f - Seg(t, 0.2f, 0.35f)));
                    // near arm: cocked low at his own hip, uppercuts up under the blocker's armpit and through past the shoulder
                    Transform rArm = rNearLeft ? d.ArmL : d.ArmR;
                    // (bigger and held longer than before: in game it read as a level arm across the chest)
                    Vector3 lo = rArm.position + Vector3.down * 0.62f + d.Torso.forward * 0.05f;
                    Vector3 pit = oNear.position + Vector3.down * 0.24f - oF * 0.05f, hi = oNear.position + up * 0.5f - oF * 0.32f;
                    Vector3 clearR = rArm.position + Vector3.down * 0.45f - d.Torso.forward * 0.1f;   // then back down to a running arm
                    Vector3 tgt = t < 0.28f ? Vector3.Lerp(lo, pit, Seg(t, 0.08f, 0.28f)) : t < 0.5f ? Vector3.Lerp(pit, hi, Seg(t, 0.28f, 0.5f))
                                : t < 0.62f ? hi : Vector3.Lerp(hi, clearR, Seg(t, 0.62f, 0.8f));
                    Vector3 pole = d.Torso.rotation * new Vector3(rNearLeft ? -0.3f : 0.3f, -1f, 0.2f);   // elbow down and in: an uppercut, not a swing
                    ContactIK.Arm(d, rNearLeft, tgt, pole, Seg(t, 0f, 0.1f) * rel);
                    // the rip lifts the blocker's near arm off him
                    Vector3 lifted = oNear.position + up * 0.1f + o.Torso.right * (0.35f * s) - oF * 0.1f;
                    ContactIK.Arm(o, s < 0, lifted + up * 0.15f, o.Torso.rotation * new Vector3(s < 0 ? -0.6f : 0.6f, -0.5f, -0.5f), Seg(t, 0.28f, 0.45f) * (1f - Seg(t, 0.65f, 0.85f)));
                    break;
                }
                default:  // bull rush, then shuck
                {
                    float lk = Seg(t, 0f, 0.2f);
                    Vector3 chest = ContactIK.Chest(o, 0.7f, 0.14f);
                    float onChest = Seg(t, 0f, 0.08f) * (1f - Seg(t, 0.72f, 0.92f));
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Vector3 hit = chest - o.Torso.right * (0.14f * sd);
                        ContactIK.Arm(d, sd < 0, Vector3.Lerp(dLoad + d.Torso.right * (0.1f * sd), hit, 0.4f + 0.6f * lk), d.Torso.rotation * new Vector3(0.35f * sd, -1f, -0.3f), onChest);
                    }
                    // low and driving, then standing up into the shuck
                    float driveLow = Seg(t, 0f, 0.15f) * (1f - Seg(t, 0.72f, 1.0f));
                    d.Pelvis.localPosition += Vector3.down * (0.12f * driveLow);
                    d.Torso.localRotation = d.Torso.localRotation * Quaternion.Euler(24f * driveLow, 0f, 0f);
                    ContactIK.Plant(d, daL, daR, driveLow);
                    // shuck: the far hand grabs the blocker's far pad and throws him across
                    float shuck = Seg(t, 0.72f, 0.92f);
                    Vector3 farPad = oFar.position + oF * 0.05f - o.Torso.right * (0.3f * s * shuck);
                    ContactIK.Arm(d, !rNearLeft, farPad, dPoleFar, Seg(t, 0.55f, 0.65f) * rel);
                    // the blocker: knocked back on his heels, then turned and thrown aside
                    float heels = Seg(t, 0.05f, 0.3f) * (1f - Seg(t, 0.8f, 1.1f));
                    float thrown = shuck * (1f - Seg(t, 0.95f, 1.25f));
                    // driven back: on his heels, chest up, hips behind him (it read as standing tall before)
                    o.Root.localRotation = o.Root.localRotation * Quaternion.Euler(-16f * heels, -28f * s * thrown, 12f * s * thrown);
                    o.Torso.localRotation = o.Torso.localRotation * Quaternion.Euler(-14f * heels, 0f, 0f);
                    o.Head.localRotation = o.Head.localRotation * Quaternion.Euler(-12f * heels, 0f, 0f);
                    blocker.transform.position += -o.Torso.right * (0.3f * s * thrown);
                    // his hands stay on the rusher's arms, losing
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Transform dFore = sd < 0 ? d.ForearmR : d.ForearmL;   // across: his left hand on the rusher's right arm
                        ContactIK.Arm(o, sd < 0, dFore.position, o.Torso.rotation * new Vector3(0.3f * sd, -1f, -0.3f), Seg(t, 0f, 0.1f) * (1f - Seg(t, 0.55f, 0.75f)));
                    }
                    return false;
                }
            }
            o.Torso.localRotation = o.Torso.localRotation * Quaternion.Euler(0f, 30f * s * Seg(t, 0.2f, 0.6f) * rel, 0f);
            // blocker (swim, rip): near hand knocked down to his hip, the other grabs at the rusher's back, shoulders
            // turning to chase
            Vector3 hip = o.Pelvis.position + o.Torso.right * (0.35f * s) + Vector3.down * 0.15f;
            ContactIK.Arm(o, s < 0, hip, o.Torso.rotation * new Vector3(s < 0 ? -0.3f : 0.3f, -1f, -0.25f), Seg(t, 0.02f, 0.15f) * (1f - Seg(t, 0.45f, 0.7f)) * (p.Move == 1 ? 0f : 1f));
            Vector3 backPt = Vector3.Lerp(d.Pelvis.position, d.Head.position, 0.55f) - d.Torso.forward * 0.16f;
            ContactIK.Arm(o, s > 0, backPt, o.Torso.rotation * new Vector3(s > 0 ? -0.3f : 0.3f, -1f, -0.25f), Seg(t, 0.15f, 0.3f) * (1f - Seg(t, 0.5f, 0.75f)));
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
            if (t > 2.6f) { tk.ForceDown = false; return true; }
            Rig(tk, out var k); Rig(car, out var c);
            Vector3 toT = tk.transform.position - car.transform.position; toT.y = 0f;
            if (toT.sqrMagnitude < 1e-4f) toT = -car.transform.forward;
            Vector3 dir = toT.normalized;     // carrier -> tackler
            // both fall the way the tackler drives
            Vector3 push = -dir;
            car.OverrideFall(Flat(car.transform.InverseTransformDirection(push)));
            tk.ForceDown = t > 0.06f;
            if (tk.ForceDown && !Forced.Contains(tk)) Forced.Add(tk);
            tk.OverrideFall(new Vector2(0.45f, 1f));   // he goes down across the carrier at an angle, not inside him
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
            // once they land, he rolls off to the side and lies on top of the carrier's legs instead of inside him
            float land = Seg(t, 0.25f, 0.55f);
            Vector3 aside = tk.transform.right; aside.y = 0f; aside = aside.sqrMagnitude > 1e-4f ? aside.normalized : Vector3.right;
            // the pull onto him fades once they're down, but he stays lying beside and across him until he gets up
            float hold = land * (1f - Seg(t, 2.2f, 2.6f));
            tk.transform.position += Vector3.ClampMagnitude(off, 0.9f) * w + (aside * 0.52f + Vector3.up * 0.09f) * hold;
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
            if (t > 1.2f || tk == null || car == null || tk.Rig == null || car.Rig == null) return true;
            Rig(tk, out var k); Rig(car, out var c);
            // keep the tackler out of the carrier's path: never closer than 0.62 m to either side of his line
            Vector3 cf = car.transform.forward; cf.y = 0f; cf = cf.sqrMagnitude > 1e-4f ? cf.normalized : Vector3.forward;
            Vector3 cr = Vector3.Cross(Vector3.up, cf), rp = tk.transform.position - car.transform.position;
            float lat = Vector3.Dot(rp, cr), along = Vector3.Dot(rp, cf);
            if (Mathf.Abs(lat) < 0.62f && along > -1.4f && along < 1.0f)
                tk.transform.position += cr * ((lat >= 0f ? 1f : -1f) * (0.62f - Mathf.Abs(lat)) * (1f - Seg(t, 0.9f, 1.2f)));
            if (t > 0.6f) return false;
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
        object _handsNoted, _contestNoted;
        readonly HashSet<Player> _stiffNoted = new HashSet<Player>(), _slideNoted = new HashSet<Player>(), _wrapNoted = new HashSet<Player>(), _jamNoted = new HashSet<Player>();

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
                bool contested = Contest(m, views, ri, ball, w);
                if (w > 0.6f && !contested && _handsNoted != f) { _handsNoted = f; GameplayLog.Note("catch_hands", views[ri].transform); }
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

        bool Contest(Match m, MatchPlayerView[] views, int ri, Transform ball, float w)
        {
            if (w <= 0f) return false;
            int best = -1; float bd = 1.8f;
            for (int j = 0; j < m.All.Count; j++)
            {
                var d = m.All[j];
                if (d.Offense || d.B.Down || Busy(j) || views[j] == null) continue;
                float dd = Vector3.Distance(views[j].transform.position, views[ri].transform.position);
                if (dd < bd) { bd = dd; best = j; }
            }
            if (best < 0 || views[best].Rig == null) return false;
            if (w > 0.6f && _contestNoted != m.Ball.Fl) { _contestNoted = m.Ball.Fl; GameplayLog.Note("catch_contested", views[ri].transform); }
            Rig(views[best], out var k);
            bool left = (k.ArmL.position - ball.position).sqrMagnitude < (k.ArmR.position - ball.position).sqrMagnitude;
            Vector3 toward = ball.position - k.Torso.position;
            Vector3 late = ball.position - toward.normalized * 0.12f;     // a beat behind the ball
            ContactIK.Arm(k, left, late, k.Torso.rotation * new Vector3(left ? -1f : 1f, -0.3f, -0.5f), w * 0.9f);
            return true;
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

        /// <summary>Stiff arm: the carrier's arm on the tackler's side shoots out, locks and lands on the tackler's
        /// helmet / shoulder pad if he is in reach, snapping his head back; otherwise it punches out into space.</summary>
        static void StiffArms(Match m, MatchPlayerView[] views)
        {
            for (int i = 0; i < m.All.Count; i++)
            {
                var c = m.All[i];
                if (!c.IsAct(Act.StiffArm) || c.B.Down || views[i] == null || views[i].Rig == null) continue;
                float u = 1f - (float)(c.ActT / c.ActDur);
                float w = Seg(u, 0f, 0.15f) * (1f - Seg(u, 0.75f, 1f));
                Rig(views[i], out var r);
                bool right = c.ActDir >= 0;
                int best = -1; float bd = 1.6f;
                for (int j = 0; j < m.All.Count; j++)
                {
                    var d = m.All[j];
                    if (d.Offense == c.Offense || d.B.Down || views[j] == null) continue;
                    float dd = Vector3.Distance(views[i].transform.position, views[j].transform.position);
                    if (dd < bd) { bd = dd; best = j; }
                }
                Transform sh = right ? r.ArmR : r.ArmL;
                Vector3 side = r.Torso.right * (right ? 1f : -1f);
                Vector3 tgt = sh.position + (side * 0.55f + r.Torso.forward * 0.25f).normalized * 0.56f + Vector3.down * 0.05f;
                if (best >= 0)
                {
                    var dr = views[best].Rig;
                    Vector3 pad = Vector3.Lerp(dr.Head.position, right ? dr.ArmL.position : dr.ArmR.position, 0.5f);
                    if ((pad - sh.position).magnitude < 0.62f)
                    {
                        tgt = pad;
                        float jolt = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / 0.6f)) * w;
                        dr.Head.localRotation = dr.Head.localRotation * Quaternion.Euler(-28f * jolt, 0f, 0f);
                        dr.Torso.localRotation = dr.Torso.localRotation * Quaternion.Euler(-12f * jolt, 0f, 0f);
                    }
                }
                // lean into it: the shoulder drops toward the arm, the off shoulder comes forward
                r.Torso.localRotation = r.Torso.localRotation * Quaternion.Euler(6f * w, (right ? 14f : -14f) * w, (right ? -10f : 10f) * w);
                ContactIK.Arm(r, !right, tgt, r.Torso.rotation * new Vector3(right ? 1f : -1f, -0.4f, -0.6f), w);
            }
        }


        // ------------------------------------------------------------ wrap and drive, press jam (Dec 16)

        /// <summary>Wrap-and-drive: the tackler's arms locked around the runner's waist, his shoulder in the hip and his
        /// body pitched into him; the runner low and leaning, legs still churning, the free hand shoving at the tackler's
        /// shoulder pad. The pair is pulled to a believable spacing so nobody stands inside anybody.</summary>
        static void Wraps(Match m, MatchPlayerView[] views)
        {
            for (int i = 0; i < m.All.Count; i++)
            {
                var car = m.All[i];
                var tk = car.WrapBy;
                if (tk == null || car.B.Down || views[i] == null || views[i].Rig == null) continue;
                int j = m.All.IndexOf(tk);
                if (j < 0 || views[j] == null || views[j].Rig == null) continue;
                PoseWrap(views[j], views[i], (float)(car.WrapT / System.Math.Max(0.05, car.WrapDur)));
            }
        }

        static void PoseWrap(MatchPlayerView tkv, MatchPlayerView carv, float u)
        {
            Rig(tkv, out var k); Rig(carv, out var c);
            float w = Seg(u, 0f, 0.25f);
            Vector3 cf = carv.transform.forward; cf.y = 0f; cf = cf.sqrMagnitude > 1e-4f ? cf.normalized : Vector3.forward;
            Vector3 cr = Vector3.Cross(Vector3.up, cf);
            Vector3 rel = tkv.transform.position - carv.transform.position; rel.y = 0f;
            float sgn = Vector3.Dot(rel, cr) >= 0f ? 1f : -1f;          // the side of the runner he hit
            float ahead = Mathf.Clamp(Vector3.Dot(rel, cf), -0.3f, 0.3f);
            // his shoulder in the runner's hip, head across the side, body beside (not in front of) the runner so the
            // runner's driving legs clear him: about 0.56 m out to the side, a little ahead or behind where he hit
            Vector3 want = carv.transform.position + cr * (0.56f * sgn) + cf * ahead;
            tkv.transform.position = Vector3.Lerp(tkv.transform.position, want, w);
            Vector3 waist = Vector3.Lerp(c.Pelvis.position, c.Torso.position, 0.35f);
            Vector3 look = waist - tkv.transform.position; look.y = 0f;
            if (look.sqrMagnitude > 1e-4f) tkv.transform.rotation = Quaternion.Slerp(tkv.transform.rotation, Quaternion.LookRotation(look.normalized), w);
            Vector3 dir = look.sqrMagnitude > 1e-4f ? -look.normalized : cr * sgn;   // runner -> tackler
            // the runner: low pad level, leaning into the drive, legs still churning
            float churn = Mathf.Sin(Time.time * 15f) * 4f;
            c.Pelvis.localPosition += Vector3.down * (0.06f * w);
            c.Torso.localRotation = c.Torso.localRotation * Quaternion.Euler((14f + churn) * w, 10f * sgn * w, 0f);
            // the tackler (driving block posture): chest up into him, sinking a little as he's dragged
            k.Torso.localRotation = k.Torso.localRotation * Quaternion.Euler((2f + 6f * u) * w, 0f, 0f);
            k.Pelvis.localPosition += Vector3.down * (0.05f * u * w);
            // both arms locked round the far side of the waist
            Vector3 back = waist - dir * 0.06f + Vector3.down * 0.02f, side = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 h1 = back + side * 0.2f, h2 = back - side * 0.2f;   // one hand round the belly, one round the small of his back
            bool lFirst = (k.ArmL.position - h1).sqrMagnitude < (k.ArmL.position - h2).sqrMagnitude;
            ContactIK.Arm(k, true, lFirst ? h1 : h2, k.Torso.rotation * new Vector3(-1f, -0.2f, -0.4f), w);
            ContactIK.Arm(k, false, lFirst ? h2 : h1, k.Torso.rotation * new Vector3(1f, -0.2f, -0.4f), w);
            // the runner's free hand (the one on the tackler's side, if it isn't carrying the ball) shoves at his shoulder pad
            if (sgn < 0f)
            {
                Vector3 pad = Vector3.Lerp(k.ArmL.position, k.ArmR.position, 0.5f) + Vector3.up * 0.06f;
                ContactIK.Arm(c, true, pad, c.Torso.rotation * new Vector3(-1f, -0.4f, -0.5f), w * 0.85f);
            }
        }

        /// <summary>Press jam at the line. The corner's two hands punch into the receiver's chest plate (or into air on a
        /// whiff); the receiver answers with his release: a club-and-swim through a hand fight, a jolt back then a rip
        /// around when he's jammed, a dip of the shoulder and gone when the corner whiffs. Bodies held apart a pad's width.</summary>
        static void Jams(Match m, MatchPlayerView[] views)
        {
            for (int i = 0; i < m.All.Count; i++)
            {
                var w = m.All[i];
                if (!w.Offense || !w.IsAct(Act.Jam) || w.B.Down || views[i] == null || views[i].Rig == null) continue;
                var c = w.JamBy;
                if (c == null) continue;
                int j = m.All.IndexOf(c);
                if (j < 0 || views[j] == null || views[j].Rig == null) continue;
                float u = 1f - (float)(w.ActT / System.Math.Max(0.01, w.ActDur));
                PoseJam(views[i], views[j], w.JamKind, w.JamSide, u);
            }
        }

        public static void PoseJam(MatchPlayerView wv, MatchPlayerView cv, int kind, int sideX, float u)
        {
            Rig(wv, out var r); Rig(cv, out var d);
            Vector3 ab = cv.transform.position - wv.transform.position; ab.y = 0f;
            float dist = ab.magnitude;
            Vector3 fw = dist > 1e-3f ? ab / dist : wv.transform.forward;          // receiver -> corner
            float on = Seg(u, 0f, 0.1f) * (1f - Seg(u, 0.85f, 1f));
            // hands on: about 0.78 m between them (bent arms reach the chest plate, pads never overlap). On a whiff they
            // only have to stay out of each other as he goes by.
            float want = kind == 1 ? Mathf.Max(dist, 0.85f) : 0.78f;
            if (dist > 1e-3f && Mathf.Abs(dist - want) > 0.01f)
            {
                float corr = (dist - want) * (kind == 1 ? 1f : on);
                cv.transform.position -= fw * (corr * 0.5f); wv.transform.position += fw * (corr * 0.5f);
                ab = cv.transform.position - wv.transform.position; ab.y = 0f; dist = ab.magnitude;
                if (dist > 1e-3f) fw = ab / dist;
            }
            // release side in the receiver's own frame (+1 his right)
            Vector3 right = Vector3.Cross(Vector3.up, fw).normalized;
            float s = Mathf.Sign(Vector3.Dot(new Vector3(sideX, 0f, 0f), right) + 1e-4f);
            Vector3 wChest = ContactIK.Chest(r, 0.55f, 0.16f), cChest = ContactIK.Chest(d, 0.55f, 0.16f);
            // ---- the corner: punch with both hands, thumbs up, elbows in
            float punch = kind == 1 ? Seg(u, 0.05f, 0.35f) : kind == 2 ? 0.55f + 0.45f * Mathf.Sin(u * 18f) : Seg(u, 0.05f, 0.22f);
            float lock3 = kind == 3 ? 1f - Seg(u, 0.32f, 0.5f) : 1f;     // jammed: he locks out, then the receiver rips his arms off
            Vector3 loadC = ContactIK.Chest(d, 0.62f, 0.3f);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                // on a whiff the punch goes to where the receiver was, ending in air past his shoulder
                Vector3 hit = kind == 1 ? wChest - right * (0.35f * s) + fw * 0.1f + d.Torso.right * (0.1f * sd) : wChest + r.Torso.right * (0.11f * sd);
                ContactIK.Arm(d, sd < 0, Vector3.Lerp(loadC + d.Torso.right * (0.09f * sd), hit, punch), d.Torso.rotation * new Vector3(0.25f * sd, -1f, -0.35f), on * lock3);
            }
            d.Pelvis.localPosition += Vector3.down * (0.1f * on);
            d.Torso.localRotation = d.Torso.localRotation * Quaternion.Euler(14f * on + (kind == 1 ? 18f * punch * on : 0f), kind == 1 ? -20f * s * punch * on : 0f, 0f);
            // ---- the receiver. He releases to his right when s > 0, so the corner ends up on his left: his left arm is
            // the inside (rip) arm and the corner's right shoulder (on the receiver's left, since they face each other)
            // is the one he rips under and past; his right hand clubs the corner's left forearm (on his right) away.
            bool relRight = s > 0;
            Transform cShoulder = relRight ? d.ArmR : d.ArmL;
            Transform cFore = relRight ? d.ForearmL : d.ForearmR;
            Vector3 ripPole = r.Torso.rotation * new Vector3(relRight ? -0.4f : 0.4f, -1f, 0.1f);   // elbow down and in: an uppercut
            switch (kind)
            {
                case 1:
                {
                    // whiff: a jab step, the shoulder dips under the punch and the inside arm rips up past the corner
                    float dip = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / 0.8f)) * on;
                    r.Pelvis.localPosition += Vector3.down * (0.1f * dip);
                    r.Torso.localRotation = r.Torso.localRotation * Quaternion.Euler(24f * dip, 0f, -16f * s * dip);
                    Rip(r, relRight, cShoulder, fw, ripPole, u, 0.1f, 0.65f, on);
                    break;
                }
                case 2:
                {
                    // hand fight: chopping his feet, hands swiping the corner's wrists down, one then the other
                    float a = 0.5f + 0.5f * Mathf.Sin(u * 20f);
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Transform fore = sd < 0 ? d.ForearmR : d.ForearmL;     // facing each other: his left hand meets the corner's right wrist
                        float hand = sd < 0 ? a : 1f - a;
                        Vector3 t = Vector3.Lerp(fore.position + Vector3.up * 0.05f, fore.position + Vector3.down * 0.25f, hand);
                        ContactIK.Arm(r, sd < 0, t, r.Torso.rotation * new Vector3(0.3f * sd, -1f, -0.3f), on);
                    }
                    r.Torso.localRotation = r.Torso.localRotation * Quaternion.Euler(10f * on, 12f * s * Mathf.Sin(u * 9f) * on, 0f);
                    break;
                }
                default:
                {
                    // jammed: the punch lands and snaps him back, then he clubs the near arm away and rips around
                    float jolt = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / 0.34f)) * on;
                    r.Torso.localRotation = r.Torso.localRotation * Quaternion.Euler(-16f * jolt, 0f, 0f);
                    r.Head.localRotation = r.Head.localRotation * Quaternion.Euler(-14f * jolt, 0f, 0f);
                    float club = Seg(u, 0.3f, 0.45f) * (1f - Seg(u, 0.55f, 0.7f));
                    ContactIK.Arm(r, !relRight, cFore.position + Vector3.down * 0.22f + right * (0.15f * s), r.Torso.rotation * new Vector3(relRight ? 0.4f : -0.4f, -1f, -0.3f), club * on);
                    Rip(r, relRight, cShoulder, fw, ripPole, u, 0.42f, 0.85f, on);
                    float rip = Seg(u, 0.42f, 0.85f);
                    r.Torso.localRotation = r.Torso.localRotation * Quaternion.Euler(18f * rip * on, -14f * s * rip * on, -10f * s * rip * on);
                    break;
                }
            }
        }

        /// <summary>The rip: the inside arm cocked low at his hip, driven up under the corner's armpit and through past
        /// the shoulder, fist finishing near his own face level beyond the corner (never straight up in the air).</summary>
        static void Rip(PlayerRig r, bool leftArm, Transform cShoulder, Vector3 fw, Vector3 pole, float u, float t0, float t1, float on)
        {
            Transform arm = leftArm ? r.ArmL : r.ArmR;
            Vector3 lo = arm.position + Vector3.down * 0.45f + fw * 0.05f;
            Vector3 pit = cShoulder.position + Vector3.down * 0.32f - fw * 0.05f;
            Vector3 past = cShoulder.position + Vector3.down * 0.18f + fw * 0.3f;   // through, under his arm, not over the top
            float k = Seg(u, t0, t1);
            Vector3 tgt = k < 0.65f ? Vector3.Lerp(lo, pit, k / 0.65f) : Vector3.Lerp(pit, past, (k - 0.65f) / 0.35f);
            // keep the fist below his own shoulder line: a rip, never a swim over the head
            float cap = arm.position.y - 0.12f;
            if (tgt.y > cap) tgt.y = cap;
            ContactIK.Arm(r, leftArm, tgt, pole, Seg(u, t0 - 0.08f, t0 + 0.05f) * (1f - Seg(u, 0.9f, 1f)) * on);
        }

        public static void PoseWrapPair(MatchPlayerView tk, MatchPlayerView car, float u) => PoseWrap(tk, car, u);

        // ---- entry points for the editor's contact sheet (Editor/ContactSnapshots), which poses two bodies without a match
        public static void PoseBlock(MatchPlayerView ol, MatchPlayerView dl, float t) => Block(ol, dl, t);
        public static void PoseShed(MatchPlayerView rusher, MatchPlayerView blocker, int move, float side, float t) => Shed(new Pair { K = Kind.Shed, T = t, Move = move, Side = side }, rusher, blocker);
        public bool PoseTackle(MatchPlayerView tk, MatchPlayerView car, float t) => Tackle(new Pair { K = Kind.Tackle, T = t }, tk, car);
        public static void PoseBroken(MatchPlayerView tk, MatchPlayerView car, float t) => Broken(new Pair { K = Kind.Broken, T = t }, tk, car);

        static void Rig(MatchPlayerView v, out PlayerRig r) => r = v.Rig;
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
    }
}
