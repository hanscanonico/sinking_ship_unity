using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// What a body hangs by (the Rust game's ADR 0106): a railing of the frame's layout, its hands
    /// on the rail's top, or an open deck edge, its hands on the deck; named by the number a seat
    /// keeps (PlayerState.Hang): a railing's index plus one, an edge's below zero (Edge).
    /// </summary>
    public static class HangHolds
    {
        /// <summary>
        /// How far off a hold's line a body hanging by it stands, past its radius: a hair, so the
        /// railing it holds is not one it is in.
        /// </summary>
        public const double Clear = 0.001;

        /// <summary>
        /// A hold as a frame's surfaces have it: a span in the deck plane, the way onto its
        /// platform, and the height a body's hands grip it at.
        /// </summary>
        public sealed class Hold
        {
            public readonly Vec2 From;
            public readonly Vec2 To;

            /// <summary>Unit vector in the deck plane from the span onto its platform.</summary>
            public readonly Vec2 Onto;

            public readonly double Hands;
            public readonly int Platform;

            public Hold(Vec2 from, Vec2 to, Vec2 onto, double hands, int platform)
            {
                From = from;
                To = to;
                Onto = onto;
                Hands = hands;
                Platform = platform;
            }

            /// <summary>The nearest point of the span to a point, in the deck plane.</summary>
            public Vec2 Nearest(Vec2 point)
            {
                return Geometry2D.GetClosestPointToSegment(point, From, To);
            }

            /// <summary>The span's way, a unit vector from its first end to its last.</summary>
            public Vec2 Along()
            {
                return (To - From).Normalized();
            }
        }

        /// <summary>The number a railing is held by.</summary>
        public static int Railing(int index)
        {
            return index + 1;
        }

        /// <summary>
        /// The number a platform's side is held by: 0 its least z, 1 its most x, 2 its most z, 3
        /// its least x.
        /// </summary>
        public static int Edge(int platform, int side)
        {
            return -1 - ((platform * 4) + side);
        }

        /// <summary>
        /// The hold a number names, as a frame's surfaces have it now: null for nothing, for a
        /// railing broken or a platform gone, or for a number the frame has not got.
        /// </summary>
        public static Hold? Of(Surfaces surfaces, BrawlRules rules, int hang)
        {
            if (hang > 0)
            {
                int index = hang - 1;
                if (index >= surfaces.Railings.Count || surfaces.RailGone[index] == 1)
                {
                    return null;
                }

                ShipRailing railing = surfaces.Railings[index];
                double deck = surfaces.Platforms[railing.Platform].Height;
                return new Hold(railing.From, railing.To, surfaces.RailNormals[index], deck + rules.RailingHeight, railing.Platform);
            }

            if (hang < 0)
            {
                int named = -1 - hang;
                int platform = named / 4;
                if (platform >= surfaces.PlatformCount() || surfaces.Gone[platform] == 1)
                {
                    return null;
                }

                return Side(surfaces, platform, named % 4);
            }

            return null;
        }

        /// <summary>A platform's side as a hold.</summary>
        private static Hold Side(Surfaces surfaces, int platform, int side)
        {
            ShipPlatform deck = surfaces.Platforms[platform];
            Vec2 low = deck.Area.Position;
            Vec2 high = deck.Area.End;
            switch (side)
            {
                case 0:
                    return new Hold(low, new Vec2(high.X, low.Y), new Vec2(0.0, 1.0), deck.Height, platform);
                case 1:
                    return new Hold(new Vec2(high.X, low.Y), high, new Vec2(-1.0, 0.0), deck.Height, platform);
                case 2:
                    return new Hold(high, new Vec2(low.X, high.Y), new Vec2(0.0, -1.0), deck.Height, platform);
                default:
                    return new Hold(new Vec2(low.X, high.Y), low, new Vec2(1.0, 0.0), deck.Height, platform);
            }
        }

        /// <summary>
        /// The hold a body so tall with its feet at a point catches at a Grab press, or 0: the
        /// nearest railing or open edge within hang_reach of its circle, gripped between its waist
        /// and hang_reach over its head; in the air (aloft), or by an edge, only one it is not over
        /// the platform of by more than its radius. Of a railing and the edge it runs along, as
        /// near, the railing: its hands are higher, and it is asked first.
        /// </summary>
        public static int Find(Surfaces surfaces, BrawlRules rules, Vec3 feet, double height, bool aloft)
        {
            Vec2 point = new Vec2(feet.X, feet.Z);
            double reach = rules.BodyRadius + rules.HangReach;
            double lowest = feet.Y + (height * 0.5);
            double highest = feet.Y + height + rules.HangReach;
            Rect2 box = new Rect2(point - (Vec2.One * reach), Vec2.One * reach * 2.0);
            int best = 0;
            double nearest = double.PositiveInfinity;
            foreach (int index in surfaces.RailGrid.Near(box, lowest - rules.RailingHeight, highest - rules.RailingHeight))
            {
                Hold? hold = Of(surfaces, rules, Railing(index));
                if (hold != null && Reaches(hold, rules, point, lowest, highest, aloft, false, reach, ref nearest))
                {
                    best = Railing(index);
                }
            }

            // Copied: whether an edge is open asks the grid again (Open, Surfaces.Under).
            List<int> near = new List<int>(surfaces.Grid.Near(box));
            foreach (int surface in near)
            {
                if (surface >= surfaces.PlatformCount() || surfaces.Gone[surface] == 1)
                {
                    continue;
                }

                for (int side = 0; side < 4; side++)
                {
                    Hold hold = Side(surfaces, surface, side);
                    if (hold.Hands < lowest || hold.Hands > highest)
                    {
                        continue;
                    }

                    if (Open(surfaces, rules, hold, point)
                        && Reaches(hold, rules, point, lowest, highest, aloft, true, reach, ref nearest))
                    {
                        best = Edge(surface, side);
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Whether a body's hands at a point reach a hold nearer than any before it (nearest,
        /// brought in when so): gripped within its heights, within reach of the point, and — in
        /// the air, or by an edge — from no further onto its platform than its radius.
        /// </summary>
        private static bool Reaches(
            Hold hold,
            BrawlRules rules,
            Vec2 point,
            double lowest,
            double highest,
            bool aloft,
            bool edge,
            double reach,
            ref double nearest)
        {
            if (hold.Hands < lowest || hold.Hands > highest)
            {
                return false;
            }

            Vec2 off = point - hold.Nearest(point);
            double distance = off.Length();
            double inside = off.Dot(hold.Onto);
            if (distance > reach || ((aloft || edge) && inside > rules.BodyRadius))
            {
                return false;
            }

            if (distance >= nearest)
            {
                return false;
            }

            nearest = distance;
            return true;
        }

        /// <summary>
        /// Whether a deck edge drops away off its platform by the point of it nearest a point: no
        /// surface within a step of the deck just past it.
        /// </summary>
        private static bool Open(Surfaces surfaces, BrawlRules rules, Hold hold, Vec2 point)
        {
            Vec2 past = hold.Nearest(point) - (hold.Onto * Clear * 10.0);
            return surfaces.Under(new Vec3(past.X, hold.Hands, past.Y), rules.StepHeight) == Surfaces.None;
        }

        /// <summary>
        /// Where a body hanging by a hold stands in the deck plane, by its nearest point: off the
        /// line on the side side (1 onto its platform, -1 off it) by its radius and a hair.
        /// </summary>
        public static Vec2 Beside(Hold hold, Vec2 at, double side, double radius)
        {
            return at + (hold.Onto * (side * (radius + Clear)));
        }

        /// <summary>
        /// The point of a hold's span by metres along it from a point's nearest point of it, kept
        /// within its ends.
        /// </summary>
        public static Vec2 MovedAlong(Hold hold, Vec2 point, double by)
        {
            Vec2 span = hold.To - hold.From;
            double length = span.Length();
            if (length <= 0.0)
            {
                return hold.From;
            }

            double along = (point - hold.From).Dot(span) / length;
            return hold.From + (span * (SimMath.Clamp(along + by, 0.0, length) / length));
        }
    }
}
