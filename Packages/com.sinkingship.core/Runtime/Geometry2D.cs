namespace SinkingShip.Core
{
    /// <summary>The two questions of Godot's Geometry2D the sim asks, by its own formulas.</summary>
    public static class Geometry2D
    {
        /// <summary>The point of the segment from a to b nearest a point.</summary>
        public static Vec2 GetClosestPointToSegment(Vec2 point, Vec2 a, Vec2 b)
        {
            Vec2 p = point - a;
            Vec2 n = b - a;
            double l2 = n.LengthSquared();
            if (l2 < 1e-20)
            {
                return a;
            }

            double d = n.Dot(p) / l2;
            if (d <= 0.0)
            {
                return a;
            }

            if (d >= 1.0)
            {
                return b;
            }

            return a + (n * d);
        }

        /// <summary>
        /// Whether two segments cross (Godot's segment_intersects_segment, asked only whether
        /// it gives a point): never two that are parallel or lie along one line.
        /// </summary>
        public static bool SegmentIntersectsSegment(Vec2 fromA, Vec2 toA, Vec2 fromB, Vec2 toB)
        {
            Vec2 b = toA - fromA;
            Vec2 c = fromB - fromA;
            Vec2 d = toB - fromA;
            double abLen = b.Dot(b);
            if (abLen <= 0.0)
            {
                return false;
            }

            Vec2 bn = b / abLen;
            c = new Vec2((c.X * bn.X) + (c.Y * bn.Y), (c.Y * bn.X) - (c.X * bn.Y));
            d = new Vec2((d.X * bn.X) + (d.Y * bn.Y), (d.Y * bn.X) - (d.X * bn.Y));

            // Fail if C x B and D x B have the same sign (segments don't intersect).
            if ((c.Y < -SimMath.Epsilon && d.Y < -SimMath.Epsilon) || (c.Y > SimMath.Epsilon && d.Y > SimMath.Epsilon))
            {
                return false;
            }

            // Fail if segments are parallel or colinear.
            if (SimMath.IsEqualApprox(c.Y, d.Y))
            {
                return false;
            }

            double abPos = d.X + ((c.X - d.X) * d.Y / (d.Y - c.Y));

            // Fail if segment C-D crosses line A-B outside of segment A-B.
            return !(abPos < 0.0 || abPos > 1.0);
        }
    }
}
