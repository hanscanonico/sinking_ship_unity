using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The finder's ping (the Godot game's BonusSeeker): a metal detector's, toward the bonus
    /// aboard nearest the listening seat, faster and a little higher the closer its feet are,
    /// so a bonus is found by walking toward the ping. It seeks only a bonus on the floor
    /// underfoot (OnItsFloor): one on the deck over or under the listener's would ping as if
    /// beside it, and say "here" where there is nothing to pick up (the Rust game's ADR 0103).
    /// Which bonus it seeks reads a snapshot and the layout's bonus spots alone (D5); when the
    /// next ping falls is paced by the frames' seconds given it, presentation only.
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

        /// <summary>
        /// How far over or under the listener's feet, along her up where it stands, a bonus is
        /// still on its floor, in metres: over a jump (0.9 m), so a seat jumping beside a bonus
        /// still hears it, and under a deck stacked over another (a body's 1.7 m and the deck),
        /// so the floors over and under it are both silent; floors a step or two apart in one
        /// room are one floor.
        /// </summary>
        public const double Level = 1.5;

        /// <summary>Seconds until the next ping, kept while nothing is sought so a train coming back carries on rather than bursting.</summary>
        private double _until;

        /// <summary>
        /// The index into a snapshot's bonuses of the one nearest a seat's feet within Range, of
        /// those on its floor (OnItsFloor) — over and under measured along her up on the seat's
        /// piece, so it holds as she lies on her side and her walls are floors —; -1 for none,
        /// no seat (-1), or a seat that is out.
        /// </summary>
        public static int Sought(Dictionary<string, object> snapshot, ShipLayout layout, int seat)
        {
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            if (seat < 0 || seat >= seats.Count || (bool)seats[seat]["out"])
            {
                return -1;
            }

            Vec3 feet = (Vec3)seats[seat]["pos"];
            Vec3 up = Faces.ToShip(MatchState.UpOf(snapshot, seats[seat])) * Vec3.Up;
            int best = -1;
            double nearest = Range;
            List<Dictionary<string, object>> bonuses = (List<Dictionary<string, object>>)snapshot["bonuses"];
            for (int index = 0; index < bonuses.Count; index++)
            {
                Vec3? lies = BonusState.PointOf(bonuses[index], layout);
                if (lies == null)
                {
                    continue;
                }

                Vec3 spot = lies.Value;
                if (!OnItsFloor(feet, up, spot))
                {
                    continue;
                }

                double gap = feet.DistanceTo(spot);
                if (gap <= nearest)
                {
                    best = index;
                    nearest = gap;
                }
            }

            return best;
        }

        /// <summary>Whether a bonus at a spot lies on the floor of feet standing up a way in her space: no more than Level over or under them along it.</summary>
        public static bool OnItsFloor(Vec3 feet, Vec3 up, Vec3 spot)
        {
            return Math.Abs((spot - feet).Dot(up)) <= Level;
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
