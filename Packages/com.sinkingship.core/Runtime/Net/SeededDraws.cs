namespace SinkingShip.Core.Net
{
    /// <summary>
    /// Draws from a seeded SimRng: the same seed, the same draws. A few of its outputs give
    /// its state away, and with it every draw to come, so it never draws a room code on a
    /// server others play on.
    /// </summary>
    public sealed class SeededDraws : Draws
    {
        private readonly SimRng _rng;

        public SeededDraws(SimRng rng)
        {
            _rng = rng;
        }

        public override int Below(int count)
        {
            return _rng.RandiRange(0, count - 1);
        }

        public override long U32()
        {
            return _rng.Randi();
        }
    }
}
