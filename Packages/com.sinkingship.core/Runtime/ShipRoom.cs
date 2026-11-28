using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// A named room in ship space (D6): an annotation over the platforms it stands on and
    /// the walls round it, read by the lint, the bots' walk graph, the HUD and the
    /// greybox. One rule reads it, and only its floor: a bonus comes to the room's spot only
    /// while no water stands anywhere on it (#311). The walls are blockers and stop bodies as
    /// blockers do, and the water inside is its cells' own, each at its level (D7).
    /// </summary>
    public sealed class ShipRoom
    {
        /// <summary>A gap in a room's walls along one of its sides: a doorway, open, never closed.</summary>
        public sealed class Door
        {
            /// <summary>The gap's two ends in the ship's x/z plane, along the room's side.</summary>
            public Vec2 From;
            public Vec2 To;

            /// <summary>Unit vector in the ship plane, out of the room.</summary>
            public Vec2 Outward;

            public Door(Vec2 gapFrom, Vec2 gapTo, Vec2 outOfRoom)
            {
                From = gapFrom;
                To = gapTo;
                Outward = outOfRoom;
            }

            public double Width()
            {
                return From.DistanceTo(To);
            }

            public Vec2 Middle()
            {
                return (From + To) * 0.5;
            }
        }

        public string Name = "";

        /// <summary>
        /// The floor in the ship's x/z plane, out to the middle of its walls: position is its
        /// (x, z) minimum corner.
        /// </summary>
        public Rect2 Area;

        /// <summary>The height of the deck it stands on.</summary>
        public double FloorHeight;

        /// <summary>
        /// A crawl space: somewhere on its floor the headroom is enough to crawl, not to stand
        /// (BrawlRules.crawl_height). The lint holds every other room's floor to standing
        /// headroom; a body crawls wherever the headroom is that low, marked or not.
        /// </summary>
        public bool CrawlSpace;

        /// <summary>A room as this one is, its own: what a piece of her cuts (Pieces.Cut).</summary>
        public ShipRoom Copy()
        {
            return (ShipRoom)MemberwiseClone();
        }

        /// <summary>
        /// Whether feet at a point stand in this room: inside its area, within a step of its
        /// floor.
        /// </summary>
        public bool Holds(Vec3 shipPoint, double step)
        {
            return SimMath.Abs(shipPoint.Y - FloorHeight) <= step
                && shipPoint.X >= Area.Position.X
                && shipPoint.X <= Area.End.X
                && shipPoint.Z >= Area.Position.Y
                && shipPoint.Z <= Area.End.Y;
        }

        /// <summary>
        /// Every gap in the walls along this room's four sides for a body so tall standing on
        /// its floor — what stands where, the surfaces answer.
        /// </summary>
        public List<Door> Doors(Surfaces surfaces, double bodyHeight, double step)
        {
            List<Door> found = new List<Door>();
            Vec2 low = Area.Position;
            Vec2 high = Area.End;
            Vec2[][] sides =
            {
                new[] { new Vec2(low.X, low.Y), new Vec2(high.X, low.Y), Vec2.Up },
                new[] { new Vec2(high.X, low.Y), new Vec2(high.X, high.Y), Vec2.Right },
                new[] { new Vec2(high.X, high.Y), new Vec2(low.X, high.Y), Vec2.Down },
                new[] { new Vec2(low.X, high.Y), new Vec2(low.X, low.Y), Vec2.Left },
            };
            foreach (Vec2[] side in sides)
            {
                Vec2 start = side[0];
                Vec2 end = side[1];
                Vec2 along = (end - start).Normalized();
                List<Vec2> stretches = surfaces.ClearStretches(
                    new Vec3(start.X, FloorHeight, start.Y),
                    new Vec3(end.X, FloorHeight, end.Y),
                    bodyHeight,
                    step);
                foreach (Vec2 stretch in stretches)
                {
                    found.Add(new Door(start + (along * stretch.X), start + (along * stretch.Y), side[2]));
                }
            }

            return found;
        }
    }
}
