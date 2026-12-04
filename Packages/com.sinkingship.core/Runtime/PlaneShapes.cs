using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// The flat shapes Surfaces' questions are made of, in the ship's x/z plane: where a
    /// circle meets a rectangle, another circle or a stair too steep for it, where a
    /// segment crosses one, and how contacts facing one way merge. Pure functions, nothing
    /// kept.
    /// </summary>
    public static class PlaneShapes
    {
        /// <summary>
        /// How far under a step's reach a body slammed up a ramp is held, so that its feet
        /// still find the ramp within a step.
        /// </summary>
        public const double ClimbMargin = 0.001;

        /// <summary>How far apart two pieces' faces may stand and still be one face (CarriesOn).</summary>
        public const double Seam = 0.001;

        /// <summary>
        /// Whether a body so tall with its feet at a height meets something between a bottom
        /// and a top — it cannot step up onto it, and it is not clear overhead.
        /// </summary>
        public static bool Overlaps(double feet, double bodyHeight, double step, double bottom, double top)
        {
            return feet + step < top && feet + bodyHeight > bottom;
        }

        public static Surfaces.Contact? RectContact(Rect2 rect, Vec2 point, double radius)
        {
            Vec2 closest = point.Clamp(rect.Position, rect.End);
            Vec2 offset = point - closest;
            double distance = offset.Length();
            if (distance > 0.0)
            {
                return distance < radius ? new Surfaces.Contact(offset / distance, radius - distance) : null;
            }

            // The centre is inside: out through the nearest side.
            double[] depths =
            {
                point.X - rect.Position.X, rect.End.X - point.X, point.Y - rect.Position.Y, rect.End.Y - point.Y,
            };
            Vec2[] ways = { Vec2.Left, Vec2.Right, Vec2.Up, Vec2.Down };
            int nearest = 0;
            for (int side = 0; side < 4; side++)
            {
                if (depths[side] < depths[nearest])
                {
                    nearest = side;
                }
            }

            return new Surfaces.Contact(ways[nearest], depths[nearest] + radius);
        }

        /// <summary>
        /// Whether a circle of a radius centred on a point lies wholly inside a rectangle: its
        /// middle the radius or more in from every side, at none of its edges.
        /// </summary>
        public static bool Inside(Rect2 rect, Vec2 point, double radius)
        {
            Vec2 end = rect.End;
            return point.X - rect.Position.X >= radius
                && end.X - point.X >= radius
                && point.Y - rect.Position.Y >= radius
                && end.Y - point.Y >= radius;
        }

        /// <summary>
        /// Whether a rectangle carries on toward a point one of the two faces that meet at a
        /// corner, another rectangle's corner nearest a circle centred there: it stands over
        /// the corner, within Seam, and on past it along one of those faces toward the circle.
        /// The two rectangles' edges are then one edge, and the corner a seam in it (#566).
        /// </summary>
        public static bool CarriesOn(Rect2 rect, Vec2 corner, Vec2 point)
        {
            Vec2 low = rect.Position;
            Vec2 high = rect.End;
            if (corner.X < low.X - Seam || corner.X > high.X + Seam)
            {
                return false;
            }

            if (corner.Y < low.Y - Seam || corner.Y > high.Y + Seam)
            {
                return false;
            }

            if (point.X < corner.X ? low.X < corner.X - Seam : high.X > corner.X + Seam)
            {
                return true;
            }

            return point.Y < corner.Y ? low.Y < corner.Y - Seam : high.Y > corner.Y + Seam;
        }

        public static Surfaces.Contact? CircleContact(Vec2 centre, double circleRadius, Vec2 point, double radius)
        {
            Vec2 offset = point - centre;
            double distance = offset.Length();
            if (distance >= circleRadius + radius)
            {
                return null;
            }

            Vec2 normal = distance > 0.0 ? offset / distance : Vec2.Right;
            return new Surfaces.Contact(normal, circleRadius + radius - distance);
        }

        /// <summary>
        /// What holds back a circle of a radius whose centre at a point stands on a ramp where
        /// it rises above a reach, the highest its feet can step this tick — carried up a steep
        /// stair faster than a step a tick, or onto its side: the least move of back down the
        /// ramp to where the rise runs out, or out through a side or the low end. Never out
        /// through the high end: past a stair's head is the deck it climbs to, standing over a
        /// wall or the hull.
        /// </summary>
        public static Surfaces.Contact ClimbContact(ShipRamp ramp, Vec2 point, double radius, double reach)
        {
            bool xAxis = ramp.Axis == ShipRamp.RampAxis.X;
            int axis = xAxis ? 0 : 1;
            double length = ramp.Area.Size[axis];
            double along = point[axis] - ramp.Area.Position[axis];
            double rise = (ramp.EndHeight - ramp.StartHeight) / length;
            Vec2 outward = xAxis ? Vec2.Right : Vec2.Down;
            Vec2 highEnd = rise > 0.0 ? outward : -outward;

            // A hair under the reach, so the feet find the ramp within a step when grounded.
            double limit = SimMath.Clamp((reach - ClimbMargin - ramp.StartHeight) / rise, 0.0, length);
            Surfaces.Contact best =
                new Surfaces.Contact(-highEnd, SimMath.Abs(along - limit) + (ClimbMargin / SimMath.Abs(rise)));
            Rect2 area = ramp.Area;
            double[] depths =
            {
                point.X - area.Position.X, area.End.X - point.X, point.Y - area.Position.Y, area.End.Y - point.Y,
            };
            Vec2[] ways = { Vec2.Left, Vec2.Right, Vec2.Up, Vec2.Down };
            for (int side = 0; side < 4; side++)
            {
                if (ways[side] == highEnd)
                {
                    continue;
                }

                if (depths[side] + radius < best.Depth)
                {
                    best = new Surfaces.Contact(ways[side], depths[side] + radius);
                }
            }

            return best;
        }

        public static bool SegmentMeetsRect(Vec2 start, Vec2 end, Rect2 rect)
        {
            if (rect.HasPoint(start) || rect.HasPoint(end))
            {
                return true;
            }

            Vec2[] corners =
            {
                rect.Position, new Vec2(rect.End.X, rect.Position.Y), rect.End, new Vec2(rect.Position.X, rect.End.Y),
            };
            for (int index = 0; index < 4; index++)
            {
                Vec2 sideStart = corners[index];
                Vec2 sideEnd = corners[(index + 1) % 4];
                if (Geometry2D.SegmentIntersectsSegment(start, end, sideStart, sideEnd))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The part of the segment from a start to an end inside a rectangle, as (from, to)
        /// fractions along it; empty (from > to) when it misses.
        /// </summary>
        public static Vec2 SegmentInRect(Vec2 start, Vec2 end, Rect2 rect)
        {
            double low = 0.0;
            double high = 1.0;
            Vec2 delta = end - start;
            for (int axis = 0; axis < 2; axis++)
            {
                double lower = rect.Position[axis];
                double upper = rect.End[axis];
                if (SimMath.IsZeroApprox(delta[axis]))
                {
                    if (start[axis] < lower || start[axis] > upper)
                    {
                        return new Vec2(double.PositiveInfinity, double.NegativeInfinity);
                    }

                    continue;
                }

                double first = (lower - start[axis]) / delta[axis];
                double second = (upper - start[axis]) / delta[axis];
                low = SimMath.Max(low, SimMath.Min(first, second));
                high = SimMath.Min(high, SimMath.Max(first, second));
            }

            return low <= high ? new Vec2(low, high).Held() : new Vec2(double.PositiveInfinity, double.NegativeInfinity);
        }

        /// <summary>
        /// The part of the segment from a start to an end inside the circle of a radius round
        /// a centre, as (from, to) fractions along it; empty (from > to) when it misses.
        /// </summary>
        public static Vec2 SegmentInCircle(Vec2 start, Vec2 end, Vec2 centre, double radius)
        {
            Vec2 delta = end - start;
            double a = delta.LengthSquared();
            Vec2 offset = start - centre;
            double b = offset.Dot(delta);
            double discriminant = (b * b) - (a * (offset.LengthSquared() - (radius * radius)));
            if (a == 0.0 || discriminant < 0.0)
            {
                return new Vec2(double.PositiveInfinity, double.NegativeInfinity);
            }

            double root = SimMath.Sqrt(discriminant);
            double low = SimMath.Max(0.0, (-b - root) / a);
            double high = SimMath.Min(1.0, (-b + root) / a);
            return low <= high ? new Vec2(low, high).Held() : new Vec2(double.PositiveInfinity, double.NegativeInfinity);
        }

        /// <summary>
        /// Touching shapes facing the same way — two railing spans end to end, a deck over
        /// the house it stands on — hold a body back once, not twice; the deepest names what
        /// holds it. Merged in the list itself, which its asker made for the answer: those kept
        /// are its first ones, each direction's where its first contact stood, in their order.
        /// </summary>
        public static List<Surfaces.Contact> DeepestPerDirection(List<Surfaces.Contact> contacts)
        {
            if (contacts.Count < 2)
            {
                return contacts;
            }

            // The kept are the list's first kept: one is never written over before it is read.
            int kept = 0;
            for (int at = 0; at < contacts.Count; at++)
            {
                Surfaces.Contact contact = contacts[at];
                bool merged = false;
                for (int was = 0; was < kept; was++)
                {
                    Surfaces.Contact other = contacts[was];
                    if (other.Normal.IsEqualApprox(contact.Normal))
                    {
                        if (contact.Depth > other.Depth)
                        {
                            other.Depth = contact.Depth;
                            other.Railing = contact.Railing;
                            other.Prop = contact.Prop;
                        }

                        merged = true;
                        break;
                    }
                }

                if (!merged)
                {
                    contacts[kept] = contact;
                    kept += 1;
                }
            }

            contacts.RemoveRange(kept, contacts.Count - kept);
            return contacts;
        }
    }
}
