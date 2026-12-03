using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her rooms as the Godot game's ShipSpace.outdoors has them: a point is in a room where
    /// it stands in the room's area, over its floor and under its deckhead (RoomWalls.Ceiling),
    /// each grown by Inside. What no room holds the Godot game draws in the open air; Eaves
    /// asks it where a wall looks across a cell's box to the open sea (#204). Read off her
    /// data alone.
    /// </summary>
    public sealed class RoomSpace
    {
        /// <summary>The margin round a room's box a point is judged in it by (ShipSpace.INSIDE).</summary>
        public const double Inside = 0.02;

        /// <summary>The side of the squares her rooms are looked up in, in metres.</summary>
        private const double Square = 2.0;

        /// <summary>The most deckheads Ceiling keeps before it forgets them all and starts again.</summary>
        private const int MostKept = 65536;

        private readonly ShipLayout _layout;
        private readonly RoomWalls _walls;
        private readonly Dictionary<(ShipRoom, double, double), double> _ceilings = new Dictionary<(ShipRoom, double, double), double>();
        private readonly Dictionary<(int, int), List<ShipRoom>> _squares = new Dictionary<(int, int), List<ShipRoom>>();

        public RoomSpace(ShipLayout layout)
        {
            _layout = layout;
            _walls = new RoomWalls(layout);
            foreach (ShipRoom room in layout.Rooms)
            {
                Rect2 area = room.Area.Grow(Inside);
                for (int x = Key(area.Position.X); x <= Key(area.End.X); x++)
                {
                    for (int z = Key(area.Position.Y); z <= Key(area.End.Y); z++)
                    {
                        if (!_squares.TryGetValue((x, z), out List<ShipRoom>? held))
                        {
                            held = new List<ShipRoom>();
                            _squares[(x, z)] = held;
                        }

                        held.Add(room);
                    }
                }
            }

        }

        /// <summary>Whether a ship point stands in one of her rooms, under its deckhead (ShipSpace.outdoors, negated).</summary>
        public bool Holds(Vec3 at)
        {
            if (!_squares.TryGetValue((Key(at.X), Key(at.Z)), out List<ShipRoom>? near))
            {
                return false;
            }

            Vec2 plan = new Vec2(at.X, at.Z);
            foreach (ShipRoom room in near)
            {
                if (at.Y < room.FloorHeight - Inside || !room.Area.Grow(Inside).HasPoint(plan))
                {
                    continue;
                }

                if (at.Y <= Ceiling(room, at.X, at.Z) + Inside)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A room's deckhead over a point (RoomWalls.Ceiling), kept as asked: a wall is asked of at every height up it, over the same spot.</summary>
        private double Ceiling(ShipRoom room, double x, double z)
        {
            (ShipRoom, double, double) key = (room, x, z);
            if (!_ceilings.TryGetValue(key, out double height))
            {
                // Kept only so long: a point's look across a room asks of spots it never comes
                // back to, and a Titanic's drawing asked of millions, a table that only grew (#298).
                if (_ceilings.Count >= MostKept)
                {
                    _ceilings.Clear();
                }

                height = _walls.Ceiling(room, x, z);
                _ceilings[key] = height;
            }

            return height;
        }

        private static int Key(double along)
        {
            return (int)System.Math.Floor(along / Square);
        }
    }
}
