using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// The ship as a bot finds its way round it (§7). The nodes are zones: the layout's
    /// rooms — each with the half nearer it of a door's depth into another where that is in
    /// neither, a door through a bulkhead — then its open decks — the platforms of one
    /// height that touch, outside every room. The edges are portals: the doorways in the
    /// rooms' walls and the ramps, so a path crosses a wall only through a doorway. A bot
    /// routes to a zone, then steers locally. What stands where, what a ramp joins and
    /// which points are wet it asks Surfaces; it never routes into a flooded zone or one
    /// giving way, nor through a portal with an end under water — but for a swimmer's way
    /// ashore, which swims them, and the wade out of rooms whose every dry way leads to
    /// floors about to go under.
    ///
    /// The Godot game hands its loops over every zone and portal, and its searches, to its
    /// extension where that is loaded; here they run as its GDScript writes them, the only path.
    /// </summary>
    public sealed class WalkGraph
    {
        public const int None = -1;

        /// <summary>
        /// How far apart two platforms' edges may be and still meet: the data's rectangles
        /// are single precision.
        /// </summary>
        public const double Edge = 0.001;

        /// <summary>
        /// Past what rounding a sum of Edge and an edge can lose: how much further along x a
        /// platform's neighbours are looked for (LinkDecks).
        /// </summary>
        public const double SweepSlack = 0.000001;

        /// <summary>One way from a zone into the next: through a doorway, or along a ramp.</summary>
        public sealed class Portal
        {
            public int FromZone;
            public int ToZone;

            /// <summary>
            /// Where it is entered and where it is left: a doorway's middle twice, a ramp's
            /// two end points.
            /// </summary>
            public Vec3 Entry;
            public Vec3 Exit;

            /// <summary>Unit vector in the ship plane, the way through.</summary>
            public Vec2 Along;
            public double HalfWidth;

            /// <summary>The layout's ramp it runs along, or None for a doorway.</summary>
            public int Ramp;

            public Portal(Vec2i zones, Vec3 enteredAt, Vec3 leftAt, Vec2 way, double width, int rampIndex)
            {
                FromZone = zones.X;
                ToZone = zones.Y;
                Entry = enteredAt;
                Exit = leftAt;
                Along = way;
                HalfWidth = width * 0.5;
                Ramp = rampIndex;
            }
        }

        /// <summary>
        /// The zones a search has still to settle, cheapest first, ties to the lower zone: a
        /// binary heap of (cost, zone).
        /// </summary>
        public sealed class OpenSet
        {
            public List<double> Costs = new List<double>();
            public List<int> Zones = new List<int>();

            public bool IsEmpty()
            {
                return Zones.Count == 0;
            }

            /// <summary>Empties it, for a search to begin again with what room it had.</summary>
            public void Clear()
            {
                Costs.Clear();
                Zones.Clear();
            }

            public void Push(double cost, int zone)
            {
                int at = Zones.Count;
                Costs.Add(cost);
                Zones.Add(zone);
                while (at > 0)
                {
                    int parent = (at - 1) >> 1;
                    double above = Costs[parent];
                    if (above < cost || (above == cost && Zones[parent] < zone))
                    {
                        break;
                    }

                    Costs[at] = above;
                    Zones[at] = Zones[parent];
                    at = parent;
                }

                Costs[at] = cost;
                Zones[at] = zone;
            }

            public int Pop()
            {
                int top = Zones[0];
                int last = Zones.Count - 1;
                double cost = Costs[last];
                int zone = Zones[last];
                Costs.RemoveAt(last);
                Zones.RemoveAt(last);
                if (last == 0)
                {
                    return top;
                }

                int at = 0;
                while (true)
                {
                    int child = (at * 2) + 1;
                    if (child >= last)
                    {
                        break;
                    }

                    int right = child + 1;
                    if (right < last
                        && (Costs[right] < Costs[child] || (Costs[right] == Costs[child] && Zones[right] < Zones[child])))
                    {
                        child = right;
                    }

                    if (cost < Costs[child] || (cost == Costs[child] && zone < Zones[child]))
                    {
                        break;
                    }

                    Costs[at] = Costs[child];
                    Zones[at] = Zones[child];
                    at = child;
                }

                Costs[at] = cost;
                Zones[at] = zone;
                return top;
            }
        }

        private readonly Surfaces _surfaces;
        private readonly ShipLayout _layout;
        private readonly List<ShipRamp> _ramps;

        /// <summary>Per platform, the zone of the open deck it belongs to.</summary>
        private readonly List<int> _decks = new List<int>();
        private int _zoneCount = 0;
        private readonly List<Portal> _portals = new List<Portal>();

        /// <summary>Per zone, the portals leading out of it, in the order they were found.</summary>
        private readonly List<List<int>> _out = new List<List<int>>();

        /// <summary>
        /// Per zone, what a metre walked in it costs: walk speed over crawl speed in a crawl
        /// space, 1 anywhere else — a route's cost is in metres walked.
        /// </summary>
        private readonly double[] _pace;

        /// <summary>Per ramp, the zones at its start and end ends, None where it joins nothing.</summary>
        private readonly List<int[]> _rampZones = new List<int[]>();

        /// <summary>Per ramp, its portals toward its start end and toward its end end, or None.</summary>
        private readonly List<int[]> _rampPortals = new List<int[]>();

        /// <summary>A body's width: how far before a portal a bot lines up, and past it it aims.</summary>
        private readonly double _lead;
        private readonly double _bodyRadius;
        private readonly double _step;

        /// <summary>Per open deck, its platforms; empty for a room.</summary>
        private readonly List<List<int>> _zonePlatforms = new List<List<int>>();

        /// <summary>
        /// Per platform, the rooms standing on it, in layout order: the only ones a body on it
        /// can be in.
        /// </summary>
        private readonly List<List<int>> _platformRooms = new List<List<int>>();

        /// <summary>Its doorways, and the halves of doors' depths held as rooms' (ZoneOn).</summary>
        private readonly WalkDoors _doors;

        /// <summary>
        /// The pieces its rooms' floors fall into for a body, and how many zones the rooms and their
        /// pieces take, the open decks numbered after them.
        /// </summary>
        private readonly WalkPieces _pieces;
        private readonly int _roomZones = 0;

        /// <summary>
        /// What the last pose asked about says of each zone and portal, worked out the first
        /// time it is asked — 0 not yet, 1 no, 2 yes — so a tick pays for each answer once,
        /// however many bots share the graph.
        /// A pose is a value: one handed in is never changed afterwards.
        /// </summary>
        private ShipPose? _poseKnown;
        private readonly byte[] _flooded;
        private readonly byte[] _doomed;
        private readonly byte[] _portalWet;

        /// <summary>
        /// Per platform under that pose, 1 where the water stands over its middle
        /// (Surfaces.Flooded): every platform's read at once, the first time one is asked;
        /// empty until then.
        /// </summary>
        private byte[] _platformFlooded = Array.Empty<byte>();

        /// <summary>
        /// Per portal, whether a watertight door is shut across it (Shut): worked out under the
        /// doors shut, the openings failed and the funnels felled of the pose it was first asked
        /// of, and good for every pose since that has them all the same — the line between a
        /// doorway's sides crosses nothing else that moves (Surfaces.Blocked).
        /// </summary>
        private readonly byte[] _portalShut;

        /// <summary>
        /// Per way a search may go — by swim * 2 + wade — and per portal, 1 where it may not go
        /// through it under the pose known: its far zone doomed, flooded, or the portal shut or
        /// wet, as the search's flags say. Null until a search of that way asks, once a pose.
        /// </summary>
        private readonly byte[]?[] _portalsClosed = new byte[]?[4];
        private Dictionary<string, double> _shutDoors = new Dictionary<string, double>();
        private Dictionary<string, int> _shutOpened = new Dictionary<string, int>();
        private List<FunnelFall> _shutFelled = new List<FunnelFall>();

        /// <summary>Which portals each door's leaf may stand across, so a door sliding forgets only theirs.</summary>
        private readonly WalkDoorLeaves _doorLeaves;

        /// <summary>
        /// Per zone under that pose: how high it stands, and its floor's lowest corner; NaN
        /// until asked.
        /// </summary>
        private readonly double[] _heights;
        private readonly double[] _lowest;

        /// <summary>
        /// The share of her deck area under water under that pose (FloodedShare); NaN until
        /// asked.
        /// </summary>
        private double _floodedShare = double.NaN;

        /// <summary>Per portal, what a search reads of it, laid out flat.</summary>
        private readonly int[] _portalTo;
        private readonly Vec3[] _portalEntry;
        private readonly Vec3[] _portalExit;
        private readonly double[] _portalLength;

        /// <summary>
        /// The points of her the answers on the water read, none of which ever moves in her
        /// (StillPoints), read against each pose asked: per portal its entry, then its exit; per
        /// room the middle of its floor; per platform its middle (Surfaces.Centre); and per zone
        /// the corners of its floor — a room's area's, then each of an open deck's platforms' —
        /// from _zoneCorners[zone] to _zoneCorners[zone + 1].
        /// </summary>
        private readonly StillPoints _ends;
        private readonly StillPoints _middles;
        private readonly StillPoints _centres;
        private readonly StillPoints _corners;
        private readonly int[] _zoneCorners;

        /// <summary>Whether every zone's _heights and _lowest are known under the pose known.</summary>
        private bool _heightsKnown = false;
        private bool _lowestKnown = false;

        /// <summary>
        /// The search its own ways search with (Route, WadeOut, WayAshore, HighestReachable),
        /// started again for each: none of them hands it out or keeps it past its answer. And
        /// the portals of a way, by index, as RouteIn reads them off a search.
        /// </summary>
        private readonly WalkSearch _ownSearch = new WalkSearch();
        private readonly List<int> _way = new List<int>();

        public WalkGraph(ShipLayout layout, Surfaces surfaces, BrawlRules rules)
        {
            _surfaces = surfaces;
            _layout = layout;
            _ramps = new List<ShipRamp>(layout.Ramps);
            _bodyRadius = rules.BodyRadius;
            _step = rules.StepHeight;
            _lead = rules.BodyRadius * 2.0;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                List<int> rooms = new List<int>();
                for (int room = 0; room < layout.Rooms.Count; room++)
                {
                    if (SimMath.Abs(layout.Rooms[room].FloorHeight - platform.Height) <= _step
                        && layout.Rooms[room].Area.Intersects(platform.Area, true))
                    {
                        rooms.Add(room);
                    }
                }

                _platformRooms.Add(rooms);
            }

            _pieces = new WalkPieces(layout, surfaces, rules);
            _roomZones = layout.Rooms.Count + _pieces.Extra();
            LinkDecks();
            for (int zone = 0; zone < _zoneCount; zone++)
            {
                _out.Add(new List<int>());
                _zonePlatforms.Add(new List<int>());
            }

            for (int platform = 0; platform < _decks.Count; platform++)
            {
                _zonePlatforms[_decks[platform]].Add(platform);
            }

            _pace = new double[_zoneCount];
            for (int zone = 0; zone < _zoneCount; zone++)
            {
                _pace[zone] = 1.0;
            }

            for (int zone = 0; zone < _roomZones; zone++)
            {
                if (layout.Rooms[RoomOf(zone)].CrawlSpace)
                {
                    _pace[zone] = rules.WalkSpeed / rules.CrawlSpeed;
                }
            }

            _doors = new WalkDoors(layout, surfaces, rules);
            _doors.Pieces = _pieces;
            _doors.FindDepths(this);
            AddRamps(rules);
            foreach (Portal portal in _doors.Portals(this, rules))
            {
                Add(portal);
            }

            if (_pieces.Glue(_portals, _rampZones, MainDeck(), _zoneCount))
            {
                for (int zone = 0; zone < _zoneCount; zone++)
                {
                    _out[zone] = new List<int>();
                }

                for (int index = 0; index < _portals.Count; index++)
                {
                    _out[_portals[index].FromZone].Add(index);
                }
            }

            _flooded = new byte[_zoneCount];
            _doomed = new byte[_zoneCount];
            _heights = new double[_zoneCount];
            _lowest = new double[_zoneCount];
            _portalWet = new byte[_portals.Count];
            _portalShut = new byte[_portals.Count];
            _portalTo = new int[_portals.Count];
            _portalEntry = new Vec3[_portals.Count];
            _portalExit = new Vec3[_portals.Count];
            _portalLength = new double[_portals.Count];
            Vec3[] ends = new Vec3[_portals.Count * 2];
            for (int index = 0; index < _portals.Count; index++)
            {
                Portal portal = _portals[index];
                _portalTo[index] = portal.ToZone;
                _portalEntry[index] = portal.Entry.Held();
                _portalExit[index] = portal.Exit.Held();
                _portalLength[index] = WalkSearch.Apart(portal.Entry, portal.Exit);
                ends[index * 2] = portal.Entry;
                ends[(index * 2) + 1] = portal.Exit;
            }

            _ends = new StillPoints(ends);
            Vec3[] middles = new Vec3[_roomZones];
            for (int zone = 0; zone < _roomZones; zone++)
            {
                middles[zone] = RoomMiddle(RoomOf(zone));
            }

            _middles = new StillPoints(middles);

            // Each platform's middle at its height, where Surfaces.Flooded reads its water.
            Vec3[] centres = new Vec3[layout.Platforms.Count];
            for (int platform = 0; platform < layout.Platforms.Count; platform++)
            {
                ShipPlatform deck = layout.Platforms[platform];
                Vec2 middle = deck.Area.GetCenter();
                centres[platform] = new Vec3(middle.X, deck.Height, middle.Y);
            }

            _centres = new StillPoints(centres);
            List<Vec3> corners = new List<Vec3>();
            _zoneCorners = new int[_zoneCount + 1];
            for (int zone = 0; zone < _zoneCount; zone++)
            {
                _zoneCorners[zone] = corners.Count;
                if (zone < _roomZones)
                {
                    ShipRoom room = layout.Rooms[RoomOf(zone)];
                    AddCorners(corners, room.Area, room.FloorHeight);
                }
                else
                {
                    foreach (int platform in _zonePlatforms[zone])
                    {
                        ShipPlatform deck = layout.Platforms[platform];
                        AddCorners(corners, deck.Area, deck.Height);
                    }
                }
            }

            _zoneCorners[_zoneCount] = corners.Count;
            _corners = new StillPoints(corners.ToArray());
            _doorLeaves = new WalkDoorLeaves(surfaces.Doors, _portals, _bodyRadius, _step);
        }

        /// <summary>
        /// The zone of her main deck, the first platform at her datum; the first open deck's on a
        /// ship with none.
        /// </summary>
        private int MainDeck()
        {
            for (int index = 0; index < _layout.Platforms.Count; index++)
            {
                if (SimMath.IsZeroApprox(_layout.Platforms[index].Height))
                {
                    return _decks[index];
                }
            }

            return _roomZones;
        }

        /// <summary>The Surfaces it asks.</summary>
        public Surfaces Surfaces()
        {
            return _surfaces;
        }

        public int ZoneCount()
        {
            return _zoneCount;
        }

        /// <summary>
        /// Whether a zone is a room, or a piece of one (WalkPieces) — walled, so it floods
        /// from its lowest corner up — rather than an open deck.
        /// </summary>
        private bool IsRoom(int zone)
        {
            return zone >= 0 && zone < _roomZones;
        }

        /// <summary>The layout's room a zone is, or is a piece of; None for an open deck.</summary>
        public int RoomOf(int zone)
        {
            return IsRoom(zone) ? _pieces.RoomOf(zone) : None;
        }

        /// <summary>The zone of the open deck a platform belongs to.</summary>
        public int DeckOf(int platform)
        {
            return _decks[platform];
        }

        /// <summary>
        /// The deck area of a platform, in m²: none for a floor fitted inside her lines
        /// (#148) — her deck area is her decks', so how much of her is under reads as it did
        /// before her old voids were places.
        /// </summary>
        public double PlatformArea(int platform)
        {
            ShipPlatform deck = _layout.Platforms[platform];
            return deck.Fitted ? 0.0 : deck.Area.GetArea();
        }

        /// <summary>
        /// The share of her deck area under water under a pose: each platform by its
        /// area, under once the water stands over its middle — a small platform going under
        /// floods little of her. Worked out once per pose, however many bots ask.
        /// </summary>
        public double FloodedShare(ShipPose pose)
        {
            Know(pose);
            if (double.IsNaN(_floodedShare))
            {
                double flooded = 0.0;
                double whole = 0.0;
                for (int platform = 0; platform < _surfaces.PlatformCount(); platform++)
                {
                    double area = PlatformArea(platform);
                    whole += area;
                    flooded += PlatformUnder(platform, pose) ? area : 0.0;
                }

                _floodedShare = whole > 0.0 ? flooded / whole : 0.0;
            }

            return _floodedShare;
        }

        /// <summary>Every portal, in the order they were found.</summary>
        public List<Portal> Portals()
        {
            return _portals;
        }

        /// <summary>
        /// The zone a body with its feet at a point on a surface is in: the
        /// room holding it, else the open deck it stands on — a blocker top's footing for
        /// the top — and on a ramp, the zone at the end its feet are nearer in height. None
        /// when it stands on nothing, and on a ramp whose ends' zones are not yet found: a door's
        /// depth is found before them (WalkDoors.FindDepths), as they are read off it (#579).
        /// </summary>
        public int ZoneAt(Vec3 shipPoint, int surface)
        {
            if (surface == Core.Surfaces.None)
            {
                return None;
            }

            int footing = _surfaces.Footing(surface);
            if (footing == Core.Surfaces.None)
            {
                return None;
            }

            if (_surfaces.IsRamp(footing))
            {
                int index = footing - _surfaces.PlatformCount();
                if (index >= _rampZones.Count)
                {
                    return None;
                }

                ShipRamp ramp = _ramps[index];
                double toStart = SimMath.Abs(shipPoint.Y - ramp.StartHeight);
                int nearer = toStart <= SimMath.Abs(shipPoint.Y - ramp.EndHeight) ? 0 : 1;
                return _rampZones[index][nearer];
            }

            return ZoneOn(footing, new Vec2(shipPoint.X, shipPoint.Z));
        }

        /// <summary>
        /// Whether a zone is under the water: a room when the middle of its floor is,
        /// an open deck when the middle of every platform of it is.
        /// </summary>
        public bool Flooded(int zone, ShipPose pose)
        {
            Know(pose);
            if (_flooded[zone] == 0)
            {
                _flooded[zone] = (byte)(IsFlooded(zone, pose) ? 2 : 1);
            }

            return _flooded[zone] == 2;
        }

        /// <summary>
        /// Whether a zone is giving way or gone under a pose: an open deck every
        /// platform of which the pose has collapsing or collapsed. A room never is — its
        /// floor stays when the deck over it goes.
        /// </summary>
        public bool Doomed(int zone, ShipPose pose)
        {
            if (zone < _roomZones || (pose.Collapsing.Count == 0 && pose.Collapsed.Count == 0))
            {
                return false;
            }

            Know(pose);
            if (_doomed[zone] == 0)
            {
                _doomed[zone] = 2;
                foreach (int platform in _zonePlatforms[zone])
                {
                    string deckName = _layout.Platforms[platform].Name;
                    if (!(pose.Collapsing.Contains(deckName) || pose.Collapsed.Contains(deckName)))
                    {
                        _doomed[zone] = 1;
                        break;
                    }
                }
            }

            return _doomed[zone] == 2;
        }

        /// <summary>
        /// Whether legs is a way still to take under a pose: not empty, and no
        /// portal on it with an end under water or into a zone flooded or giving way.
        /// </summary>
        public bool Open(List<Portal> legs, ShipPose pose)
        {
            if (legs.Count == 0)
            {
                return false;
            }

            foreach (Portal leg in legs)
            {
                if (_surfaces.Wet(leg.Entry, pose)
                    || _surfaces.Wet(leg.Exit, pose)
                    || Flooded(leg.ToZone, pose)
                    || Doomed(leg.ToZone, pose))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// How high a zone stands in the world under a pose: a room by the
        /// middle of its floor, an open deck by the highest middle of its platforms.
        /// </summary>
        public double WorldHeight(int zone, ShipPose pose)
        {
            Know(pose);
            if (double.IsNaN(_heights[zone]))
            {
                if (zone < _roomZones)
                {
                    _heights[zone] = _middles.WorldHeight(zone);
                }
                else
                {
                    _heights[zone] = double.NegativeInfinity;
                    foreach (int platform in _zonePlatforms[zone])
                    {
                        _heights[zone] = SimMath.Max(_heights[zone], _centres.WorldHeight(platform));
                    }
                }
            }

            return _heights[zone];
        }

        /// <summary>
        /// How high the lowest corner of a zone's floor stands above the water it is in
        /// under a pose — its cell's, or the sea's — of a room's area, or of every
        /// platform of an open deck: a room behind a shut door stays dry as the sea outside
        /// rises past its floor, and is seen to flood as its own water rises.
        /// </summary>
        public double LowestAboveWater(int zone, ShipPose pose)
        {
            Know(pose);
            if (double.IsNaN(_lowest[zone]))
            {
                _lowest[zone] = FloorLowest(zone);
            }

            return _lowest[zone];
        }

        /// <summary>
        /// How high above its water the floor under a body at a point in a zone
        /// stands under a pose, as the water comes for it: a room floods from its lowest
        /// corner up, an open deck where the body stands.
        /// </summary>
        public double FloorHeight(int zone, Vec3 at, ShipPose pose)
        {
            if (IsRoom(zone))
            {
                return LowestAboveWater(zone, pose);
            }

            return pose.AboveWater(at);
        }

        private double FloorLowest(int zone)
        {
            double lowest = double.PositiveInfinity;
            for (int corner = _zoneCorners[zone]; corner < _zoneCorners[zone + 1]; corner++)
            {
                lowest = SimMath.Min(lowest, _corners.AboveWater(corner));
            }

            return lowest;
        }

        /// <summary>Adds the four corners of an area, a height up, to corners.</summary>
        private static void AddCorners(List<Vec3> corners, Rect2 area, double height)
        {
            Vec2[] flat =
            {
                area.Position,
                new Vec2(area.End.X, area.Position.Y),
                area.End,
                new Vec2(area.Position.X, area.End.Y),
            };
            foreach (Vec2 corner in flat)
            {
                corners.Add(new Vec3(corner.X, height, corner.Y));
            }
        }

        /// <summary>
        /// The portals from a body on a surface at a point to the zone goal, in order. Shortest
        /// by the distance walked; empty when already there, when either end is nowhere, or when
        /// every way ends in or crosses a flooded zone or a portal with an end under water —
        /// unless it may wade through those (Search).
        /// </summary>
        public List<Portal> Route(Vec3 fromPos, int fromSurface, int goal, ShipPose pose, bool wade = false)
        {
            return RouteIn(Search(fromPos, fromSurface, pose, false, wade, _ownSearch), goal);
        }

        /// <summary>
        /// The portals of the shortest wade from a body on a surface at a point — through
        /// portals with an end under water, never a flooded zone, one giving way or a shut door —
        /// to the nearest zone not flooded whose floor's lowest corner stands clearBy out of its
        /// water: the way out of rooms whose every dry way leads only to floors about to go under.
        /// Empty when it reaches none.
        /// </summary>
        public List<Portal> WadeOut(Vec3 fromPos, int fromSurface, ShipPose pose, double clearBy)
        {
            WalkSearch found = Search(fromPos, fromSurface, pose, false, true, _ownSearch);
            double[] cost = found.Costs();
            int nearest = None;
            for (int zone = 0; zone < cost.Length; zone++)
            {
                if (double.IsPositiveInfinity(cost[zone])
                    || Flooded(zone, pose)
                    || Doomed(zone, pose)
                    || LowestAboveWater(zone, pose) < clearBy)
                {
                    continue;
                }

                if (nearest == None || cost[zone] < cost[nearest])
                {
                    nearest = zone;
                }
            }

            return RouteIn(found, nearest);
        }

        /// <summary>The portals to a goal in what a search found, in order: as Route().</summary>
        public List<Portal> RouteIn(WalkSearch found, int goal)
        {
            if (goal == None)
            {
                return new List<Portal>();
            }

            found.WayInto(goal, _way);
            List<Portal> legs = new List<Portal>(_way.Count);
            foreach (int index in _way)
            {
                legs.Add(_portals[index]);
            }

            return legs;
        }

        /// <summary>
        /// The portals of the shortest way from a body on a surface at a point on an open deck
        /// out of it into the rooms beside it, through their doorways only, and back out onto
        /// that deck by another doorway — scored to a point on it: round what stands between the
        /// two on the deck, a wall or a stair's side. Empty when the body is in a room or on
        /// nothing, or no room joins its deck twice.
        /// </summary>
        public List<Portal> Detour(Vec3 fromPos, int fromSurface, Vec3 toPoint, ShipPose pose)
        {
            List<Portal> legs = new List<Portal>();
            int start = ZoneAt(fromPos, fromSurface);
            if (start == None || start < _roomZones)
            {
                return legs;
            }

            Know(pose);
            double[] cost = new double[_zoneCount];
            int[] cameBy = new int[_zoneCount];
            for (int index = 0; index < _zoneCount; index++)
            {
                cost[index] = double.PositiveInfinity;
                cameBy[index] = None;
            }

            Vec3[] arrived = new Vec3[_zoneCount];

            // Per room, the doorway the way to it left the deck by: it never comes back by it.
            Vec3[] leftBy = new Vec3[_zoneCount];
            byte[] done = new byte[_zoneCount];
            OpenSet open = new OpenSet();
            cost[start] = 0.0;
            arrived[start] = fromPos;
            open.Push(0.0, start);
            double best = double.PositiveInfinity;
            int bestPortal = None;
            while (!open.IsEmpty())
            {
                int zone = open.Pop();
                if (done[zone] == 1)
                {
                    continue;
                }

                done[zone] = 1;
                foreach (int index in _out[zone])
                {
                    int other = _portalTo[index];
                    if (_portals[index].Ramp != None || Wet(index, pose))
                    {
                        continue;
                    }

                    double through = cost[zone]
                        + (arrived[zone].DistanceTo(_portalEntry[index]) * _pace[zone])
                        + _portalLength[index];
                    if (other == start)
                    {
                        double total = through + _portalExit[index].DistanceTo(toPoint);
                        if (zone != start
                            && total < best
                            && _portalExit[index].DistanceTo(leftBy[zone]) > _lead)
                        {
                            best = total;
                            bestPortal = index;
                        }

                        continue;
                    }

                    if (other >= _roomZones || done[other] == 1 || Closed(other, pose))
                    {
                        continue;
                    }

                    if (through < cost[other])
                    {
                        cost[other] = through;
                        cameBy[other] = index;
                        arrived[other] = _portalExit[index];
                        leftBy[other] = zone == start ? _portalEntry[index] : leftBy[zone];
                        open.Push(through, other);
                    }
                }
            }

            if (bestPortal == None)
            {
                return legs;
            }

            legs.Add(_portals[bestPortal]);
            int back = _portals[bestPortal].FromZone;
            while (back != start)
            {
                legs.Insert(0, _portals[cameBy[back]]);
                back = _portals[cameBy[back]].FromZone;
            }

            return legs;
        }

        /// <summary>
        /// The zone standing highest in the world (WorldHeight) of those a body on a surface at
        /// a point can reach without crossing a flooded one — its own included, unless it is
        /// giving way; None when it stands on nothing.
        /// </summary>
        public int HighestReachable(Vec3 fromPos, int fromSurface, ShipPose pose)
        {
            return HighestIn(Search(fromPos, fromSurface, pose, false, false, _ownSearch), pose);
        }

        /// <summary>The highest zone of those a search reaches, as HighestReachable().</summary>
        public int HighestIn(WalkSearch found, ShipPose pose)
        {
            int best = None;
            double bestHeight = double.NegativeInfinity;
            byte[] reached = found.Reached();
            bool falling = !(pose.Collapsing.Count == 0 && pose.Collapsed.Count == 0);
            Know(pose);
            for (int zone = 0; zone < reached.Length; zone++)
            {
                if (reached[zone] == 0 || (falling && Doomed(zone, pose)))
                {
                    continue;
                }

                double height = _heights[zone];
                if (double.IsNaN(height))
                {
                    height = WorldHeight(zone, pose);
                }

                if (height > bestHeight)
                {
                    best = zone;
                    bestHeight = height;
                }
            }

            return best;
        }

        /// <summary>
        /// The portal along the stair of a surface out by its end in a zone, or
        /// null when neither of its ends is in that zone: the way off it there.
        /// </summary>
        public Portal? WayOff(int rampSurface, int zone)
        {
            int ramp = rampSurface - _surfaces.PlatformCount();
            for (int end = 0; end < 2; end++)
            {
                if (_rampZones[ramp][end] == zone && _rampPortals[ramp][end] != None)
                {
                    return _portals[_rampPortals[ramp][end]];
                }
            }

            return null;
        }

        /// <summary>
        /// The portals of the shortest swim from a swimmer at a point over a bottom — through
        /// flooded zones and portals under water, never a zone giving way — to the nearest zone
        /// not flooded: out of a flooded room by its doorways and stairs. Empty when it swims
        /// over nothing, or over a zone not flooded itself, or no such zone is reached.
        /// </summary>
        public List<Portal> WayAshore(Vec3 fromPos, int bottom, ShipPose pose)
        {
            WalkSearch found = Search(fromPos, bottom, pose, true, false, _ownSearch);
            double[] cost = found.Costs();
            int nearest = None;
            for (int zone = 0; zone < cost.Length; zone++)
            {
                if (double.IsPositiveInfinity(cost[zone]) || Flooded(zone, pose) || Doomed(zone, pose))
                {
                    continue;
                }

                if (nearest == None || cost[zone] < cost[nearest])
                {
                    nearest = zone;
                }
            }

            return RouteIn(found, nearest);
        }

        /// <summary>
        /// Where a body on a surface at a point walks next toward the zone goal: one point, or
        /// none when there is no portal to go through.
        /// </summary>
        public Vec3[] Steer(Vec3 fromPos, int fromSurface, int goal, ShipPose pose)
        {
            List<Portal> legs = Route(fromPos, fromSurface, goal, pose);
            if (legs.Count == 0)
            {
                return Array.Empty<Vec3>();
            }

            return new[] { Toward(legs[0], fromPos, fromSurface) };
        }

        /// <summary>
        /// Where a body on a surface at a point walks next to go through a leg. Lined up in
        /// front of it, a point just past it; further out in front,
        /// a point a body's width further along its axis than the body is, so the walk
        /// closes on the axis rather than circling a point — no further than the portal, but for
        /// a body within a stair's width at its head that walking on lines up by the head
        /// (LinesUpAtHead): that one walks on onto the stair as it closes, not square to the
        /// head's middle first (#543); just past it within its width,
        /// the point past it too, never back to it; beside it, the middle of its near edge, so the
        /// body turns in rather than doubling back. On the leg's ramp, the point
        /// past its far end; under it or behind its high end, out to its nearer side first, so
        /// the walk to its foot runs along the stair rather than into it. A portal wider than a
        /// body's width either side of the axis — a step the breadth of her deck, a wide opening
        /// — is closed on along the body's own line rather than its axis, as far off the axis
        /// as leaves a body's width to its side (Line): the middle of a deck is where her gear
        /// stands (#497).
        /// </summary>
        public Vec3 Toward(Portal leg, Vec3 fromPos, int fromSurface)
        {
            Vec3 along = new Vec3(leg.Along.X, 0.0, leg.Along.Y);
            Vec2 offset = new Vec2(fromPos.X - leg.Entry.X, fromPos.Z - leg.Entry.Z);
            double ahead = offset.Dot(leg.Along);
            double aside = offset.Cross(leg.Along);
            Vec3 line = Line(leg, aside);
            Vec3 past = leg.Exit + (along * _lead) + line;
            if (leg.Ramp != None && fromSurface == _surfaces.RampSurface(leg.Ramp))
            {
                return past;
            }

            bool linedUp = SimMath.Abs(aside) <= SimMath.Max(leg.HalfWidth - _bodyRadius, 0.0);
            bool through = ahead > 0.0 && SimMath.Abs(aside) < leg.HalfWidth;
            if ((linedUp || through) && SimMath.Abs(ahead) <= _lead)
            {
                return past;
            }

            if (ahead < 0.0)
            {
                double onto = ahead + _lead;
                if (!LinesUpAtHead(leg, ahead, aside, line))
                {
                    onto = SimMath.Min(onto, 0.0);
                }

                return leg.Entry + (along * onto) + line;
            }

            if (leg.Ramp != None && ahead > _lead && SimMath.Abs(aside) < leg.HalfWidth)
            {
                Vec2 side = leg.Along.Orthogonal() * (aside >= 0.0 ? 1.0 : -1.0);
                Vec3 outTo = leg.Entry + (along * ahead);
                return outTo + (new Vec3(side.X, 0.0, side.Y) * (leg.HalfWidth + _lead));
            }

            return leg.Entry;
        }

        /// <summary>
        /// Whether a body ahead of a leg's stair head and aside of its axis,
        /// within the stair's width, walking on toward a line a body's width further along,
        /// is lined up by the time it reaches the head: a body's width inside the stair's sides,
        /// so its shoulder never clips their ends (#543).
        /// </summary>
        private bool LinesUpAtHead(Portal leg, double ahead, double aside, Vec3 line)
        {
            if (leg.Ramp == None || SimMath.Abs(aside) >= leg.HalfWidth)
            {
                return false;
            }

            double lineAside = new Vec2(line.X, line.Z).Cross(leg.Along);
            double atHead = SimMath.Lerp(aside, lineAside, -ahead / _lead);
            return SimMath.Abs(atHead) <= SimMath.Max(leg.HalfWidth - _bodyRadius, 0.0);
        }

        /// <summary>
        /// How far off a leg's axis, across it, a body aside of it walks through it:
        /// its own line, kept a body's width inside either side — on the axis through a portal
        /// two bodies wide or narrower.
        /// </summary>
        private Vec3 Line(Portal leg, double aside)
        {
            double room = SimMath.Max(leg.HalfWidth - _lead, 0.0);
            Vec2 side = leg.Along.Orthogonal() * SimMath.Clamp(aside, -room, room);
            return new Vec3(side.X, 0.0, side.Y);
        }

        /// <summary>
        /// The open decks: platforms of one height whose areas meet along an edge share
        /// one zone, numbered after the rooms in the order of their first platform.
        /// </summary>
        private void LinkDecks()
        {
            List<ShipPlatform> platforms = _layout.Platforms;
            int[] parent = new int[platforms.Count];
            double[] heights = new double[platforms.Count];
            double[] ends = new double[platforms.Count];
            double[] near = new double[platforms.Count];
            double[] far = new double[platforms.Count];

            // Two platforms touch (Touch) only where their spans along x come within Edge of
            // each other and they stand at one height: each is tried against those that start no
            // further along x past its end, in the order they start — her thousands of faces' floors
            // never all against all — and of those only the ones at a height its own is equal to
            // (IsEqualApprox), never the thousands beside it along x at other heights that a turned
            // piece's floors stand at. Which pairs touch is all that makes the decks: the lower of
            // two joined roots becomes theirs, so a deck's root is its first platform, whatever
            // order its pairs are found in.
            List<Vec2> starts = new List<Vec2>(platforms.Count);
            for (int index = 0; index < platforms.Count; index++)
            {
                Rect2 area = platforms[index].Area;
                parent[index] = index;
                heights[index] = platforms[index].Height;
                ends[index] = area.End.X;
                near[index] = area.Position.Y;
                far[index] = area.End.Y;
                starts.Add(new Vec2(area.Position.X, index));
            }

            starts.Sort(Vec2.Compare);
            int count = starts.Count;
            int[] platformAt = new int[count];
            double[] startAt = new double[count];
            for (int at = 0; at < count; at++)
            {
                platformAt[at] = (int)starts[at].Y;
                startAt[at] = starts[at].X;
            }

            // The places in that order by height, lowest first, each height's in that order: a
            // run per height, which IsEqualApprox's tolerance about one height spans whole.
            int[] byHeight = new int[count];
            for (int at = 0; at < count; at++)
            {
                byHeight[at] = at;
            }

            Array.Sort(byHeight, (one, other) =>
            {
                int height = heights[platformAt[one]].CompareTo(heights[platformAt[other]]);
                return height != 0 ? height : one.CompareTo(other);
            });
            List<int> runStarts = new List<int>();
            int[] runOf = new int[count];
            for (int sorted = 0; sorted < count; sorted++)
            {
                if (sorted == 0
                    || heights[platformAt[byHeight[sorted]]].CompareTo(heights[platformAt[byHeight[sorted - 1]]]) != 0)
                {
                    runStarts.Add(sorted);
                }

                runOf[byHeight[sorted]] = runStarts.Count - 1;
            }

            int runs = runStarts.Count;
            runStarts.Add(count);
            for (int at = 0; at < count; at++)
            {
                int first = platformAt[at];
                double height = heights[first];
                if (!SimMath.IsEqualApprox(height, height))
                {
                    // Not a number: equal to no height, its own neither.
                    continue;
                }

                // The runs of the heights equal to its own: its own, and the next ones down and up
                // while they are — the heights it is equal to lie together about its own.
                int lowest = runOf[at];
                int highest = lowest;
                while (lowest > 0 && SimMath.IsEqualApprox(height, heights[platformAt[byHeight[runStarts[lowest - 1]]]]))
                {
                    lowest--;
                }

                while (highest < runs - 1 && SimMath.IsEqualApprox(height, heights[platformAt[byHeight[runStarts[highest + 1]]]]))
                {
                    highest++;
                }

                double reach = ends[first] + Edge + SweepSlack;
                for (int run = lowest; run <= highest; run++)
                {
                    // The run's first place after this one's, then on while they start within reach.
                    int low = runStarts[run];
                    int high = runStarts[run + 1];
                    int end = high;
                    while (low < high)
                    {
                        int middle = low + ((high - low) / 2);
                        if (byHeight[middle] <= at)
                        {
                            low = middle + 1;
                        }
                        else
                        {
                            high = middle;
                        }
                    }

                    for (int sorted = low; sorted < end; sorted++)
                    {
                        int next = byHeight[sorted];
                        if (startAt[next] > reach)
                        {
                            break;
                        }

                        int second = platformAt[next];

                        // Touch's own first two tests, asked of the numbers in hand first.
                        if (!SimMath.IsEqualApprox(heights[first], heights[second])
                            || SimMath.Min(far[first], far[second]) - SimMath.Max(near[first], near[second]) < -Edge
                            || !Touch(platforms[first], platforms[second]))
                        {
                            continue;
                        }

                        int a = Root(parent, first);
                        int b = Root(parent, second);
                        parent[SimMath.Max(a, b)] = SimMath.Min(a, b);
                    }
                }
            }

            _zoneCount = _roomZones;
            int[] zoneOfRoot = new int[platforms.Count];
            for (int index = 0; index < platforms.Count; index++)
            {
                zoneOfRoot[index] = None;
            }

            for (int index = 0; index < platforms.Count; index++)
            {
                int root = Root(parent, index);
                if (zoneOfRoot[root] == None)
                {
                    zoneOfRoot[root] = _zoneCount;
                    _zoneCount += 1;
                }

                _decks.Add(zoneOfRoot[root]);
            }
        }

        /// <summary>
        /// A portal each way along every ramp whose two ends join platforms and that a body could
        /// walk (WayThrough.Flight).
        /// </summary>
        private void AddRamps(BrawlRules rules)
        {
            for (int ramp = 0; ramp < _ramps.Count; ramp++)
            {
                bool walked = WayThrough.Flight(_surfaces, rules, _layout, ramp);
                int[] joined = _surfaces.Joins(_surfaces.RampSurface(ramp));
                Vec3[] ends = { _ramps[ramp].EndPoint(0), _ramps[ramp].EndPoint(1) };
                int[] zones = new int[2];
                for (int end = 0; end < 2; end++)
                {
                    if (joined[end] == Core.Surfaces.None)
                    {
                        zones[end] = None;
                        continue;
                    }

                    Vec3 other = ends[1 - end];
                    Vec2 outward = new Vec2(ends[end].X - other.X, ends[end].Z - other.Z).Normalized();
                    zones[end] = EndZone(joined[end], new Vec2(ends[end].X, ends[end].Z), outward);
                }

                _rampZones.Add(zones);
                int[] toward = { None, None };
                if (zones[0] != None && zones[1] != None && walked)
                {
                    Rect2 area = _ramps[ramp].Area;
                    double width = _ramps[ramp].Axis == ShipRamp.RampAxis.X ? area.Size.Y : area.Size.X;
                    for (int end = 0; end < 2; end++)
                    {
                        Vec3 from = ends[1 - end];
                        Vec2 way = new Vec2(ends[end].X - from.X, ends[end].Z - from.Z).Normalized();
                        toward[end] = Add(
                            new Portal(new Vec2i(zones[1 - end], zones[end]), from, ends[end], way, width, ramp));
                    }
                }

                _rampPortals.Add(toward);
            }
        }

        /// <summary>
        /// The zone a body stepping off a flight's end (x/z) the way outward stands in on a
        /// platform, the floor that end joins: the one a body's width on past the end, unless that
        /// is no room while the end itself stands in one — a foot laid less than a body's width
        /// short of its room's edge, the point past it on that floor but in none of its rooms, is
        /// still in the room it ends in, not on an open deck no doorway joins.
        /// </summary>
        private int EndZone(int platform, Vec2 end, Vec2 outward)
        {
            int zone = ZoneOn(platform, end + (outward * _lead));
            if (IsRoom(zone))
            {
                return zone;
            }

            int at = ZoneOn(platform, end + (outward * Edge));
            return IsRoom(at) ? at : zone;
        }

        private int Add(Portal portal)
        {
            _portals.Add(portal);
            _out[portal.FromZone].Add(_portals.Count - 1);
            return _portals.Count - 1;
        }

        /// <summary>
        /// The zone at a point (x/z) on a platform: the room holding it there, or
        /// the one whose half of a door's depth holds it (WalkDoors.DepthRoom), else the
        /// platform's open deck.
        /// </summary>
        private int ZoneOn(int platform, Vec2 point)
        {
            double height = _layout.Platforms[platform].Height;
            Vec3 feet = new Vec3(point.X, height, point.Y);
            foreach (int room in _platformRooms[platform])
            {
                if (_layout.Rooms[room].Holds(feet, _step))
                {
                    return _pieces.Zone(room, point);
                }
            }

            int held = _doors.DepthRoom(point, height);
            return held != None ? held : _decks[platform];
        }

        private Vec3 RoomMiddle(int room)
        {
            Vec2 middle = _layout.Rooms[room].Area.GetCenter();
            return new Vec3(middle.X, _layout.Rooms[room].FloorHeight, middle.Y);
        }

        /// <summary>
        /// Dijkstra over the zones from where a body on a surface at a point stands — a zone, or
        /// both ends of the ramp it is on, its foot's from where it stands within a step of that
        /// floor, which its sides are a step up off (#562) — never entering a doomed zone, nor,
        /// unless it may swim, a flooded one or going through a portal with an end under water —
        /// nor, if it may wade, a flooded one or a shut door, but through a portal with an end
        /// under water; ties go to the lower zone number. Its costs are metres walked, a crawl
        /// space's at crawl speed (_pace). Empty when it stands on nothing. Lazy: it settles only
        /// as far as it is asked (WalkSearch). Searched into again, a search a caller no longer
        /// reads (WalkSearch.Reset) — the same answers, in place of a new one's arrays.
        /// </summary>
        public WalkSearch Search(
            Vec3 fromPos, int fromSurface, ShipPose pose, bool swim = false, bool wade = false, WalkSearch? again = null)
        {
            int footing = fromSurface != Core.Surfaces.None ? _surfaces.Footing(fromSurface) : None;
            if (footing == Core.Surfaces.None)
            {
                return new WalkSearch();
            }

            Know(pose);
            WalkSearch found;
            if (again == null)
            {
                found = new WalkSearch(_zoneCount);
            }
            else
            {
                again.Reset(_zoneCount);
                found = again;
            }
            if (_surfaces.IsRamp(footing))
            {
                int ramp = footing - _surfaces.PlatformCount();
                int foot = _ramps[ramp].StartHeight < _ramps[ramp].EndHeight ? 0 : 1;
                for (int end = 0; end < 2; end++)
                {
                    int zone = _rampZones[ramp][end];
                    int portal = _rampPortals[ramp][end];
                    Vec3 exit = _ramps[ramp].EndPoint(end);
                    if (end == foot && zone != None && SimMath.Abs(fromPos.Y - exit.Y) <= _step)
                    {
                        found.Reach(zone, 0.0, fromPos);
                        continue;
                    }

                    if (portal == None || Doomed(zone, pose))
                    {
                        continue;
                    }

                    if (!swim && (Flooded(zone, pose) || (!wade && _surfaces.Wet(exit, pose))))
                    {
                        continue;
                    }

                    found.Reach(zone, WalkSearch.Apart(fromPos, exit), exit, portal);
                }
            }
            else
            {
                found.Reach(ZoneAt(fromPos, footing), 0.0, fromPos);
            }

            found.Walk(_out, _portalTo, _portalEntry, _portalExit, _portalLength, _pace, ClosedWays(pose, swim, wade));
            return found;
        }

        /// <summary>
        /// Per portal, 1 where a search with swim and wade may not go through
        /// it under a pose (Search): worked out for every portal at once, once a pose.
        /// </summary>
        private byte[] ClosedWays(ShipPose pose, bool swim, bool wade)
        {
            Know(pose);
            int way = (swim ? 2 : 0) + (wade ? 1 : 0);
            byte[]? known = _portalsClosed[way];
            if (known == null)
            {
                bool falling = !(pose.Collapsing.Count == 0 && pose.Collapsed.Count == 0);
                if (!swim)
                {
                    FloodEveryZone(pose);
                    if (!wade)
                    {
                        WetEveryPortal(pose);
                    }
                }

                byte[] closed = new byte[_portalTo.Length];
                for (int index = 0; index < closed.Length; index++)
                {
                    int other = _portalTo[index];
                    if ((falling && Doomed(other, pose))
                        || (!swim && (_flooded[other] == 2 || Shut(index, pose)))
                        || (!swim && !wade && _portalWet[index] == 2))
                    {
                        closed[index] = 1;
                    }
                }

                _portalsClosed[way] = closed;
                known = closed;
            }

            return known;
        }

        /// <summary>
        /// Works out flooded for every zone under the pose known at once (_flooded): the rooms'
        /// middles read together.
        /// </summary>
        private void FloodEveryZone(ShipPose pose)
        {
            int rooms = _roomZones;
            byte[] middles = _middles.WetAll();
            for (int zone = 0; zone < _zoneCount; zone++)
            {
                if (_flooded[zone] != 0)
                {
                    continue;
                }

                bool under = zone < rooms ? middles[zone] == 1 : IsFlooded(zone, pose);
                _flooded[zone] = (byte)(under ? 2 : 1);
            }
        }

        /// <summary>Works out Wet for every portal under the pose known at once: their ends read together.</summary>
        private void WetEveryPortal(ShipPose pose)
        {
            byte[] ends = _ends.WetAll();
            for (int index = 0; index < _portalWet.Length; index++)
            {
                if (_portalWet[index] != 0)
                {
                    continue;
                }

                bool wet = ends[index * 2] == 1 || ends[(index * 2) + 1] == 1;
                _portalWet[index] = (byte)(wet || Shut(index, pose) ? 2 : 1);
            }
        }

        /// <summary>Whether a zone is flooded or giving way under a pose: never entered.</summary>
        private bool Closed(int zone, ShipPose pose)
        {
            return Flooded(zone, pose) || Doomed(zone, pose);
        }

        /// <summary>
        /// Whether the portal at an index is closed: either end under water, or a
        /// doorway a watertight door is shut across (Shut).
        /// </summary>
        private bool Wet(int index, ShipPose pose)
        {
            Know(pose);
            if (_portalWet[index] == 0)
            {
                bool wet = _ends.Wet(index * 2) || _ends.Wet((index * 2) + 1);
                _portalWet[index] = (byte)(wet || Shut(index, pose) ? 2 : 1);
            }

            return _portalWet[index] == 2;
        }

        /// <summary>
        /// Whether the portal at an index is a doorway a watertight door is shut across
        /// (Surfaces.Blocked) — the routes a shut door changes (§5b.2): not even waded through.
        /// </summary>
        private bool Shut(int index, ShipPose pose)
        {
            Know(pose);
            if (_portalShut[index] == 0)
            {
                Portal portal = _portals[index];
                bool shut = false;
                if (portal.Ramp == None)
                {
                    List<Vec3> line = _doorLeaves.Lines;
                    shut = _surfaces.Blocked(line[index * 2], line[(index * 2) + 1], _step * 2.0, _step);
                }

                _portalShut[index] = (byte)(shut ? 2 : 1);
            }

            return _portalShut[index] == 2;
        }

        /// <summary>Forgets what an earlier pose said, when a pose is another.</summary>
        private void Know(ShipPose pose)
        {
            if (ReferenceEquals(pose, _poseKnown))
            {
                return;
            }

            _poseKnown = pose;
            Array.Clear(_flooded, 0, _flooded.Length);
            Array.Clear(_doomed, 0, _doomed.Length);
            Array.Clear(_portalWet, 0, _portalWet.Length);
            _platformFlooded = Array.Empty<byte>();
            for (int zone = 0; zone < _zoneCount; zone++)
            {
                _heights[zone] = double.NaN;
                _lowest[zone] = double.NaN;
            }

            _floodedShare = double.NaN;
            _heightsKnown = false;
            _lowestKnown = false;
            for (int way = 0; way < _portalsClosed.Length; way++)
            {
                _portalsClosed[way] = null;
            }

            _ends.Read(pose);
            _middles.Read(pose);
            _centres.Read(pose);
            _corners.Read(pose);

            // What stands across a doorway moves only with a door's leaf or a funnel coming down:
            // a leaf forgets only the portals it may stand across, a funnel every one.
            bool felled = !SameFalls(pose.Felled, _shutFelled);
            if (!SameShares(pose.DoorsShut, _shutDoors) || !SameStates(pose.Opened, _shutOpened) || felled)
            {
                bool every = felled;
                _shutDoors = pose.DoorsShut;
                _shutOpened = pose.Opened;
                _shutFelled = pose.Felled;
                _doorLeaves.Forget(pose, _portalShut, every);
            }
        }

        /// <summary>Whether two poses' doors stand as far shut, name for name: Godot's == of two dictionaries.</summary>
        private static bool SameShares(Dictionary<string, double> a, Dictionary<string, double> b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a.Count != b.Count)
            {
                return false;
            }

            foreach (KeyValuePair<string, double> entry in a)
            {
                if (!b.TryGetValue(entry.Key, out double other) || other != entry.Value)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool SameStates(Dictionary<string, int> a, Dictionary<string, int> b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a.Count != b.Count)
            {
                return false;
            }

            foreach (KeyValuePair<string, int> entry in a)
            {
                if (!b.TryGetValue(entry.Key, out int other) || other != entry.Value)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether two poses have the same funnels down, in order: Godot's == of two arrays of them.</summary>
        private static bool SameFalls(List<FunnelFall> a, List<FunnelFall> b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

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

        /// <summary>
        /// Whether the water stands over the middle of a platform under a pose
        /// (Surfaces.Flooded), worked out once a pose.
        /// </summary>
        private bool PlatformUnder(int platform, ShipPose pose)
        {
            return PlatformsWet(pose)[platform] == 1;
        }

        /// <summary>Per platform, 1 where the water stands over its middle under a pose.</summary>
        private byte[] PlatformsWet(ShipPose pose)
        {
            Know(pose);
            if (_platformFlooded.Length == 0)
            {
                _platformFlooded = _centres.WetAll();
            }

            return _platformFlooded;
        }

        /// <summary>Per zone, WorldHeight under a pose: every zone's at once.</summary>
        public double[] HeightsAll(ShipPose pose)
        {
            Know(pose);
            if (!_heightsKnown)
            {
                for (int zone = 0; zone < _zoneCount; zone++)
                {
                    WorldHeight(zone, pose);
                }

                _heightsKnown = true;
            }

            return _heights;
        }

        /// <summary>Per zone, LowestAboveWater under a pose: every zone's at once.</summary>
        public double[] LowestAll(ShipPose pose)
        {
            Know(pose);
            if (!_lowestKnown)
            {
                for (int zone = 0; zone < _zoneCount; zone++)
                {
                    LowestAboveWater(zone, pose);
                }

                _lowestKnown = true;
            }

            return _lowest;
        }

        private bool IsFlooded(int zone, ShipPose pose)
        {
            if (zone < _roomZones)
            {
                return _middles.Wet(zone);
            }

            foreach (int platform in _zonePlatforms[zone])
            {
                if (!PlatformUnder(platform, pose))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether two platforms stand at one height and their areas meet along an edge.</summary>
        private static bool Touch(ShipPlatform a, ShipPlatform b)
        {
            if (!SimMath.IsEqualApprox(a.Height, b.Height))
            {
                return false;
            }

            double overlapX = SimMath.Min(a.Area.End.X, b.Area.End.X) - SimMath.Max(a.Area.Position.X, b.Area.Position.X);
            double overlapZ = SimMath.Min(a.Area.End.Y, b.Area.End.Y) - SimMath.Max(a.Area.Position.Y, b.Area.Position.Y);
            return overlapX >= -Edge && overlapZ >= -Edge && SimMath.Max(overlapX, overlapZ) > Edge;
        }

        private static int Root(int[] parent, int index)
        {
            while (parent[index] != index)
            {
                index = parent[index];
            }

            return index;
        }
    }
}
