using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>
    /// Draws one man in a match. The match runner pushes his world pose after each simulation tick; the view
    /// interpolates between the last two ticks and adds simple body language (lean, stride bob, going down)
    /// until the rigged, animated player model replaces the placeholder.
    /// </summary>
    public sealed class MatchPlayerView : MonoBehaviour
    {
        public Transform Visual;        // the placeholder body (leans and falls)
        public GameObject Ring;         // the "you" ring under the controlled player

        Vector3 _prev, _curr;
        float _prevYaw, _currYaw;
        float _gait, _down, _lean;
        float _phase;

        /// <summary>World pose after a tick. yawDeg: facing, degrees around Y. gait 0..1, down: on the ground.</summary>
        public void Push(Vector3 pos, float yawDeg, float gait, bool down, float lean)
        {
            _prev = _curr; _prevYaw = _currYaw;
            _curr = pos; _currYaw = yawDeg;
            _gait = gait;
            _down = Mathf.MoveTowards(_down, down ? 1f : 0f, 0.12f);
            _lean = lean;
        }

        /// <summary>Jump straight to the current pose (a new play, or a change of possession).</summary>
        public void Snap() { _prev = _curr; _prevYaw = _currYaw; }

        public void SetControlled(bool on) { if (Ring != null && Ring.activeSelf != on) Ring.SetActive(on); }

        public void Draw(float alpha)
        {
            transform.position = Vector3.LerpUnclamped(_prev, _curr, alpha);
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_prevYaw, _currYaw, alpha), 0f);
            if (Visual == null) return;
            _phase += Time.deltaTime * Mathf.Lerp(0f, 13f, _gait);
            float bob = Mathf.Abs(Mathf.Sin(_phase)) * 0.07f * _gait;
            float pitch = Mathf.Lerp(_gait * 12f + _lean, 82f, _down);
            Visual.localPosition = new Vector3(0f, bob - _down * 0.55f, 0f);
            Visual.localRotation = Quaternion.Euler(pitch, 0f, Mathf.Sin(_phase) * 3f * _gait);
        }
    }
}
