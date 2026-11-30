using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The local seat's share of a correction online (D12, the Godot game's CorrectionSmoother):
    /// when the client's prediction of its body jumps — a shove it could not foresee — the body
    /// and the eyes over it are drawn where they were and close on the prediction at a steady
    /// pace, within the net rules' correction_time. Presentation only: the sim and the
    /// prediction are never held back or nudged.
    /// </summary>
    public sealed class CorrectionSmoother
    {
        private readonly double _seconds;
        private double _speed;

        /// <summary>How far the body is drawn from its prediction, in the space of the piece it stands on.</summary>
        public Vec3 Offset { get; private set; } = Vec3.Zero;

        public CorrectionSmoother(double correctionTime)
        {
            _seconds = correctionTime;
        }

        /// <summary>The prediction jumped by so much: drawn away from where the body is drawn now.</summary>
        public void Absorb(Vec3 by)
        {
            if (_seconds <= 0.0 || by == Vec3.Zero)
            {
                return;
            }

            Offset -= by;
            _speed = Offset.Length() / _seconds;
        }

        /// <summary>So many seconds of drawing: the offset closed on nothing at a steady pace.</summary>
        public void Advance(double delta)
        {
            double length = Offset.Length();
            double step = _speed * delta;
            Offset = length <= step || length == 0.0 ? Vec3.Zero : Offset * ((length - step) / length);
        }
    }
}
