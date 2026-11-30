using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// How far inside an opening in her side the room behind it begins: the face toward the
    /// room of the innermost wall of her data that stands behind the whole of the opening,
    /// across her within Most of it — the steamer's engine room is lined 1.1 m in from her
    /// plating, with a bunker's space between. A porthole's jet hangs off that face (PourPlan),
    /// so it is seen from the room and not poured into the space behind its lining.
    /// Engine-free: her layout's boxes, ship space.
    /// </summary>
    public static class ShellLining
    {
        /// <summary>The furthest in from an opening's plane a wall may stand and still line her side there.</summary>
        public const double Most = 1.6;

        /// <summary>The thickest a wall may be.</summary>
        public const double Thickest = 0.3;

        /// <summary>
        /// How far in from the plane of an opening in a wall across her (facing along z), toward
        /// a point of hers inside, the innermost lining's face toward that point stands: 0 where
        /// no wall lines her there.
        /// </summary>
        public static double Depth(ShipLayout layout, ShipOpening opening, double inward)
        {
            if (opening.Facing() != 2 || inward == 0.0)
            {
                return 0.0;
            }

            Vec3 centre = opening.Centre;
            double half = opening.Size.X * 0.5;
            double bottom = centre.Y - (opening.Size.Y * 0.5);
            double top = centre.Y + (opening.Size.Y * 0.5);
            double plane = centre.Z;
            double deepest = 0.0;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape != ShipBlocker.BlockerShape.Box || blocker.Bottom > bottom || blocker.Top < top)
                {
                    continue;
                }

                Rect2 area = blocker.Area;
                if (area.Size.Y > Thickest || area.Position.X > centre.X - half || area.End.X < centre.X + half)
                {
                    continue;
                }

                // Its two faces, in from the plane toward the inside: the one further in is toward the room.
                double near = (area.Position.Y - plane) * Math.Sign(inward);
                double far = (area.End.Y - plane) * Math.Sign(inward);
                double face = Math.Max(near, far);
                if (Math.Min(near, far) < -0.05 || face > Most)
                {
                    continue;
                }

                deepest = Math.Max(deepest, face);
            }

            return deepest;
        }
    }
}
