namespace SinkingShip.Core
{
    /// <summary>Plays one seat back from an InputLog.</summary>
    public sealed class ReplayInputSource : InputSource
    {
        private readonly InputLog _log;
        private readonly int _seat;

        public ReplayInputSource(InputLog inputLog, int seat)
        {
            _log = inputLog;
            _seat = seat;
        }

        public override InputFrame? NextFrame(int tick)
        {
            return _log.Frame(tick, _seat);
        }
    }
}
