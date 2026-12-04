using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// Every dry zone reachable from one place, and the cheapest way to each: what one
    /// WalkGraph.Search finds, for RouteIn and HighestIn to read as often as they like.
    /// Lazy: which zones it reaches is a walk over the open portals, done once asked; the
    /// cheapest ways a Dijkstra that settles zones only until the one asked for is — in the
    /// same order, ties to the lower zone, as one run to its end — so a zone's cost and way
    /// are the same whenever they are asked. One that searches again and again — a bot's
    /// think, a walk graph's own ways — starts the same search again (Reset) rather than
    /// making one anew: on a liner its arrays are thousands of zones long.
    ///
    /// The Godot game hands every question to its extension where that is loaded (#410);
    /// this is its GDScript, the reference, and the only path here.
    /// </summary>
    public sealed class WalkSearch
    {
        public const int None = -1;

        /// <summary>Per zone, the distance walked to reach it, or INF; final once the zone is settled.</summary>
        private double[] _cost;

        /// <summary>Per zone, the portal it was reached through, or None where the search started.</summary>
        private int[] _cameBy;

        /// <summary>Per zone, the zone that portal was entered from, or None.</summary>
        private int[] _cameFrom;
        private Vec3[] _arrived;

        /// <summary>Per zone, 1 once settled.</summary>
        private byte[] _done;

        /// <summary>
        /// The zones still to settle, a binary heap of (cost, zone): cheapest first, ties to the
        /// lower zone.
        /// </summary>
        private readonly List<double> _heapCosts = new List<double>();
        private readonly List<int> _heapZones = new List<int>();

        /// <summary>
        /// The zones the search starts from; per zone, 1 where it reaches, once asked (Reached),
        /// and the zones its walk over the open portals has still to go on from.
        /// </summary>
        private readonly List<int> _seeds = new List<int>();
        private byte[] _reach = Array.Empty<byte>();
        private bool _asked = false;
        private readonly List<int> _queue = new List<int>();

        /// <summary>Per portal, 1 where this search may not go through it.</summary>
        private byte[] _closed = Array.Empty<byte>();
        private List<List<int>> _out = new List<List<int>>();
        private int[] _portalTo = Array.Empty<int>();
        private Vec3[] _portalEntry = Array.Empty<Vec3>();
        private Vec3[] _portalExit = Array.Empty<Vec3>();
        private double[] _portalLength = Array.Empty<double>();
        private double[] _pace = Array.Empty<double>();

        /// <summary>
        /// A search over so many zones with nothing reached: one standing on nothing, until
        /// Walk() and Reach() give it where it starts.
        /// </summary>
        public WalkSearch(int zones = 0)
        {
            _cost = new double[zones];
            _cameBy = new int[zones];
            _cameFrom = new int[zones];
            for (int zone = 0; zone < zones; zone++)
            {
                _cost[zone] = double.PositiveInfinity;
                _cameBy[zone] = None;
                _cameFrom[zone] = None;
            }

            _arrived = new Vec3[zones];
            _done = new byte[zones];
        }

        /// <summary>
        /// Starts it again over so many zones with nothing reached, as a new search over them
        /// stands — what it found before forgotten, its arrays kept where they are the size —
        /// until Walk() and Reach() give it where it starts. Only for a search nobody reads any
        /// more: whatever still holds it reads the new one.
        /// </summary>
        public void Reset(int zones)
        {
            if (_cost.Length != zones)
            {
                _cost = new double[zones];
                _cameBy = new int[zones];
                _cameFrom = new int[zones];
                _arrived = new Vec3[zones];
                _done = new byte[zones];
            }
            else
            {
                Array.Clear(_arrived, 0, zones);
                Array.Clear(_done, 0, zones);
            }

            for (int zone = 0; zone < zones; zone++)
            {
                _cost[zone] = double.PositiveInfinity;
                _cameBy[zone] = None;
                _cameFrom[zone] = None;
            }

            _heapCosts.Clear();
            _heapZones.Clear();
            _seeds.Clear();
            _asked = false;
        }

        /// <summary>
        /// Gives it the graph it walks: per zone its portals out and its pace, per portal where
        /// it leads, is entered and left, its length, and whether it is closed.
        /// </summary>
        public void Walk(
            List<List<int>> outOf,
            int[] portalTo,
            Vec3[] portalEntry,
            Vec3[] portalExit,
            double[] portalLength,
            double[] pace,
            byte[] closed)
        {
            _out = outOf;
            _portalTo = portalTo;
            _portalEntry = portalEntry;
            _portalExit = portalExit;
            _portalLength = portalLength;
            _pace = pace;
            _closed = closed;
        }

        /// <summary>
        /// Starts it in a zone, a cost walked to a point — through a portal or None — unless
        /// it starts there cheaper already.
        /// </summary>
        public void Reach(int zone, double cost, Vec3 at, int portal = None)
        {
            if (cost >= _cost[zone])
            {
                return;
            }

            _cost[zone] = cost;
            _cameBy[zone] = portal;
            _arrived[zone] = at.Held();
            _seeds.Add(zone);
            Push(cost, zone);
        }

        /// <summary>Whether it stands on nothing: it reaches no zone.</summary>
        public bool IsEmpty()
        {
            return _cost.Length == 0;
        }

        /// <summary>Whether it reaches a zone.</summary>
        public bool Reaches(int zone)
        {
            return zone >= 0 && zone < _cost.Length && Reached()[zone] == 1;
        }

        /// <summary>
        /// Per zone, 1 where it reaches: every zone a portal not closed leads on to from where it
        /// starts — those a search run to its end gives a cost. Its own array, until it is Reset.
        /// </summary>
        public byte[] Reached()
        {
            if (_asked)
            {
                return _reach;
            }

            _asked = true;
            if (_reach.Length != _cost.Length)
            {
                _reach = new byte[_cost.Length];
            }
            else
            {
                Array.Clear(_reach, 0, _reach.Length);
            }

            List<int> queue = _queue;
            queue.Clear();
            queue.AddRange(_seeds);
            foreach (int zone in queue)
            {
                _reach[zone] = 1;
            }

            int next = 0;
            while (next < queue.Count)
            {
                int zone = queue[next];
                next += 1;
                List<int> ways = _out[zone];
                for (int at = 0; at < ways.Count; at++)
                {
                    int index = ways[at];
                    int other = _portalTo[index];
                    if (_closed[index] == 1 || _reach[other] == 1)
                    {
                        continue;
                    }

                    _reach[other] = 1;
                    queue.Add(other);
                }
            }

            return _reach;
        }

        /// <summary>
        /// The distance walked to a zone — INF where it does not reach it, or where that is
        /// more than within: its settling stops there.
        /// </summary>
        public double CostTo(int zone, double within = double.PositiveInfinity)
        {
            if (!Reaches(zone))
            {
                return double.PositiveInfinity;
            }

            Settle(zone, within);
            return _done[zone] == 1 && _cost[zone] <= within ? _cost[zone] : double.PositiveInfinity;
        }

        /// <summary>Per zone, the distance walked to it, or INF: every zone settled.</summary>
        public double[] Costs()
        {
            Settle(None, double.PositiveInfinity);
            return _cost;
        }

        /// <summary>
        /// The portals, by index, of the cheapest way to a zone, in order; empty where it does
        /// not reach it or starts there.
        /// </summary>
        public List<int> WayTo(int zone)
        {
            List<int> legs = new List<int>();
            WayInto(zone, legs);
            return legs;
        }

        /// <summary>WayTo() into a list of the caller's, emptied first.</summary>
        public void WayInto(int zone, List<int> legs)
        {
            legs.Clear();
            if (double.IsPositiveInfinity(CostTo(zone)))
            {
                return;
            }

            while (_cameBy[zone] != None)
            {
                legs.Add(_cameBy[zone]);
                zone = _cameFrom[zone];
                if (zone == None)
                {
                    break;
                }
            }

            legs.Reverse();
        }

        /// <summary>
        /// How far apart two points are as Godot's 32-bit vectors measure it: each difference,
        /// square, sum and the root rounded to a 32-bit float as it is worked out. A way's cost
        /// is a sum of these, and of two ways as long the one that costs a float's last digit
        /// less is the one taken — and where a zone is entered then says what every way on
        /// through it costs (WalkGraphGoldenTests: with the distances left in doubles, 21 of
        /// 2,700 seeded routes took the other of two such ways).
        /// </summary>
        public static double Apart(Vec3 a, Vec3 b)
        {
            double x = SimMath.RoundToSingle(SimMath.RoundToSingle(b.X) - SimMath.RoundToSingle(a.X));
            double y = SimMath.RoundToSingle(SimMath.RoundToSingle(b.Y) - SimMath.RoundToSingle(a.Y));
            double z = SimMath.RoundToSingle(SimMath.RoundToSingle(b.Z) - SimMath.RoundToSingle(a.Z));
            double squares = SimMath.RoundToSingle(SimMath.RoundToSingle(x * x) + SimMath.RoundToSingle(y * y));
            squares = SimMath.RoundToSingle(squares + SimMath.RoundToSingle(z * z));
            return SimMath.RoundToSingle(SimMath.Sqrt(squares));
        }

        private void Push(double cost, int zone)
        {
            int up = _heapZones.Count;
            _heapCosts.Add(cost);
            _heapZones.Add(zone);
            while (up > 0)
            {
                int parent = (up - 1) >> 1;
                double above = _heapCosts[parent];
                if (above < cost || (above == cost && _heapZones[parent] < zone))
                {
                    break;
                }

                _heapCosts[up] = above;
                _heapZones[up] = _heapZones[parent];
                up = parent;
            }

            _heapCosts[up] = cost;
            _heapZones[up] = zone;
        }

        /// <summary>
        /// Settles zones, cheapest first, until a goal is — every zone for None — or the
        /// cheapest left costs more than within.
        /// </summary>
        private void Settle(int goal, double within)
        {
            List<double> heapCosts = _heapCosts;
            List<int> heapZones = _heapZones;
            double[] cost = _cost;
            byte[] done = _done;
            byte[] closed = _closed;
            int[] portalTo = _portalTo;
            while (heapZones.Count != 0 && heapCosts[0] <= within)
            {
                if (goal != None && done[goal] == 1)
                {
                    break;
                }

                int zone = heapZones[0];
                int last = heapZones.Count - 1;
                double siftCost = heapCosts[last];
                int siftZone = heapZones[last];
                heapCosts.RemoveAt(last);
                heapZones.RemoveAt(last);
                if (last > 0)
                {
                    int down = 0;
                    while (true)
                    {
                        int child = (down * 2) + 1;
                        if (child >= last)
                        {
                            break;
                        }

                        int right = child + 1;
                        if (right < last
                            && (heapCosts[right] < heapCosts[child]
                                || (heapCosts[right] == heapCosts[child] && heapZones[right] < heapZones[child])))
                        {
                            child = right;
                        }

                        if (siftCost < heapCosts[child] || (siftCost == heapCosts[child] && siftZone < heapZones[child]))
                        {
                            break;
                        }

                        heapCosts[down] = heapCosts[child];
                        heapZones[down] = heapZones[child];
                        down = child;
                    }

                    heapCosts[down] = siftCost;
                    heapZones[down] = siftZone;
                }

                if (done[zone] == 1)
                {
                    continue;
                }

                done[zone] = 1;
                double soFar = cost[zone];
                Vec3 at = _arrived[zone];
                double pace = _pace[zone];
                List<int> ways = _out[zone];
                for (int way = 0; way < ways.Count; way++)
                {
                    int index = ways[way];
                    int other = portalTo[index];
                    if (done[other] == 1 || closed[index] == 1)
                    {
                        continue;
                    }

                    double through = soFar + (Apart(at, _portalEntry[index]) * pace) + _portalLength[index];
                    if (through < cost[other])
                    {
                        cost[other] = through;
                        _cameBy[other] = index;
                        _cameFrom[other] = zone;
                        _arrived[other] = _portalExit[index];
                        Push(through, other);
                    }
                }
            }
        }
    }
}
