using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The watertight doors the ship shuts at the hit (§5b.2, SH26), as Surfaces meets
    /// them: each a steel leaf sliding across its doorway from one jamb over its shut time,
    /// as far as the pose says (ShipPose.DoorsShut); a jammed one never moves. A leaf
    /// holds a body back like a wall, but pushes anyone in its path to the side of the
    /// doorway their centre is on — never along it — and hides and stops a shove like a
    /// wall where it has slid across. Ship-local metres (D6).
    /// </summary>
    public sealed class DoorLeaves
    {
        /// <summary>
        /// Per door: its name, the axis its doorway is flat across (0 x, 2 z) and where, the
        /// jamb it slides from and how wide it is, from its sill to its head; and how far shut
        /// the pose last honoured has it.
        /// </summary>
        private readonly List<string> _names = new List<string>();
        private readonly List<int> _axes = new List<int>();
        private readonly List<double> _planes = new List<double>();
        private readonly List<double> _jambs = new List<double>();
        private readonly List<double> _widths = new List<double>();
        private readonly List<double> _sills = new List<double>();
        private readonly List<double> _heads = new List<double>();
        private readonly List<double> _shut = new List<double>();

        public DoorLeaves(ShipStructure? structure)
        {
            if (structure == null)
            {
                return;
            }

            foreach (ShipOpening opening in structure.Openings)
            {
                if (!opening.ShutsAtHit)
                {
                    continue;
                }

                int axis = opening.Facing();
                int along = axis == 0 ? 2 : 0;
                _names.Add(opening.Name);
                _axes.Add(axis);
                _planes.Add(opening.Centre[axis]);
                _jambs.Add(opening.Centre[along] - (opening.Size[along] * 0.5));
                _widths.Add(opening.Size[along]);
                _sills.Add(opening.Centre.Y - (opening.Size.Y * 0.5));
                _heads.Add(opening.Centre.Y + (opening.Size.Y * 0.5));
                _shut.Add(0.0);
            }
        }

        /// <summary>Takes how far a pose has each door shut (ShutIn).</summary>
        public void Honour(ShipPose pose)
        {
            for (int door = 0; door < _names.Count; door++)
            {
                _shut[door] = ShutIn(pose, _names[door]);
            }
        }

        public int Count()
        {
            return _names.Count;
        }

        /// <summary>
        /// How far a door — numbered among her openings that shut at the hit — stands shut as
        /// the pose last honoured has it.
        /// </summary>
        public double ShutOf(int door)
        {
            return _shut[door];
        }

        /// <summary>How far each door stands shut as the pose last honoured has it.</summary>
        public List<double> ShutAll()
        {
            return _shut;
        }

        /// <summary>
        /// A door's doorway in the ship plane (x/z): the line across it its leaf slides along,
        /// from the jamb it slides from to the other — all a leaf of it ever reaches is a
        /// circle over that line (Contacts).
        /// </summary>
        public Rect2 Doorway(int door)
        {
            if (_axes[door] == 0)
            {
                return new Rect2(_planes[door], _jambs[door], 0.0, _widths[door]);
            }

            return new Rect2(_jambs[door], _planes[door], _widths[door], 0.0);
        }

        /// <summary>
        /// How far a pose has the door of a name shut — none where it has given way
        /// (ShipPose.Opened).
        /// </summary>
        public static double ShutIn(ShipPose pose, string door)
        {
            if (pose.Opened.TryGetValue(door, out int failed) && failed >= 2)
            {
                return 0.0;
            }

            return pose.DoorsShut.TryGetValue(door, out double shut) ? shut : 0.0;
        }

        /// <summary>
        /// A door's leaf some share of the way across its doorway as a box so thick in ship
        /// space: from the jamb it slides from, from its sill to its head.
        /// </summary>
        public static Aabb Leaf(ShipOpening door, double shut, double thickness)
        {
            int axis = door.Facing();
            int along = axis == 0 ? 2 : 0;
            Vec3 low = door.Centre - (door.Size * 0.5);
            Vec3 size = door.Size;
            low = low.With(axis, door.Centre[axis] - (thickness * 0.5));
            size = size.With(axis, thickness);
            size = size.With(along, door.Size[along] * shut);
            return new Aabb(low, size);
        }

        /// <summary>
        /// What the leaves hold back a circle of a radius at a point (x/z) with its feet able
        /// to step to a height and its head at another: per leaf it reaches, out to the side of
        /// the doorway its centre is on, by as much as it reaches past the leaf's line.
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

        /// <summary>Whether a leaf holds that circle back at all: Contacts(...).Count != 0, with nothing made.</summary>
        public bool Holds(Vec2 point, double reachUp, double head, double radius)
        {
            return Reach(point, reachUp, head, radius, null);
        }

        /// <summary>
        /// Contacts' working, into found; with none to fill, whether a leaf reaches the circle,
        /// asked no further than the first that does.
        /// </summary>
        private bool Reach(Vec2 point, double reachUp, double head, double radius, List<Surfaces.Contact>? found)
        {
            for (int door = 0; door < _names.Count; door++)
            {
                if (_shut[door] <= 0.0 || reachUp >= _heads[door] || head <= _sills[door])
                {
                    continue;
                }

                double across = (_axes[door] == 0 ? point.X : point.Y) - _planes[door];
                double along = _axes[door] == 0 ? point.Y : point.X;
                double from = _jambs[door];
                double to = from + (_widths[door] * _shut[door]);
                double off = SimMath.Max(SimMath.Max(from - along, along - to), 0.0);
                if (off >= radius)
                {
                    continue;
                }

                double reach = SimMath.Sqrt((radius * radius) - (off * off));
                if (SimMath.Abs(across) >= reach)
                {
                    continue;
                }

                if (found == null)
                {
                    return true;
                }

                double side = across >= 0.0 ? 1.0 : -1.0;
                Vec2 normal = _axes[door] == 0 ? new Vec2(side, 0.0) : new Vec2(0.0, side);
                found.Add(new Surfaces.Contact(normal, reach - SimMath.Abs(across)));
            }

            return found != null && found.Count != 0;
        }

        /// <summary>The name of a door.</summary>
        public string NameOf(int door)
        {
            return _names[door];
        }

        /// <summary>
        /// Whether a door's leaf could stand across the line from a start to an end (x/z)
        /// between a low and a high at any shut up to all the way: Crossed's test with the leaf
        /// across its whole doorway, so a line this says no to no shut of the door from 0 to 1
        /// ever crosses.
        /// </summary>
        public bool MayCross(int door, Vec2 start, Vec2 end, double low, double high)
        {
            if (high <= _sills[door] || low >= _heads[door])
            {
                return false;
            }

            int axis = _axes[door] == 0 ? 0 : 1;
            double a = start[axis] - _planes[door];
            double b = end[axis] - _planes[door];
            if (a * b > 0.0 || a == b)
            {
                return false;
            }

            double along = start.Lerp(end, a / (a - b))[1 - axis];
            return along >= _jambs[door] && along <= _jambs[door] + _widths[door];
        }

        /// <summary>
        /// Whether a leaf stands across the line from a start to an end (x/z) anywhere between
        /// a low and a high.
        /// </summary>
        public bool Crossed(Vec2 start, Vec2 end, double low, double high)
        {
            for (int door = 0; door < _names.Count; door++)
            {
                if (_shut[door] <= 0.0 || high <= _sills[door] || low >= _heads[door])
                {
                    continue;
                }

                int axis = _axes[door] == 0 ? 0 : 1;
                double a = start[axis] - _planes[door];
                double b = end[axis] - _planes[door];
                if (a * b > 0.0 || a == b)
                {
                    continue;
                }

                double along = start.Lerp(end, a / (a - b))[1 - axis];
                double from = _jambs[door];
                if (along >= from && along <= from + (_widths[door] * _shut[door]))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
