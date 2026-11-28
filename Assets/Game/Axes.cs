using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The one place the sim's axes become Unity's. The sim is right-handed as the Godot game
    /// is — x toward the bow, y up, z to starboard — and Unity is left-handed, so one axis has
    /// to be mirrored somewhere: here the sim's x and z change places. Unity's +z is her bow,
    /// +x her starboard side and +y up, which keeps starboard on the right of an eye looking
    /// at her bow in both.
    /// </summary>
    public static class Axes
    {
        public static Vector3 Point(Vec3 sim)
        {
            return new Vector3((float)sim.Z, (float)sim.Y, (float)sim.X);
        }

        /// <summary>A point given as the sim names its axes: toward the bow, up, to starboard.</summary>
        public static Vector3 Point(double bow, double up, double starboard)
        {
            return new Vector3((float)starboard, (float)up, (float)bow);
        }

        public static Vec3 ToSim(Vector3 unity)
        {
            return new Vec3(unity.z, unity.y, unity.x);
        }

        /// <summary>
        /// A sim turn as Unity's: the turn that takes Unity's forward to where the sim's takes
        /// her bow, and up to where it takes up. The mirror is in Point, so the third axis follows.
        /// </summary>
        public static Quaternion Rotation(Basis sim)
        {
            return Quaternion.LookRotation(Point(sim.X), Point(sim.Y));
        }

        /// <summary>The unit vector along a look yaw — radians from her bow toward starboard — in a sim plane.</summary>
        public static Vec3 Ahead(double yaw)
        {
            return new Vec3(System.Math.Cos(yaw), 0.0, System.Math.Sin(yaw));
        }
    }
}
