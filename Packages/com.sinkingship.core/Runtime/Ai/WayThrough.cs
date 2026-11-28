using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// Where the walk graph's portals stand, so that a route goes where a body could get through
    /// (§7, #501). Along a flight, no other flight over it takes a body off it, no solid stands in
    /// its run, and it has the headroom to crawl at least. Through a
    /// doorway one way, somewhere across its width a body BotFloorWay.Snug of its radius round
    /// stands on its floor a body's depth inside, clear of everything the sim holds a body back
    /// by, and walks straight out as deep past its line with nothing pushing it back the way it
    /// came. It stands on the side it comes from, not first past the line: a stair run on under
    /// a doorway, down in its well under the floor, is no way out of the room whose floor its
    /// railings fence off (#551). WalkDoors asks too that it stands in the zone the way leads out
    /// of, and comes to stand in the one it leads into: on a stair a body is in the zone of the
    /// end it is nearer, so a stair run on through a doorway is no way into the room past it
    /// either (#575). Standing on the line it stands a hair on the room's side: a stair's head or
    /// another room's floor that begins there is not the room's (#561). The sim holds a body on a
    /// stair by the railings along its sides by its head (#552), and so is it held here.
    ///
    /// Where neither is true, a route through walks a bot into it for good: there is no way round
    /// to find, so the graph leaves it out. Two flights stacked in one well, the lower one under
    /// the upper's wedge: a body walking down the upper one walks on along the lower one's head.
    /// A flight under a deck too low to crawl under, or with a solid standing in its run (the
    /// layout lint holds every ship to none of either, EveryFlightIsWalkedEndToEnd,
    /// #541). A railing holds a body on the side it came from, whatever floor it stepped from
    /// (#592), so a doorway across a railed hole's edge lets no body across it either way. A
    /// stair's high end in a doorway, machinery or furniture against it, a railing in a doorway
    /// between two rooms. The layout lint holds every ship's rooms to a way out and back in that
    /// a body takes (#514), so none is sealed off the graph by what it leaves out
    /// (NoSealedRoom). Asked of Surfaces once, as the graph is built, before any crate or
    /// broken railing is honoured.
    /// </summary>
    public static class WayThrough
    {
        /// <summary>How far apart along a flight's middle, and across a doorway, a body is tried, in metres.</summary>
        public const double Stride = 0.125;

        /// <summary>
        /// How far apart across a doorway a body is tried again where no body got through it every
        /// Stride: a way through can lie between them (No. 1 hold's join on the orlop, #514).
        /// </summary>
        public const double Fine = 0.03125;

        /// <summary>
        /// How much higher than the flight another flight must stand over a point of it to take a
        /// body off it there: two flights meeting end to end at one height do not.
        /// </summary>
        public const double Over = 0.01;

        /// <summary>
        /// How far a contact's normal may turn against a body's way through a doorway, as a cosine,
        /// before it pushes the body back: a jamb's, square across the way, does not.
        /// </summary>
        public const double Back = 0.5;

        /// <summary>
        /// How much of a body's radius round its feet a flight's middle is looked at by for a solid
        /// standing in its run (SolidIn), as BotFooting.Walled looks: the sides of a ladder's well a
        /// body's width wide stand clear of it.
        /// </summary>
        public const double Inside = 0.1;

        /// <summary>
        /// How far on the room's side of a doorway's line a body standing on it is read: the floor
        /// there is the room's, not one that begins at the line.
        /// </summary>
        public const double Hair = 0.001;

        /// <summary>
        /// Whether a way may begin where a body stands with its feet at a point on a surface, the
        /// way out (WalkDoors.Begins).
        /// </summary>
        public delegate bool Begins(Vec3 point, int surface, Vec2 outward);

        /// <summary>
        /// Whether a body could walk a layout's ramp from end to end along its middle
        /// (FlightFault), its feet standing in nothing anywhere along it (SolidIn).
        /// </summary>
        public static bool Flight(Surfaces surfaces, BrawlRules rules, ShipLayout layout, int index)
        {
            return FlightFault(surfaces, rules, layout, index).Length == 0
                && SolidIn(surfaces, rules, layout, index) == Vec3.Inf;
        }

        /// <summary>
        /// The first point along a layout's ramp's middle, every Stride, where a body's feet would
        /// stand inside something that holds it back (Surfaces.ObstacleContacts, as
        /// BotFooting.Walled asks it): a solid standing in the flight's run, its top more than a
        /// step over the flight there — a body walking down it walks into its face, and up it into
        /// its other one; Vec3.Inf where nothing does.
        /// </summary>
        public static Vec3 SolidIn(Surfaces surfaces, BrawlRules rules, ShipLayout layout, int index)
        {
            foreach (Vec3 feet in Along(layout.Ramps[index]))
            {
                List<Surfaces.Contact> contacts = surfaces.ObstacleContacts(
                    feet,
                    rules.BodyRadius * Inside,
                    rules.BodyHeight,
                    rules.StepHeight,
                    Surfaces.None,
                    rules.CrawlHeight,
                    rules.BodyRadius);
                if (contacts.Count != 0)
                {
                    return feet;
                }
            }

            return Vec3.Inf;
        }

        /// <summary>
        /// Why no body could walk a layout's ramp from end to end along its middle, or "" when one
        /// could: taken off it onto a higher flight between its ends (Surfaces.Under), else,
        /// somewhere along it, too little headroom over it even to crawl.
        /// </summary>
        public static string FlightFault(Surfaces surfaces, BrawlRules rules, ShipLayout layout, int index)
        {
            int surface = surfaces.RampSurface(index);
            List<Vec3> points = Along(layout.Ramps[index]);
            foreach (Vec3 feet in points)
            {
                int on = surfaces.Under(feet, rules.StepHeight);
                if (on != surface
                    && on != Surfaces.None
                    && surfaces.IsRamp(on)
                    && surfaces.HeightAt(on, feet) > feet.Y + Over)
                {
                    return "stacked under another flight";
                }
            }

            foreach (Vec3 feet in points)
            {
                double over = surfaces.Ceiling(feet, rules.StepHeight) - feet.Y;
                if (over < rules.CrawlHeight)
                {
                    return SimText.Fixed(over, 2) + " m over " + feet + ", too low to crawl";
                }
            }

            return "";
        }

        /// <summary>The points along a ramp's middle a body is tried at, every Stride between its ends.</summary>
        private static List<Vec3> Along(ShipRamp ramp)
        {
            bool alongX = ramp.Axis == ShipRamp.RampAxis.X;
            double length = alongX ? ramp.Area.Size.X : ramp.Area.Size.Y;
            Vec2 middle = ramp.Area.GetCenter();
            int steps = SimMath.CeilToInt(length / Stride);
            List<Vec3> points = new List<Vec3>();
            for (int step = 1; step < steps; step++)
            {
                double share = (double)step / steps;
                double x = alongX ? ramp.Area.Position.X + (ramp.Area.Size.X * share) : middle.X;
                double z = alongX ? middle.Y : ramp.Area.Position.Y + (ramp.Area.Size.Y * share);
                points.Add(new Vec3(x, ramp.HeightAt(x, z), z));
            }

            return points;
        }

        /// <summary>
        /// Where the walk graph's portals through a door, out of its room's floor at a height and
        /// back in, stand: as offsets from its middle toward its To end (Doorway), tried every
        /// Stride across it, then, where no body got through, every Fine; only offsets from low to
        /// high — the lane of a wide doorway that gives onto the floor past it, not onto a stair
        /// beside it (WalkDoors); NaN for a way no body goes, which the graph leaves out. Only the
        /// way out where ways is 1. Each way begins only where begins lets it (Crosses).
        /// </summary>
        public static double[] Crossings(
            Surfaces surfaces,
            BrawlRules rules,
            ShipRoom.Door door,
            double floorHeight,
            double low = double.NegativeInfinity,
            double high = double.PositiveInfinity,
            int ways = 2,
            Begins? begins = null)
        {
            double[] offs = new double[ways];
            Vec2[] outs = { door.Outward, -door.Outward };
            for (int way = 0; way < ways; way++)
            {
                Vec2 outward = outs[way];
                double off = Doorway(surfaces, rules, door, floorHeight, outward, true, Stride, low, high, begins);
                if (double.IsNaN(off))
                {
                    off = Doorway(surfaces, rules, door, floorHeight, outward, true, Fine, low, high, begins);
                }

                offs[way] = off;
            }

            return offs;
        }

        /// <summary>
        /// Where along a door a body could go out through it from its room's floor at a height the
        /// way outward (its outward, or back in): how far from its middle toward its To end, tried
        /// at the middle, then every stride out from it either way, as far as a body's radius in
        /// from each jamb (Crosses), and only from low to high, held back by railings too unless
        /// rails is false, and beginning only where begins lets it (Crosses); NaN where nowhere. A
        /// stride finer than Stride skips the points Stride apart, which Crossings has tried
        /// already.
        /// </summary>
        public static double Doorway(
            Surfaces surfaces,
            BrawlRules rules,
            ShipRoom.Door door,
            double floorHeight,
            Vec2 outward,
            bool rails = true,
            double stride = Stride,
            double low = double.NegativeInfinity,
            double high = double.PositiveInfinity,
            Begins? begins = null)
        {
            double room = SimMath.Max((door.Width() * 0.5) - rules.BodyRadius, 0.0);
            int steps = SimMath.FloorToInt(room / stride);
            for (int index = 0; index < (steps * 2) + 1; index++)
            {
                double off = stride * SimMath.CeilToInt(index * 0.5) * (index % 2 == 1 ? 1.0 : -1.0);
                if (off < low || off > high || (stride < Stride && SimMath.IsZeroApprox(SimMath.Fmod(off, Stride))))
                {
                    continue;
                }

                Vec3 at = Across(door, off, floorHeight);
                if (Crosses(surfaces, rules, new Vec2(at.X, at.Z), outward, floorHeight, rails, begins))
                {
                    return off;
                }
            }

            return double.NaN;
        }

        /// <summary>
        /// The point on a door's line off from its middle toward its To end, at a floor's height.
        /// </summary>
        public static Vec3 Across(ShipRoom.Door door, double off, double floorHeight)
        {
            Vec2 at = door.Middle() + ((door.To - door.From).Normalized() * off);
            return new Vec3(at.X, floorHeight, at.Y);
        }

        /// <summary>
        /// Whether a body could walk straight through a point on a doorway's line the way
        /// outward: from where it first stands clear on the room's side — a body's radius before
        /// the line at most, every Stride nearer, on the line at the last, a Hair on the room's side
        /// of it, never first past it — on until it stands clear past it, its feet on a floor or a
        /// stair all the way and nothing pushing it back (Back); the railings the sim holds it by
        /// among what holds it unless rails is false: a floor's own, on a stair those along
        /// its sides by its head (Surfaces.RailContacts, #552, #561), and, walking on from the
        /// stride before, the floor's it stepped from and any it crossed, on the side it came from
        /// (#592). Where begins is given, it stands there only where begins(feet, surface, outward)
        /// is true — in the zone the way leads out of (WalkDoors.Begins) — and clear past the line
        /// only where begins(feet, surface, -outward) is: where the way back would begin, in the
        /// zone it leads into.
        /// </summary>
        private static bool Crosses(
            Surfaces surfaces,
            BrawlRules rules,
            Vec2 at,
            Vec2 outward,
            double floorHeight,
            bool rails,
            Begins? begins)
        {
            double radius = rules.BodyRadius * BotFloorWay.Snug;
            int depth = SimMath.CeilToInt(rules.BodyRadius / Stride);
            double feet = floorHeight;
            bool stood = false;

            // Where it stood the stride before, and on what, once it stands: the railings hold it as
            // the sim holds a body walking there from that point (#592).
            Vec2 came = Vec2.Inf;
            int stoodOn = Surfaces.None;
            for (int step = -depth; step < depth + 1; step++)
            {
                Vec2 flat = at + (outward * (Stride * step));
                if (step == 0 && !stood)
                {
                    flat -= outward * Hair;
                }

                Vec3 point = new Vec3(flat.X, feet, flat.Y);
                int surface = surfaces.Under(point, rules.StepHeight);
                if (surface == Surfaces.None)
                {
                    if (stood || step >= 0)
                    {
                        return false;
                    }

                    continue;
                }

                point = point.WithY(surfaces.HeightAt(surface, point));
                List<Surfaces.Contact> held = surfaces.ObstacleContacts(
                    point, radius, rules.BodyHeight, rules.StepHeight, Surfaces.None, rules.CrawlHeight);
                if (rails)
                {
                    held.AddRange(
                        surfaces.RailContacts(
                            point,
                            radius,
                            stood ? stoodOn : surface,
                            rules.StepHeight,
                            rules.RailingHeight,
                            came));
                }

                if (stood
                    && step > 0
                    && held.Count == 0
                    && (begins == null || begins(point, surface, -outward)))
                {
                    return true;
                }

                if (!stood)
                {
                    stood = held.Count == 0 && (begins == null || begins(point, surface, outward));
                    if (!stood && step == 0)
                    {
                        return false;
                    }

                    feet = stood ? point.Y : feet;
                    came = stood ? flat : came;
                    stoodOn = surface;
                    continue;
                }

                feet = point.Y;
                came = flat;
                stoodOn = surface;
                foreach (Surfaces.Contact contact in held)
                {
                    if (contact.Normal.Dot(outward) < -Back)
                    {
                        return false;
                    }
                }
            }

            return false;
        }
    }
}
