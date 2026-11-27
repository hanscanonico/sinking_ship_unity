using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// A sinking's paced clock (Q20, SinkPacing.ClockOf): physics seconds after the hit to
    /// match seconds after it and back, a straight run between knots — each knot the second
    /// she first holds a share of her water, and the match second it is played at — and on
    /// past the last at the last pace. Before the first knot it runs one to one. Only +, −,
    /// × and ÷ (D4): built the same from the same timeline, on the host and on a client.
    /// </summary>
    public sealed class PacedClock
    {
        /// <summary>
        /// Per knot, its physics second and its match second, both rising; the pace — physics
        /// seconds per match second — from the last on.
        /// </summary>
        private readonly List<double> _physics = new List<double> { 0.0 };
        private readonly List<double> _match = new List<double> { 0.0 };
        private double _lastPace = 1.0;

        /// <summary>The clock that plays the physics as it is: one to one.</summary>
        public static PacedClock Even()
        {
            return new PacedClock();
        }

        /// <summary>
        /// Adds a knot so many physics seconds after the last, played at a pace — physics
        /// seconds per match second — and keeps that pace as the last.
        /// </summary>
        public void Add(double physicsSeconds, double pace)
        {
            _physics.Add(_physics[_physics.Count - 1] + physicsSeconds);
            _match.Add(_match[_match.Count - 1] + (physicsSeconds / pace));
            _lastPace = pace;
        }

        /// <summary>The match second some seconds of physics after the hit are played at.</summary>
        public double MatchOf(double seconds)
        {
            return Read(seconds, _physics, _match, 1.0 / _lastPace);
        }

        /// <summary>The physics second the match stands at some seconds after the hit.</summary>
        public double PhysicsOf(double seconds)
        {
            return Read(seconds, _match, _physics, _lastPace);
        }

        /// <summary>
        /// A second on the from knots, read on the to knots: straight between the two either
        /// side, one to one before the first, on at past after the last.
        /// </summary>
        private static double Read(double at, List<double> from, List<double> to, double past)
        {
            int last = from.Count - 1;
            if (at <= from[0])
            {
                return to[0] + at - from[0];
            }

            if (at >= from[last])
            {
                return to[last] + ((at - from[last]) * past);
            }

            int low = 0;
            int high = last;
            while (high - low > 1)
            {
                int middle = (low + high) >> 1;
                if (from[middle] <= at)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            double span = from[high] - from[low];
            if (span <= 0.0)
            {
                return to[high];
            }

            return to[low] + ((at - from[low]) * (to[high] - to[low]) / span);
        }
    }
}
