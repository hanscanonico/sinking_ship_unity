using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// How a funnel the sinking fells (SH31, FunnelFall) comes to rest on her, as her layout
    /// lays out what is in its way (D6): where it breaks off — its foot, or where it rises out
    /// of a roof it stands through — and how far over it goes, tipped over its rim there on
    /// the side it falls until its underside meets a wall's top, a roof or a deck. One answer
    /// for the two that ask: FallenFunnels, for what the funnel lying there holds back, and
    /// FunnelArt, which draws it — a funnel propped on a deckhouse holds nobody inside the
    /// deckhouse under it (#790). Ship-local metres.
    /// </summary>
    public static class FunnelRest
    {
        /// <summary>How far over, in degrees, it lies with nothing in its way: flat on its deck.</summary>
        public const double DownDeg = 90.0;

        /// <summary>
        /// How far apart, in metres, its path is sampled for what it lands on, and how far over
        /// a top must stand above its foot to hold it.
        /// </summary>
        public const double Sample = 0.1;
        public const double Clear = 0.02;

        /// <summary>
        /// How high a fitting's funnel breaks off as it falls on a layout: at its foot, or
        /// where it rises out of a roof or a deck it stands through — a deck over its foot
        /// that holds it as it goes over, never one it falls into.
        /// </summary>
        public static double BreaksAt(ShipLayout layout, ShipFitting fitting)
        {
            double foot = fitting.Base.Y;
            double top = foot + fitting.Height;
            Vec2 at = new Vec2(fitting.Base.X, fitting.Base.Z);
            double pierced = foot;
            List<object> found = Over(layout, fitting, foot, new Rect2(at, Vec2.Zero));
            foreach (Vec2 span in SpansAt(found, at))
            {
                if (span.Y < top)
                {
                    pierced = SimMath.Max(pierced, span.Y);
                }
            }

            return pierced;
        }

        /// <summary>
        /// How far over, in degrees, a fall's funnel comes to rest on a layout, broken off so
        /// high (BreaksAt): tipped over the rim there, where its underside first meets the top
        /// of a blocker — a deckhouse's wall or roof — or a deck standing over its foot in its
        /// path, as the layout lays them out (D6); DownDeg, flat on what it broke off from,
        /// when nothing is in its way. Its path is its width wide, as long as it stands over
        /// its break.
        /// </summary>
        public static double Resting(ShipLayout layout, FunnelFall fall, double foot)
        {
            ShipFitting fitting = fall.Fitting;
            double length = fitting.Base.Y + fitting.Height - foot;
            Vec2 across = new Vec2(fall.Along.Y, -fall.Along.X);
            Vec3 tips = Rim(fall, foot);
            Vec2 from = new Vec2(tips.X, tips.Z);
            Vec2 tipAt = from + (fall.Along * length);
            Rect2 path = new Rect2(from, Vec2.Zero).Expand(tipAt).Grow(fitting.Radius);
            List<object> found = Over(layout, fitting, foot, path);
            double best = SimMath.DegToRad(DownDeg);
            int count = SimMath.CeilToInt(length / Sample);
            double[] sides = { -1.0, 0.0, 1.0 };
            for (int at = 1; at < count; at++)
            {
                double reach = length * at / count;

                // How high the tip stands as it first reaches this far: anything wholly over
                // that it passes under.
                double tip = SimMath.Sqrt((length * length) - (reach * reach));
                double meets = SimMath.Asin(reach / length);
                if (meets >= best)
                {
                    break;
                }

                foreach (double side in sides)
                {
                    Vec2 point = from + (fall.Along * reach) + (across * (fitting.Radius * side));
                    foreach (Vec2 span in SpansAt(found, point))
                    {
                        double low = span.X - foot;
                        double high = span.Y - foot;
                        if (high <= Clear || low > tip)
                        {
                            continue;
                        }

                        double angle = high >= tip ? meets : SimMath.Atan2(reach, high);
                        best = SimMath.Min(best, angle);
                    }
                }
            }

            return SimMath.RadToDeg(best);
        }

        /// <summary>
        /// The point it tips over of a fall's funnel broken off so high: its rim there on the
        /// side it falls.
        /// </summary>
        public static Vec3 Rim(FunnelFall fall, double foot)
        {
            ShipFitting fitting = fall.Fitting;
            Vec2 along = new Vec2(fitting.Base.X, fitting.Base.Z) + (fall.Along * fitting.Radius);
            return new Vec3(along.X, foot, along.Y);
        }

        /// <summary>
        /// The blockers and decks of a layout standing over a foot anywhere in an area (x/z) —
        /// never the blocker the fitting stands on.
        /// </summary>
        private static List<object> Over(ShipLayout layout, ShipFitting fitting, double foot, Rect2 area)
        {
            List<object> found = new List<object>();
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Top <= foot || FallenFunnels.StandsOn(fitting, blocker))
                {
                    continue;
                }

                Vec2 round = new Vec2(blocker.Radius, blocker.Radius);
                Rect2 bounds = blocker.Area;
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
                {
                    bounds = new Rect2(blocker.Centre - round, round * 2.0);
                }

                if (Meets(bounds, area))
                {
                    found.Add(blocker);
                }
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height > foot && Meets(platform.Area, area))
                {
                    found.Add(platform);
                }
            }

            return found;
        }

        /// <summary>
        /// The bottom and top heights of each thing found (Over) standing at a point (x/z): a
        /// blocker's, from its bottom to its top; a deck's, its height.
        /// </summary>
        private static List<Vec2> SpansAt(List<object> found, Vec2 point)
        {
            List<Vec2> spans = new List<Vec2>();
            foreach (object thing in found)
            {
                if (thing is ShipPlatform platform)
                {
                    if (platform.Contains(point.X, point.Y))
                    {
                        spans.Add(new Vec2(platform.Height, platform.Height));
                    }

                    continue;
                }

                ShipBlocker blocker = (ShipBlocker)thing;
                bool inside;
                if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
                {
                    inside = point.DistanceTo(blocker.Centre) <= blocker.Radius;
                }
                else
                {
                    inside = Covers(blocker.Area, point);
                }

                if (inside)
                {
                    spans.Add(new Vec2(blocker.Bottom, blocker.Top));
                }
            }

            return spans;
        }

        /// <summary>Whether two rectangles overlap or touch.</summary>
        private static bool Meets(Rect2 a, Rect2 b)
        {
            return a.Position.X <= b.End.X
                && b.Position.X <= a.End.X
                && a.Position.Y <= b.End.Y
                && b.Position.Y <= a.End.Y;
        }

        /// <summary>Whether an area holds a point, its edges with it.</summary>
        private static bool Covers(Rect2 area, Vec2 point)
        {
            return point.X >= area.Position.X
                && point.X <= area.End.X
                && point.Y >= area.Position.Y
                && point.Y <= area.End.Y;
        }
    }
}
