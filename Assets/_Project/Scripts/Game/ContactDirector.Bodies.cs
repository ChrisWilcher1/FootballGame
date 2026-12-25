using System.Collections.Generic;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using UnityEngine;
using Pose = FootballGame.Presentation.Players.Pose;

namespace FootballGame.Game
{
    /// <summary>
    /// Weight and momentum in contact (Dec 21, Chris: "make this more real as far as the tackling and the players
    /// running into each other"). A man knocked off his feet becomes a <see cref="FallingBody"/>, started with the speed
    /// both men really had, so no two tackles fall alike; tacklers hang on as they go down; men arriving late pile on;
    /// a bump knocks a man's shoulders around; pursuers step over bodies on the turf and run it out after the whistle.
    /// The match decides who is tackled, where and when. This only draws it, and never writes anything back.
    /// </summary>
    public sealed partial class ContactDirector
    {
        sealed class Fall
        {
            public int I; public FallingBody Body; public float T, UpT = -1f; public bool Tackler, Dove, OnBack;
            // getting up: from the body's last pose into the animator's
            public Vector3 Offset; public float Yaw, Turn;
            public Vector3 Pelvis; public readonly Quaternion[] Rot = new Quaternion[11];
        }

        readonly BodyWorld _world = new BodyWorld();
        readonly List<Fall> _falls = new List<Fall>();
        readonly Stack<FallingBody> _pool = new Stack<FallingBody>();
        FallingBody[] _stand = new FallingBody[0];
        Vector3[] _vel = new Vector3[0];         // speed of each man on the last tick he was on his feet
        Vector3[] _lean = new Vector3[0], _leanV = new Vector3[0];   // how far his shoulders are knocked off balance (world, radians-ish) and how fast
        float[] _lift = new float[0];
        bool _whistled;

        /// <summary>A body hit the turf (0..1 how hard): for the thud.</summary>
        public System.Action<float> OnLand;
        /// <summary>Off: every fall is the old animation (kept for side-by-side comparison).</summary>
        public static bool Physical = true;

        bool BodiesActive => _falls.Count > 0 || _whistled;

        void ResetBodies()
        {
            for (int i = 0; i < _drawn.Length; i++) _drawn[i] = false;
            foreach (var f in _falls) _pool.Push(f.Body);
            _falls.Clear(); _world.Clear(); _blow.On = false; _whistled = false;
            for (int i = 0; i < _rawOn.Length; i++) { _rawOn[i] = false; _absorb[i] = Vector3.zero; }
            for (int i = 0; i < _lean.Length; i++) { _lean[i] = _leanV[i] = Vector3.zero; _lift[i] = 0f; }
            foreach (var v in _coasting) if (v != null) v.StopCoast();
            _coasting.Clear();
        }

        readonly List<MatchPlayerView> _coasting = new List<MatchPlayerView>();

        /// <summary>He's on the turf or still getting up off it.</summary>
        public bool OnTurf(int i) => FallOf(i) != null;

        Fall FallOf(int i) { foreach (var f in _falls) if (f.I == i) return f; return null; }

        static float Mass(Player p) => 95f * Mathf.Clamp((float)p.A.Weight, 0.7f, 1.6f);

        // ------------------------------------------------------------ no teleports

        Vector3[] _rawAt = new Vector3[0], _absorb = new Vector3[0]; bool[] _rawOn = new bool[0];

        /// <summary>Contact poses start, end and hand over to each other at different spots. Whatever a man would have jumped in
        /// one frame is held back and eased in over a quarter second instead, so nobody ever pops across the grass.</summary>
        void NoJumps(MatchPlayerView[] views, float dt)
        {
            Limbs(views, dt);
            if (_rawAt.Length != views.Length) { _rawAt = new Vector3[views.Length]; _absorb = new Vector3[views.Length]; _rawOn = new bool[views.Length]; }
            if (dt <= 0f)
            {
                // the picture is held still (coach cam, an audible): what is still being eased in stays where it was
                for (int i = 0; i < views.Length; i++) if (_rawOn[i] && views[i] != null && !views[i].Puppet && FallOf(i) == null) views[i].transform.position += _absorb[i];
                return;
            }
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                if (v == null || v.Puppet || FallOf(i) != null) { _rawOn[i] = false; _absorb[i] = Vector3.zero; continue; }
                Vector3 at = v.transform.position;
                if (_rawOn[i])
                {
                    Vector3 step = at - _rawAt[i]; step.y = 0f;
                    Vector3 extra = step - (v.Coasting ? v.CoastVel : v.Velocity) * dt;
                    float most = 0.03f + 3f * dt, m = extra.magnitude;
                    if (m > most && m < 3f) _absorb[i] -= extra * ((m - most) / m);
                }
                _rawAt[i] = at; _rawOn[i] = true;
                _absorb[i] *= Mathf.Exp(-9f * dt);
                if (_absorb[i].sqrMagnitude > 1e-6f) v.transform.position = at + _absorb[i];
            }
        }

        Quaternion[] _limbWas = new Quaternion[0], _hipsWas = new Quaternion[0], _chestWas = new Quaternion[0]; float[] _hipYWas = new float[0];

