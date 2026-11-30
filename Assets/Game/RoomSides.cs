using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The four sides of a room of hers, as what dresses its walls reads them (the Godot game's
    /// RoomDressing.Wall): the way out of the room through each, its face — the face toward the
    /// room of the wall that stands along it, or the room's edge where none does —, whether
    /// her shell is beyond it (the sea), and where along it a wall stands behind a fitting, so
    /// nothing is hung in a doorway. Read from her data alone.
    /// </summary>
    public sealed class RoomSides
    {
        /// <summary>A wall is no thicker than this, and stands this near the room's edge to be its side's.</summary>
        public const double WallThick = 0.5;
        public const double Near = 0.3;

        /// <summary>How far apart along a side a wall behind a fitting is looked for.</summary>
        public const double Step = 0.1;

        /// <summary>How far past a side the point asked whether it is inside her lies.</summary>
        public const double Beyond = 0.6;

        /// <summary>A stair a body climbs within this, in plan, of a fitting reaches it (EngineRoom.STAIR_REACH).</summary>
        public const double StairReach = 0.8;

        /// <summary>A head's height: under it nothing hangs proud of a wall more than a wall fitting does.</summary>
        public const double Headroom = 1.85;

        /// <summary>One side of a room.</summary>
        public sealed class Side
        {
            public ShipRoom Room = null!;

            /// <summary>The way out of the room through it, a unit vector of her plan along one of her axes.</summary>
            public Vec2 Outward;

            /// <summary>The way along it, the room on its left looking out: Outward turned a quarter.</summary>
            public Vec2 Along;

            /// <summary>Along it, from and to, in her plan's coordinate along Along's axis.</summary>
            public double From;
            public double To;

            /// <summary>Its face's coordinate along Outward's axis.</summary>
            public double Face;

            /// <summary>Whether her side is beyond it: her shell, or a void inside it that is no room of hers.</summary>
            public bool Hull;

            /// <summary>The walls along it, those a fitting may stand against.</summary>
            public readonly List<ShipBlocker> Walls = new List<ShipBlocker>();

            public double Length => To - From;

            public double Middle => (From + To) * 0.5;

            /// <summary>The point of her ship space on its face at a distance along it, a height over the room's floor, and so far off the face into the room.</summary>
            public Vec3 At(double along, double up, double off = 0.0)
            {
                Vec2 axis = new Vec2(Math.Abs(Along.X), Math.Abs(Along.Y));
                Vec2 across = new Vec2(Math.Abs(Outward.X), Math.Abs(Outward.Y));
                Vec2 plan = (axis * along) + (across * Face) - (Outward * off);
                return new Vec3(plan.X, Room.FloorHeight + up, plan.Y);
            }

            /// <summary>Whether a wall of hers stands behind the face from one distance along it to another, from one height over the floor to another: her shell does, all along a side she is beyond.</summary>
            public bool Backed(double from, double to, double low, double high)
            {
                if (Hull)
                {
                    return true;
                }

                int count = Math.Max(1, (int)Math.Ceiling((to - from) / Step));
                for (int index = 0; index <= count; index++)
                {
                    Vec3 at = At(from + ((to - from) * index / count), 0.0);
                    Vec2 behind = new Vec2(at.X, at.Z) + (Outward * (Step * 0.5));

                    // The walls stacked behind the point, one over another, reaching from low to high without a gap.
                    double reached = Room.FloorHeight + low;
                    bool grew = true;
                    while (grew && reached < Room.FloorHeight + high - 0.01)
                    {
                        grew = false;
                        foreach (ShipBlocker wall in Walls)
                        {
                            if (wall.Bottom <= reached + 0.01 && wall.Top > reached + 0.01 && wall.Area.Grow(0.01).HasPoint(behind))
                            {
                                reached = wall.Top;
                                grew = true;
                            }
                        }
                    }

                    if (reached < Room.FloorHeight + high - 0.01)
                    {
                        return false;
                    }
                }

                return true;
            }

            /// <summary>
            /// The stretches of a run along it, each one long at least, clear of every stair a body
            /// climbing would reach a fitting at a height over the floor from: within StairReach of
            /// the face in plan, its treads less than a head's height under it.
            /// </summary>
            public List<(double From, double To)> ClearOfStairs(ShipLayout layout, double from, double to, double height, double least)
            {
                List<(double, double)> runs = new List<(double, double)>();
                double start = double.NaN;
                int count = Math.Max(1, (int)Math.Ceiling((to - from) / Step));
                double top = Room.FloorHeight + height;
                for (int index = 0; index <= count; index++)
                {
                    double along = from + ((to - from) * index / count);
                    Vec3 at = At(along, 0.0);
                    Rect2 near = new Rect2(new Vec2(at.X, at.Z), Vec2.Zero).Grow(StairReach);
                    bool clear = true;
                    foreach (ShipRamp ramp in layout.Ramps)
                    {
                        if (!ramp.Area.Intersects(near))
                        {
                            continue;
                        }

                        double low = Math.Min(ramp.StartHeight, ramp.EndHeight);
                        double high = Math.Max(ramp.StartHeight, ramp.EndHeight);
                        if (low < top && high > top - Headroom)
                        {
                            clear = false;
                            break;
                        }
                    }

                    if (clear && double.IsNaN(start))
                    {
                        start = along;
                    }

                    if ((!clear || index == count) && !double.IsNaN(start))
                    {
                        double end = clear ? along : from + ((to - from) * (index - 1) / count);
                        if (end - start >= least)
                        {
                            runs.Add((start, end));
                        }

                        start = double.NaN;
                    }
                }

                return runs;
            }
        }

        /// <summary>Whether a point of her ship space is in a room of hers other than one, standing over its floor by less than a deck's height.</summary>
        public static bool InARoom(ShipLayout layout, ShipRoom but, Vec3 at)
        {
            foreach (ShipRoom room in layout.Rooms)
            {
                if (room != but && at.Y >= room.FloorHeight - 0.05 && at.Y < room.FloorHeight + 2.5 && room.Area.HasPoint(new Vec2(at.X, at.Z)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A room's four sides: aft, forward, port, starboard (ways out of it -x, +x, -z, +z).</summary>
        public static List<Side> Of(ShipLayout layout, ShipRoom room, Func<Vector3, bool>? indoors)
        {
            List<Side> sides = new List<Side>();
            Rect2 area = room.Area;
            foreach (Vec2 way in new[] { new Vec2(-1.0, 0.0), new Vec2(1.0, 0.0), new Vec2(0.0, -1.0), new Vec2(0.0, 1.0) })
            {
                bool acrossX = way.X != 0.0;
                double edge = acrossX ? (way.X > 0.0 ? area.End.X : area.Position.X) : (way.Y > 0.0 ? area.End.Y : area.Position.Y);
                Side side = new Side
                {
                    Room = room,
                    Outward = way,
                    Along = new Vec2(-way.Y, way.X),
                    From = acrossX ? area.Position.Y : area.Position.X,
                    To = acrossX ? area.End.Y : area.End.X,
                    Face = edge,
                };

                // The walls along it, standing through a body's height over its floor; its face is theirs toward the room.
                double face = double.NaN;
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    if (blocker.Shape != ShipBlocker.BlockerShape.Box || blocker.Top <= room.FloorHeight + 0.05 || blocker.Bottom > room.FloorHeight + Headroom)
                    {
                        continue;
                    }

                    Rect2 box = blocker.Area;
                    double thick = acrossX ? box.Size.X : box.Size.Y;
                    double low = acrossX ? box.Position.X : box.Position.Y;
                    double high = acrossX ? box.End.X : box.End.Y;
                    double from = acrossX ? box.Position.Y : box.Position.X;
                    double to = acrossX ? box.End.Y : box.End.X;
                    if (thick > WallThick || (low + high) * 0.5 < edge - Near || (low + high) * 0.5 > edge + Near || to <= side.From || from >= side.To)
                    {
                        continue;
                    }

                    side.Walls.Add(blocker);
                    double inner = (acrossX ? way.X : way.Y) > 0.0 ? low : high;
                    if (double.IsNaN(face) || (acrossX ? way.X : way.Y) * (inner - face) < 0.0)
                    {
                        face = inner;
                    }
                }

                if (!double.IsNaN(face))
                {
                    side.Face = face;
                }

                if (indoors != null)
                {
                    // Outside her shell, or in no room of hers: a void between her side and the room's wall is her side's.
                    Vec3 beyond = side.At(side.Middle, 1.2, -Beyond);
                    side.Hull = !indoors(Axes.Point(beyond)) || !InARoom(layout, room, beyond);
                }

                sides.Add(side);
            }

            return sides;
        }
    }
}
