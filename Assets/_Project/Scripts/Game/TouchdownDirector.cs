using FootballGame.Presentation.CameraRig;
using FootballGame.Presentation.Players;
using FootballGame.Sim.Matches;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// The scorer's touchdown celebration: picks his dance (floss or C-walk, taking turns), plays it on his body
    /// with a close-up camera, and queues his voice line so it follows the announcer's touchdown call and comes
    /// before any analyst comment. His voice is chosen by skin tone (several voices, so it isn't one man every
    /// time). While he dances the dead-ball pause is held so the dance can finish. Presentation only.
    /// </summary>
    public sealed class TouchdownDirector
    {
        int _scorer = -1, _count;
        Dances.Kind _kind;
        float _t, _len;
        Vector3 _anchor; Quaternion _facing;

        public bool Active => _scorer >= 0;

        /// <summary>True while the sim's dead-ball time should wait for the dance to finish.</summary>
        public bool Holding(Match m) => Active && m.Phase == Phase.Dead && m.PhaseT > 2.0 && _t < _len - 0.3f;

        /// <summary>Seconds of celebration left (the rest of the team keeps celebrating this long).</summary>
        public float Remaining => Active ? Mathf.Max(0f, _len - _t) + 0.4f : 0f;

        // darker skin tones get the three African American voices, lighter tones the fourth
        static readonly string[] DarkVoices = { "player_jt", "player_tyrone", "player_chrisv" };

        public static string VoiceFor(int tone, int seed)
        {
            if (tone == 4 || tone == 5) return "player_alex";
            if (tone == 3) return "player_chrisv";
            return DarkVoices[((seed % 3) + 3) % 3];
        }

        /// <summary>A touchdown was just scored by this team near (x, z) in the play's frame.</summary>
        public void Begin(Match m, MatchPlayerView[] views, int team, double x, double z, Commentary booth)
        {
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
            _kind = (_count++ & 1) == 0 ? Dances.Kind.Floss : Dances.Kind.CWalk;
            _scorer = best; _t = -0.7f; _len = Dances.Length(_kind);   // let him pull up out of his run first
            _anchor = views[best].transform.position;
            _facing = views[best].transform.rotation;
            if (booth != null)
            {
                string ev = _kind == Dances.Kind.Floss ? "floss" : "cwalk";
                booth.PlayerLine(VoiceFor(views[best].Rig.Tone, sp.TeamIdx * 7 + sp.Slot), ev);
            }
        }

        public void Stop() { _scorer = -1; }

        /// <summary>Runs after the views are drawn: dance on the scorer, close-up camera.</summary>
        public void Tick(Match m, MatchPlayerView[] views, BroadcastCamera cam, float dt)
        {
            if (!Active) return;
            if (m.Phase == Phase.Live || m.Phase == Phase.PreSnap || _scorer >= views.Length || views[_scorer] == null) { Stop(); return; }
            var v = views[_scorer];
            if (m.All[_scorer].B.Down) { Stop(); return; }   // went down in the end zone: the plain celebration
            _t += dt;
            if (_t >= _len) { Stop(); return; }
            if (_t < 0f) { _anchor = v.transform.position; _facing = v.transform.rotation; return; }
            float w = Mathf.Clamp01(_t / 0.3f) * Mathf.Clamp01((_len - _t) / 0.4f);
            Dances.Apply(v.Rig, _kind, _t, w);
            if (cam != null)
            {
                // frame the shot from where he planted, so his drift doesn't shake the camera
                Vector3 pos = v.transform.position, at = Vector3.Lerp(_anchor, pos, 0.5f);
                Dances.Shot(_kind, _t, out var cp, out var cl);
                cam.Shot(at + _facing * cp, at + _facing * cl, _t < dt * 1.5f);
            }
        }
    }
}
