using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The full walls round her rooms, as what dresses a room's walls reads them (the Godot game's
    /// ShipSpace.wall_runs and RoomDressing.Wall): along each side of a room, each run of walls
    /// that stand on its floor from it up to its deckhead, unbroken but by a sliver; the gaps
    /// between them a doorway wide, and the room through each; how high a room's deckhead is
    /// over a point, and whether a stair or anything else stands in a stretch of it. Read from
    /// her data alone, her blockers filed by where they stand so a liner's two thousand rooms
    /// are read in moments. Drawn only (D6).
    /// </summary>
    public sealed class RoomWalls
    {
        /// <summary>A wall is no thicker than this (ShipSpace.WALL_MAX); one this tall is a full wall whatever its deckhead.</summary>
        public const double WallMax = 0.3;
        public const double FullWall = 1.9;

        /// <summary>How far inside a room's edge a point is in it, and what counts as the same height.</summary>
        public const double InsideBy = 0.02;
        public const double Sliver = 0.01;

        /// <summary>The headroom of a room no deck covers, and a head's height: under it nothing stands proud of a wall more than a wall fitting.</summary>
        public const double OpenRoom = 2.5;
        public const double Headroom = 1.85;

        /// <summary>A gap this wide between a side's walls is a doorway, and a point this far past a side is beyond it.</summary>
        public const double Doorway = 0.6;
        public const double Past = 0.3;

        /// <summary>The side of the squares her blockers are filed in.</summary>
        private const double Cell = 4.0;

        /// <summary>A side's way out of its room, by number (ShipSpace.OUTWARD): low z, high x, high z, low x.</summary>
        public static readonly Vec2[] Outward = { new Vec2(0.0, -1.0), new Vec2(1.0, 0.0), new Vec2(0.0, 1.0), new Vec2(-1.0, 0.0) };

        /// <summary>One run of full walls along a side of a room, seen from inside it.</summary>
        public sealed class Wall
        {
            public ShipRoom Room = null!;

            /// <summary>Which side: 0 low z, 1 high x, 2 high z, 3 low x; a side along x is even.</summary>
            public int Side;

            /// <summary>Along the side, in her plan's coordinate along it, from and to; half the wall's thickness.</summary>
            public double From;
            public double To;
            public double Half;

            /// <summary>The side's line, the room's edge it stands on.</summary>
            public double Line;

            public double Floor => Room.FloorHeight;

            public double Middle => (From + To) * 0.5;

            public double Length => To - From;

            /// <summary>The way into the room off its face.</summary>
            public Vec2 Normal => -Outward[Side];

            /// <summary>The way along it a part set on it takes as its across, so it stands turned and not mirrored: up crossed with Normal.</summary>
            public Vec2 Right => new Vec2(Normal.Y, -Normal.X);

            public bool AlongX => Side % 2 == 0;

            /// <summary>The point of her plan so far along it and so far into the room off its line.</summary>
            public Vec2 OnPlan(double along, double depth)
            {
                Vec2 point = AlongX ? new Vec2(along, Line) : new Vec2(Line, along);
                return point - (Outward[Side] * depth);
            }

            /// <summary>The point of her ship space so far along it, so high over its floor, and so far out of its face into the room.</summary>
            public Vec3 At(double along, double height, double off = 0.0)
            {
                Vec2 point = OnPlan(along, Half + off);
                return new Vec3(point.X, Floor + height, point.Y);
            }

            /// <summary>The rectangle of her plan from a to b along it and from near to far out of its face.</summary>
            public Rect2 Rect(double a, double b, double near, double far)
            {
                Vec2 low = OnPlan(a, Half + near);
                Vec2 high = OnPlan(b, Half + far);
                return new Rect2(new Vec2(Math.Min(low.X, high.X), Math.Min(low.Y, high.Y)), Vec2.Zero)
                    .Expand(new Vec2(Math.Max(low.X, high.X), Math.Max(low.Y, high.Y)));
            }

            /// <summary>Where along it its end by another side is (RoomDressing.Wall.end_by): the end nearer that side.</summary>
            public double EndBy(int side)
            {
                int low = Side % 2 == 1 ? 0 : 3;
                return side == low ? From : To;
            }
        }

        private readonly ShipLayout _layout;
        private readonly Dictionary<long, List<int>> _filed = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, List<ShipPlatform>> _decks = new Dictionary<long, List<ShipPlatform>>();
        private readonly Dictionary<ShipRoom, List<Wall>> _runs = new Dictionary<ShipRoom, List<Wall>>();
        private readonly RoomIndex _rooms;
        private readonly int[] _seen;
        private int _asked;
        private RoomKind[]? _kinds;

        public RoomWalls(ShipLayout layout)
        {
            _layout = layout;
            _rooms = new RoomIndex(layout);
            _seen = new int[layout.Blockers.Count];
            for (int index = 0; index < layout.Blockers.Count; index++)
            {
                Rect2 area = Of(layout.Blockers[index]);
                foreach (long key in Keys(area))
                {
                    if (!_filed.TryGetValue(key, out List<int>? held))
                    {
                        held = new List<int>();
                        _filed[key] = held;
                    }

                    held.Add(index);
                }
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                foreach (long key in Keys(platform.Area))
                {
                    if (!_decks.TryGetValue(key, out List<ShipPlatform>? held))
                    {
                        held = new List<ShipPlatform>();
                        _decks[key] = held;
                    }

                    held.Add(platform);
                }
            }
        }

        public ShipLayout Layout => _layout;

        /// <summary>Every room's kind, a narrow room a passage or a cuddy by its doorways (RoomKinds).</summary>
        public RoomKind[] Kinds => _kinds ??= RoomKinds.Of(_layout, Doorways);

        /// <summary>Whether a blocker is a wall: a box no thicker than WallMax either way.</summary>
        public static bool IsWall(ShipBlocker blocker)
        {
            return blocker.Shape == ShipBlocker.BlockerShape.Box && Math.Min(blocker.Area.Size.X, blocker.Area.Size.Y) <= WallMax;
        }

        /// <summary>Her blockers whose plan comes within an area, each once.</summary>
        public List<ShipBlocker> Near(Rect2 area)
        {
            _asked++;
            List<ShipBlocker> found = new List<ShipBlocker>();
            foreach (long key in Keys(area))
            {
                if (!_filed.TryGetValue(key, out List<int>? held))
                {
                    continue;
                }

                foreach (int index in held)
                {
                    if (_seen[index] == _asked)
                    {
                        continue;
                    }

                    _seen[index] = _asked;
                    if (Of(_layout.Blockers[index]).Intersects(area, true))
                    {
                        found.Add(_layout.Blockers[index]);
                    }
                }
            }

            return found;
        }

        /// <summary>A room's full walls, run by run, side by side (ShipSpace.wall_runs).</summary>
        public List<Wall> Of(ShipRoom room)
        {
            if (_runs.TryGetValue(room, out List<Wall>? kept))
            {
                return kept;
            }

            List<Wall> runs = new List<Wall>();
            Rect2 area = room.Area;
            List<ShipBlocker> walls = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in Near(area.Grow(InsideBy)))
            {
                if (FullWallOf(blocker, room))
                {
                    walls.Add(blocker);
                }
            }

            for (int side = 0; side < 4; side++)
            {
                bool alongX = side % 2 == 0;
                double line = LineOf(room, side);
                double low = alongX ? area.Position.X : area.Position.Y;
                double high = alongX ? area.End.X : area.End.Y;
                List<(double From, double To, double Half)> pieces = new List<(double, double, double)>();
                foreach (ShipBlocker blocker in walls)
                {
                    Rect2 box = blocker.Area;
                    double acrossLow = alongX ? box.Position.Y : box.Position.X;
                    double acrossHigh = alongX ? box.End.Y : box.End.X;
                    if (acrossHigh - acrossLow > WallMax || line < acrossLow - Sliver || line > acrossHigh + Sliver)
                    {
                        continue;
                    }

                    double from = alongX ? box.Position.X : box.Position.Y;
                    double to = alongX ? box.End.X : box.End.Y;
                    pieces.Add((Math.Max(from, low), Math.Min(to, high), (acrossHigh - acrossLow) * 0.5));
                }

                pieces.Sort((a, b) => a.From.CompareTo(b.From));
                List<(double From, double To, double Half)> merged = new List<(double, double, double)>();
                foreach ((double from, double to, double half) in pieces)
                {
                    if (to - from < Sliver)
                    {
                        continue;
                    }

                    int last = merged.Count - 1;
                    if (last >= 0 && from <= merged[last].To + Sliver)
                    {
                        merged[last] = (merged[last].From, Math.Max(merged[last].To, to), Math.Min(merged[last].Half, half));
                    }
                    else
                    {
                        merged.Add((from, to, half));
                    }
                }

                foreach ((double from, double to, double half) in merged)
                {
                    double start = Math.Max(from, low + half);
                    double end = Math.Min(to, high - half);
                    if (end - start > Sliver)
                    {
                        runs.Add(new Wall { Room = room, Side = side, From = start, To = end, Half = half, Line = line });
                    }
                }
            }

            _runs[room] = runs;
            return runs;
        }

        /// <summary>The gaps along a side of a room between its full walls, a doorway wide at least (RoomDressing._gaps).</summary>
        public List<(double From, double To)> Gaps(ShipRoom room, int side)
        {
            bool alongX = side % 2 == 0;
            double low = alongX ? room.Area.Position.X : room.Area.Position.Y;
            double high = alongX ? room.Area.End.X : room.Area.End.Y;
            List<double> edges = new List<double> { low + 0.1 };
            foreach (Wall run in Of(room))
            {
                if (run.Side == side)
                {
                    edges.Add(run.From);
                    edges.Add(run.To);
                }
            }

            edges.Add(high - 0.1);
            edges.Sort();
            List<(double, double)> gaps = new List<(double, double)>();
            for (int index = 0; index + 1 < edges.Count; index += 2)
            {
                if (edges[index + 1] - edges[index] >= Doorway)
                {
                    gaps.Add((edges[index], edges[index + 1]));
                }
            }

            return gaps;
        }

        /// <summary>The room through a gap along a side of a room, by its index; -1 where none is or a wall stands across the way (RoomDressing._beyond).</summary>
        public int Beyond(ShipRoom room, int side, (double From, double To) gap)
        {
            double middle = (gap.From + gap.To) * 0.5;
            Vec2 here = OnSide(room, side, middle, Past);
            Vec2 past = OnSide(room, side, middle, -Past);
            if (WalledBetween(here, past, room.FloorHeight, room.FloorHeight + FullWall))
            {
                return -1;
            }

            return _rooms.RoomAround(new Vec3(past.X, room.FloorHeight + 1.0, past.Y), 0.12);
        }

        /// <summary>
        /// Her rooms whole (the Rust game's furnishing::whole_rooms): the pieces of one name on
        /// one floor open to each other through a gap, by their indices, largest first, the
        /// wholes in the order of their first piece.
        /// </summary>
        public List<List<int>> WholeRooms()
        {
            List<ShipRoom> rooms = _layout.Rooms;
            int[] wholeOf = new int[rooms.Count];
            for (int at = 0; at < wholeOf.Length; at++)
            {
                wholeOf[at] = at;
            }

            int Root(int at)
            {
                while (wholeOf[at] != at)
                {
                    wholeOf[at] = wholeOf[wholeOf[at]];
                    at = wholeOf[at];
                }

                return at;
            }

            for (int index = 0; index < rooms.Count; index++)
            {
                ShipRoom room = rooms[index];
                for (int side = 0; side < 4; side++)
                {
                    foreach ((double, double) gap in Gaps(room, side))
                    {
                        int beyond = Beyond(room, side, gap);
                        if (beyond < 0)
                        {
                            continue;
                        }

                        ShipRoom other = rooms[beyond];
                        if (other.Name == room.Name && Math.Abs(other.FloorHeight - room.FloorHeight) < 0.05)
                        {
                            int a = Root(index);
                            int b = Root(beyond);
                            wholeOf[Math.Max(a, b)] = Math.Min(a, b);
                        }
                    }
                }
            }

            SortedDictionary<int, List<int>> whole = new SortedDictionary<int, List<int>>();
            for (int index = 0; index < rooms.Count; index++)
            {
                int at = Root(index);
                if (!whole.TryGetValue(at, out List<int>? pieces))
                {
                    pieces = new List<int>();
                    whole[at] = pieces;
                }

                pieces.Add(index);
            }

            List<List<int>> found = new List<List<int>>();
            foreach (List<int> pieces in whole.Values)
            {
                pieces.Sort((a, b) =>
                {
                    int larger = rooms[b].Area.GetArea().CompareTo(rooms[a].Area.GetArea());
                    return larger != 0 ? larger : a.CompareTo(b);
                });
                found.Add(pieces);
            }

            return found;
        }

        /// <summary>How many of a room's gaps lead into another room: its doorways.</summary>
        public int Doorways(ShipRoom room)
        {
            int count = 0;
            for (int side = 0; side < 4; side++)
            {
                foreach ((double, double) gap in Gaps(room, side))
                {
                    count += Beyond(room, side, gap) != -1 ? 1 : 0;
                }
            }

            return count;
        }

        /// <summary>The height of a room's deckhead over a point (ShipSpace.ceiling): the lowest deck or slab over its floor there, or OpenRoom over it.</summary>
        public double Ceiling(ShipRoom room, double x, double z)
        {
            // Allocating nothing: RoomSpace asks it at every step of every look a point of her
            // drawing takes across a room, millions of times for a Titanic (#298). The lowest of
            // what roofs the point either way, so the order they are met in is no matter.
            double height = room.FloorHeight + OpenRoom;
            bool roofed = false;
            Vec2 point = new Vec2(x, z);
            if (_decks.TryGetValue(Key(Math.Floor(x / Cell), Math.Floor(z / Cell)), out List<ShipPlatform>? decks))
            {
                foreach (ShipPlatform platform in decks)
                {
                    if (platform.Height > room.FloorHeight + 0.5 && platform.Contains(x, z) && (!roofed || platform.Height < height))
                    {
                        height = platform.Height;
                        roofed = true;
                    }
                }
            }

            Rect2 near = new Rect2(point, Vec2.Zero).Grow(0.05);
            _asked++;
            int x1 = (int)Math.Floor(near.End.X / Cell);
            int z0 = (int)Math.Floor(near.Position.Y / Cell);
            int z1 = (int)Math.Floor(near.End.Y / Cell);
            for (int column = (int)Math.Floor(near.Position.X / Cell); column <= x1; column++)
            {
                for (int row = z0; row <= z1; row++)
                {
                    if (!_filed.TryGetValue(Key(column, row), out List<int>? held))
                    {
                        continue;
                    }

                    foreach (int index in held)
                    {
                        if (_seen[index] == _asked)
                        {
                            continue;
                        }

                        _seen[index] = _asked;
                        ShipBlocker slab = _layout.Blockers[index];
                        if (Of(slab).Intersects(near, true) && slab.Shape == ShipBlocker.BlockerShape.Box && slab.Top - slab.Bottom <= WallMax && !IsWall(slab)
                            && slab.Bottom > room.FloorHeight + Sliver && slab.Bottom < height && slab.Area.Grow(InsideBy).HasPoint(point))
                        {
                            height = slab.Bottom;
                        }
                    }
                }
            }

            return height;
        }

        /// <summary>How far past an area Roofing looks for slabs: past Ceiling's own reach round a point.</summary>
        private const double SlabReach = 0.1;

        /// <summary>
        /// What can roof a room anywhere over an area of its plan, for CeilingAmong: every deck
        /// over its floor (as Ceiling takes one) that reaches into the area, edges and all, and
        /// every slab under one that comes within SlabReach of it — all Ceiling would find for
        /// a point of the area, and more.
        /// </summary>
        public void Roofing(ShipRoom room, Rect2 area, List<ShipPlatform> decks, List<ShipBlocker> slabs)
        {
            double over = room.FloorHeight + 0.5;
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                if (platform.Height > over && platform.Area.Intersects(area, true))
                {
                    decks.Add(platform);
                }
            }

            foreach (ShipBlocker slab in Near(area.Grow(SlabReach)))
            {
                if (slab.Shape == ShipBlocker.BlockerShape.Box && slab.Top - slab.Bottom <= WallMax && !IsWall(slab) && slab.Bottom > room.FloorHeight + Sliver)
                {
                    slabs.Add(slab);
                }
            }
        }

        /// <summary>
        /// A room's deckhead over a point of an area, as Ceiling works it out, from what Roofing
        /// found for that area: the same lowest of the same decks and slabs, without looking
        /// them up (RoomSpace asks it millions of times for a Titanic, #298).
        /// </summary>
        public static double CeilingAmong(ShipRoom room, double x, double z, List<ShipPlatform> decks, List<ShipBlocker> slabs)
        {
            double height = room.FloorHeight + OpenRoom;
            bool roofed = false;
            foreach (ShipPlatform platform in decks)
            {
                if (platform.Contains(x, z) && (!roofed || platform.Height < height))
                {
                    height = platform.Height;
                    roofed = true;
                }
            }

            if (slabs.Count == 0)
            {
                return height;
            }

            Vec2 point = new Vec2(x, z);
            Rect2 near = new Rect2(point, Vec2.Zero).Grow(0.05);
            foreach (ShipBlocker slab in slabs)
            {
                if (Of(slab).Intersects(near, true) && slab.Bottom < height && slab.Area.Grow(InsideBy).HasPoint(point))
                {
                    height = slab.Bottom;
                }
            }

            return height;
        }

        /// <summary>Whether an area reaches over a stair standing between two heights (RoomDressing.over_a_ramp).</summary>
        public bool OverARamp(Rect2 area, double low, double high)
        {
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                double top = Math.Max(ramp.StartHeight, ramp.EndHeight);
                if (ramp.Area.Intersects(area) && ramp.Base() < high && top > low)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether nothing but floor stands in an area between two heights: no blocker and no stair between them (ShipSpace.clear, which counts a stair on any deck, but its deck).</summary>
        public bool Clear(Rect2 area, double bottom, double top)
        {
            foreach (ShipBlocker blocker in Near(area))
            {
                if (blocker.Top <= bottom + Sliver || blocker.Bottom >= top - Sliver)
                {
                    continue;
                }

                if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                {
                    if (area.Grow(-Sliver).Intersects(blocker.Area))
                    {
                        return false;
                    }
                }
                else
                {
                    Vec2 nearest = new Vec2(
                        Math.Max(area.Position.X, Math.Min(blocker.Centre.X, area.End.X)),
                        Math.Max(area.Position.Y, Math.Min(blocker.Centre.Y, area.End.Y)));
                    if ((nearest - blocker.Centre).Length() < blocker.Radius)
                    {
                        return false;
                    }
                }
            }

            foreach (ShipRamp ramp in _layout.Ramps)
            {
                if (area.Intersects(ramp.Area) && ramp.Base() < top && Math.Max(ramp.StartHeight, ramp.EndHeight) > bottom)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The boxes thicker than a wall standing at a height over a room's floor with their middles in it.</summary>
        public List<ShipBlocker> BoxesAt(ShipRoom room, double over)
        {
            List<ShipBlocker> found = new List<ShipBlocker>();
            foreach (ShipBlocker blocker in Near(room.Area))
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box && !IsWall(blocker)
                    && Math.Abs(blocker.Bottom - (room.FloorHeight + over)) < 0.005 + Sliver && room.Area.HasPoint(blocker.Area.GetCenter()))
                {
                    found.Add(blocker);
                }
            }

            return found;
        }

        /// <summary>The point of her plan so far along a side of a room and so far into it off its line (ShipSpace.on_side).</summary>
        public static Vec2 OnSide(ShipRoom room, int side, double along, double depth)
        {
            double line = LineOf(room, side);
            Vec2 point = side % 2 == 0 ? new Vec2(along, line) : new Vec2(line, along);
            return point - (Outward[side] * depth);
        }

        /// <summary>A side's line: the room's edge it stands on.</summary>
        public static double LineOf(ShipRoom room, int side)
        {
            Rect2 area = room.Area;
            switch (side)
            {
                case 0:
                    return area.Position.Y;
                case 1:
                    return area.End.X;
                case 2:
                    return area.End.Y;
                default:
                    return area.Position.X;
            }
        }

        /// <summary>Whether a wall standing from one height to another stands between two points of her plan.</summary>
        private bool WalledBetween(Vec2 from, Vec2 to, double bottom, double top)
        {
            Rect2 between = new Rect2(from, Vec2.Zero).Expand(to).Grow(0.001);
            foreach (ShipBlocker blocker in Near(between))
            {
                if (IsWall(blocker) && blocker.Area.Intersects(between) && blocker.Bottom <= bottom + Sliver && blocker.Top >= top)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a blocker is one of a room's full walls: a wall on its floor by it, up to its deckhead or a full wall's height (ShipSpace._full_wall_of).</summary>
        private bool FullWallOf(ShipBlocker blocker, ShipRoom room)
        {
            if (!IsWall(blocker) || Math.Abs(blocker.Bottom - room.FloorHeight) >= 0.05 || !blocker.Area.Grow(InsideBy).Intersects(room.Area))
            {
                return false;
            }

            if (blocker.Top - blocker.Bottom > FullWall)
            {
                return true;
            }

            Rect2 inner = room.Area.Grow(-InsideBy);
            Vec2 centre = blocker.Area.GetCenter();
            Vec2 at = new Vec2(Math.Max(inner.Position.X, Math.Min(centre.X, inner.End.X)), Math.Max(inner.Position.Y, Math.Min(centre.Y, inner.End.Y)));
            return blocker.Top >= Ceiling(room, at.X, at.Y) - Sliver;
        }

        private static Rect2 Of(ShipBlocker blocker)
        {
            if (blocker.Shape == ShipBlocker.BlockerShape.Box)
            {
                return blocker.Area;
            }

            return new Rect2(blocker.Centre - new Vec2(blocker.Radius, blocker.Radius), new Vec2(blocker.Radius * 2.0, blocker.Radius * 2.0));
        }

        /// <summary>The key a square of her plan is filed under, as Keys gives it.</summary>
        private static long Key(double column, double row)
        {
            return ((long)(int)column << 32) ^ (uint)(int)row;
        }

        private static IEnumerable<long> Keys(Rect2 area)
        {
            int x0 = (int)Math.Floor(area.Position.X / Cell);
            int x1 = (int)Math.Floor(area.End.X / Cell);
            int z0 = (int)Math.Floor(area.Position.Y / Cell);
            int z1 = (int)Math.Floor(area.End.Y / Cell);
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    yield return ((long)x << 32) ^ (uint)z;
                }
            }
        }
    }
}
