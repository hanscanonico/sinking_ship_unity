using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// Which of a WalkGraph's portals each watertight door's leaf can stand across, so that
    /// a door sliding forgets only those portals' shut answers (WalkGraph.Shut) rather
    /// than every portal's (#636). Per door a superset, judged from the same line and
    /// heights Surfaces.Blocked hands DoorLeaves.Crossed: a line no shut of the door from 0
    /// to 1 crosses (DoorLeaves.MayCross) is never listed, and never needs to be.
    /// </summary>
    public sealed class WalkDoorLeaves
    {
        /// <summary>
        /// Per portal, the line WalkGraph.Shut asks Surfaces.Blocked about — from a body's
        /// width before its entry to a body's width past its exit —, laid out flat: its start at
        /// index * 2, its end at index * 2 + 1.
        /// </summary>
        public readonly List<Vec3> Lines = new List<Vec3>();

        private readonly DoorLeaves _leaves;

        /// <summary>Per door, the portals its leaf may stand across.</summary>
        private readonly List<List<int>> _portals = new List<List<int>>();

        /// <summary>Per door, how far shut it stood (DoorLeaves.ShutIn) when the answers kept were asked.</summary>
        private readonly double[] _shut;

        /// <summary>
        /// Lists each of the portals — its line asked about for a body radius wide and
        /// step * 2 tall with its feet able to step, as WalkGraph.Shut asks it — under every
        /// door whose leaf may stand across it.
        /// </summary>
        public WalkDoorLeaves(DoorLeaves leaves, List<WalkGraph.Portal> portals, double radius, double step)
        {
            _leaves = leaves;
            for (int door = 0; door < leaves.Count(); door++)
            {
                _portals.Add(new List<int>());
            }

            _shut = new double[leaves.Count()];
            for (int index = 0; index < portals.Count; index++)
            {
                WalkGraph.Portal portal = portals[index];
                Vec3 through = new Vec3(portal.Along.X, 0.0, portal.Along.Y) * radius;
                Lines.Add(portal.Entry - through);
                Lines.Add(portal.Exit + through);
                if (portal.Ramp != WalkGraph.None)
                {
                    continue;
                }

                Vec2 start = new Vec2(Lines[index * 2].X, Lines[index * 2].Z);
                Vec2 end = new Vec2(Lines[(index * 2) + 1].X, Lines[(index * 2) + 1].Z);
                double feet = SimMath.Min(Lines[index * 2].Y, Lines[(index * 2) + 1].Y) + step;
                double head = SimMath.Max(Lines[index * 2].Y, Lines[(index * 2) + 1].Y) + (step * 2.0);
                for (int door = 0; door < leaves.Count(); door++)
                {
                    if (leaves.MayCross(door, start, end, feet, head))
                    {
                        _portals[door].Add(index);
                    }
                }
            }
        }

        /// <summary>
        /// Forgets in shut (per portal, 0 not yet known) the answers of the portals whose door
        /// stands otherwise under a pose than when they were asked — every one where every, or
        /// where a door stands past what the lists vouch for (0 to 1). Whether it forgot any.
        /// </summary>
        public bool Forget(ShipPose pose, byte[] shut, bool every)
        {
            List<int> moved = new List<int>();
            for (int door = 0; door < _shut.Length; door++)
            {
                double now = DoorLeaves.ShutIn(pose, _leaves.NameOf(door));
                if (now == _shut[door])
                {
                    continue;
                }

                if (!(now >= 0.0 && now <= 1.0 && _shut[door] <= 1.0))
                {
                    every = true;
                }

                _shut[door] = now;
                moved.Add(door);
            }

            if (every)
            {
                Array.Clear(shut, 0, shut.Length);
                return true;
            }

            foreach (int door in moved)
            {
                foreach (int portal in _portals[door])
                {
                    shut[portal] = 0;
                }
            }

            return moved.Count != 0;
        }
    }
}
