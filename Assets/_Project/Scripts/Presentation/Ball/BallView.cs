using UnityEngine;

namespace FootballGame.Presentation.BallViews
{
    /// <summary>Draws the football from its simulated position and spin, interpolated between ticks, with a ground shadow.</summary>
    public sealed class BallView : MonoBehaviour
    {
        public Transform Shadow;
        Vector3 _prev, _curr;
        Quaternion _prevR = Quaternion.identity, _currR = Quaternion.identity;

        public void Push(Vector3 pos, Quaternion rot) { _prev = _curr; _prevR = _currR; _curr = pos; _currR = rot; }
        public void Snap() { _prev = _curr; _prevR = _currR; }

        /// <summary>Put the ball in a carrier's hands as his body is actually posed (w blends from the drawn spot).</summary>
        public void Attach(Vector3 pos, Quaternion rot, float w)
        {
            transform.position = Vector3.Lerp(transform.position, pos, w);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, w);
            if (Shadow != null) Shadow.localScale = Vector3.zero;   // in a man's arms: his own shadow is enough (this read as a black hole in the turf)
        }

        public void Draw(float alpha)
        {
            transform.position = Vector3.LerpUnclamped(_prev, _curr, alpha);
            transform.rotation = Quaternion.Slerp(_prevR, _currR, alpha);
            if (Shadow != null)
            {
                var p = transform.position;
                Shadow.position = new Vector3(p.x, 0.02f, p.z);
                float h = Mathf.Clamp01(p.y / 12f);
                Shadow.localScale = new Vector3(0.35f, 0.01f, 0.35f) * (1f - h * 0.6f);
            }
        }
    }
}
