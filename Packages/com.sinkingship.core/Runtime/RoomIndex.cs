using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// ShipLayout.RoomAt's answers for a layout that does not change, looked for among the
    /// rooms whose areas reach the metre of x the point is in, in the layout's order — for
    /// a view asking every step or frame: the Titanic has 2,268 rooms.
    /// </summary>
    public sealed class RoomIndex
    {
        /// <summary>How wide each stretch of x is, in metres.</summary>
        public const double Slot = 1.0;

        private readonly ShipLayout _layout;
        private readonly double _from;

        /// <summary>Per stretch of x from _from on, the rooms reaching into it, in order.</summary>
        private readonly List<List<int>> _slots = new List<List<int>>();

        public RoomIndex(ShipLayout layout)
        {
            _layout = layout;
            if (layout.Rooms.Count == 0)
            {
                return;
            }

            double low = double.PositiveInfinity;
            double high = double.NegativeInfinity;
            foreach (ShipRoom room in layout.Rooms)
            {
                low = SimMath.Min(low, room.Area.Position.X);
                high = SimMath.Max(high, room.Area.End.X);
            }

            _from = low;
            List<List<int>> slots = new List<List<int>>();
            int last = SlotOf(high);
            for (int slot = 0; slot < last + 1; slot++)
            {
                slots.Add(new List<int>());
            }

            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                Rect2 area = layout.Rooms[index].Area;
                int to = SlotOf(area.End.X);
                for (int slot = SlotOf(area.Position.X); slot <= to; slot++)
                {
                    slots[slot].Add(index);
                }
            }

            _slots = slots;
        }

        /// <summary>
        /// The first room of the layout holding a point within a step of its floor
        /// (ShipRoom.Holds), or -1 — as ShipLayout.RoomAt.
        /// </summary>
        public int RoomAt(Vec3 shipPoint, double step)
        {
            int slot = SlotOf(shipPoint.X);
            if (slot < 0 || slot >= _slots.Count)
            {
                return -1;
            }

            foreach (int index in _slots[slot])
            {
                if (_layout.Rooms[index].Holds(shipPoint, step))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// The room a point is in off its floor, as a body afloat in it is: of the rooms whose
        /// area holds it and whose floor is no more than a step over it, the one with the
        /// highest floor — the first such in the layout's order — or -1. Nothing is asked of
        /// what lies between the point and that floor: it is the room only of a point known to
        /// be inside her (ShipPose.CellAt).
        /// </summary>
        public int RoomAround(Vec3 shipPoint, double step)
        {
            int slot = SlotOf(shipPoint.X);
            if (slot < 0 || slot >= _slots.Count)
            {
                return -1;
            }

            int found = -1;
            double highest = double.NegativeInfinity;
            foreach (int index in _slots[slot])
            {
                ShipRoom room = _layout.Rooms[index];
                if (room.FloorHeight <= highest || room.FloorHeight > shipPoint.Y + step)
                {
                    continue;
                }

                // Over its floor, in its area as ShipRoom.Holds has it.
                Vec3 onFloor = new Vec3(shipPoint.X, room.FloorHeight, shipPoint.Z);
                if (room.Holds(onFloor, step))
                {
                    found = index;
                    highest = room.FloorHeight;
                }
            }

            return found;
        }

        private int SlotOf(double x)
        {
            return SimMath.FloorToInt((x - _from) / Slot);
        }
    }
}
