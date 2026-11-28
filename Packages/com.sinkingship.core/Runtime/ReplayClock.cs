using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// The pace a replay is watched at (R4, #212): an accumulator of match time, as the
    /// scene's driver keeps for a live match, run at a speed off the replay data's ladder
    /// (ReplayRules.Speeds), paused, or stepped a tick at a time while paused. Engine-free:
    /// the driver feeds it each frame's seconds and steps the timeline as many ticks as it
    /// answers, and reads Alpha() to draw between two ticks.
    /// </summary>
    public sealed class ReplayClock
    {
        /// <summary>
        /// The most ticks one frame may step: the top of the ladder at 30 frames a second holds,
        /// while a stall never fast-forwards past it.
        /// </summary>
        public const int MaxStepsPerFrame = 8;

        public bool Paused = false;

        private readonly double[] _speeds;
        private int _at;
        private double _accumulator = 0.0;

        /// <summary>
        /// A clock over speeds, slowest first; it starts at 1×, or the middle of the
        /// ladder when 1× is not on it.
        /// </summary>
        public ReplayClock(double[] speeds)
        {
            _speeds = speeds.Length != 0 ? speeds : new[] { 1.0 };
            _at = Array.IndexOf(_speeds, 1.0);
            if (_at < 0)
            {
                _at = _speeds.Length / 2;
            }
        }

        public double Speed()
        {
            return _speeds[_at];
        }

        public void SpeedUp()
        {
            _at = SimMath.Min(_at + 1, _speeds.Length - 1);
        }

        public void SpeedDown()
        {
            _at = SimMath.Max(_at - 1, 0);
        }

        /// <summary>
        /// How many ticks to step this frame, delta seconds on at the speed: none while
        /// paused or once atEnd, when what was accumulated is dropped too.
        /// </summary>
        public int Advance(double delta, bool atEnd)
        {
            if (Paused || atEnd)
            {
                _accumulator = 0.0;
                return 0;
            }

            _accumulator += delta * Speed();
            int steps = 0;
            while (_accumulator >= Ticks.SecondsPerTick && steps < MaxStepsPerFrame)
            {
                _accumulator -= Ticks.SecondsPerTick;
                steps += 1;
            }

            if (steps == MaxStepsPerFrame)
            {
                _accumulator = SimMath.Min(_accumulator, Ticks.SecondsPerTick);
            }

            return steps;
        }

        /// <summary>How far the display is into the next tick, 0…1.</summary>
        public double Alpha()
        {
            return SimMath.Clamp(_accumulator / Ticks.SecondsPerTick, 0.0, 1.0);
        }

        /// <summary>Drops what is accumulated — after a seek, so play goes on from the tick sought.</summary>
        public void Reset()
        {
            _accumulator = 0.0;
        }
    }
}
