using FootballGame.Sim.Movement;
using UnityEngine;

namespace FootballGame.Presentation.Players
{
    /// <summary>
    /// Draws one simulated body. It never changes the simulation: it copies the state after each tick and
    /// interpolates between the last two ticks so motion is smooth at any frame rate.
    /// </summary>
    public sealed class PlayerView : MonoBehaviour
    {
        public const float YardsToMeters = 0.9144f;

        private Body _body;
        private Vector3 _prevPos, _currPos;
        private float _prevFace, _currFace;

        public Body Body => _body;

        public void Bind(Body body)
        {
            _body = body;
            Capture();
            Capture();
        }

        /// <summary>Call once after every simulation tick.</summary>
        public void Capture()
        {
            _prevPos = _currPos;
            _prevFace = _currFace;
            _currPos = new Vector3((float)_body.X, 0f, (float)_body.Z) * YardsToMeters;
            _currFace = (float)_body.Face * Mathf.Rad2Deg;
        }

        /// <summary>Call every frame with the clock's alpha (0..1 between ticks).</summary>
        public void Draw(float alpha)
        {
            transform.position = Vector3.LerpUnclamped(_prevPos, _currPos, alpha);
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_prevFace, _currFace, alpha), 0f);
        }
    }
}
