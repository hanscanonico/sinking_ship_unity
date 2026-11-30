using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// How her rooms' hanging lamps swing (the Godot game's ShipLamp swing and LampSwing): each
    /// a damped pendulum pulled toward the world's down as she stands, so a steady list leaves
    /// it plumb and a lurch, a turn or her plunge sets it rocking. Every lamp of one piece of
    /// her hangs from the same frame and starts at rest, so all of them swing as one: one
    /// pendulum a piece, stepped in one loop, whose hang each lamp is turned by (ShipLamps.Swing)
    /// — where the Godot game stepped one a lamp, 2,700 on the Titanic. It rests, and nothing
    /// is turned, once it hangs still and she stops turning. A globe hangs in a gallery screwed
    /// to her deckhead, so it is drawn tilted off her deckhead's square by no more than MostTilt
    /// however far she lists. Presentation only, from the poses as drawn.
    /// </summary>
    public sealed class LampSwing
    {
        /// <summary>How hard the hang pulls back toward plumb, and how fast a swing dies, per second (ShipLamp.STIFFNESS, DAMPING).</summary>
        public const float Stiffness = 26f;
        public const float Damping = 1.4f;

        /// <summary>Below this a swing, and how far it hangs off plumb, are still (ShipLamp.STILL).</summary>
        public const float Still = 2e-3f;

        /// <summary>The longest step it is stepped by at once, in seconds: a slow frame is stepped in several.</summary>
        public const float LongestStep = 1f / 60f;

        /// <summary>How far a lamp is drawn tilted off her deckhead's square at the most, in degrees.</summary>
        public const float MostTilt = 14f;

        /// <summary>Where it hangs and how fast that turns, in the space of the frame it hangs from.</summary>
        public Vector3 Hang { get; private set; } = Vector3.down;

        public Vector3 Swing { get; private set; } = Vector3.zero;

        /// <summary>Whether it hangs still: nothing to turn till its down moves.</summary>
        public bool Resting { get; private set; } = true;

        private bool _started;

        /// <summary>
        /// Steps it by so many seconds toward a down — the world's, in the frame it hangs
        /// from —; false when it rests and has nothing new to show. The first down it is given
        /// it hangs at, still.
        /// </summary>
        public bool Step(Vector3 down, float seconds)
        {
            down = down.normalized;
            if (!_started)
            {
                _started = true;
                Hang = down;
                Resting = true;
                return true;
            }

            if (Resting && (down - Hang).magnitude < Still)
            {
                return false;
            }

            Resting = false;
            Vector3 hang = Hang;
            Vector3 swing = Swing;
            while (seconds > 0f)
            {
                float step = Mathf.Min(seconds, LongestStep);
                seconds -= step;
                swing += (((down - hang) * Stiffness) - (swing * Damping)) * step;
                hang = (hang + (swing * step)).normalized;
            }

            if (swing.magnitude < Still && (down - hang).magnitude < Still)
            {
                hang = down;
                swing = Vector3.zero;
                Resting = true;
            }

            Hang = hang;
            Swing = swing;
            return true;
        }

        /// <summary>The turn a lamp is drawn with, off the square of the frame it hangs from: from that frame's down to its hang, no further than MostTilt.</summary>
        public Quaternion Turn()
        {
            Quaternion turn = Quaternion.FromToRotation(Vector3.down, Hang);
            turn.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }

            return Mathf.Abs(angle) <= MostTilt ? turn : Quaternion.AngleAxis(Mathf.Sign(angle) * MostTilt, axis);
        }

        /// <summary>Hangs it still again at the next down it is given: a replay sought.</summary>
        public void Reset()
        {
            _started = false;
            Swing = Vector3.zero;
            Resting = true;
        }
    }
}
