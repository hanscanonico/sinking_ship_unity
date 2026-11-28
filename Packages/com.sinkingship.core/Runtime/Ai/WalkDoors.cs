using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// The walk graph's doorways (§7): per room the gaps in its walls a body fits through, the
    /// half nearer each room of a door's depth into another where that is in neither — a door
    /// through a bulkhead — and the portals through them, each where a body could go through
    /// from the zone it leads out of (WayThrough.Crossings, Begins). WalkGraph asks it for both
    /// as it is built, and of the depths as it puts a point in a zone (WalkGraph.ZoneOn).
    /// </summary>
    public sealed class WalkDoors
    {
        public const int None = -1;

        /// <summary>What Onto says of a point on a ramp.</summary>
        public const int OnARamp = -2;

        /// <summary>
        /// How long along her length, in metres, the stretches are that her stairs are sorted into
        /// to find the doors one comes near (ByStairs).
        /// </summary>
        public const double Stretch = 4.0;

        private readonly ShipLayout _layout;
        private readonly Surfaces _surfaces;

        /// <summary>A body's width: how far out through a doorway the zone it gives onto is read.</summary>
        private readonly double _lead;
        private readonly double _radius;
        private readonly double _step;

        /// <summary>
        /// Per room, the gaps in its walls wide enough for a body — crawling, crawl height tall, if
        /// it must.
        /// </summary>
        private readonly List<List<ShipRoom.Door>> _doors = new List<List<ShipRoom.Door>>();

        /// <summary>
        /// The doors a stair stands in front of, within a body's width out past their line: through
        /// these, the zone a doorway gives onto is read where a walk out takes the feet (Feet);
        /// through the rest, at the room's floor height, as a walk out on the level does.
        /// </summary>
        private readonly HashSet<ShipRoom.Door> _byStairs = new HashSet<ShipRoom.Door>();

        /// <summary>
        /// Per door between two rooms whose depth is in neither — a door through a bulkhead, each
        /// room stopping at its own wall — the half of that depth nearer the room it leads out
        /// of, held as that room's: its floor's area, and the room.
        /// </summary>
        private readonly List<Rect2> _depthAreas = new List<Rect2>();
        private readonly List<int> _depthRooms = new List<int>();

        /// <summary>
        /// The pieces the graph reads its rooms' floors in: a doorway leads into the one a body's
        /// width inside it stands in.
        /// </summary>
        public WalkPieces? Pieces;

        public WalkDoors(ShipLayout layout, Surfaces surfaces, BrawlRules rules)
        {
            _layout = layout;
            _surfaces = surfaces;
            _lead = rules.BodyRadius * 2.0;
            _radius = rules.BodyRadius;
            _step = rules.StepHeight;
            Dictionary<int, List<Rect2>> stairs = new Dictionary<int, List<Rect2>>();
            foreach (ShipRamp ramp in layout.Ramps)
            {
                for (int stretch = StretchOf(ramp.Area.Position.X); stretch < StretchOf(ramp.Area.End.X) + 1; stretch++)
                {
                    if (!stairs.TryGetValue(stretch, out List<Rect2>? areas))
                    {
                        areas = new List<Rect2>();
                        stairs[stretch] = areas;
                    }

                    areas.Add(ramp.Area);
                }
            }

            for (int room = 0; room < layout.Rooms.Count; room++)
            {
                List<ShipRoom.Door> wide = new List<ShipRoom.Door>();
                foreach (ShipRoom.Door door in layout.Rooms[room].Doors(surfaces, rules.CrawlHeight, rules.StepHeight))
                {
                    if (door.Width() >= rules.BodyRadius * 2.0)
                    {
                        wide.Add(door);
                        ByStairsOf(door, stairs);
                    }
                }

                _doors.Add(wide);
            }
        }

        /// <summary>
        /// Holds a door among those a stair stands in front of (_byStairs) where one of the
        /// stairs' areas, sorted into the stretches they reach, comes within a body's width out
        /// past its line.
        /// </summary>
        private void ByStairsOf(ShipRoom.Door door, Dictionary<int, List<Rect2>> stairs)
        {
            Rect2 past = new Rect2(door.From, Vec2.Zero).Expand(door.To);
            past = past.Expand(door.From + (door.Outward * _lead)).Expand(door.To + (door.Outward * _lead));
            for (int stretch = StretchOf(past.Position.X); stretch < StretchOf(past.End.X) + 1; stretch++)
            {
                if (!stairs.TryGetValue(stretch, out List<Rect2>? areas))
                {
                    continue;
                }

                foreach (Rect2 area in areas)
                {
                    if (area.Intersects(past, true))
                    {
                        _byStairs.Add(door);
                        return;
                    }
                }
            }
        }

        /// <summary>The stretch (Stretch) along her length an x lies in.</summary>
        private static int StretchOf(double x)
        {
            return SimMath.FloorToInt(x / Stretch);
        }

        /// <summary>
        /// The half nearer each room of the depth of every one of its doors onto another room —
        /// the floor between their walls, in neither: a door through a bulkhead — held as that
        /// room's (DepthRoom) before any portal is found, so a body standing in it has a way on;
        /// none where the two rooms meet. Each door is read against the graph's zones with the
        /// depths found before it.
        /// </summary>
        public void FindDepths(WalkGraph graph)
        {
            for (int room = 0; room < _doors.Count; room++)
            {
                foreach (ShipRoom.Door door in _doors[room])
                {
                    int other = GivesOnto(graph, room, door);
                    if (other == None || graph.RoomOf(other) == None)
                    {
                        continue;
                    }

                    int axis = door.Outward.Y == 0.0 ? 0 : 1;
                    Rect2 past = _layout.Rooms[graph.RoomOf(other)].Area;
                    double edge = door.Outward[axis] > 0.0 ? past.Position[axis] : past.End[axis];
                    double depth = (edge - door.Middle()[axis]) * door.Outward[axis];
                    if (depth <= WalkGraph.Edge)
                    {
                        continue;
                    }

                    Vec2 half = door.From + (door.Outward * depth * 0.5);
                    _depthAreas.Add(new Rect2(door.From, Vec2.Zero).Expand(door.To).Expand(half));
                    _depthRooms.Add(room);
                }
            }
        }

        /// <summary>
        /// The room whose half of a door's depth (FindDepths) holds a point (x/z) on a floor at a
        /// height, or None.
        /// </summary>
        public int DepthRoom(Vec2 point, double height)
        {
            for (int index = 0; index < _depthAreas.Count; index++)
            {
                int room = _depthRooms[index];
                bool level = SimMath.Abs(height - _layout.Rooms[room].FloorHeight) <= _step;
                if (level && _depthAreas[index].HasPoint(point))
                {
                    return room;
                }
            }

            return None;
        }

        /// <summary>
        /// A portal out through each of a room's doors for each zone of the graph it gives onto
        /// (Lanes), and back in from an open deck — a room's own scan adds the way back from a room
        /// —, each where a body could go through it that way within that zone's lane, nearest the
        /// door's middle (WayThrough.Crossings), beginning in the zone it leads out of and ending in
        /// the one it leads into (Begins), as wide as the lane; in the order they are found. Its
        /// room's end is the piece a body walking in through the doorway there first stands in
        /// (WalkPieces.ZoneIn): where it stands in none a body's width in, no body in the room comes
        /// to that way — the Titanic's C deck after second-class entrance's way out onto her well
        /// deck, along a strip by a stair's railing narrower than a body (#561) — and the graph
        /// leaves it out.
        /// </summary>
        public List<WalkGraph.Portal> Portals(WalkGraph graph, BrawlRules rules)
        {
            List<WalkGraph.Portal> found = new List<WalkGraph.Portal>();
            for (int room = 0; room < _doors.Count; room++)
            {
                double floorHeight = _layout.Rooms[room].FloorHeight;
                foreach (ShipRoom.Door door in _doors[room])
                {
                    List<double> lanes = Lanes(graph, room, door);
                    for (int lane = 0; lane < lanes.Count; lane += 3)
                    {
                        int other = (int)lanes[lane];
                        double low = lanes[lane + 1];
                        double high = lanes[lane + 2];
                        bool deck = graph.RoomOf(other) == None;
                        int ways = deck ? 2 : 1;
                        int ofRoom = room;
                        ShipRoom.Door through = door;
                        WayThrough.Begins begins = (point, surface, outward) =>
                            Begins(point, surface, outward, graph, ofRoom, through, other);
                        double[] offs = WayThrough.Crossings(
                            _surfaces, rules, door, floorHeight, low, high, ways, begins);
                        for (int way = 0; way < ways; way++)
                        {
                            if (!double.IsNaN(offs[way]))
                            {
                                Vec3 at = WayThrough.Across(door, offs[way], floorHeight);
                                int mine = Pieces!.ZoneIn(room, new Vec2(at.X, at.Z), -door.Outward);
                                if (mine == None)
                                {
                                    continue;
                                }

                                Vec2i ends = way == 0 ? new Vec2i(mine, other) : new Vec2i(other, mine);
                                Vec2 outward = way == 0 ? door.Outward : -door.Outward;
                                double wide = 2.0 * SimMath.Min(offs[way] - low, high - offs[way]);
                                found.Add(new WalkGraph.Portal(ends, at, at, outward, wide, None));
                            }
                        }
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// Whether a way through a door of a room onto another zone's floor, the way outward, may
        /// begin where a body stands with its feet at a point on a surface (WayThrough.Crossings):
        /// anywhere on a floor; on a stair, only where the stair's zone there is the one the way
        /// leads out of — a zone of the room's on the way out, the other on the way in. A body on a
        /// stair is in the zone of the end it is nearer in height (WalkGraph.ZoneAt): on the foot of
        /// a stair run on up through the doorway, or down in the well of one run on under it, it is
        /// in the zone the stair leads to, never on the floor the stair cuts, which no body walks
        /// from to where it stands (#551). A way ends where the way back would begin
        /// (WayThrough.Crosses): a body walking on onto such a stair is in its zone, never in the
        /// room past the doorway (#575).
        /// </summary>
        private bool Begins(
            Vec3 point, int surface, Vec2 outward, WalkGraph graph, int room, ShipRoom.Door door, int other)
        {
            if (!_surfaces.IsRamp(surface))
            {
                return true;
            }

            int zone = graph.ZoneAt(point, surface);
            if (outward != door.Outward)
            {
                return zone == other;
            }

            return zone != None && graph.RoomOf(zone) == room;
        }

        /// <summary>
        /// The zone of the graph that a door out of a room gives onto, a body's width out through
        /// it: read at its middle, then every WayThrough.Stride out from it either way as far as a
        /// body's radius in from each jamb, past where that is on nothing or on a ramp — a wide
        /// doorway's middle can give onto a stair beside the floor it opens onto. None where it is
        /// on nothing or a ramp all across, or is the room again.
        /// </summary>
        private int GivesOnto(WalkGraph graph, int room, ShipRoom.Door door)
        {
            double floorHeight = _layout.Rooms[room].FloorHeight;
            int steps = SimMath.FloorToInt(SimMath.Max((door.Width() * 0.5) - _radius, 0.0) / WayThrough.Stride);
            for (int index = 0; index < (steps * 2) + 1; index++)
            {
                double off = WayThrough.Stride * SimMath.CeilToInt(index * 0.5) * (index % 2 == 1 ? 1.0 : -1.0);
                int other = Onto(graph, door, off, floorHeight);
                if (other != None && other != OnARamp)
                {
                    return graph.RoomOf(other) == room ? None : other;
                }
            }

            return None;
        }

        /// <summary>
        /// The lanes of a door out of a room: what a body's width out through it stands on, read
        /// every WayThrough.Stride across it as far as a body's radius in from each jamb, in runs
        /// of one zone of the graph each — a point on a ramp or on nothing (over a stair's hole) no
        /// zone's, so that a stair beside the floor a wide doorway opens onto splits it. Per run
        /// whose zone is not the room again, from the From end: the zone, and the offsets from the
        /// door's middle its lane spans — to a jamb where the run reaches it, else half a Stride
        /// past its last point.
        /// </summary>
        private List<double> Lanes(WalkGraph graph, int room, ShipRoom.Door door)
        {
            double floorHeight = _layout.Rooms[room].FloorHeight;
            int steps = SimMath.FloorToInt(SimMath.Max((door.Width() * 0.5) - _radius, 0.0) / WayThrough.Stride);
            List<int> onto = new List<int>();
            for (int index = -steps; index < steps + 1; index++)
            {
                onto.Add(Onto(graph, door, index * WayThrough.Stride, floorHeight));
            }

            List<double> lanes = new List<double>();
            double half = door.Width() * 0.5;
            double gap = WayThrough.Stride * 0.5;
            int first = 0;
            for (int index = 1; index < onto.Count + 1; index++)
            {
                if (index < onto.Count && onto[index] == onto[first])
                {
                    continue;
                }

                int zone = onto[first];
                if (zone != OnARamp && zone != None && graph.RoomOf(zone) != room)
                {
                    double low = first == 0 ? -half : ((first - steps) * WayThrough.Stride) - gap;
                    int last = index - 1;
                    double high = index == onto.Count ? half : ((last - steps) * WayThrough.Stride) + gap;
                    lanes.Add(zone);
                    lanes.Add(low);
                    lanes.Add(high);
                }

                first = index;
            }

            return lanes;
        }

        /// <summary>
        /// The zone a body's width out through a door at an offset from its middle stands in, else
        /// a body's radius out where that is on nothing (a floor turning a corner close past the
        /// door): None where both are on nothing, OnARamp on a ramp. Where a stair stands in front
        /// of the door (_byStairs) its feet are walked out from the door's line a step at a time:
        /// through a doorway onto a stair's foot a body walks up the stair, never onto the deck
        /// under it, inside the stair's solid.
        /// </summary>
        private int Onto(WalkGraph graph, ShipRoom.Door door, double off, double floorHeight)
        {
            Vec3 at = WayThrough.Across(door, off, floorHeight);
            Vec3 outside = Vec3.Zero;
            int surface = Surfaces.None;
            bool stairs = _byStairs.Contains(door);
            double[] leads = { _lead, _radius };
            foreach (double lead in leads)
            {
                Vec2 beyond = new Vec2(at.X, at.Z) + (door.Outward * lead);
                outside = new Vec3(beyond.X, stairs ? Feet(at, beyond) : floorHeight, beyond.Y);
                surface = _surfaces.Under(outside, _step);
                if (surface != Surfaces.None)
                {
                    break;
                }
            }

            if (surface == Surfaces.None)
            {
                return None;
            }

            if (_surfaces.IsRamp(surface))
            {
                return OnARamp;
            }

            return graph.ZoneAt(outside, surface);
        }

        /// <summary>
        /// How high the feet of a walk from a point straight to another (x/z) come, a step at a
        /// time, as BotFooting.FeetAt walks them: up a stair from its foot, onto it. Where the walk
        /// leaves every surface, the height they had there.
        /// </summary>
        private double Feet(Vec3 from, Vec2 to)
        {
            Vec2 start = new Vec2(from.X, from.Z);
            int samples = SimMath.Max(1, SimMath.CeilToInt(start.DistanceTo(to) / _step));
            double feet = from.Y;
            for (int index = 1; index < samples + 1; index++)
            {
                Vec2 at = start.Lerp(to, (double)index / samples);
                Vec3 point = new Vec3(at.X, feet, at.Y);
                int surface = _surfaces.Under(point, _step);
                if (surface == Surfaces.None)
                {
                    break;
                }

                feet = _surfaces.HeightAt(surface, point);
            }

            return feet;
        }
    }
}
