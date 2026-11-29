using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The finder's ping (the Godot game's BonusSeeker): a metal detector's, toward the bonus
    /// aboard nearest the listening seat, faster and a little higher the closer its feet are,
    /// so a bonus is found by walking toward the ping. Which bonus it seeks reads a snapshot
    /// and the layout's bonus spots alone (D5); when the next ping falls is paced by the
    /// frames' seconds given it, presentation only.
    /// </summary>
    public sealed class BonusSeeker
    {
        /// <summary>Metres from the listener's feet to the bonus past which nothing pings.</summary>
        public const double Range = 30.0;

        /// <summary>Within this many metres the ping comes at its quickest and highest.</summary>
        public const double Close = 1.5;

        /// <summary>Seconds between pings at the range's edge, and within Close.</summary>
        public const double Slowest = 1.4;
        public const double Quickest = 0.18;

        /// <summary>The ping's pitch at the range's edge, and within Close.</summary>
        public const double Lowest = 1.0;
        public const double Highest = 1.3;

        /// <summary>Seconds until the next ping, kept while nothing is sought so a train coming back carries on rather than bursting.</summary>
        private double _until;

        /// <summary>The index into a snapshot's bonuses of the one nearest a seat's feet within Range; -1 for none, no seat (-1), or a seat that is out.</summary>
        public static int Sought(Dictionary<string, object> snapshot, ShipLayout layout, int seat)
        {
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            if (seat < 0 || seat >= seats.Count || (bool)seats[seat]["out"])
            {
                return -1;
            }

            Vec3 feet = (Vec3)seats[seat]["pos"];
            int best = -1;
            double nearest = Range;
            List<Dictionary<string, object>> bonuses = (List<Dictionary<string, object>>)snapshot["bonuses"];
            for (int index = 0; index < bonuses.Count; index++)
            {
                double gap = feet.DistanceTo(layout.BonusSpots[(int)bonuses[index]["spot"]].Point);
                if (gap <= nearest)
                {
                    best = index;
                    nearest = gap;
                }
            }

            return best;
        }

        /// <summary>How near so many metres is: 0 at Range and beyond, 1 within Close.</summary>
        public static double Closeness(double distance) => Math.Max(0.0, Math.Min(1.0, (Range - distance) / (Range - Close)));

        /// <summary>Seconds between pings with the bonus so many metres off.</summary>
        public static double Interval(double distance) => SimMath.Lerp(Slowest, Quickest, Closeness(distance));

        /// <summary>The ping's pitch with the bonus so many metres off.</summary>
        public static double Pitch(double distance) => SimMath.Lerp(Lowest, Highest, Closeness(distance));

        /// <summary>
        /// Whether a ping sounds this frame, so many seconds on, the bonus sought so many metres
        /// off — infinity for none, when nothing pings and the wait left is kept. The wait is
        /// never longer than the interval now, so a train quickens at once as the bonus nears.
        /// </summary>
        public bool Ping(double delta, double distance)
        {
            if (distance > Range)
            {
                return false;
            }

            double every = Interval(distance);
            _until = Math.Min(_until, every) - delta;
            if (_until > 0.0)
            {
                return false;
            }

            _until += every;
            if (_until <= 0.0)
            {
                _until = every;
            }

            return true;
        }
    }
}
