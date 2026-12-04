using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// Surfaces' working of the railings that hold back a body on its feet
    /// (Surfaces.RailContacts, D6): standing on a surface, and walking there this tick from
    /// where it stood. Surfaces stays the only door: it alone asks these, handing itself in,
    /// and they read Surfaces' own lists as Surfaces keeps them, as ObstacleContacts does.
    ///
    /// A railing holds a body whatever surface it stepped from, on the side it came from
    /// (#592). A body reads the railings of the surface it stands on; one that walked onto
    /// another this tick reads that one's too, and any railing whose span its centre crossed
    /// holds it back on the side its centre came from. On main a body stepping from a
    /// landing past a stair's side railing onto the deck the railing belongs to met it there,
    /// from the deck's side, and was pushed on out through it.
    /// </summary>
    public static class RailContacts
    {
        /// <summary>
        /// Into the contacts, every railing that holds back a circle of a radius on its feet on
        /// a surface, centred on a point, as Surfaces.RailContacts reads them before taking
        /// them one per direction.
        /// </summary>
        public static void Standing(
            Surfaces s,
            int surface,
            Vec3 shipPoint,
            double radius,
            double step,
            double railingHeight,
            List<Surfaces.Contact> contacts)
        {
            Stand(s, surface, shipPoint, radius, step, railingHeight, contacts);
        }

        /// <summary>
        /// Whether any railing holds back that circle standing there: what Standing finds is not
        /// none, asked no further than the first.
        /// </summary>
        public static bool AnyStanding(Surfaces s, int surface, Vec3 shipPoint, double radius, double step, double railingHeight)
        {
            return Stand(s, surface, shipPoint, radius, step, railingHeight, null);
        }

        /// <summary>Standing's working, into contacts; with none to fill, whether one holds it.</summary>
        private static bool Stand(
            Surfaces s,
            int surface,
            Vec3 shipPoint,
            double radius,
            double step,
            double railingHeight,
            List<Surfaces.Contact>? contacts)
        {
            Vec2 point = new Vec2(shipPoint.X, shipPoint.Z);
            if (s.IsRamp(surface))
            {
                Rect2 box = new Rect2(point - new Vec2(radius, radius), new Vec2(radius, radius) * 2.0);
                double feet = shipPoint.Y;
                Vec2 middle = s.Areas[surface].GetCenter();
                foreach (int index in s.RailGrid.Near(box, feet - railingHeight, feet + step))
                {
                    if (s.RailGone[index] == 1)
                    {
                        continue;
                    }

                    double deck = s.Platforms[s.Railings[index].Platform].Height;
                    if (deck > feet + step || feet >= deck + railingHeight)
                    {
                        continue;
                    }

                    double side = (middle - s.Railings[index].From).Dot(s.RailNormals[index]);
                    Surfaces.Contact? contact = s.RailContact(index, point, radius, side < 0.0);
                    if (contact != null)
                    {
                        if (contacts == null)
                        {
                            return true;
                        }

                        contacts.Add(contact);
                    }
                }

                return false;
            }

            if (surface < 0 || surface >= s.PlatformCount())
            {
                return false;
            }

            foreach (int index in s.PlatformRails[surface])
            {
                if (s.RailGone[index] == 1)
                {
                    continue;
                }

                Surfaces.Contact? contact = s.RailContact(index, point, radius);
                if (contact != null)
                {
                    if (contacts == null)
                    {
                        return true;
                    }

                    contacts.Add(contact);
                }
            }

            return false;
        }

        /// <summary>
        /// Every railing that holds back a circle of a radius on its feet that has walked this
        /// tick from cameFrom (x/z) to a point, off a surface: those it meets standing on the
        /// surface and on the surface it stands over now, within a step — that one's, where
        /// both hold it by one railing — and every railing whose span its centre crossed on the
        /// way (Crossed), in their stead. One per direction. Made in into when it is given,
        /// emptied first.
        /// </summary>
        public static List<Surfaces.Contact> Walked(
            Surfaces s,
            Vec3 shipPoint,
            Vec2 cameFrom,
            double radius,
            int surface,
            double step,
            double railingHeight,
            List<Surfaces.Contact>? into = null)
        {
            List<Surfaces.Contact> contacts = Crossed(s, cameFrom, shipPoint, radius, step, railingHeight, into);
            List<int> held = new List<int>();
            foreach (Surfaces.Contact contact in contacts)
            {
                held.Add(contact.Railing);
            }

            int now = s.Under(shipPoint, step);
            int[] ons = now != surface ? new[] { now, surface } : new[] { surface };
            foreach (int on in ons)
            {
                List<Surfaces.Contact> met = new List<Surfaces.Contact>();
                Standing(s, on, shipPoint, radius, step, railingHeight, met);
                foreach (Surfaces.Contact contact in met)
                {
                    if (!held.Contains(contact.Railing))
                    {
                        contacts.Add(contact);
                    }
                }

                foreach (Surfaces.Contact contact in met)
                {
                    held.Add(contact.Railing);
                }
            }

            return PlaneShapes.DeepestPerDirection(contacts);
        }

        /// <summary>
        /// Every railing whose span a centre walking straight from cameFrom (x/z) to a point
        /// crosses, its deck no more than a step over the feet nor railingHeight or more under
        /// them, as on a stair beside it: each holding a circle of a radius back on the side of
        /// its line the centre came from, however far past the line the centre is. Into into
        /// when it is given, emptied first.
        /// </summary>
        private static List<Surfaces.Contact> Crossed(
            Surfaces s,
            Vec2 cameFrom,
            Vec3 shipPoint,
            double radius,
            double step,
            double railingHeight,
            List<Surfaces.Contact>? into)
        {
            List<Surfaces.Contact> contacts = into ?? new List<Surfaces.Contact>();
            contacts.Clear();
            Vec2 point = new Vec2(shipPoint.X, shipPoint.Z);
            if (point == cameFrom)
            {
                return contacts;
            }

            double feet = shipPoint.Y;
            List<int> met = new List<int>();
            foreach (int index in s.RailGrid.Along(cameFrom, point, feet - railingHeight, feet + step))
            {
                if (s.RailGone[index] == 1 || met.Contains(index))
                {
                    continue;
                }

                met.Add(index);
                ShipRailing railing = s.Railings[index];
                double deck = s.Platforms[railing.Platform].Height;
                if (deck > feet + step || feet >= deck + railingHeight)
                {
                    continue;
                }

                double was = (cameFrom - railing.From).Dot(s.RailNormals[index]);
                if (was == 0.0)
                {
                    continue;
                }

                if (!Geometry2D.SegmentIntersectsSegment(cameFrom, point, railing.From, railing.To))
                {
                    continue;
                }

                Vec2 normal = was > 0.0 ? s.RailNormals[index] : -s.RailNormals[index];
                double depth = radius - (point - railing.From).Dot(normal);
                contacts.Add(new Surfaces.Contact(normal, depth, index));
            }

            return contacts;
        }
    }
}
