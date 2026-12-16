using SinkingShip.Core;

namespace SinkingShip.Crowd
{
    /// <summary>Walks in circles and shoves now and then: a seat's input that costs its client nothing.</summary>
    public sealed class Wanderer : InputSource
    {
        private readonly int _seat;

        public Wanderer(int seat)
        {
            _seat = seat;
        }

        public override InputFrame? NextFrame(int tick)
        {
            double turn = (tick * 0.02) + _seat;
            Vec2i stick = InputFrame.Quantize(Vec2.FromAngle(turn) * 0.8);
            int look = InputFrame.QuantizeYaw(tick * 0.026);
            bool shove = (tick + (_seat * 7)) % 45 < 3;
            return new InputFrame(_seat, tick, stick, shove ? InputFrame.Shove : 0, look);
        }
    }
}
