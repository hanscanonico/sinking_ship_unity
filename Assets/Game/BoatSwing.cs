using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A run of hung lifeboats swinging about the line through its davits' heads (HungBoats;
    /// the Godot game's Lifeboat): toward plumb in the world as she lists, a pendulum that a
    /// lurch sets going and that dies away, and no further in toward her middle line than its
    /// side's list limit, where it lies against her. It reads only where MatchView has put the
    /// piece of her it hangs under (D5).
    /// </summary>
    public sealed class BoatSwing : MonoBehaviour
    {
        /// <summary>How fast a hanging boat swings toward plumb, its pendulum's rate per second, and how much of its swing dies away each second.</summary>
        public const double Rate = 3.0;
        public const double Damping = 2.2;

        /// <summary>The longest step it is swung by at once, in seconds: a frame that stalls does not fling it.</summary>
        public const double LongestStep = 0.05;

        private int _side = 1;
        private double _limit;
        private double _swing;
        private double _swinging;
        private bool _started;

        /// <summary>Its side (1 starboard, -1 port) and how far in it may swing, in radians.</summary>
        public void Set(int side, double limit)
        {
            _side = side;
            _limit = limit;
        }

        /// <summary>Its swing now, in radians toward her starboard side.</summary>
        public double Swing => _swing;

        private void LateUpdate()
        {
            Transform? ship = transform.parent;
            if (ship == null)
            {
                return;
            }

            Vec3 down = Axes.ToSim(ship.InverseTransformDirection(Vector3.down));
            double plumb = HungBoats.Plumb(down, _side, _limit);
            if (!_started)
            {
                // Hung where it hangs at rest, not swung there from upright.
                _started = true;
                _swing = plumb;
            }

            for (double left = Time.deltaTime; left > 0.0; left -= LongestStep)
            {
                Step(ref _swing, ref _swinging, plumb, System.Math.Min(left, LongestStep), _side, _limit);
            }

            transform.localRotation = Axes.Rotation(new Basis(Vec3.Right, -_swing));
        }

        /// <summary>One step of the pendulum toward plumb, so many seconds long, stopped dead where it lies against her.</summary>
        public static void Step(ref double swing, ref double swinging, double plumb, double seconds, int side, double limit)
        {
            swinging += (((plumb - swing) * Rate * Rate) - (swinging * Damping)) * seconds;
            swing += swinging * seconds;
            if (swing * -side > limit)
            {
                swing = -limit * side;
                swinging = 0.0;
            }
        }
    }
}
