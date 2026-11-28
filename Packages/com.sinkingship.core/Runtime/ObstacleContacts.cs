using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// Surfaces' working of what holds a body back in the deck plane
    /// (Surfaces.ObstacleContacts, D6). Surfaces stays the only door: it alone asks this,
    /// handing itself in, and this reads Surfaces' own lists as Surfaces keeps them, holding
    /// nothing of its own. (In the Godot game it is an object that also keeps the mirror of a
    /// Surfaces in the game's extension, made the first time it is asked for and told of
    /// every change Surfaces.honour() makes — native() and honoured(); with no extension
    /// there is nothing to keep, and its GDScript working is these functions.)
    /// </summary>
    public static class ObstacleContacts
    {
        /// <summary>Surfaces.ObstacleContacts of a Surfaces.</summary>
        public static List<Surfaces.Contact> Contacts(
            Surfaces surfaces,
            Vec3 shipPoint,
            double radius,
            double bodyHeight,
            double step,
            int exceptProp,
            double crawlHeight,
            double crawlReach,
            bool there)
        {
            Surfaces s = surfaces;
            List<double> tops = s.Tops;
            List<double> bottoms = s.Bottoms;
            int firstTop = s.FirstTop;
            int firstRamp = s.FirstRamp;
            List<Surfaces.Contact> contactsFound = new List<Surfaces.Contact>();

            // Every flat piece that holds the body — a box blocker, a deck — and the contacts with
            // their corners, each with its corner and its piece, for Unseam.
            List<Rect2> flats = new List<Rect2>();
            List<Surfaces.Contact> cornered = new List<Surfaces.Contact>();
            List<Vec2> corneredAt = new List<Vec2>();
            List<int> corneredOf = new List<int>();
            Vec2 point = new Vec2(shipPoint.X, shipPoint.Z);
            double feet = shipPoint.Y;

            // Overlaps' two heights, once: what the body can step onto stands under the first,
            // and its head is at the second.
            double reachUp = feet + step;
            double head = feet + bodyHeight;
            double reachIn = crawlReach < 0.0 ? radius : crawlReach;
            Rect2 box = new Rect2(point - new Vec2(radius, radius), new Vec2(radius, radius) * 2.0);
            List<int> near = s.Grid.Near(box, reachUp, head);
            int stair = Surfaces.Unasked;
            foreach (int surface in near)
            {
                if (surface < firstTop)
                {
                    continue;
                }

                if (!(reachUp < tops[surface] && head > bottoms[surface]))
                {
                    continue;
                }

                if (stair == Surfaces.Unasked)
                {
                    stair = StairUnder(s, point, feet, step);
                }

                if (CrawlsUnder(s, surface, point, reachIn, feet, step, crawlHeight, stair))
                {
                    continue;
                }

                ShipBlocker blocker = s.BlockerOf(surface);
                Surfaces.Contact? contact;
                if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                {
                    Vec2 nearest = point.Clamp(blocker.Area.Position, blocker.Area.End);
                    if (tops[surface] <= Along(s, stair, nearest, feet) + step)
                    {
                        continue;
                    }

                    contact = PlaneShapes.RectContact(blocker.Area, point, radius);
                    if (contact != null)
                    {
                        flats.Add(blocker.Area);
                        if (nearest.X != point.X && nearest.Y != point.Y)
                        {
                            cornered.Add(contact);
                            corneredAt.Add(nearest);
                            corneredOf.Add(flats.Count - 1);
                        }
                    }
                }
                else
                {
                    contact = PlaneShapes.CircleContact(blocker.Centre, blocker.Radius, point, radius);
                }

                if (contact != null)
                {
                    contactsFound.Add(contact);
                }
            }

            byte[] gone = s.Gone;
            List<Rect2> areas = s.Areas;
            foreach (int surface in near)
            {
                if (surface >= firstTop)
                {
                    break;
                }

                if (gone[surface] == 1)
                {
                    continue;
                }

                Rect2 area = areas[surface];
                Vec2 closest = point.Clamp(area.Position, area.End);
                double top = s.HeightAt(surface, new Vec3(closest.X, 0.0, closest.Y));
                if (!(reachUp < top && head > bottoms[surface]))
                {
                    continue;
                }

                // A slab is all edge: a body there, wholly in under its area, is at no edge of it.
                if (there && surface < firstRamp && bottoms[surface] == top && PlaneShapes.Inside(area, point, radius))
                {
                    continue;
                }

                if (stair == Surfaces.Unasked)
                {
                    stair = StairUnder(s, point, feet, step);
                }

                if (surface < firstRamp && top <= Along(s, stair, closest, feet) + step)
                {
                    continue;
                }

                if (CrawlsUnder(s, surface, point, reachIn, feet, step, crawlHeight, stair))
                {
                    continue;
                }

                Surfaces.Contact? contact = surface >= firstRamp && closest == point
                    ? PlaneShapes.ClimbContact(s.Ramps[surface - firstRamp], point, radius, reachUp)
                    : PlaneShapes.RectContact(area, point, radius);
                if (contact != null)
                {
                    contactsFound.Add(contact);
                    if (surface < firstRamp)
                    {
                        flats.Add(area);
                        if (closest.X != point.X && closest.Y != point.Y)
                        {
                            cornered.Add(contact);
                            corneredAt.Add(closest);
                            corneredOf.Add(flats.Count - 1);
                        }
                    }
                }
            }

            if (cornered.Count != 0)
            {
                Unseam(contactsFound, flats, cornered, corneredAt, corneredOf, point);
            }

            PropStands stands = s.Stands;
            foreach (int prop in stands.Near(point.X, point.Y, radius, exceptProp))
            {
                Vec3 underIt = stands.Feet[prop];
                if (!(reachUp < underIt.Y + stands.Heights[prop] && head > underIt.Y))
                {
                    continue;
                }

                Vec2 centre = new Vec2(underIt.X, underIt.Z);
                Surfaces.Contact? contact = PlaneShapes.CircleContact(centre, stands.Radii[prop], point, radius);
                if (contact != null)
                {
                    contact.Prop = prop;
                    contactsFound.Add(contact);
                }
            }

            contactsFound.AddRange(s.Doors.Contacts(point, reachUp, head, radius));
            contactsFound.AddRange(s.Fallen.Contacts(point, reachUp, head, radius));
            return PlaneShapes.DeepestPerDirection(contactsFound);
        }

        /// <summary>
        /// Takes out of those found each of the cornered — a contact with the corner of one of
        /// the flats nearest a body's middle at a point — where another of the flats carries
        /// one of that corner's faces on toward the body (PlaneShapes.CarriesOn): two abutting
        /// pieces' edges are one edge, and a seam in it holds nothing back that the edge does
        /// not (#566). What carries the face on holds the body itself, nearer than the corner.
        /// </summary>
        private static void Unseam(
            List<Surfaces.Contact> found,
            List<Rect2> flats,
            List<Surfaces.Contact> cornered,
            List<Vec2> at,
            List<int> of,
            Vec2 point)
        {
            for (int index = 0; index < cornered.Count; index++)
            {
                for (int other = 0; other < flats.Count; other++)
                {
                    if (other != of[index] && PlaneShapes.CarriesOn(flats[other], at[index], point))
                    {
                        found.Remove(cornered[index]);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Whether a body with its feet at a height and its middle at a point ducks under a
        /// surface to crawl: under it — a reach in from its edge nearest the body, where its
        /// middle would be once its circle is under it — a deck or a stair stands within a step
        /// of the feet, or of the stair going on down to there, with crawlHeight or more of
        /// headroom up to it, and its underside is crawlHeight or more over the feet, or over
        /// that stair there.
        /// </summary>
        private static bool CrawlsUnder(
            Surfaces s, int surface, Vec2 point, double reach, double feet, double step, double crawlHeight, int stair)
        {
            double underside = s.Bottoms[surface];
            if (underside < feet + crawlHeight && stair == Surfaces.None)
            {
                return false;
            }

            Rect2 area = s.Areas[surface];
            Vec2 closest = point.Clamp(area.Position, area.End);
            Vec2 underIt = closest;
            if (closest != point)
            {
                underIt += (closest - point).Normalized() * reach;
            }

            double low = SimMath.Min(Along(s, stair, underIt, feet), feet);
            if (underside < low + crawlHeight)
            {
                return false;
            }

            Vec3 at = new Vec3(underIt.X, feet + step, underIt.Y);
            int ground = s.HighestAtOrBelow(at, s.FirstTop);
            if (ground == Surfaces.None)
            {
                return false;
            }

            double height = s.HeightAt(ground, at);
            return height >= low - step && underside - height >= crawlHeight;
        }

        /// <summary>
        /// The ramp a body with its feet at a height and its middle at a point stands on — the
        /// highest surface within a step under them, if a ramp — or None.
        /// </summary>
        private static int StairUnder(Surfaces s, Vec2 point, double feet, double step)
        {
            Vec3 at = new Vec3(point.X, feet + step, point.Y);
            int stand = s.HighestAtOrBelow(at, s.FirstTop);
            if (stand < s.FirstRamp || s.HeightAt(stand, at) < feet - step)
            {
                return Surfaces.None;
            }

            return stand;
        }

        /// <summary>
        /// The height a stair stands at at a point, carried on level past its ends; off a
        /// stair (None), the feet's.
        /// </summary>
        private static double Along(Surfaces s, int stair, Vec2 at, double feet)
        {
            if (stair == Surfaces.None)
            {
                return feet;
            }

            return s.Ramps[stair - s.FirstRamp].HeightAt(at.X, at.Y);
        }
    }
}
