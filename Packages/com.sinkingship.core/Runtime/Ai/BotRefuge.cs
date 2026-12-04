using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot's refuge once the ship founders (§5b.3, D10): of the zones it can reach, the one
    /// standing highest now, marked down by how fast the water under it has come up toward
    /// it over the bot's own view window — its floor over its water then against now, as the
    /// bot saw both — times refuge_rise_s: seen, never foreseen. Nothing is extrapolated
    /// from her lean. A refuge once made for is kept through a lurch — a swing, not the way
    /// she founders — and else unless another would stand refuge_keep_m higher. And where a
    /// bot below deck wades to when every dry way it has leads only to floors going under, and
    /// whether its way dips toward the water on the way there.
    /// </summary>
    public sealed class BotRefuge
    {
        private readonly WalkGraph _graph;
        private readonly int _window;
        private readonly double _riseSeconds;
        private readonly double _keep;
        private readonly double _clearBy;
        private readonly double _margin;

        /// <summary>
        /// Each zone's floor over its water as the bot saw it a window ago and at its latest
        /// look, and the ticks it saw them on; -1 for not yet.
        /// </summary>
        private double[] _then = Array.Empty<double>();
        private int _thenTick = -1;
        private double[] _now = Array.Empty<double>();
        private int _nowTick = -1;

        public BotRefuge(WalkGraph graph, BotProfile profile)
        {
            _graph = graph;
            _window = Ticks.FromSeconds(profile.RefugeWindowS);
            _riseSeconds = profile.RefugeRiseS;
            _keep = profile.RefugeKeepM;
            _clearBy = profile.ClimbMarginM;
            _margin = profile.RefugeMarginM;
        }

        /// <summary>
        /// The refuge for a bot whose search is found, seeing a pose as it stood
        /// on a tick, its refuge till now kept (WalkGraph.None for none).
        /// </summary>
        public int Choose(WalkSearch found, ShipPose pose, int tick, int kept)
        {
            Look(pose, tick);
            int best = WalkGraph.None;
            double bestHeight = double.NegativeInfinity;
            double keptHeight = double.NegativeInfinity;
            byte[] reached = found.Reached();
            for (int zone = 0; zone < reached.Length; zone++)
            {
                if (reached[zone] == 0 || _graph.Doomed(zone, pose))
                {
                    continue;
                }

                double height = _graph.WorldHeight(zone, pose) - (Rise(zone) * _riseSeconds);
                if (zone == kept)
                {
                    keptHeight = height;
                }

                if (height > bestHeight)
                {
                    best = zone;
                    bestHeight = height;
                }
            }

            if (keptHeight > double.NegativeInfinity && (pose.Lurch != 0.0 || bestHeight <= keptHeight + _keep))
            {
                return kept;
            }

            return best;
        }

        /// <summary>
        /// The wade out (WalkGraph.WadeOut) for a bot standing in a zone at a point on
        /// a surface under a pose, to the nearest floor climb_margin_m out of its
        /// water: its own floor not, and refuge — the best its dry ways reach — a room
        /// whose floor is not either; or, wading for a goal and not there yet, on
        /// through whatever water lies on the way. Empty when it need not, or has no way.
        /// </summary>
        public List<WalkGraph.Portal> WadeOut(
            int zone, Vec3 at, int surface, ShipPose pose, int refuge, int goal, bool wading)
        {
            List<WalkGraph.Portal> none = new List<WalkGraph.Portal>();
            if (zone == WalkGraph.None || _graph.FloorHeight(zone, at, pose) >= _clearBy)
            {
                return none;
            }

            bool trapped = refuge != WalkGraph.None
                && _graph.RoomOf(refuge) != WalkGraph.None
                && _graph.LowestAboveWater(refuge, pose) < _clearBy;
            if (!trapped && !(wading && goal != zone))
            {
                return none;
            }

            return _graph.WadeOut(at, surface, pose, _clearBy);
        }

        /// <summary>
        /// Whether a portal on legs has an end lower than below — how high
        /// above its water under a pose the bot's feet stand — and within
        /// refuge_margin_m of its own water: the way dips toward the water and will be under
        /// before the bot is through. A way along its own floor is that floor's to answer for.
        /// </summary>
        public bool GoingUnder(List<WalkGraph.Portal> legs, ShipPose pose, double below)
        {
            foreach (WalkGraph.Portal leg in legs)
            {
                // Its entry, then its exit.
                for (int end = 0; end < 2; end++)
                {
                    double height = pose.AboveWater(end == 0 ? leg.Entry : leg.Exit);
                    if (height < below && height < _margin)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// How fast the water under a zone has come up toward its floor over the window,
        /// in m/s; 0 before the bot has seen it twice, and for water falling away.
        /// </summary>
        private double Rise(int zone)
        {
            if (_thenTick < 0 || _nowTick <= _thenTick)
            {
                return 0.0;
            }

            double seconds = Ticks.ToSeconds(_nowTick - _thenTick);
            return SimMath.Max((_then[zone] - _now[zone]) / seconds, 0.0);
        }

        /// <summary>
        /// Keeps what a pose, seen on a tick, shows of each zone's floor over its
        /// water; what it kept last becomes the window's start once that is a window old.
        /// </summary>
        private void Look(ShipPose pose, int tick)
        {
            if (tick == _nowTick)
            {
                return;
            }

            if (_nowTick >= 0 && (_thenTick < 0 || tick - _thenTick >= _window))
            {
                // The latest look becomes the window's start: the two arrays change places, the
                // one the start had filled again below.
                double[] start = _then;
                _then = _now;
                _now = start;
                _thenTick = _nowTick;
            }

            // Its own copy: the graph fills its own afresh for the next pose it is asked of.
            double[] lowest = _graph.LowestAll(pose);
            if (_now.Length != lowest.Length)
            {
                _now = new double[lowest.Length];
            }

            Array.Copy(lowest, _now, lowest.Length);
            _nowTick = tick;
        }
    }
}
