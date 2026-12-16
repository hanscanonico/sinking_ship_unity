using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// Where a bot in the sea swims (SH5): for the nearest way out it can reach — round
    /// through open water when the hull or a wall stands across the straight swim — or,
    /// where none is in reach, for the nearest air pocket it has seen that is (BotPockets,
    /// SH29); and in a flooded room with no way out in sight, out by the doorways and stairs
    /// the walk graph has from it to dry ground: the sea takes the stair's foot first, never
    /// its head. With its head in a pocket it climbs onto a dry face there if there is one,
    /// else waits, the cold coming slower (Q22), until its meter is down to what the swim on
    /// costs — and its own lag — then goes (§5b.3); a swim on longer than its meter it does
    /// not start. Every answer is asked of Surfaces, the
    /// pose and the walk graph under the pose handed in; nothing here rolls the bot's stream.
    /// </summary>
    public sealed class BotSwim
    {
        /// <summary>Directions probed around the swimmer for open water.</summary>
        public const int Probes = 8;

        /// <summary>How far apart the open-water points a swimmer tries for a way round are, in metres.</summary>
        public const double SwimLeg = 1.5;

        /// <summary>Well past what single-precision points can round a ring's leg by, in metres.</summary>
        public const double RingSlack = 0.001;

        /// <summary>
        /// The way out the last look found, and the point it swims through on the way — the
        /// open water round a wall, the next portal out of a flooded room, or a pocket; null and
        /// INF for none.
        /// </summary>
        public Surfaces.Climb? WayOut;
        public Vec3 Via = Vec3.Inf;

        /// <summary>Whether the last look found it in a pocket, waiting there.</summary>
        public bool Waiting = false;

        private readonly Surfaces _surfaces;
        private readonly WalkGraph _walkGraph;
        private readonly BrawlRules _rules;
        private readonly double _eyeHeight;
        private readonly BotPockets _pockets;

        /// <summary>
        /// The cold meter a wait in a pocket keeps in hand past the swim's own cost: what drains
        /// there between its looks and while its view of itself lags.
        /// </summary>
        private readonly double _lag;

        /// <summary>
        /// The walk graph's portals to dry ground the last look found, for the swim's length;
        /// and the cell of the pocket it has set out from, or -1: once it goes, it goes.
        /// </summary>
        private List<WalkGraph.Portal> _legs = new List<WalkGraph.Portal>();
        private int _leaving = -1;

        /// <summary>
        /// For each point Round tries, the distance its last ask for a way out was made within:
        /// a second Round of the same look, further out, asks only past it.
        /// </summary>
        private readonly double[] _tried = new double[Probes * 3];

        /// <summary>The highest over the water the swimmer climbs onto, as the last look had its rules.</summary>
        private double _climbReach;

        public BotSwim(WalkGraph walkGraph, BrawlRules rules, BotProfile profile)
        {
            _walkGraph = walkGraph;
            _surfaces = walkGraph.Surfaces();
            _rules = rules;
            _eyeHeight = profile.EyeHeightM;
            _pockets = new BotPockets(_surfaces, rules, profile.EyeHeightM);
            _lag = (profile.ReactionTicks + Ticks.Rate) * Ticks.SecondsPerTick * rules.PocketColdRate;
        }

        /// <summary>
        /// Where a swimmer swims next, as the last look found it: through Via first;
        /// INF when it found nowhere to make for, or waits.
        /// </summary>
        public Vec3 Goal()
        {
            if (Waiting)
            {
                return Vec3.Inf;
            }

            if (Via != Vec3.Inf)
            {
                return Via;
            }

            return WayOut != null ? WayOut.Aim : Vec3.Inf;
        }

        /// <summary>
        /// Looks for the way out of the sea of a swimmer at a point with so many
        /// seconds of cold left — its meter's, and a spare meter's still unspent (BotBonuses.Spare)
        /// — by its own rules (SeatRules): the cold lasting the longer the slower it
        /// drains, and climbing out up to its climb reach. The nearest way out within the swim that
        /// leaves, straight across the water; failing that, the nearest by way of a point of open
        /// water a leg or a few off that nothing hides from it; failing that, the nearest pocket it
        /// knows within that swim; failing that, the nearest way out within a whole cold meter's
        /// swim, so it keeps swimming while there is one; and in a flooded room with none of those,
        /// the next portal of the walk graph's way to dry ground. With its head in a pocket it takes
        /// a dry face there at once, and anything else only once its cold is down to what that swim
        /// costs.
        /// </summary>
        public void Find(double cold, Vec3 nowPos, ShipPose pose, SeatRules mine)
        {
            cold /= mine.SeaColdRate;
            _climbReach = mine.ClimbReach;
            // At its own swim's pace (SeatRules.SwimPace: Sprint, Undertow; the Rust game's ADRs 0111, 0142).
            double speed = _rules.SwimSpeed * mine.SwimPace;
            double reach = cold * speed;
            Vec3 head = nowPos + (Vec3.Up * _rules.HeadHeight(_rules.HeightAt(_surfaces, nowPos)));
            Waiting = false;
            _pockets.Look(nowPos, pose);
            FindOut(reach, nowPos, pose);
            if (!pose.InPocket(head) || pose.CellAt(head) == _leaving)
            {
                return;
            }

            _leaving = -1;
            if (WayOut != null && Via == Vec3.Inf)
            {
                return;
            }

            double cost = Length(nowPos, pose) / speed;
            Waiting = cold > cost + _lag || cost > cold;
            if (!Waiting)
            {
                _leaving = pose.CellAt(head);
            }
        }

        /// <summary>The way out as Find() has it, within a swim of a reach.</summary>
        private void FindOut(double reach, Vec3 nowPos, ShipPose pose)
        {
            Via = Vec3.Inf;
            _legs = new List<WalkGraph.Portal>();
            WayOut = _surfaces.NearestClimb(nowPos, pose, _rules, reach, _climbReach);
            if (WayOut != null)
            {
                return;
            }

            if (Round(reach, nowPos, pose, false))
            {
                return;
            }

            Via = _pockets.Nearest(nowPos, reach, pose);
            if (Via != Vec3.Inf)
            {
                return;
            }

            if (Round(_rules.ColdMeter * _rules.SwimSpeed, nowPos, pose, true))
            {
                return;
            }

            // What it swims over: the floor or the stair under the sea where it is.
            Vec3 sea = new Vec3(nowPos.X, pose.WaterHeight(nowPos), nowPos.Z);
            int bottom = _surfaces.Landing(sea);
            _legs = _walkGraph.WayAshore(nowPos, bottom, pose);
            if (_legs.Count != 0)
            {
                Via = _walkGraph.Toward(_legs[0], nowPos, bottom);
            }
        }

        /// <summary>
        /// Whether a way out within a swim of within lies by way of a point of open
        /// water a leg or a few off a point that nothing hides from it: the nearest such
        /// found, into WayOut and Via. Again, the same look's second Round, further out than a
        /// first that found none: each point asks only past where the first asked (_tried).
        /// </summary>
        private bool Round(double within, Vec3 nowPos, ShipPose pose, bool again)
        {
            Vec3 eye = Vec3.Up * _eyeHeight;
            double best = double.PositiveInfinity;
            for (int ring = 1; ring < 4; ring++)
            {
                // Its legs alone — rounding and all — as long as the best way found, no point of
                // this ring or past it finds a shorter one.
                if ((SwimLeg * ring) - RingSlack >= best)
                {
                    break;
                }

                for (int index = 0; index < Probes; index++)
                {
                    Vec2 direction = Vec2.FromAngle(SimMath.Tau * index / Probes);
                    Vec3 point = nowPos + (new Vec3(direction.X, 0.0, direction.Y) * SwimLeg * ring);
                    if (!_surfaces.LineOfSight(nowPos + eye, point + eye, pose))
                    {
                        continue;
                    }

                    // Asked again further out, each point's ways out within the first reach are known to fail.
                    double leg = nowPos.DistanceTo(point);
                    int probe = ((ring - 1) * Probes) + index;
                    double tried = again ? _tried[probe] : 0.0;
                    Surfaces.Climb? climb = _surfaces.NearestClimb(point, pose, _rules, within - leg, _climbReach, tried);
                    _tried[probe] = SimMath.Max(tried, within - leg);
                    if (climb == null || leg + point.DistanceTo(climb.Stand) >= best)
                    {
                        continue;
                    }

                    best = leg + point.DistanceTo(climb.Stand);
                    WayOut = climb;
                    Via = point;
                }
            }

            return WayOut != null;
        }

        /// <summary>
        /// How far across the water the swim the last look found runs from a point
        /// under a pose: through Via to the way out or the pocket it makes for — or, by the
        /// walk graph's portals, on from Via straight to the first of their ends whose floor
        /// stands in a climb's reach of the water, floating over whatever a walk goes round.
        /// </summary>
        private double Length(Vec3 nowPos, ShipPose pose)
        {
            Vec3 from = nowPos;
            double length = 0.0;
            if (Via != Vec3.Inf)
            {
                length += Across(from, Via);
                from = Via;
            }

            if (WayOut != null)
            {
                return length + Across(from, WayOut.Stand);
            }

            foreach (WalkGraph.Portal leg in _legs)
            {
                Vec3[] ends = { leg.Entry, leg.Exit };
                foreach (Vec3 point in ends)
                {
                    if (point.Y > pose.WaterHeight(point) - _climbReach)
                    {
                        return length + Across(from, point);
                    }
                }
            }

            return length;
        }

        /// <summary>How far apart two points are across the ship's plane.</summary>
        private static double Across(Vec3 a, Vec3 b)
        {
            return new Vec2(a.X, a.Z).DistanceTo(new Vec2(b.X, b.Z));
        }
    }
}
