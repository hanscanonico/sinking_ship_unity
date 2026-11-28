using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// The pieces a room's floor falls into for a body (§7, #501, #505): a room is one zone of
    /// the walk graph only while a body could walk its floor from any of its ways — doorways and
    /// the ends of flights in it — to any other. Three flights side by side across a passage,
    /// a boiler block across a stokehold, an oil tank across a passage: each cuts its room in
    /// two, and a route through the room from one side to the other walks a bot into it for good.
    /// So a room's floor is read over BotFloorWay's squares, each one a body BotFloorWay.Snug of
    /// its radius round could stand on — the squares a bot's way round by the floor is found
    /// over — and the squares that touch, eight ways and never across a corner, are its pieces.
    /// Each piece one of its ways lands in is a zone of its own: the room's own index for the
    /// piece its first way lands in, one after the rooms (first zone on) for each other. A piece
    /// no way lands in is left the room's, as a body standing in it was before.
    /// A room read split over squares of Cell is read again over squares of Fine: a doorway's
    /// clear width has room for a body's middle that the coarse squares' middles can miss.
    /// Asked of Surfaces once, as the graph is built, before any crate or railing moves.
    /// </summary>
    public sealed class WalkPieces
    {
        /// <summary>The side of a square a room's floor is first read over: BotFloorWay's.</summary>
        public const double Cell = BotFloorWay.Cell;

        /// <summary>The side of a square a room the first read splits is read over again.</summary>
        public const double Fine = BotFloorWay.Cell * 0.5;

        /// <summary>
        /// How far from a point its piece is looked for, when no body could stand at it: a body
        /// against a wall stands nearer it than a square's middle a body could stand on.
        /// </summary>
        public const double Reach = 0.75;

        /// <summary>What a square a body stands on stands on (Stands): a floor, or a stair's end.</summary>
        public const int OnFloor = 1;
        public const int OnStair = 2;

        /// <summary>
        /// A room's grid: the side of its squares, its origin and width and depth in squares,
        /// and per square its piece — its zone, once the room is split — or -1.
        /// </summary>
        private sealed class Grid
        {
            public double Side;
            public Vec2 Origin;
            public int Width;
            public int Depth;
            public int[] Pieces = System.Array.Empty<int>();
        }

        /// <summary>A way into a room: a point and the way in from it, none (zero) off a flight's end.</summary>
        private readonly struct Way
        {
            public readonly Vec2 From;
            public readonly Vec2 Inward;

            public Way(Vec2 from, Vec2 inward)
            {
                From = from;
                Inward = inward;
            }
        }

        private readonly ShipLayout _layout;
        private readonly Surfaces _surfaces;
        private readonly BrawlRules _rules;
        private readonly double _radius;
        private readonly double _lead;

        /// <summary>The first zone after the rooms: the pieces' zones are numbered from it.</summary>
        private readonly int _first = 0;

        /// <summary>Per piece zone, from _first on, the room it is a piece of.</summary>
        private readonly List<int> _rooms = new List<int>();

        /// <summary>Per room split, its grid, in the rooms' order.</summary>
        private readonly SortedDictionary<int, Grid> _gridOf = new SortedDictionary<int, Grid>();

        /// <summary>The pieces of every room of a layout whose ways land in more than one.</summary>
        public WalkPieces(ShipLayout layout, Surfaces surfaces, BrawlRules rules)
        {
            _layout = layout;
            _surfaces = surfaces;
            _rules = rules;
            _radius = rules.BodyRadius * BotFloorWay.Snug;
            _lead = rules.BodyRadius * 2.0;
            _first = layout.Rooms.Count;
            List<Vec3> ends = FlightEnds();
            for (int room = 0; room < layout.Rooms.Count; room++)
            {
                List<Way> ways = Ways(room, ends);
                if (ways.Count < 2)
                {
                    continue;
                }

                Grid coarse = Read(room, Cell);
                if (Landings(coarse, ways).Count < 2)
                {
                    continue;
                }

                Grid fine = Read(room, Fine);
                List<int> landed = Landings(fine, ways);
                if (landed.Count < 2)
                {
                    continue;
                }

                // The piece of the first way keeps the room; each other piece a way lands in is a
                // zone of its own, in the order its first way comes; the rest are the room's.
                Dictionary<int, int> zoneOf = new Dictionary<int, int>();
                foreach (int piece in landed)
                {
                    if (zoneOf.Count == 0)
                    {
                        zoneOf[piece] = room;
                    }
                    else
                    {
                        zoneOf[piece] = _first + _rooms.Count;
                        _rooms.Add(room);
                    }
                }

                int[] squares = fine.Pieces;
                for (int index = 0; index < squares.Length; index++)
                {
                    if (squares[index] >= 0)
                    {
                        squares[index] = zoneOf.TryGetValue(squares[index], out int zone) ? zone : room;
                    }
                    else
                    {
                        squares[index] = -1;
                    }
                }

                _gridOf[room] = fine;
            }
        }

        /// <summary>How many zones the pieces add after the rooms.</summary>
        public int Extra()
        {
            return _rooms.Count;
        }

        /// <summary>The room a zone is a piece of: itself for a room's own index.</summary>
        public int RoomOf(int zone)
        {
            if (zone < _first)
            {
                return zone;
            }

            return _rooms[zone - _first];
        }

        /// <summary>
        /// The zone of the piece of a room a body at a point (x/z) stands in: the room's own
        /// where it is not split, or no square near the point is one a body stands on.
        /// </summary>
        public int Zone(int room, Vec2 point)
        {
            if (!_gridOf.TryGetValue(room, out Grid? grid))
            {
                return room;
            }

            int piece = PieceAt(grid, point);
            return piece < 0 ? room : piece;
        }

        /// <summary>
        /// The zone of the piece of a room a body walking in from a point (x/z), on its edge, the
        /// way inward first stands in (WalkedIn), else is pushed aside onto (WalkedBeside) — by
        /// the solid under a stair's head beside the walk through the Titanic's T.R.S.'s doorway
        /// aft on D deck: the room's own where it is not split; -1 where it is and the body comes
        /// to stand in none.
        /// </summary>
        public int ZoneIn(int room, Vec2 from, Vec2 inward)
        {
            if (!_gridOf.TryGetValue(room, out Grid? grid))
            {
                return room;
            }

            int piece = WalkedIn(grid, from, inward);
            return piece >= 0 ? piece : WalkedBeside(grid, from, inward);
        }

        /// <summary>
        /// Puts back into its room's own zone each piece of a split room that no route from
        /// start (her main deck's zone) reaches along the portals (of zoneCount zones): a sealed
        /// pocket, held as part of its room as it was before the room was read in pieces — with a
        /// piece a route does reach, where the room's own is one no route reaches. A pocket a body
        /// cannot walk out of is the layout's to open (NoSealedRoom), and until it is, a route
        /// through the room to it is the one it had. Each portal and ramp end at a piece put back
        /// is moved to the room's own zone, and the piece's zone is left with none. True when any
        /// piece was.
        /// </summary>
        public bool Glue(List<WalkGraph.Portal> portals, List<int[]> rampZones, int start, int zoneCount)
        {
            bool glued = false;
            while (true)
            {
                byte[] reached = Reached(portals, start, zoneCount);

                // Per piece put back, the room it goes back into.
                Dictionary<int, int> back = new Dictionary<int, int>();

                // Per room still split, the pieces of it still apart from its own zone.
                List<int> wholeRooms = new List<int>();
                List<List<int>> wholePieces = new List<List<int>>();
                foreach (KeyValuePair<int, Grid> split in _gridOf)
                {
                    List<int> apart = new List<int>();
                    foreach (int zone in split.Value.Pieces)
                    {
                        if (zone >= _first && !apart.Contains(zone))
                        {
                            apart.Add(zone);
                        }
                    }

                    wholeRooms.Add(split.Key);
                    wholePieces.Add(apart);
                }

                for (int at = 0; at < wholeRooms.Count; at++)
                {
                    int room = wholeRooms[at];
                    int kept = 0;
                    foreach (int zone in wholePieces[at])
                    {
                        if (reached[zone] == 0)
                        {
                            back[zone] = room;
                        }
                        else if (reached[room] == 0 && kept == 0)
                        {
                            back[zone] = room;
                            kept += 1;
                        }
                    }
                }

                if (back.Count == 0)
                {
                    return glued;
                }

                glued = true;
                foreach (WalkGraph.Portal portal in portals)
                {
                    portal.FromZone = back.TryGetValue(portal.FromZone, out int from) ? from : portal.FromZone;
                    portal.ToZone = back.TryGetValue(portal.ToZone, out int to) ? to : portal.ToZone;
                }

                for (int ramp = 0; ramp < rampZones.Count; ramp++)
                {
                    int[] zones = rampZones[ramp];
                    for (int end = 0; end < zones.Length; end++)
                    {
                        zones[end] = back.TryGetValue(zones[end], out int moved) ? moved : zones[end];
                    }
                }

                foreach (int room in wholeRooms)
                {
                    Grid grid = _gridOf[room];
                    int[] squares = grid.Pieces;
                    bool split = false;
                    for (int index = 0; index < squares.Length; index++)
                    {
                        squares[index] = back.TryGetValue(squares[index], out int moved) ? moved : squares[index];
                        split = split || squares[index] >= _first;
                    }

                    if (!split)
                    {
                        _gridOf.Remove(room);
                    }
                }
            }
        }

        /// <summary>Per zone of zoneCount, 1 where a route from start along the portals reaches it.</summary>
        private static byte[] Reached(List<WalkGraph.Portal> portals, int start, int zoneCount)
        {
            List<int>[] outOf = new List<int>[zoneCount];
            for (int zone = 0; zone < zoneCount; zone++)
            {
                outOf[zone] = new List<int>();
            }

            foreach (WalkGraph.Portal portal in portals)
            {
                outOf[portal.FromZone].Add(portal.ToZone);
            }

            byte[] reached = new byte[zoneCount];
            reached[start] = 1;
            List<int> open = new List<int> { start };
            while (open.Count != 0)
            {
                int zone = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                foreach (int next in outOf[zone])
                {
                    if (reached[next] == 0)
                    {
                        reached[next] = 1;
                        open.Add(next);
                    }
                }
            }

            return reached;
        }

        /// <summary>
        /// The pieces of a room over squares side across: the grid laid on the room's area, square
        /// for square on BotFloorWay's grid — from world multiples of the side — and per square
        /// its piece, or -1 where no body stands. A piece no square of which is on the room's
        /// floor, all of it on a stair, is none: a body standing on a stair is in the zone of the
        /// stair's end it is nearer (WalkGraph.ZoneAt), never in the room's (#561).
        /// </summary>
        private Grid Read(int room, double side)
        {
            Rect2 area = _layout.Rooms[room].Area;
            double height = _layout.Rooms[room].FloorHeight;
            Vec2 origin = (area.Position / side).Floor() * side;
            int width = SimMath.Max(1, SimMath.CeilToInt((area.End.X - origin.X) / side));
            int depth = SimMath.Max(1, SimMath.CeilToInt((area.End.Y - origin.Y) / side));
            int[] pieces = new int[width * depth];
            for (int index = 0; index < pieces.Length; index++)
            {
                pieces[index] = -1;
            }

            byte[] stands = StandsGrid(origin, width, depth, side, height, area);
            int count = 0;

            // Per piece, 1 where a square of it is on the room's floor.
            List<byte> floored = new List<byte>();
            for (int first = 0; first < width * depth; first++)
            {
                if (stands[first] == 0 || pieces[first] >= 0)
                {
                    continue;
                }

                pieces[first] = count;
                floored.Add(0);
                List<int> open = new List<int> { first };
                while (open.Count != 0)
                {
                    int at = open[open.Count - 1];
                    open.RemoveAt(open.Count - 1);
                    if (stands[at] == OnFloor)
                    {
                        floored[count] = 1;
                    }

                    int x = at % width;
                    int z = at / width;
                    for (int dz = -1; dz < 2; dz++)
                    {
                        for (int dx = -1; dx < 2; dx++)
                        {
                            int nx = x + dx;
                            int nz = z + dz;
                            if ((dx == 0 && dz == 0) || nx < 0 || nz < 0 || nx >= width || nz >= depth)
                            {
                                continue;
                            }

                            int next = (nz * width) + nx;
                            if (stands[next] == 0 || pieces[next] >= 0)
                            {
                                continue;
                            }

                            // Never across a corner: both squares it passes between stand too.
                            if (dx != 0
                                && dz != 0
                                && (stands[(z * width) + nx] == 0 || stands[(nz * width) + x] == 0))
                            {
                                continue;
                            }

                            pieces[next] = count;
                            open.Add(next);
                        }
                    }
                }

                count += 1;
            }

            for (int index = 0; index < pieces.Length; index++)
            {
                if (pieces[index] >= 0 && floored[pieces[index]] == 0)
                {
                    pieces[index] = -1;
                }
            }

            return new Grid { Side = side, Origin = origin, Width = width, Depth = depth, Pieces = pieces };
        }

        /// <summary>
        /// The pieces the ways land in over a grid, each once, in the order of the first way to
        /// land in it: through a doorway, where a body walking in from its middle first stands
        /// (WalkedIn); off a flight's end, the piece at the point a body's width on past it, or the
        /// nearest within Reach (PieceAt).
        /// </summary>
        private List<int> Landings(Grid grid, List<Way> ways)
        {
            List<int> landed = new List<int>();
            foreach (Way way in ways)
            {
                int piece;
                if (way.Inward.IsZeroApprox())
                {
                    piece = PieceAt(grid, way.From);
                }
                else
                {
                    piece = WalkedIn(grid, way.From, way.Inward);
                }

                if (piece >= 0 && !landed.Contains(piece))
                {
                    landed.Add(piece);
                }
            }

            return landed;
        }

        /// <summary>
        /// The piece of a grid a body walking in from a point the way inward first stands in, read
        /// every half a square along its middle as far as a body's width in; -1 where it stands in
        /// none. Not the nearest piece to a point a body's width in, which can lie past a wall
        /// (#561: in the Titanic's grand staircase on C deck a partition stands 0.72 m in from its
        /// doorway aft, and a body's width in is past it).
        /// </summary>
        private int WalkedIn(Grid grid, Vec2 from, Vec2 inward)
        {
            double side = grid.Side;
            Vec2 origin = grid.Origin;
            int width = grid.Width;
            int depth = grid.Depth;
            int[] pieces = grid.Pieces;
            double step = side * 0.5;
            double along = step * 0.5;
            while (along <= _lead)
            {
                Vec2 at = ((from + (inward * along) - origin) / side).Floor();
                int x = (int)at.X;
                int z = (int)at.Y;
                if (x >= 0 && z >= 0 && x < width && z < depth && pieces[(z * width) + x] >= 0)
                {
                    return pieces[(z * width) + x];
                }

                along += step;
            }

            return -1;
        }

        /// <summary>
        /// The piece of a grid of the nearest square within a body's radius of a walk in from a
        /// point the way inward, read every half a square along it as far as a body's width in,
        /// nearest the doorway first: a body walking in there, standing on no square, is pushed
        /// aside onto it. -1 where there is none. A square a body stands on stands a body's radius
        /// clear of every wall, so none this near the walk is past one.
        /// </summary>
        private int WalkedBeside(Grid grid, Vec2 from, Vec2 inward)
        {
            double step = grid.Side * 0.5;
            double along = step * 0.5;
            while (along <= _lead)
            {
                int beside = PieceAt(grid, from + (inward * along), _radius);
                if (beside >= 0)
                {
                    return beside;
                }

                along += step;
            }

            return -1;
        }

        /// <summary>
        /// The piece of a grid at a point, or the nearest one within so far of it; -1 where none
        /// is.
        /// </summary>
        private int PieceAt(Grid grid, Vec2 point, double within = Reach)
        {
            double side = grid.Side;
            Vec2 origin = grid.Origin;
            int width = grid.Width;
            int depth = grid.Depth;
            int[] pieces = grid.Pieces;
            Vec2 at = ((point - origin) / side).Floor();
            int reach = SimMath.CeilToInt(within / side);
            int best = -1;
            double bestDistance = double.PositiveInfinity;
            for (int dz = -reach; dz < reach + 1; dz++)
            {
                for (int dx = -reach; dx < reach + 1; dx++)
                {
                    int x = (int)at.X + dx;
                    int z = (int)at.Y + dz;
                    if (x < 0 || z < 0 || x >= width || z >= depth || pieces[(z * width) + x] < 0)
                    {
                        continue;
                    }

                    Vec2 middle = origin + ((new Vec2(x, z) + new Vec2(0.5, 0.5)) * side);
                    double distance = middle.DistanceSquaredTo(point);
                    if (distance < bestDistance && distance <= within * within)
                    {
                        best = pieces[(z * width) + x];
                        bestDistance = distance;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// The ways into a room, each a point and the way in from it: the middle of each doorway
        /// a body fits, in through it; and a body's width on past each end of a flight that lands
        /// on its floor in it, with none (zero).
        /// </summary>
        private List<Way> Ways(int room, List<Vec3> ends)
        {
            List<Way> ways = new List<Way>();
            ShipRoom data = _layout.Rooms[room];
            foreach (ShipRoom.Door door in data.Doors(_surfaces, _rules.CrawlHeight, _rules.StepHeight))
            {
                if (door.Width() >= _rules.BodyRadius * 2.0)
                {
                    ways.Add(new Way(door.Middle(), -door.Outward));
                }
            }

            foreach (Vec3 end in ends)
            {
                Vec2 flat = new Vec2(end.X, end.Z);
                if (SimMath.Abs(end.Y - data.FloorHeight) <= _rules.StepHeight && data.Area.HasPoint(flat))
                {
                    ways.Add(new Way(flat, Vec2.Zero));
                }
            }

            return ways;
        }

        /// <summary>Where a body stands stepping off each end of each flight, a body's width on past it.</summary>
        private List<Vec3> FlightEnds()
        {
            List<Vec3> ends = new List<Vec3>();
            foreach (ShipRamp ramp in _layout.Ramps)
            {
                for (int end = 0; end < 2; end++)
                {
                    Vec3 at = ramp.EndPoint(end);
                    Vec3 other = ramp.EndPoint(1 - end);
                    Vec2 outward = new Vec2(at.X - other.X, at.Z - other.Z).Normalized() * _lead;
                    ends.Add(new Vec3(at.X + outward.X, at.Y, at.Z + outward.Y));
                }
            }

            return ends;
        }

        /// <summary>
        /// Per square of the grid from an origin, so many squares wide and deep, each side across,
        /// where its middle lies in an area and a body could stand with its feet there at a
        /// height, what it stands on (Stands), else 0.
        /// </summary>
        private byte[] StandsGrid(Vec2 origin, int width, int depth, double side, double height, Rect2 within)
        {
            byte[] stands = new byte[width * depth];
            for (int index = 0; index < width * depth; index++)
            {
                Vec2 middle = origin + ((new Vec2(index % width, index / width) + new Vec2(0.5, 0.5)) * side);
                if (within.HasPoint(middle))
                {
                    stands[index] = (byte)Stands(new Vec3(middle.X, height, middle.Y));
                }
            }

            return stands;
        }

        /// <summary>
        /// What a body with its feet at a point would stand on: OnFloor on a floor within a step
        /// of its height, OnStair on a stair's end there, which a body walks across; 0 where it
        /// stands on neither, or something holds it back (BotFloorWay.Stands): every obstacle and
        /// every railing the sim holds it by — on a stair, the floor's railings along its sides by
        /// its head (Surfaces.RailContacts, #552, #561).
        /// </summary>
        private int Stands(Vec3 point)
        {
            int surface = _surfaces.Under(point, _rules.StepHeight);
            if (surface == Surfaces.None)
            {
                return 0;
            }

            Vec3 feet = new Vec3(point.X, _surfaces.HeightAt(surface, point), point.Z);
            List<Surfaces.Contact> held = _surfaces.ObstacleContacts(
                feet, _radius, _rules.BodyHeight, _rules.StepHeight, Surfaces.None, _rules.CrawlHeight);
            if (held.Count != 0)
            {
                return 0;
            }

            List<Surfaces.Contact> railed = _surfaces.RailContacts(
                feet, _radius, surface, _rules.StepHeight, _rules.RailingHeight);
            if (railed.Count != 0)
            {
                return 0;
            }

            return _surfaces.IsRamp(surface) ? OnStair : OnFloor;
        }
    }
}
