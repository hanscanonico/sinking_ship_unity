using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// Where a bot looks for seats it cannot see (#737). Down to the last seats (BotPacing)
    /// with none of them in sight or memory, it goes to the highest ground first, as any bot
    /// with nobody to go at does; stood there, it does not wait on its perch: it walks to the
    /// zone it can reach that it has stood in least lately — never one giving way, nor
    /// one whose lowest corner stands within climb_margin_m of the water, as the CLIMB_OUT
    /// that would bring it straight back out of it reads a floor —
    /// the nearest of those it has not stood in for search_forget_s, else the one it stood in
    /// longest ago, and keeps that goal until it stands there. Standing in a zone is looking
    /// into it: a seat hiding there is seen (BotView) and becomes its target.
    /// </summary>
    public sealed class BotSearch
    {
        public const int None = WalkGraph.None;

        private readonly WalkGraph _graph;
        private readonly int _forgetTicks;
        private readonly double _margin;

        /// <summary>Per zone, the snapshot tick the bot last stood in it, or -1 for never.</summary>
        private readonly List<int> _stood = new List<int>();

        /// <summary>The zone it is making for, or None.</summary>
        private int _goal = None;

        public BotSearch(WalkGraph graph, BotProfile profile)
        {
            _graph = graph;
            _forgetTicks = Ticks.FromSeconds(profile.SearchForgetS);
            _margin = profile.ClimbMarginM;
        }

        /// <summary>The bot stands in a zone on a snapshot's tick: looked into.</summary>
        public void StoodIn(int zone, int tick)
        {
            if (zone == None)
            {
                return;
            }

            while (zone >= _stood.Count)
            {
                _stood.Add(-1);
            }

            _stood[zone] = tick;
            if (zone == _goal)
            {
                _goal = None;
            }
        }

        /// <summary>
        /// The zone to look in next on a snapshot's tick, of those found reaches
        /// under a pose: highest until it has stood there lately, and again when it
        /// reaches no other zone worth walking to.
        /// </summary>
        public int Goal(WalkSearch found, ShipPose pose, int tick, int highest)
        {
            if (highest != None && !Lately(highest, tick))
            {
                return highest;
            }

            if (_goal != None && found.Reaches(_goal) && Safe(_goal, pose))
            {
                return _goal;
            }

            _goal = None;
            double[] costs = found.Costs();
            double nearest = double.PositiveInfinity;
            int oldest = tick + 1;
            int oldestZone = None;
            for (int zone = 0; zone < costs.Length; zone++)
            {
                if (double.IsPositiveInfinity(costs[zone]) || costs[zone] == 0.0 || !Safe(zone, pose))
                {
                    continue;
                }

                if (!Lately(zone, tick))
                {
                    if (costs[zone] < nearest)
                    {
                        nearest = costs[zone];
                        _goal = zone;
                    }
                }
                else if (_stood[zone] < oldest)
                {
                    oldest = _stood[zone];
                    oldestZone = zone;
                }
            }

            if (_goal == None)
            {
                _goal = oldestZone;
            }

            return _goal != None ? _goal : highest;
        }

        /// <summary>
        /// Whether a zone is worth walking to under a pose: neither giving way nor
        /// its lowest corner within the climb margin of the water.
        /// </summary>
        private bool Safe(int zone, ShipPose pose)
        {
            return !_graph.Doomed(zone, pose) && _graph.LowestAboveWater(zone, pose) >= _margin;
        }

        /// <summary>Whether the bot stood in a zone within search_forget_s of a snapshot's tick.</summary>
        private bool Lately(int zone, int tick)
        {
            return zone < _stood.Count && _stood[zone] >= 0 && tick - _stood[zone] < _forgetTicks;
        }
    }
}
