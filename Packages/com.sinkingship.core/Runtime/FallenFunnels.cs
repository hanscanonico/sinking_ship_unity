using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// Her funnels as Surfaces meets them once they have come down (SH31, FunnelFall): the
    /// upright blocker each stood as holds nothing over where it broke off any more, and the
    /// funnel lying along the strip it fell across holds a body back as a wall does — from where
    /// it broke off to its girth over that — and stops and hides a shove's line there. It lies
    /// as her layout has it come to rest (FunnelRest): flat along its whole strip with nothing
    /// in its way; propped on a deckhouse it fell onto, only as far along as its underside is
    /// still under what is asked about — a body's head, a line's top — so it holds nobody in
    /// the room under it, between itself and the room's walls (#790). As far down as the pose
    /// says (ShipPose.Felled); the strip's way is the schedule's. Ship-local metres (D6).
    /// </summary>
    public sealed class FallenFunnels
    {
        /// <summary>
        /// How far, in metres, a funnel's foot may sit under the bottom of the blocker it stands
        /// on, and must sit under its top: its foot is single precision, the blocker's heights
        /// double — the trawler's stack stands at 2.3 m, its foot at 2.2999999523 (#142) — and a
        /// foot that close to a blocker's top stands on it, not in it.
        /// </summary>
        public const double FootSlack = 0.001;

        /// <summary>
        /// Per funnel of the layout's structure, the layout's blocker it stands on, -1 for none;
        /// and the falls the pose last honoured has landed. Per fall landed: its foot, as high as
        /// it broke off (FunnelRest.BreaksAt); and how far along it lies for each metre over
        /// that — infinity lying flat, less propped (FunnelRest.Resting).
        /// </summary>
        private readonly ShipLayout _layout;
        private readonly List<ShipFitting> _funnels = new List<ShipFitting>();
        private readonly List<int> _blockers = new List<int>();
        private List<FunnelFall> _down = new List<FunnelFall>();
        private readonly List<Vec3> _feet = new List<Vec3>();
        private readonly List<double> _runs = new List<double>();

        public FallenFunnels(ShipLayout layout)
        {
            _layout = layout;
            if (layout.Structure == null)
            {
                return;
            }

            foreach (ShipFitting fitting in layout.Structure.Fittings)
            {
                if (fitting.Kind != ShipFitting.FittingKind.Funnel)
                {
                    continue;
                }

                _funnels.Add(fitting);
                int on = -1;
                for (int index = 0; index < layout.Blockers.Count; index++)
                {
                    if (StandsOn(fitting, layout.Blockers[index]))
                    {
                        on = index;
                    }
                }

                _blockers.Add(on);
            }
        }

        /// <summary>
        /// Whether a fitting — a funnel — stands on a blocker: its foot within the blocker's
        /// round and its height, FootSlack lower at both ends.
        /// </summary>
        public static bool StandsOn(ShipFitting fitting, ShipBlocker blocker)
        {
            if (blocker.Shape != ShipBlocker.BlockerShape.Cylinder)
            {
                return false;
            }

            Vec2 foot = new Vec2(fitting.Base.X, fitting.Base.Z);
            bool round = foot.DistanceTo(blocker.Centre) <= blocker.Radius;
            double from = blocker.Bottom - FootSlack;
            double to = blocker.Top - FootSlack;
            return round && fitting.Base.Y >= from && fitting.Base.Y < to;
        }

        /// <summary>
        /// Takes the falls a pose has landed of its funnels — a piece of her has its own
        /// (Pieces, SH33) —; whether they differ from those it had.
        /// </summary>
        public bool Honour(ShipPose pose)
        {
            List<FunnelFall> down = new List<FunnelFall>();
            foreach (FunnelFall fall in pose.Felled)
            {
                if (_funnels.Contains(fall.Fitting))
                {
                    down.Add(fall);
                }
            }

            if (Same(down, _down))
            {
                return false;
            }

            _down = down;
            _feet.Clear();
            _runs.Clear();
            foreach (FunnelFall fall in _down)
            {
                Vec3 @base = fall.Fitting.Base;
                double foot = FunnelRest.BreaksAt(_layout, fall.Fitting);
                double rest = FunnelRest.Resting(_layout, fall, foot);
                _feet.Add(new Vec3(@base.X, foot, @base.Z));
                _runs.Add(rest >= FunnelRest.DownDeg ? double.PositiveInfinity : SimMath.Tan(SimMath.DegToRad(rest)));
            }

            return true;
        }

        /// <summary>Whether any of her funnels is down: none, and every blocker stands to its own top.</summary>
        public bool AnyDown()
        {
            return _down.Count != 0;
        }

        /// <summary>
        /// The top a blocker of the layout stands to now: a fallen funnel's, where it broke
        /// off — its foot, or the roof it stood through, its casing standing on in the room
        /// under that —; any other's, its own.
        /// </summary>
        public double TopOf(int blocker, double top)
        {
            for (int index = 0; index < _down.Count; index++)
            {
                if (_blockers[_funnels.IndexOf(_down[index].Fitting)] == blocker)
                {
                    return _feet[index].Y;
                }
            }

            return top;
        }

        /// <summary>
        /// How far along its strip, from its foot, a fall landed lies under a top, a height
        /// over its foot: all its height lying flat; propped, from its foot to where its
        /// underside — tipped up from its rim on the side it fell — stands that high.
        /// </summary>
        private double Lies(int index, double top)
        {
            ShipFitting fitting = _down[index].Fitting;
            return SimMath.Min(fitting.Height, fitting.Radius + ((top - _feet[index].Y) * _runs[index]));
        }

        /// <summary>
        /// What the funnels lying down hold back a circle of a radius at a point (x/z) with
        /// its feet able to step to a height and its head at another: per one it reaches — as
        /// far along as it lies under that head (Lies) —, out of its strip by the least way.
        /// </summary>
        public List<Surfaces.Contact> Contacts(Vec2 point, double reachUp, double head, double radius)
        {
            List<Surfaces.Contact> found = new List<Surfaces.Contact>();
            Reach(point, reachUp, head, radius, found);
            return found;
        }

        /// <summary>
        /// Contacts(...) added onto the end of a list of the asker's, in their order: what an
        /// asker gathering every contact a body meets hands in (ObstacleContacts).
        /// </summary>
        public void AddContacts(Vec2 point, double reachUp, double head, double radius, List<Surfaces.Contact> into)
        {
            Reach(point, reachUp, head, radius, into);
        }

        /// <summary>Whether a funnel lying down holds that circle back at all: Contacts(...).Count != 0.</summary>
        public bool Holds(Vec2 point, double reachUp, double head, double radius)
        {
            return Reach(point, reachUp, head, radius, null);
        }

        /// <summary>
        /// Contacts' working, into found; with none to fill, whether one reaches the circle,
        /// asked no further than the first that does.
        /// </summary>
        private bool Reach(Vec2 point, double reachUp, double head, double radius, List<Surfaces.Contact>? found)
        {
            for (int index = 0; index < _down.Count; index++)
            {
                FunnelFall fall = _down[index];
                ShipFitting fitting = fall.Fitting;
                double foot = _feet[index].Y;
                if (reachUp >= foot + (fitting.Radius * 2.0) || head <= foot)
                {
                    continue;
                }

                Vec2 local = Into(fall, point);
                Rect2 strip = new Rect2(0.0, -fitting.Radius, Lies(index, head), fitting.Radius * 2.0);
                Surfaces.Contact? contact = PlaneShapes.RectContact(strip, local, radius);
                if (contact != null)
                {
                    if (found == null)
                    {
                        return true;
                    }

                    contact.Normal = OutOf(fall, contact.Normal);
                    found.Add(contact);
                }
            }

            return found != null && found.Count != 0;
        }

        /// <summary>
        /// Whether a funnel lying down stands across the line from a start to an end (x/z)
        /// anywhere between a low and a high, as far along as it lies under the high (Lies).
        /// </summary>
        public bool Crossed(Vec2 start, Vec2 end, double low, double high)
        {
            for (int index = 0; index < _down.Count; index++)
            {
                FunnelFall fall = _down[index];
                ShipFitting fitting = fall.Fitting;
                double foot = _feet[index].Y;
                if (high <= foot || low >= foot + (fitting.Radius * 2.0))
                {
                    continue;
                }

                Rect2 strip = new Rect2(0.0, -fitting.Radius, Lies(index, high), fitting.Radius * 2.0);
                if (PlaneShapes.SegmentMeetsRect(Into(fall, start), Into(fall, end), strip))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A point (x/z) in a fall's strip's own axes: along it from its foot, and across it.
        /// </summary>
        private static Vec2 Into(FunnelFall fall, Vec2 point)
        {
            Vec2 off = point - new Vec2(fall.Fitting.Base.X, fall.Fitting.Base.Z);
            return new Vec2(off.Dot(fall.Along), (off.X * fall.Along.Y) - (off.Y * fall.Along.X));
        }

        /// <summary>A way in a fall's strip's axes, back in the ship's x/z.</summary>
        private static Vec2 OutOf(FunnelFall fall, Vec2 local)
        {
            Vec2 along = fall.Along;
            return (along * local.X) + (new Vec2(along.Y, -along.X) * local.Y);
        }

        /// <summary>Whether two lists hold the same falls in the same order.</summary>
        private static bool Same(List<FunnelFall> a, List<FunnelFall> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int index = 0; index < a.Count; index++)
            {
                if (!ReferenceEquals(a[index], b[index]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
