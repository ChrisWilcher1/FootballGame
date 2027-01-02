using FootballGame.Presentation.CameraRig;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The scorer's touchdown celebration, taking turns: the floss, the C-walk, or a team rally (his teammates run in
    /// and surround him while he fires them up). Dances play on his body with a close-up camera; the rally pulls the
    /// camera back to frame the group. His voice line follows the announcer's touchdown call and comes before any
    /// analyst comment. His voice is chosen by skin tone (several voices, so it isn't one man every time). While he
    /// celebrates the dead-ball pause is held so it can finish. Presentation only.
    /// </summary>
    public sealed class TouchdownDirector
    {
        public enum Kind { Floss, CWalk, Rally }

        int _scorer = -1, _count;
        Kind _kind;
        float _t, _len;
        Vector3 _anchor, _face; Quaternion _facing;
        readonly System.Collections.Generic.List<MatchPlayerView> _puppets = new System.Collections.Generic.List<MatchPlayerView>();
        readonly System.Collections.Generic.List<(MatchPlayerView v, Renderer r)> _aside = new System.Collections.Generic.List<(MatchPlayerView, Renderer)>();
        readonly System.Collections.Generic.List<Renderer> _parts = new System.Collections.Generic.List<Renderer>();

        readonly System.Collections.Generic.List<(float ang, MatchPlayerView v)> _gather = new System.Collections.Generic.List<(float, MatchPlayerView)>();

        public bool Active => _scorer >= 0;

        /// <summary>True while the sim's dead-ball time should wait for the celebration to finish.</summary>
        public bool Holding(Match m) => Active && m.Phase == Phase.Dead && m.PhaseT > 2.0 && _t < _len - 0.3f;

        /// <summary>Seconds of celebration left (the rest of the team keeps celebrating this long).</summary>
        public float Remaining => Active ? Mathf.Max(0f, _len - _t) + 0.4f : 0f;

        // darker skin tones get the three African American voices, lighter tones the fourth
        static readonly string[] DarkVoices = { "player_jt", "player_tyrone", "player_chrisv" };

        public static string VoiceFor(int tone, int seed)
        {
            if (tone == 4 || tone == 5) return "player_alex";
            return DarkVoices[((seed % 3) + 3) % 3];
        }

        static float Length(Kind k) => k == Kind.Rally ? 5.4f : Dances.Length(k == Kind.Floss ? Dances.Kind.Floss : Dances.Kind.CWalk);

        /// <summary>A touchdown was just scored by this team near (x, z) in the play's frame.</summary>
        public void Begin(Match m, MatchPlayerView[] views, int team, double x, double z, Commentary booth)
        {
            Release();
            int best = -1; double bd = 1e9;
            var holder = m.Ball.Holder;
            for (int i = 0; i < m.All.Count; i++)
            {
                var p = m.All[i];
                if (p.TeamIdx != team) continue;
                double d = (p.B.X - x) * (p.B.X - x) + (p.B.Z - z) * (p.B.Z - z);
                if (p == holder) d -= 1e6;
                if (d < bd) { bd = d; best = i; }
            }
            if (best < 0 || views[best] == null || views[best].Rig == null) return;
            var sp = m.All[best];
            _kind = (Kind)(_count++ % 3);
            if (_kind == Kind.Rally && !CanRally(m, views, best)) _kind = _count % 2 == 0 ? Kind.Floss : Kind.CWalk;   // all alone down there: he dances
            _scorer = best; _t = -0.7f; _len = Length(_kind);   // let him pull up out of his run first
            _anchor = views[best].transform.position;
            _facing = views[best].transform.rotation;
            string ev = _kind == Kind.Floss ? "floss" : _kind == Kind.CWalk ? "cwalk" : "rally";
            GameplayLog.Note("td_" + ev, views[best].transform);
            if (booth != null) booth.PlayerLine(VoiceFor(views[best].Rig.Tone, sp.TeamIdx * 7 + sp.Slot), ev);
        }

        /// <summary>Teammates run about 6.5 m/s: from further than this they'd reach him after the camera has pulled back on a man alone.</summary>
        const float RallyReach = 15f;

        /// <summary>Where the camera ends up in a rally, from the scorer and the way he faces.</summary>
        static readonly Vector3 RallyWide = new Vector3(-3f, 3.3f, 6.8f);

        /// <summary>A rally needs company: three teammates who can be with him by the time the picture opens up.</summary>
        static bool CanRally(Match m, MatchPlayerView[] views, int scorer)
        {
            int near = 0;
            for (int i = 0; i < m.All.Count && i < views.Length; i++)
                if (i != scorer && m.All[i].TeamIdx == m.All[scorer].TeamIdx && views[i] != null
                    && (views[i].transform.position - views[scorer].transform.position).magnitude < RallyReach) near++;
            return near >= 3;
        }

        /// <summary>The celebration is over. Whoever was left out of the picture stays out while the camera is still on it (see Tick).</summary>
        public void Stop() { _scorer = -1; }

        /// <summary>Everyone back to the sim and back in the picture: a replay or the next play is about to be drawn.</summary>
        public void Clear() { Stop(); Release(); }

        /// <summary>The look of the close-up: on his head, wherever the jump has taken it, a touch behind it.</summary>
        Vector3 OnFace(MatchPlayerView v, float dt, bool cut)
        {
            Vector3 head = v.Rig.Head != null ? v.Rig.Head.position + v.Rig.Head.up * 0.13f : v.transform.position + Dances.FaceLook;
            return _face = cut ? head : Vector3.Lerp(_face, head, 1f - Mathf.Exp(-28f * dt));
        }

        static float Lens(BroadcastCamera cam, float g) => Mathf.Lerp(Dances.FaceLens, cam.FieldOfView, g);

        /// <summary>
        /// The rally is his team's: men of the other team standing where it gathers, or between it and where the camera ends up, are left
        /// out of the picture on the cut.
        /// </summary>
        void ClearRing(Match m, MatchPlayerView[] views)
        {
            for (int i = 0; i < views.Length && i < m.All.Count; i++)
            {
                var v = views[i];
                if (v == null || v.Rig == null || m.All[i].TeamIdx == m.All[_scorer].TeamIdx || IsAside(v)) continue;
                Vector3 d = Quaternion.Inverse(_facing) * (v.transform.position - views[_scorer].transform.position); d.y = 0f;
                Vector3 lane = new Vector3(RallyWide.x, 0f, RallyWide.z);
                float along = Mathf.Clamp01(Vector3.Dot(d, lane) / lane.sqrMagnitude);
                if (d.magnitude < 3.4f || (d - lane * along).magnitude < 3f) Aside(v);
            }
        }

        bool IsAside(MatchPlayerView v) { foreach (var h in _aside) if (h.v == v) return true; return false; }

        void Aside(MatchPlayerView v)
        {
            v.GetComponentsInChildren(false, _parts);
            foreach (var part in _parts) if (part.enabled) { part.enabled = false; _aside.Add((v, part)); }
            if (v.Rig.transform.IsChildOf(v.transform)) return;
            v.Rig.GetComponentsInChildren(false, _parts);
            foreach (var part in _parts) if (part.enabled) { part.enabled = false; _aside.Add((v, part)); }
        }

        /// <summary>
        /// Nobody stands between the camera and the scorer's face: whoever is in the way is left out of the picture, a wider lane
        /// on the cut (when nobody sees him go) than later. Teammates running in to rally are drawn again once they are clear.
        /// </summary>
        void ClearShot(MatchPlayerView[] views, Vector3 from, Vector3 to, bool cut)
        {
            from.y = to.y = 0f;
            Vector3 line = to - from;
            float len2 = Mathf.Max(1e-4f, line.sqrMagnitude);
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                if (i == _scorer || v == null || v.Rig == null) continue;
                Vector3 p = v.transform.position; p.y = 0f;
                float off = (p - from - line * Mathf.Clamp01(Vector3.Dot(p - from, line) / len2)).magnitude;
                if (IsAside(v)) { if (off > 1.1f && _puppets.Contains(v)) BackInShot(v); continue; }
                if (off > (cut ? 1.3f : 0.7f) || !cut && _puppets.Contains(v)) continue;
                Aside(v);
            }
        }

        /// <summary>Draws one man again, or everyone.</summary>
        void BackInShot(MatchPlayerView v)
        {
            for (int i = _aside.Count - 1; i >= 0; i--)
            {
                if (v != null && _aside[i].v != v) continue;
                if (_aside[i].r != null) _aside[i].r.enabled = true;
                _aside.RemoveAt(i);
            }
        }

        /// <summary>Hand the teammates back to the sim (the next play's formation puts everyone in place anyway).</summary>
        void Release()
        {
            foreach (var v in _puppets) if (v != null) v.Puppet = false;
            _puppets.Clear();
            BackInShot(null);
        }

        void StartRally(Match m, MatchPlayerView[] views)
        {
            var sc = m.All[_scorer];
            Vector3 c = views[_scorer].transform.position;
            Vector3 fwd = _facing * Vector3.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            var look = Quaternion.LookRotation(fwd);
            _gather.Clear();
            for (int i = 0; i < m.All.Count; i++)
            {
                if (i == _scorer || m.All[i].TeamIdx != sc.TeamIdx || views[i] == null) continue;
                var v = views[i];
                Vector3 off = Quaternion.Inverse(look) * (v.transform.position - c); off.y = 0f;
                if (off.magnitude > 45f) continue;
                // the picture cuts here, so a man who stood on the camera's side starts behind the scorer: he comes into the shot, not through it
                if (off.z > -2f)
                {
                    off.z = -Mathf.Clamp(Mathf.Abs(off.z), 2.5f, 9f);
                    v.transform.position = c + look * off + Vector3.up * (v.transform.position.y - c.y);
                }
                _gather.Add((Mathf.Repeat(Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg, 360f), v));
            }
            _gather.Sort((p, q) => p.ang.CompareTo(q.ang));   // places in the ring go round in the order they stand, so nobody runs across him
            int k = 0;
            foreach (var (_, v) in _gather)
            {
                // a loose ring beside and behind him, open toward the camera (in front of him, a little to his right): his face and theirs show
                float ang = (46f + 44f * k) * Mathf.Deg2Rad;
                float rad = 1.15f + 0.2f * (k % 2);
                v.PuppetTarget = c + look * new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * rad;
                v.PuppetFace = c;
                v.PuppetDelay = 0.6f + 0.12f * k;   // his face has the screen to itself first
                v.Puppet = true;
                _puppets.Add(v);
                k++;
            }
            GameplayLog.Note("td_rally_gather:" + k, c);
        }

        /// <summary>Runs after the views are drawn: dance on the scorer, close-up camera, the rally.</summary>
        public void Tick(Match m, MatchPlayerView[] views, BroadcastCamera cam, float dt, System.Func<int, bool> onTurf = null)
        {
            if (m.Phase != Phase.Dead && (_puppets.Count > 0 || _aside.Count > 0)) Release();
            if (!Active) return;
            if (m.Phase == Phase.Live || m.Phase == Phase.PreSnap || _scorer >= views.Length || views[_scorer] == null) { Stop(); return; }
            var v = views[_scorer];
            // (a scorer tackled as he crossed is drawn up on his feet celebrating: PoseOf puts the team in Celebrate)
            float prev = _t;
            _t += dt;
            if (_t > -0.25f && _t < 0f && onTurf != null && onTurf(_scorer)) _t = -0.25f;   // he dived in or was hit crossing the line: up first, then dance
            if (_t >= _len) { Stop(); return; }   // rally teammates stay put until the next play takes them
            if (_t < 0f) { _anchor = v.transform.position; _facing = v.transform.rotation; return; }
            if (prev < 0f && v.Rig.Face != null) v.Rig.Face.Cheer();   // the camera comes to his face as he yells
            Vector3 pos = v.transform.position, at = Vector3.Lerp(_anchor, pos, 0.5f);
            if (_kind == Kind.Rally)
            {
                if (prev < 0f) { StartRally(m, views); ClearRing(m, views); }
                if (cam != null)
                {
                    // his face first, then up and back as the team piles in
                    float g = Dances.Open(_t), e = Mathf.SmoothStep(0f, 1f, (_t - 0.5f) / 2.5f);
                    Vector3 cp = Vector3.Lerp(new Vector3(-1.2f, 1.7f, 3.2f), RallyWide, e);
                    Vector3 from = at + _facing * Vector3.Lerp(Dances.Face, cp, g);
                    ClearShot(views, from, pos, prev < 0f);
                    cam.Shot(from, Vector3.Lerp(OnFace(v, dt, prev < 0f), at + Vector3.up * (1.3f - 0.3f * e), g), prev < 0f, Lens(cam, g));
                }
                return;
            }
            var dk = _kind == Kind.Floss ? Dances.Kind.Floss : Dances.Kind.CWalk;
            float w = Mathf.Clamp01(_t / 0.3f) * Mathf.Clamp01((_len - _t) / 0.4f);
            Dances.Apply(v.Rig, dk, _t, w);
            if (cam != null)
            {
                // frame the shot from where he planted, so his drift doesn't shake the camera
                Dances.Shot(dk, _t, out var cp, out var cl);
                ClearShot(views, at + _facing * cp, pos, prev < 0f);
                float g = Dances.Open(_t);
                cam.Shot(at + _facing * cp, Vector3.Lerp(OnFace(v, dt, prev < 0f), at + _facing * cl, g), prev < 0f, Lens(cam, g));
            }
        }
    }
}