        /// <summary>An arm or a leg takes a moment to get anywhere: poses that switch hands from one job to another sweep instead of snapping.</summary>
        void Limbs(MatchPlayerView[] views, float dt)
        {
            if (_limbWas.Length != views.Length * 8) { _hipsWas = new Quaternion[views.Length]; _chestWas = new Quaternion[views.Length]; _hipYWas = new float[views.Length]; _limbWas = new Quaternion[views.Length * 8]; for (int i = 0; i < _limbWas.Length; i++) _limbWas[i] = Quaternion.identity; }
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                if (v == null || v.Rig == null) continue;
                bool on = i < _rawOn.Length && _rawOn[i] && !v.Puppet;
                Joints(v.Rig, _j);
                // nor does he face about in one frame (his spin move, the quickest turn he has, peaks near 1200 a second)
                if (on) _j[0].rotation = Quaternion.RotateTowards(_hipsWas[i], _j[0].rotation, 1400f * dt);
                _hipsWas[i] = _j[0].rotation;
                // letting go of a block, a man straightens up over a few frames, he doesn't spring upright in one
                bool held = false;
                if (on)
                {
                    Vector3 hip = _j[0].position; float wantY = hip.y; hip.y = Mathf.MoveTowards(_hipYWas[i], hip.y, 2.6f * dt); _j[0].position = hip; held = wantY - hip.y > 0.01f;
                    _j[1].localRotation = Quaternion.RotateTowards(_chestWas[i], _j[1].localRotation, 420f * dt);
                }
                _hipYWas[i] = _j[0].position.y; _chestWas[i] = _j[1].localRotation;
                for (int k = 0; k < 8; k++)
                {
                    var t = _j[k + 3];   // arms, then legs (a full sprint swings a leg at about 900 a second)
                    if (on) t.localRotation = Quaternion.RotateTowards(_limbWas[i * 8 + k], t.localRotation, (k < 4 ? 1300f : 1700f) * dt);
                    _limbWas[i * 8 + k] = t.localRotation;
                }
                if (held) OnTop(v.Rig);   // his legs are already straight and his hips are still coming up: feet on the grass, not in it
            }
        }

        // ------------------------------------------------------------ bumps

        /// <summary>Two men run into each other: the speed the collision took from him goes into his shoulders, which are
        /// knocked the way he was shoved, then come back over his feet. Run before the contact poses, which build on it.</summary>
        void Feel(Match m, MatchPlayerView[] views, float dt)
        {
            int n = m.All.Count;
            if (_vel.Length != n) { _vel = new Vector3[n]; _lean = new Vector3[n]; _leanV = new Vector3[n]; _lift = new float[n]; _stand = new FallingBody[n]; }
            if (!Physical) return;   // (dt 0, the picture held still: the lean he has stays on)
            for (int i = 0; i < n; i++)
            {
                var p = m.All[i]; var v = views[i];
                if (v == null || v.Rig == null) continue;
                Vector3 now = v.Velocity, dv = now - _vel[i];
                if (!p.B.Down && m.Phase == Phase.Live && dv.sqrMagnitude > 0.5f && p.Eng == null)
                {
                    int by = Nearest(m, views, i, 1.35f);
                    // his own cuts, jukes and lunges change his speed too: only what another man did to him counts
                    if (by >= 0 && !p.Lunge && !p.IsAct(Act.Juke) && !p.IsAct(Act.Spin))
                    {
                        Vector3 from = v.transform.position - views[by].transform.position; from.y = 0f;
                        float shove = Vector3.Dot(dv, from.normalized);
                        if (shove > 0.5f)
                        {
                            _leanV[i] += from.normalized * Mathf.Min(shove * 2.2f, 7.5f);
                            if (shove > 2f) GameplayLog.Note("bump", v.transform);
                        }
                    }
                }
                if (!p.B.Down) _vel[i] = m.Phase == Phase.Live ? now : _vel[i];
                // a damped spring: about half a second to get his shoulders back
                _leanV[i] += (-85f * _lean[i] - 10f * _leanV[i]) * Mathf.Min(dt, 0.033f);
                _lean[i] = Vector3.ClampMagnitude(_lean[i] + _leanV[i] * Mathf.Min(dt, 0.033f), 0.5f);
                if (p.B.Down || v.Puppet || FallOf(i) != null) { _lean[i] = _leanV[i] = Vector3.zero; continue; }
                if (_lean[i].sqrMagnitude > 1e-5f)
                {
                    var r = v.Rig; float a = _lean[i].magnitude; Vector3 axis = Vector3.Cross(Vector3.up, _lean[i] / a);
                    Vector3 aL = ContactIK.Ankle(r, true), aR = ContactIK.Ankle(r, false);
                    r.Pelvis.position += _lean[i] * 0.16f + Vector3.down * (a * 0.12f);
                    r.Pelvis.rotation = Quaternion.AngleAxis(a * 26f, axis) * r.Pelvis.rotation;
                    r.Torso.rotation = Quaternion.AngleAxis(a * 46f, axis) * r.Torso.rotation;
                    r.Head.rotation = Quaternion.AngleAxis(-a * 30f, axis) * r.Head.rotation;   // the eyes stay level; the head lags the blow
                    ContactIK.Plant(r, aL, aR, 0.7f);
                }
            }
            Shoulders(m, views);
        }

        static int Nearest(Match m, MatchPlayerView[] views, int i, float within)
        {
            int best = -1; float bd = within * within;
            for (int j = 0; j < m.All.Count; j++)
            {
                if (j == i || m.All[j].B.Down || views[j] == null) continue;
                float d = (views[j].transform.position - views[i].transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = j; }
            }
            return best;
        }

        /// <summary>Opponents running side by side lean on each other: near shoulder in, forearm up against the other man.</summary>
        void Shoulders(Match m, MatchPlayerView[] views)
        {
            if (m.Phase != Phase.Live) return;
            for (int i = 0; i < m.All.Count; i++)
            {
                var p = m.All[i]; var v = views[i];
                if (v == null || v.Rig == null || p.B.Down || p.Eng != null || p.WrapBy != null || p.Wrapping != null || p.Lunge || v.CurrentPose != Pose.Normal || v.Velocity.magnitude < 2f || Busy(i)) continue;
                int j = Nearest(m, views, i, 1.05f);
                if (j < 0 || m.All[j].Offense == p.Offense || m.All[j].Eng != null) continue;
                Vector3 to = views[j].transform.position - v.transform.position; to.y = 0f; float d = to.magnitude;
                if (d < 1e-3f) continue;
                var r = v.Rig; float side = Vector3.Dot(to / d, v.transform.right);
                if (Mathf.Abs(side) < 0.5f) continue;
                float w = Seg(1.05f - d, 0f, 0.3f); bool left = side < 0f;
                r.Torso.localRotation = r.Torso.localRotation * Quaternion.Euler(0f, 0f, -side * 9f * w);
                if (!left && p == m.Ball.Holder) continue;   // that arm has the ball
                Transform sh = left ? views[j].Rig.ArmR : views[j].Rig.ArmL;
                ContactIK.Arm(r, left, sh.position + Vector3.down * 0.2f - to / d * 0.1f, r.Torso.rotation * new Vector3(left ? -0.5f : 0.5f, -1f, -0.4f), w * 0.75f);
            }
        }

        // ------------------------------------------------------------ falls

        void Bodies(Match m, MatchPlayerView[] views, float dt)
        {
            if (!Physical) return;
            _dt = dt;
            int n = m.All.Count;
            Player carrier = m.Ball.Holder;
            for (int i = 0; i < n; i++)
            {
                var p = m.All[i];
                if (!p.B.Down || _wasDown[i] || views[i] == null || views[i].Rig == null || views[i].Puppet) continue;
                var old = FallOf(i);
                if (old != null) { if (old.UpT < 0f) continue; Drop(old); }   // knocked down again while getting up
                GoDown(m, views, i, p == carrier || p.B.Carrying);
            }
            for (int i = 0; i < n; i++) if (views[i] != null && views[i].Rig != null && !views[i].Puppet && !m.All[i].B.Down && views[i].CurrentPose == Pose.Dive && FallOf(i) == null) { Turnover(i, views[i], dt); OnTop(views[i].Rig); }
                else if (views[i] != null && views[i].Rig != null && !views[i].Puppet && views[i].CurrentPose == Pose.Slide && FallOf(i) == null) OnTop(views[i].Rig);   // a feet-first slide skims the grass
            Whistle(m, views);
            RunOut(m, views, dt);
            StepOver(m, views, dt);
            if (_falls.Count == 0) return;

            // the men still up, close enough to be fallen on
            _world.Standing.Clear();
            for (int i = 0; i < n; i++)
            {
                var v = views[i];
                if (v == null || v.Rig == null || FallOf(i) != null || m.All[i].B.Down) continue;
                bool near = false;
                foreach (var f in _falls) if (f.UpT < 0f && (f.Body.Pelvis - v.transform.position).sqrMagnitude < 4f) near = true;
                if (!near) continue;
                if (_stand[i] == null) _stand[i] = new FallingBody();
                _stand[i].Stand(v.Rig, dt);
                _world.Standing.Add(_stand[i]);
            }
            foreach (var f in _falls) { Vector3 h = Ground(views[f.I].transform.position); f.Body.Home = h; }
            Land(dt);
            OutOfHisWay(m, views, dt);
            _world.Step(dt);

            for (int k = _falls.Count - 1; k >= 0; k--)
            {
                var f = _falls[k]; var v = views[f.I]; var p = m.All[f.I];
                f.T += dt;
                if (f.Body.Landing > 1.5f) { if (f.T < 1.2f) OnLand?.Invoke(Mathf.Clamp01(f.Body.Landing / 6f)); f.Body.Landing = 0f; }
                // up again: when the match has him up, or (a tackler, once it's over) when he has gathered himself
                bool scorer = p == m.Ball.Holder && m.LastEnd == End.Touchdown || p == m.Ball.Holder && m.LastEnd == End.DefTouchdown;
                bool stay = p.B.Down && !(m.Phase != Phase.Live && f.T > (scorer ? 0.8f : p == m.Ball.Holder ? 0.95f + v.Variation * 0.25f : 0.8f + v.Variation * 0.4f))
                    || f.Tackler && f.T < 0.8f + v.Variation * 0.4f && m.Phase != Phase.Live || f.Dove && f.T < 0.8f;
                if (v.Puppet) { Drop(f); v.ForceDown = false; continue; }
                if (f.UpT < 0f && stay) { v.ForceDown = true; if (!Forced.Contains(v)) Forced.Add(v); Lay(f, v); continue; }
                if (f.UpT < 0f)
                {
                    float facing = v.transform.eulerAngles.y;
                    StartUp(f, v);
                    // the play is over: he gets up where he landed, not where the match last had him
                    if (m.Phase != Phase.Live && !v.Coasting) { v.Coast(Vector3.zero, f.Yaw + Mathf.Clamp(Mathf.DeltaAngle(f.Yaw, facing), -70f, 70f)); v.CoastPos = Ground(f.Body.Pelvis); _coasting.Add(v); }
                }
                f.UpT += dt * (m.Phase == Phase.Live ? 1.6f : 0.85f);   // the play is on and he may be yours: up and after him
                bool rising = Rise(f, v);
                float left = Turnover(f.I, v, dt);
                OnTop(v.Rig); Settle(v.Rig);
                if (!rising && (left < 2f || f.UpT > 1.6f)) Drop(f);   // on his feet and all the way round
            }
        }

        static Vector3 Ground(Vector3 v) { v.y = 0f; return v; }

        void Drop(Fall f) { if (_blow.Runner == f || _blow.Tackler == f) _blow.On = false; _falls.Remove(f); _world.Remove(f.Body); _pool.Push(f.Body); }

        Fall Begin(MatchPlayerView[] views, int i, Vector3 vel, bool ball, bool tackler)
        {
            Restore(views, i, vel);
            var b = _pool.Count > 0 ? _pool.Pop() : new FallingBody();
            b.Begin(views[i].Rig, vel, views[i].Variation, ball);
            var f = new Fall { I = i, Body = b, Tackler = tackler };
            _falls.Add(f); _world.Falling.Add(b);
            views[i].StopCoast(); views[i].ForceUp = false;
            return f;
        }

        // every man as he was drawn last frame
        Quaternion[] _rotWas = new Quaternion[0]; Vector3[] _hipWas = new Vector3[0]; bool[] _drawn = new bool[0]; float _dt;

        void Record(MatchPlayerView[] views)
        {
            if (_drawn.Length != views.Length) { _drawn = new bool[views.Length]; _ankleWas = new Vector3[views.Length * 2]; _hipWas = new Vector3[views.Length]; _rotWas = new Quaternion[views.Length * 11]; }
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                _drawn[i] = v != null && v.Rig != null && !v.Puppet;
                if (!_drawn[i]) continue;
                Joints(v.Rig, _j); _hipWas[i] = v.Rig.Pelvis.position;
                _ankleWas[i * 2] = ContactIK.Ankle(v.Rig, true); _ankleWas[i * 2 + 1] = ContactIK.Ankle(v.Rig, false);
                for (int k = 0; k < 11; k++) _rotWas[i * 11 + k] = _j[k].rotation;
            }
        }

        /// <summary>Getting up and laying out turn the whole body over: no part of him may spin faster than a body can.</summary>
        float Turnover(int i, MatchPlayerView v, float dt)
        {
            if (i >= _drawn.Length || !_drawn[i]) return 0f;
            Joints(v.Rig, _j);
            float left = Quaternion.Angle(_rotWas[i * 11], _j[0].rotation);
            for (int k = 0; k < 11; k++) _j[k].rotation = Quaternion.RotateTowards(_rotWas[i * 11 + k], _j[k].rotation, (k < 3 ? 620f : 1000f) * dt);
            return left - 620f * dt;
        }

        /// <summary>A fall starts from what was on screen a frame ago, never from the lying pose the animator has already gone to.</summary>
        void Restore(MatchPlayerView[] views, int i, Vector3 vel)
        {
            if (i >= _drawn.Length || !_drawn[i]) return;
            Vector3 hip = _hipWas[i] + vel * _dt;
            if ((hip - views[i].Rig.Pelvis.position).sqrMagnitude > 9f) return;   // a new spot on the field, not a fall
            Joints(views[i].Rig, _j); views[i].Rig.Pelvis.position = hip;
            for (int k = 0; k < 11; k++) _j[k].rotation = _rotWas[i * 11 + k];
        }

        /// <summary>A man has just been put on the ground: find who did it and share out the momentum.</summary>
        void GoDown(Match m, MatchPlayerView[] views, int i, bool ball)
        {
            var p = m.All[i]; var v = views[i];
            // a dive for the line, a missed layout and a feet-first slide already land the way he meant to
            bool dived = p.Act == Act.CarrierDive && p.DiveT >= Match.DiveTime - 0.03 || p.SlideT >= 0;   // (met in mid-air, he falls like anyone)
            int tk = ball ? Tackler(m, views, i) : -1;
            if (dived || !ball && LastPose(i) == Pose.Dive && !NearFall(views, i, 1.6f) && Tackled(m, p) < 0) return;

            Vector3 mine = _vel[i];
            if (!ball && tk < 0)
            {
                // a defender (or blocker) beaten to the ground: he keeps going the way he was, shoved by the man who beat him
                var h = m.Ball.Holder; int hi = h != null ? m.All.IndexOf(h) : -1;
                var fall = Begin(views, i, mine, false, false);
                if (hi >= 0 && !h.B.Down && h.Offense != p.Offense)
                {
                    Vector3 d = Ground(v.transform.position - views[hi].transform.position); float dist = d.magnitude;
                    d = dist > 1e-3f ? d / dist : v.transform.forward * -1f;
                    bool run = h.IsAct(Act.StiffArm);
                    Vector3 path = Ground(views[hi].Velocity), aside = path.magnitude > 1f ? Vector3.Cross(Vector3.up, path.normalized) : Vector3.zero;
                    if (Vector3.Dot(aside, d) < 0f) aside = -aside;      // off to the side he's already on, not under the runner's feet
                    Vector3 shove = d * (run ? 2.6f : 1.3f) + path * 0.2f + aside * 2f;
                    fall.Body.Hit(mine * 0.3f + shove, 0.6f, run ? 0.95f : 0.7f, 0.25f, 0.5f);
                    if (!run && dist < 1.5f)
                    {
                        // his hands slide off the runner's legs
                        int side = Vector3.Dot(views[hi].Rig.ShinL.position - v.transform.position, v.transform.right) < 0f ? FallingBody.HaL : FallingBody.HaR;
                        var leg = Stand(views, hi);
                        _world.Grips.Add(new BodyWorld.Grip { A = fall.Body, JointA = side, B = leg, JointB = FallingBody.KnR, Until = 0.22f, Strength = 0.6f });
                    }
                }
                EnsureTopple(fall.Body, mine, v);
                return;
            }

            float mc = Mass(p);
            var cf = Begin(views, i, mine, true, false);
            GoalPlane(m, views, cf);
            if (tk < 0) { EnsureTopple(cf.Body, mine, v); return; }

            GameplayLog.Note("tackle_fall", v.transform);
            Bring(m, views, cf, tk, mine, mc, true);
            // everyone else with a hand on him goes down in the pile
            int extra = 0;
            for (int j = 0; j < m.All.Count && extra < 2; j++)
            {
                var o = m.All[j];
                if (j == tk || o.Offense == p.Offense || o.B.Down || FallOf(j) != null || views[j] == null) continue;
                if (o.IsAct(Act.Tackle) && Vector3.Distance(views[j].transform.position, v.transform.position) < 1.6f) { Bring(m, views, cf, j, mine, mc, false); extra++; }
            }
        }

        Pose LastPose(int i) => i < _poseWas.Length ? _poseWas[i] : Pose.Normal;
        Pose[] _poseWas = new Pose[0];
        void RememberPoses(MatchPlayerView[] views)
        {
            if (_poseWas.Length != views.Length) _poseWas = new Pose[views.Length];
            for (int i = 0; i < views.Length; i++) if (views[i] != null) _poseWas[i] = views[i].CurrentPose;
        }

        bool NearFall(MatchPlayerView[] views, int i, float d)
        {
            foreach (var f in _falls) if (f.I != i && f.UpT < 0f && f.T < 0.3f && (f.Body.Pelvis - views[i].transform.position).sqrMagnitude < d * d + 1f) return true;
            return false;
        }

        /// <summary>He dived at the runner and got him: 0 or more, else -1.</summary>
        static int Tackled(Match m, Player d) { var h = m.Ball.Holder; return h != null && h.B.Down && h.Offense != d.Offense && m.Phase == Phase.Dead ? 0 : -1; }

        /// <summary>The man who brought the carrier down: the one in a tackle nearest to him (a diving tackler is on the ground already).</summary>
        int Tackler(Match m, MatchPlayerView[] views, int c)
        {
            int best = -1; float bd = 2.0f;
            for (int j = 0; j < m.All.Count; j++)
            {
                var d = m.All[j];
                if (d.Offense == m.All[c].Offense || views[j] == null || !(d.IsAct(Act.Tackle) || d.B.Down && !_wasDown[j])) continue;
                float dd = Vector3.Distance(views[c].transform.position, views[j].transform.position);
                if (dd < bd) { bd = dd; best = j; }
            }
            return best;
        }

        /// <summary>Bring the carrier down with this tackler: the two share their momentum at the height he was hit, and the tackler hangs on.</summary>
        void Bring(Match m, MatchPlayerView[] views, Fall cf, int tk, Vector3 vc, float mc, bool first)
        {
            var tv = views[tk]; var t = m.All[tk];
            Vector3 vt = _vel[tk]; float mt = Mass(t);
            var had = FallOf(tk); if (had != null) Drop(had);
            var tf = Begin(views, tk, vt, false, true);
            tv.ForceDown = true; if (!Forced.Contains(tv)) Forced.Add(tv);
            Vector3 n = Ground(cf.Body.Pelvis - tf.Body.Pelvis); float dist = n.magnitude;
            n = dist > 1e-3f ? n / dist : tv.transform.forward;          // tackler -> carrier
            // at speed the blow goes the way he was coming, however the two happened to overlap on this frame
            Vector3 rel = Ground(vt - vc);
            if (rel.magnitude > 2.5f && Vector3.Dot(rel, n) > -0.3f * rel.magnitude) n = (n * 0.5f + rel.normalized).normalized;
            float closing = Vector3.Dot(rel, n);
            Vector3 common = (vc * mc + vt * mt) / (mc + mt);
            // the match's own rule for a big hit (front on, at speed), so the picture and the call agree
            bool big = first && Vector3.Dot(views[cf.I].transform.forward, -n) > 0.25f && vt.magnitude > 5.6f * (float)Sim.Rules.ArcadeRules.SpeedScale * 0.9144f && closing > 3.5f;
            if (first)
            {
                // he always finishes through the man: even a slow wrap pulls him over
                float push = Vector3.Dot(common, n);
                if (push < 1.0f && common.magnitude < 2.4f) common += n * (1.0f - Mathf.Max(push, 0f)) + n * 0.6f;
                if (big)
                {
                    // the match calls it a stride early: they close that last stride at full speed, and then it lands
                    _blow = new Blow { Runner = cf, Tackler = tf, Pop = Mathf.Clamp(closing / 8f, 0.7f, 1.3f), Dir = n, Along = (common - n * Vector3.Dot(common, n)), On = true };
                    // a man crossing in front bends that stride into the runner: straight on, he would fly past without touching him
                    float meet = Mathf.Clamp(Vector3.Dot(Ground(cf.Body.P[FallingBody.Spine] - tf.Body.P[FallingBody.Neck]), n) / closing, 0.05f, BlowReach);
                    Vector3 to = Ground(cf.Body.P[FallingBody.Spine] + vc * meet - tf.Body.P[FallingBody.Neck]);
                    Vector3 way = to.magnitude > 0.05f ? Vector3.RotateTowards(vt.normalized, to.normalized, 40f * Mathf.Deg2Rad, 0f) : vt.normalized;
                    tf.Body.Hit(way * Mathf.Clamp(to.magnitude / meet, 4f, Mathf.Max(vt.magnitude, 6f)) + Vector3.up * 0.8f, 1f, 1f, 0.6f, 1f);
                    GameplayLog.Note("tackle_big", views[cf.I].transform);
                }
                else
                {
                    // a man standing still (a passer hit from behind) goes over the way he was driven, chest first
                    if (vc.magnitude < 2.5f) cf.Body.Hit(common * 1.25f + n * 0.8f, 0.6f, 0.95f, 0.15f, 0.7f);
                    // taken around the waist and thighs: hips stop, legs are swept, the shoulders keep going
                    else cf.Body.Hit(common, 0.85f, 0.4f, 0.75f, 0.3f);
                }
            }
            else cf.Body.Hit(common, 0.35f, 0.35f, 0.2f, 0.1f);
            if (big) return;
            tf.Body.Hit(common + n * 0.4f, 0.6f, 0.85f, 0.25f, 0.9f);
            bool hug = _held != null && _held.Tackler == tk && _held.Runner == cf.I;
            if (hug) tf.Body.Hug(cf.Body);          // his arms are round him already
            // arms round him: far hip and near thigh, whichever hand is nearer to each; a shoulder in his side
            bool lh = (tf.Body.P[FallingBody.HaL] - cf.Body.P[FallingBody.HipL]).sqrMagnitude < (tf.Body.P[FallingBody.HaL] - cf.Body.P[FallingBody.HipR]).sqrMagnitude;
            const float hold = 0.9f;
            if (!hug) Grab(tf.Body, FallingBody.HaL, cf.Body, !first ? FallingBody.Spine : lh ? FallingBody.HipL : FallingBody.HipR, hold);
            if (!hug) Grab(tf.Body, FallingBody.HaR, cf.Body, lh ? FallingBody.HipR : FallingBody.HipL, hold);
            {
                bool nearL = (tf.Body.P[FallingBody.ShL] - cf.Body.P[FallingBody.Spine]).sqrMagnitude < (tf.Body.P[FallingBody.ShR] - cf.Body.P[FallingBody.Spine]).sqrMagnitude;
                _world.Grips.Add(new BodyWorld.Grip { A = tf.Body, JointA = nearL ? FallingBody.ShL : FallingBody.ShR, B = cf.Body, JointB = FallingBody.Spine, Until = 0.45f, Reach = 0.27f, Strength = 0.8f });
            }
        }

        struct Blow { public Fall Runner, Tackler; public float Pop, T; public Vector3 Dir, Along; public bool On; }
        Blow _blow;
        /// <summary>The longest the last stride of a big hit takes (seconds).</summary>
        const float BlowReach = 0.2f;

        /// <summary>A big hit lands the moment they meet: caught high and stopped cold, the runner's chest goes back and his feet leave the turf.</summary>
        void Land(float dt)
        {
            if (!_blow.On) return;
            _blow.T += dt;
            var c = _blow.Runner.Body; var t = _blow.Tackler.Body;
            Vector3 gap = Ground(c.P[FallingBody.Spine] - t.P[FallingBody.Neck]);
            if (Vector3.Dot(gap, _blow.Dir) > 0.34f && _blow.T < BlowReach) return;
            _blow.On = false;
            Vector3 n = _blow.Dir, al = _blow.Along; float pop = _blow.Pop;   // al: a hit from the side takes them both off that way too
            c.Hit(al * 0.4f + n * (3.4f * pop) + Vector3.up * 1.5f, 1f, 0f, 0f, 0f);
            c.Hit(al * 0.75f + n * (5.6f * pop) + Vector3.up * 1.0f, 0f, 1f, 0f, 0.4f);
            c.Hit(al * 0.2f + n * 1.0f + Vector3.up * 2.2f, 0f, 0f, 0.9f, 0f);
            // the tackler's hips and shoulders run on through him, so he comes down on top instead of being left standing there
            t.Hit(al * 0.5f + n * (3.3f * pop), 0.9f, 0f, 0.5f, 0f);
            t.Hit(al * 0.6f + n * (4.6f * pop) + Vector3.down * 0.5f, 0f, 0.95f, 0f, 0.7f);
            Clasp(t, c);
        }

        /// <summary>A big hit: both arms thrown around his ribs, letting go as they land.</summary>
        void Clasp(FallingBody t, FallingBody c)
        {
            bool cross = (t.P[FallingBody.ShL] - c.P[FallingBody.ShL]).sqrMagnitude > (t.P[FallingBody.ShL] - c.P[FallingBody.ShR]).sqrMagnitude;
            _world.Grips.Add(new BodyWorld.Grip { A = t, JointA = FallingBody.HaL, B = c, JointB = cross ? FallingBody.ShR : FallingBody.ShL, Offset = Vector3.down * 0.22f, Until = 0.65f, Reach = 0.2f, Strength = 0.6f, Within = 0.6f });
            _world.Grips.Add(new BodyWorld.Grip { A = t, JointA = FallingBody.HaR, B = c, JointB = cross ? FallingBody.ShL : FallingBody.ShR, Offset = Vector3.down * 0.22f, Until = 0.65f, Reach = 0.2f, Strength = 0.6f, Within = 0.6f });
        }

        void Grab(FallingBody a, int hand, FallingBody b, int joint, float until) =>
            _world.Grips.Add(new BodyWorld.Grip { A = a, JointA = hand, B = b, JointB = joint, Until = until, Reach = 0.17f });

        FallingBody Stand(MatchPlayerView[] views, int i)
        {
            if (_stand[i] == null) _stand[i] = new FallingBody();
            _stand[i].Stand(views[i].Rig, 0f);
            return _stand[i];
        }

        /// <summary>Nobody sinks straight down like a dropped coat: a man going down slowly tips the way he was leaning.</summary>
        static void EnsureTopple(FallingBody b, Vector3 vel, MatchPlayerView v)
        {
            if (vel.magnitude > 1.8f) return;
            Vector3 d = vel.magnitude > 0.4f ? vel.normalized : (v.transform.forward * (v.Variation > 0.35f ? 1f : -1f) + v.transform.right * (v.Variation - 0.5f)).normalized;
            b.Hit(d * 2.2f, 0.4f, 1f, 0f, 0.6f);
        }

        /// <summary>Ruled down short of the goal line (or the ball spotted there): the body can't be seen sliding across it.</summary>
        static void GoalPlane(Match m, MatchPlayerView[] views, Fall f)
        {
            if (m.LastEnd != End.Tackled && m.LastEnd != End.DefDowned || m.Phase != Phase.Dead) return;
            const float yd = 0.9144f;
            float z = f.Body.Pelvis.z;
            float top = 0f, front = f.Body.P[0].z, back = front;
            for (int i = 1; i < FallingBody.N; i++) { front = Mathf.Max(front, f.Body.P[i].z); back = Mathf.Min(back, f.Body.P[i].z); }
            if (z < 100f * yd && z > 96f * yd) { top = Mathf.Max(100f * yd - 0.12f, front); f.Body.PlaneZ = top; f.Body.PlaneDir = 1; }
            else if (z > 0f && z < 4f * yd) { top = Mathf.Min(0.12f, back); f.Body.PlaneZ = top; f.Body.PlaneDir = -1; }
        }

        /// <summary>Draw him as the falling body has him.</summary>
        static void Lay(Fall f, MatchPlayerView v)
        {
            Vector3 at = Ground(f.Body.Pelvis);
            v.transform.position = at;
            f.Body.Write(v.Rig);
        }

        void LieFeet()
        {
            foreach (var f in _falls) if (f.UpT < 0f && _viewsNow != null && _viewsNow[f.I] != null && _viewsNow[f.I].Rig.Skin != null) _viewsNow[f.I].Rig.Skin.LieFeet();
        }
        MatchPlayerView[] _viewsNow;

        // ------------------------------------------------------------ getting up

        static void Joints(PlayerRig r, Transform[] t)
        {
            t[0] = r.Pelvis; t[1] = r.Torso; t[2] = r.Head; t[3] = r.ArmL; t[4] = r.ForearmL; t[5] = r.ArmR; t[6] = r.ForearmR; t[7] = r.ThighL; t[8] = r.ShinL; t[9] = r.ThighR; t[10] = r.ShinR;
        }
        static readonly Transform[] _j = new Transform[11];

        void StartUp(Fall f, MatchPlayerView v)
        {
            f.UpT = 0f; f.Turn = 0f;
            _world.Remove(f.Body);
            bool faceDown = f.Body.ChestUp < 0f;
            f.OnBack = !faceDown;
            Vector3 along = f.Body.Along * (faceDown ? 1f : -1f);
            f.Yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
            v.LieAs(faceDown);
            v.ForceDown = false; v.ForceUp = true; if (!Forced.Contains(v)) Forced.Add(v);
            f.Pelvis = f.Body.Pelvis;
            Lay(f, v);
            Joints(v.Rig, _j);
            f.Pelvis = v.Rig.Pelvis.position;
            for (int i = 0; i < _j.Length; i++) f.Rot[i] = _j[i].rotation;
            // the animator lies him down from his feet: his feet are a body's length back along the way he lies
            f.Offset = Ground(f.Pelvis) - f.Body.Along * v.Rig.HipHeight;
        }

        /// <summary>From where he lies back to where the match has him, onto a knee and up. False once he's on his feet.</summary>
        static bool Rise(Fall f, MatchPlayerView v)
        {
            float t = f.UpT;
            if (t > 0.95f) return false;
            float go = Seg(t, 0.12f, 0.95f), turn = Seg(t, 0.3f, 0.85f), lie = 1f - Seg(t, 0f, 0.42f);
            var tr = v.transform;
            Vector3 home = tr.position; float yaw = tr.eulerAngles.y;
            tr.position = Vector3.Lerp(f.Offset, home, go);
            // once he has started turning one way he keeps turning that way, even if the play swings round behind him
            float by = Mathf.DeltaAngle(f.Yaw, yaw); if (turn > 0f) by += 360f * Mathf.Round((f.Turn - by) / 360f);
            f.Turn = by;
            tr.rotation = Quaternion.Euler(0f, f.Yaw + by * turn, 0f);
            if (lie <= 0f) { SitUp(f, v.Rig, t); Kneel(f, v, t, home, yaw); return true; }
            Joints(v.Rig, _j);
            // parents first, each blended in the world so the body rolls up off the turf as one piece
            for (int i = 0; i < _j.Length; i++) _target[i] = _j[i].rotation;
            Vector3 hip = v.Rig.Pelvis.position;
            v.Rig.Pelvis.position = Vector3.Lerp(hip, f.Pelvis, lie);
            for (int i = 0; i < _j.Length; i++) _j[i].rotation = Quaternion.Slerp(_target[i], f.Rot[i], lie);
            SitUp(f, v.Rig, t); Kneel(f, v, t, home, yaw);
            return true;
        }

        /// <summary>Everybody comes up the same honest way: a hand on the grass, one knee down and the other foot planted, then he stands
        /// up over that foot. Both feet stay where they were set, so nothing floats and nothing skates.</summary>
        static void Kneel(Fall f, MatchPlayerView v, float t, Vector3 home, float yaw)
        {
            float w = (f.OnBack ? Seg(t, 0.32f, 0.6f) : Seg(t, 0.14f, 0.42f)) * (1f - Seg(t, 0.82f, 0.95f));
            if (w <= 0.001f) return;
            var r = v.Rig; bool leftUp = v.Variation < 0.5f;
            float up = Seg(t, 0.55f, 0.95f), low = 1f - up, s = leftUp ? -1f : 1f;
            Quaternion face = Quaternion.Euler(0f, yaw, 0f); Vector3 fw = face * Vector3.forward, rt = face * Vector3.right;
            Vector3 hip = r.Pelvis.position, at = home - fw * (0.10f * low); at.y = Mathf.Lerp(0.52f, r.HipHeight * 0.98f, up);
            r.Pelvis.position = Vector3.Lerp(hip, at, w);
            r.Pelvis.rotation = Quaternion.Slerp(r.Pelvis.rotation, r.Root.rotation * Quaternion.Euler(20f * low, 0f, 0f), w);
            r.Torso.localRotation = Quaternion.Slerp(r.Torso.localRotation, Quaternion.Euler(4f + 24f * low, 0f, 0f), w);
            Vector3 front = home + fw * (0.05f + 0.2f * low) + rt * (0.12f * s), back = home - fw * (0.02f + 0.42f * low) - rt * (0.12f * s);
            front.y = 0.09f; back.y = 0.09f + 0.05f * low;
            Vector3 aL = ContactIK.Ankle(r, true), aR = ContactIK.Ankle(r, false), tL = leftUp ? front : back, tR = leftUp ? back : front;
            ContactIK.Leg(r, true, Vector3.Lerp(aL, tL, w), fw + (leftUp ? Vector3.up * 0.2f : Vector3.down * 0.2f), 1f);
            ContactIK.Leg(r, false, Vector3.Lerp(aR, tR, w), fw + (leftUp ? Vector3.down * 0.2f : Vector3.up * 0.2f), 1f);
            // the free hand pushes off the grass
            float push = w * (1f - Seg(t, 0.5f, 0.72f));
            if (push > 0.001f) { Vector3 hand = home + fw * 0.42f - rt * 0.26f; hand.y = 0.05f; ContactIK.Arm(r, true, hand, -rt, push); }
        }

        /// <summary>Off his back a man sits up, gets his feet under him and rises out of a squat; he doesn't swing up like a plank.</summary>
        static void SitUp(Fall f, PlayerRig r, float t)
        {
            float w = f.OnBack ? Seg(t, 0.05f, 0.35f) * (1f - Seg(t, 0.5f, 0.95f)) : 0f;
            if (w <= 0.001f) return;
            Vector3 aL = ContactIK.Ankle(r, true), aR = ContactIK.Ankle(r, false), right = r.Pelvis.right;
            // hips stay low and come in toward the feet, chest curls forward over the knees
            Vector3 feet = Ground((aL + aR) * 0.5f), hip = r.Pelvis.position, low = Vector3.Lerp(Ground(hip), feet, 0.45f); low.y = Mathf.Min(hip.y, Mathf.Lerp(0.15f, 0.46f, Seg(t, 0.3f, 0.65f)));   // sitting on the grass first, then up into the squat
            r.Pelvis.position = Vector3.Lerp(hip, low, w);
            r.Pelvis.rotation = Quaternion.AngleAxis(30f * w, right) * r.Pelvis.rotation;
            r.Torso.rotation = Quaternion.AngleAxis(38f * w, right) * r.Torso.rotation;
            aL.y = Mathf.Lerp(aL.y, 0.09f, w); aR.y = Mathf.Lerp(aR.y, 0.09f, w);
            Feet(r, aL, aR, w);
        }
        /// <summary>The two poses can meet with a leg through the turf: knees and feet stay on top of it.</summary>
        static void OnTop(PlayerRig r)
        {
            float deep = 0.07f - Mathf.Min(r.ShinL.position.y, Mathf.Min(r.ShinR.position.y, Mathf.Min(r.Pelvis.position.y - 0.05f, r.Head.position.y - 0.05f)));
            if (deep > 0f) r.Pelvis.position += Vector3.up * deep;
            Vector3 aL = ContactIK.Ankle(r, true), aR = ContactIK.Ankle(r, false);
            if (aL.y < 0.08f || aR.y < 0.08f) { aL.y = Mathf.Max(aL.y, 0.08f); aR.y = Mathf.Max(aR.y, 0.08f); Feet(r, aL, aR, 1f); }
        }

        /// <summary>Something always carries his weight as he gets up: if every part of him is clear of the turf, he comes down onto it.</summary>
        static void Settle(PlayerRig r)
        {
            float gap = Mathf.Min(Mathf.Min(ContactIK.Ankle(r, true).y, ContactIK.Ankle(r, false).y) - 0.09f, Mathf.Min(Mathf.Min(r.ShinL.position.y, r.ShinR.position.y) - 0.09f, r.Pelvis.position.y - 0.14f));
            if (gap > 0f) r.Pelvis.position += Vector3.down * gap;
        }

        /// <summary>Feet to these spots with each knee bending the way it already does, so a leg never folds inside out while he turns over.</summary>
        static void Feet(PlayerRig r, Vector3 aL, Vector3 aR, float w)
        {
            Vector3 f = r.Pelvis.forward * 0.12f;
            Vector3 bL = r.ShinL.position - (r.ThighL.position + ContactIK.Ankle(r, true)) * 0.5f, bR = r.ShinR.position - (r.ThighR.position + ContactIK.Ankle(r, false)) * 0.5f;
            ContactIK.Leg(r, true, aL, f + bL, w); ContactIK.Leg(r, false, aR, f + bR, w);
        }
        static readonly Quaternion[] _target = new Quaternion[11];

        // ------------------------------------------------------------ around the pile

        /// <summary>The whistle: men a step away at full speed can't stop. The closest one or two go in on the pile, the rest run it out.</summary>
        void Whistle(Match m, MatchPlayerView[] views)
        {
            if (m.Phase != Phase.Dead || _whistled) return;
            _whistled = true;
            bool score = m.LastEnd == End.Touchdown || m.LastEnd == End.DefTouchdown;
            var h = m.Ball.Holder; int hi = h != null ? m.All.IndexOf(h) : -1;
            var cf = hi >= 0 ? FallOf(hi) : null;
            int piled = 0; foreach (var f in _falls) if (f.Tackler) piled++;
            for (int i = 0; i < m.All.Count; i++)
            {
                var v = views[i]; var p = m.All[i];
                if (v == null || v.Rig == null || p.B.Down || v.Puppet || FallOf(i) != null) continue;
                Vector3 vel = _vel[i]; float sp = vel.magnitude;
                // in the air over the goal line: he still has to come down
                if (p.IsAct(Act.CarrierDive) && p.DiveT >= 0 && p.DiveT < Match.DiveTime) { Begin(views, i, vel, true, false).Dove = true; continue; }
                if (cf != null && p.Offense != h.Offense && piled < 3 && sp > 3f)
                {
                    Vector3 to = Ground(cf.Body.Pelvis - v.transform.position); float d = to.magnitude;
                    if (d < 1.9f && d > 0.2f && Vector3.Dot(vel, to / d) > 0.75f * sp && (v.Variation * 7.1f) % 1f < 0.65f)
                    {
                        var f = Begin(views, i, vel * 0.85f, false, true);
                        f.Body.Hit(to / d * (sp * 0.75f) + Vector3.up * 0.7f, 0.5f, 0.9f, 0.1f, 0.9f);
                        Grab(f.Body, FallingBody.HaL, cf.Body, FallingBody.ShL, 0.5f); Grab(f.Body, FallingBody.HaR, cf.Body, FallingBody.ShR, 0.5f);
                        piled++;
                        GameplayLog.Note("pile_on", v.transform);
                        continue;
                    }
                }
                if (score && (h == null || p.Offense == h.Offense) || p.IsAct(Act.Slide) || p.IsAct(Act.Dive) || p.IsAct(Act.CarrierDive)) continue;
                v.Coast(sp < 1f ? Vector3.zero : vel); _coasting.Add(v);   // (a man standing still only steps off the bodies)
            }
        }

        /// <summary>Running it out: ease around the pile and each other, stay on the field side of the benches.</summary>
        void RunOut(Match m, MatchPlayerView[] views, float dt)
        {
            if (_coasting.Count == 0) return;
            float edge = (float)(Sim.Core.Field.HalfWidth + Sim.Core.Field.SidelineRunoff) * 0.9144f;
            // a quarterback who slid and wasn't touched: everyone gives him room to get up
            var h = m.Ball.Holder; int si = h != null && h.SlideT >= 0 && !h.B.Down ? m.All.IndexOf(h) : -1;
            var slid = si >= 0 && views[si] != null && views[si].Rig != null ? views[si] : null;
            foreach (var v in _coasting)
            {
                if (!v.Coasting) continue;
                if (v.Puppet) { v.StopCoast(); continue; }
                float sp = v.CoastVel.magnitude;
                if (Mathf.Abs(v.CoastPos.x) > edge) { v.CoastPos.x = Mathf.Sign(v.CoastPos.x) * edge; v.CoastVel.x = 0f; }
                if (slid != null && v != slid)
                {
                    Vector3 d = v.CoastPos - Ground(slid.Rig.Torso.position); float dist = d.magnitude;
                    if (dist < 2.1f && dist > 1e-3f) { v.CoastVel += d / dist * ((2.1f - dist) * 14f * dt) - v.CoastVel * Mathf.Min(1f, 3f * dt); sp = Mathf.Max(sp, 1.8f); }
                }
                foreach (var f in _falls)
                {
                    if (f.UpT >= 0f) continue;
                    Vector3 d = v.CoastPos - Ground(f.Body.P[FallingBody.Spine]); d.y = 0f; float dist = d.magnitude;
                    if (dist > 1.7f || dist < 1e-3f) continue;
                    // brake and slide off to the side he's already on
                    Vector3 side = d / dist;
                    v.CoastVel += side * ((1.7f - dist) * 9f * dt) - v.CoastVel * (Mathf.Min(1f, 3f * dt));
                    if (dist < 0.75f) v.CoastPos += side * ((0.75f - dist) * Mathf.Min(1f, 6f * dt));
                }
                for (int j = 0; j < views.Length; j++)
                {
                    var o = views[j];
                    if (o == null || o == v) continue;
                    // two men getting up out of the same pile make room for each other as they rise
                    var of = FallOf(j); if (of != null && (of.UpT < 0f || !o.Coasting)) continue;
                    Vector3 d = Ground(v.CoastPos - (o.Coasting ? o.CoastPos : o.transform.position)); float dist = d.magnitude;
                    if (dist > 0.8f) continue;
                    if (dist < 0.05f) { d = v.transform.right * (v.Variation > o.Variation ? 0.05f : -0.05f); dist = 0.05f; }
                    v.CoastPos += d / dist * ((0.8f - dist) * Mathf.Min(1f, 8f * dt));
                    v.CoastVel *= 1f - Mathf.Min(1f, 4f * dt);
                }
                v.CoastVel = Vector3.ClampMagnitude(v.CoastVel, Mathf.Max(sp, 1f));
            }
        }

        /// <summary>A runner who has just broken a tackle is running over the spot where the tackler is falling: the tackler
        /// goes down beside his path, never under his feet.</summary>
        void OutOfHisWay(Match m, MatchPlayerView[] views, float dt)
        {
            var h = m.Ball.Holder;
            if (m.Phase != Phase.Live || h == null || h.B.Down) return;
            var hv = views[m.All.IndexOf(h)];
            if (hv == null || hv.Rig == null) return;
            Vector3 vel = Ground(hv.Velocity); float sp = vel.magnitude;
            if (sp < 1.5f) return;
            Vector3 dir = vel / sp, right = Vector3.Cross(Vector3.up, dir), at = Ground(hv.Rig.Pelvis.position);
            foreach (var f in _falls)
            {
                if (f.UpT >= 0f || m.All[f.I] == h) continue;
                float mean = 0f, lo = 9f, hi = -9f; bool ahead = false;
                for (int k = 0; k < FallingBody.N; k++)
                {
                    Vector3 d = Ground(f.Body.P[k]) - at; float s = Vector3.Dot(d, right), a = Vector3.Dot(d, dir);
                    mean += s / FallingBody.N; lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s);
                    if (a > -0.35f && a < 0.5f + sp * 0.2f) ahead = true;
                }
                if (!ahead) continue;
                float need = mean >= 0f ? 0.32f - lo : 0.32f + hi;
                if (need <= 0f || need > 1.4f) continue;   // (lying right across his path: he hurdles that one)
                f.Body.Slide(right * (Mathf.Sign(mean) * Mathf.Min(need, 3.2f * dt)));
            }
        }

        readonly Vector3[] _body = new Vector3[FallingBody.N];

        /// <summary>A man on his feet whose path crosses a body on the turf picks his feet up over it instead of wading through.</summary>
        void StepOver(Match m, MatchPlayerView[] views, float dt)
        {
            for (int i = 0; i < m.All.Count; i++)
            {
                var v = views[i];
                if (v == null || v.Rig == null) continue;
                float want = 0f;
                if (!m.All[i].B.Down && FallOf(i) == null && !v.Puppet)
                {
                    // his feet have to be up before he gets there: look a stride ahead, and at every man on the turf
                    Vector3 vel = v.Coasting ? v.CoastVel : v.Velocity, from = v.transform.position; float sp = vel.magnitude;
                    for (int j = 0; j < m.All.Count; j++)
                    {
                        var o = views[j];
                        if (j == i || o == null || o.Rig == null || o.Puppet || !m.All[j].B.Down && FallOf(j) == null) continue;
                        var f = FallOf(j);
                        if (f != null && f.UpT > 0.3f || (o.Rig.Pelvis.position - from).sqrMagnitude > 9f) continue;
                        FallingBody.Read(o.Rig, _body);
                        for (int k = 0; k < FallingBody.N; k++)
                        {
                            Vector3 q = _body[k]; if (q.y > 0.6f) continue;
                            // nearest his feet come to it between now and a fifth of a second on
                            Vector3 d = Ground(q - from); float along = sp > 0.1f ? Mathf.Clamp(Vector3.Dot(d, vel) / (sp * sp), 0f, 0.18f) : 0f;
                            float d2 = (d - Ground(vel) * along).sqrMagnitude;
                            if (d2 < 0.2f) want = Mathf.Max(want, (q.y + 0.14f) * Mathf.Min(1f, 1.6f * (1f - d2 / 0.2f)));
                        }
                    }
                    if (vel.magnitude < 1.2f) want *= 0.3f;
                }
                _lift[i] = Mathf.Lerp(_lift[i], want, 1f - Mathf.Exp(-(want > _lift[i] ? 26f : 9f) * dt));
                if (_lift[i] < 0.01f) continue;
                var r = v.Rig;
                Vector3 aL = ContactIK.Ankle(r, true), aR = ContactIK.Ankle(r, false);
                r.Pelvis.position += Vector3.up * (_lift[i] * 0.55f);
                ContactIK.Plant(r, aL + Vector3.up * _lift[i], aR + Vector3.up * _lift[i], 1f);
            }
        }
    }
}
