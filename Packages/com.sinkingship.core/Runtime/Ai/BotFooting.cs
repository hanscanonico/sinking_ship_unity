using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// What a walk from where a bot stands would meet, for one bot's edge margin: the
    /// water, an open edge, the trench between two decks, a wall or a stair's solid side;
    /// what the deck round a seat would do with a shove; and whether the deck pulls the bot,
    /// by its seat's own rules. Every answer is asked of Surfaces (D6, D13) under the pose
    /// handed in; nothing here remembers a tick.
    /// </summary>
    public sealed class BotFooting
    {
        /// <summary>Directions probed round the bot.</summary>
        public const int Probes = 8;

        /// <summary>The Probes directions, a turn's equal shares from +x.</summary>
        private static readonly Vec2[] ProbeWays = Directions();

        private static readonly int[] Turns = { 0, 1, -1, 2, -2 };

        /// <summary>
        /// How far from water and open edges the bot keeps, in metres: its profile's
        /// edge margin, or less once few dry decks are left to share.
        /// </summary>
        public double Margin;

        /// <summary>
        /// Whether the water is a danger, as it is but to a bot wading out (BotRefuge.WadeOut):
        /// then only open edges are.
        /// </summary>
        public bool HeedWater = true;

        /// <summary>
        /// The rules as they stand for the bot's seat, by what its view shows it holding and its
        /// bonus (SeatRules) — Sure footing's grip angle, say: set as it decides, as HeedWater
        /// is; the shared ones until then.
        /// </summary>
        public SeatRules SeatRules;

        private readonly Surfaces _surfaces;
        private readonly WalkGraph _walkGraph;
        private readonly BrawlRules _rules;

        /// <summary>
        /// How far ahead a heading is looked along: the profile's edge margin, whatever the
        /// late game makes of the margin.
        /// </summary>
        private readonly double _lookAhead;

        /// <summary>
        /// How long the bot takes to find the deck carrying it at an edge, in seconds: its view's
        /// lag and the wait for its next think. An idle slide over it is what SlideReach covers.
        /// </summary>
        private readonly double _lagS;

        /// <summary>
        /// How deep the water stands over the floor the bot stands on, in metres, as its view
        /// shows it (Stand): 0 dry.
        /// </summary>
        private double _wading = 0.0;

        public BotFooting(Surfaces surfaces, WalkGraph walkGraph, BrawlRules rules, double edgeMargin, double lagS = 0.0)
        {
            if (!ReferenceEquals(surfaces, walkGraph.Surfaces()))
            {
                throw new ArgumentException("a footing reads its walk graph's surfaces");
            }

            _surfaces = surfaces;
            _walkGraph = walkGraph;
            _rules = rules;
            Margin = edgeMargin;
            _lookAhead = edgeMargin;
            _lagS = lagS;
            SeatRules = SeatRules.Of(rules, null);
        }

        /// <summary>
        /// Takes the water over the floor the bot stands on, a surface under
        /// its feet, in a pose — its view's — for its grip (Slides): set as it decides,
        /// as SeatRules is; none until then.
        /// </summary>
        public void Stand(Vec3 feet, int surface, ShipPose pose)
        {
            _wading = 0.0;
            if (surface != Core.Surfaces.None && _surfaces.Wet(feet, pose))
            {
                _wading = pose.WaterHeight(feet) - _surfaces.HeightAt(surface, feet);
            }
        }

        /// <summary>
        /// Whether the deck under a pose is tilted past the bot's own grip angle
        /// (SeatRules), lower in the water it stands in (Stand; BrawlRules.WetAngle): idle there
        /// it is pulled downhill, and wherever it walks it slides; under it, it holds where it
        /// stands.
        /// </summary>
        public bool Slides(ShipPose pose)
        {
            return pose.SlopeDeg() > _rules.WetAngle(SeatRules.GripAngleDeg, _wading);
        }

        /// <summary>
        /// Whether the deck under a pose is past the bot's stand limit and within the brace's
        /// hold, both as wet as its floor (BrawlRules.WetAngle): where it scrambles with Grab held
        /// (the Rust game's ADR 0106).
        /// </summary>
        public bool Scrambles(ShipPose pose)
        {
            double slope = pose.SlopeDeg();
            return slope > _rules.WetAngle(SeatRules.StandLimitDeg, _wading)
                && slope <= _rules.WetAngle(_rules.BraceHoldsTo, _wading);
        }

        /// <summary>
        /// How far down the deck under a pose the bot, going at a velocity, would be
        /// carried before it could find itself slipping: on at its speed downhill, and an idle
        /// slide (BrawlRules.IdleSlide) on top, over its lag. None under its grip angle, where it
        /// holds where it stands.
        /// </summary>
        public double SlideReach(ShipPose pose, Vec3 myVel)
        {
            if (!Slides(pose))
            {
                return 0.0;
            }

            Vec3 gravity = pose.ShipGravity(_rules.Gravity);
            Vec2 downhill = new Vec2(gravity.X, gravity.Z).Normalized();
            double speed = SimMath.Max(new Vec2(myVel.X, myVel.Z).Dot(downhill), 0.0);
            return (speed + (0.5 * _rules.IdleSlide(pose.SlopeDeg()) * _lagS)) * _lagS;
        }

        /// <summary>
        /// Whether the deck under a pose, tilted past the bot's grip angle, would carry it,
        /// going at a velocity, toward water or an open edge within its margin and its
        /// SlideReach (#341). Stood idle up the slope from there, the deck would bring it into
        /// its margin too fast to stop before its lag let it see where it was: at 40° a bot with
        /// Sure footing went over the edge that way. Asked at the margin too: on a narrow deck the
        /// farther probes find its high edge as well, which would balance the low one out.
        /// </summary>
        public bool Slipping(Vec3 myPos, Vec3 myVel, int mySurface, ShipPose pose, Dictionary<string, object>? mark)
        {
            if (!Slides(pose))
            {
                return false;
            }

            Vec3 gravity = pose.ShipGravity(_rules.Gravity);
            Vec2 downhill = new Vec2(gravity.X, gravity.Z);
            double beyond = SlideReach(pose, myVel);
            double[] outs = beyond > 0.0 ? new[] { 0.0, beyond } : new[] { 0.0 };
            foreach (double past in outs)
            {
                Vec2 push = Away(Dangers(myPos, mySurface, pose, mark, Vec2.Zero, true, past));
                if (push != Vec2.Zero && push.Dot(downhill) < 0.0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Where to walk to reach a target: straight at it, except past the brawl
        /// rules' grip angle, where the bot first gets uphill of it so that its shove goes
        /// downhill. Past it the target slides on after its stagger, whatever the bot's own grip
        /// (#341): only a bonus of its own would hold it.
        /// </summary>
        public Vec3 Approach(Vec3 myPos, Vec3 targetPos, ShipPose pose)
        {
            if (pose.SlopeDeg() <= _rules.GripAngleDeg)
            {
                return targetPos;
            }

            Vec3 gravity = pose.ShipGravity(_rules.Gravity);
            Vec3 uphill = -new Vec3(gravity.X, 0.0, gravity.Z).Normalized();
            if ((myPos - targetPos).Dot(uphill) >= 0.0)
            {
                return targetPos;
            }

            return targetPos + (uphill * ((_rules.BodyRadius * 2.0) + _rules.ShoveReach));
        }

        /// <summary>The probe direction at an index, of Probes.</summary>
        public static Vec2 Probe(int index)
        {
            return ProbeWays[index];
        }

        private static Vec2[] Directions()
        {
            Vec2[] directions = new Vec2[Probes];
            for (int index = 0; index < Probes; index++)
            {
                directions[index] = Vec2.FromAngle(SimMath.Tau * index / Probes);
            }

            return directions;
        }

        /// <summary>
        /// Away from some dangers: a unit vector when they lie to one side, shorter the
        /// more they balance out — a stair with a drop either side pushes only off the nearer.
        /// </summary>
        public static Vec2 Away(List<Vec2> dangers)
        {
            Vec2 push = Vec2.Zero;
            foreach (Vec2 danger in dangers)
            {
                push -= danger;
            }

            return push.LimitLength(1.0);
        }

        /// <summary>
        /// The directions of the probes at the margin round a point — beyond past
        /// it — that are wet or past an open edge, as DangerToward finds them.
        /// </summary>
        public List<Vec2> Dangers(
            Vec3 myPos,
            int mySurface,
            ShipPose pose,
            Dictionary<string, object>? mark,
            Vec2 stairAhead,
            bool heedDrops = true,
            double beyond = 0.0)
        {
            List<Vec2> found = new List<Vec2>();
            foreach (Vec2 direction in ProbeWays)
            {
                if (DangerToward(myPos, mySurface, pose, mark, stairAhead, direction, heedDrops, beyond))
                {
                    found.Add(direction);
                }
            }

            return found;
        }

        /// <summary>
        /// Whether the probe at the margin from a point along a direction —
        /// beyond past it — is wet or past an open edge: walking there would drop off it,
        /// even onto a surface within a step of its feet beyond — a trench is an edge. One past a
        /// railing of the surface is safe; one through a gap is not, unless the mark is
        /// lined up for a shove through it — nor one into the sea, when the mark is climbing
        /// out of it there. On a stair whose way on is stairAhead, an open edge ahead of
        /// it is the stair's far end and its sides, and is no danger. Unless
        /// heedDrops, only a wet one is; unless HeedWater, only one past an edge.
        /// </summary>
        public bool DangerToward(
            Vec3 myPos,
            int mySurface,
            ShipPose pose,
            Dictionary<string, object>? mark,
            Vec2 stairAhead,
            Vec2 direction,
            bool heedDrops,
            double beyond = 0.0)
        {
            Vec3 probe = myPos + (new Vec3(direction.X, 0.0, direction.Y) * (Margin + beyond));
            if (HeedWater && _surfaces.Wet(probe, pose))
            {
                bool guarding = mark != null && (int)mark["climb"] > 0;
                return !(guarding && LinedUp(myPos, probe, mark));
            }

            return heedDrops
                && direction.Dot(stairAhead) <= 0.0
                && _surfaces.Drops(myPos, probe, _rules.StepHeight)
                && !_surfaces.Railed(myPos, probe, mySurface, _rules)
                && !LinedUp(myPos, probe, mark);
        }

        /// <summary>
        /// Whether any probe at a reach round a point is wet or past an edge,
        /// railed or not, even onto a deck beyond — a trench is an edge: the look further out
        /// that says whether the margin's probes are worth making until the next think. A
        /// railing counts — a step along it may bring a gap in it into the margin.
        /// </summary>
        public bool DangerWithin(Vec3 myPos, ShipPose pose, double reach)
        {
            foreach (Vec2 direction in ProbeWays)
            {
                Vec3 probe = myPos + (new Vec3(direction.X, 0.0, direction.Y) * reach);
                if (_surfaces.Wet(probe, pose) || _surfaces.Drops(myPos, probe, _rules.StepHeight))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether any probe at the margin round a point is wet.</summary>
        public bool WaterNear(Vec3 myPos, ShipPose pose)
        {
            foreach (Vec2 direction in ProbeWays)
            {
                if (_surfaces.Wet(myPos + (new Vec3(direction.X, 0.0, direction.Y) * Margin), pose))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// How far a walk from a point on a surface along a direction goes
        /// before it meets the water or a drop within a reach — a body's width at a
        /// time — or INF when it meets neither, or a wall stands before it, or, unless
        /// throughRailings, a railing of a surface it walked on does: a deck in pieces
        /// railed along its outer one's edge stops a walk from an inner one.
        /// </summary>
        public double EdgeToward(
            Vec3 from, int surface, Vec2 direction, double reach, ShipPose pose, bool throughRailings)
        {
            double stride = _rules.BodyRadius * 2.0;
            double feet = from.Y;
            List<int> walked = new List<int> { surface };
            for (int index = 1; index < SimMath.CeilToInt(reach / stride) + 1; index++)
            {
                double along = SimMath.Min(index * stride, reach);
                Vec3 at = from + (new Vec3(direction.X, 0.0, direction.Y) * along);
                at = at.WithY(feet);
                int under = _surfaces.Wet(at, pose) ? Core.Surfaces.None : _surfaces.Under(at, _rules.StepHeight);
                if (under != Core.Surfaces.None)
                {
                    feet = _surfaces.HeightAt(under, at);
                    if (!walked.Contains(under))
                    {
                        walked.Add(under);
                    }

                    continue;
                }

                if (_surfaces.Blocked(from, at, _rules.HeightAt(_surfaces, from), _rules.StepHeight)
                    || (!throughRailings && Railed(from, at, walked)))
                {
                    return double.PositiveInfinity;
                }

                return along;
            }

            return double.PositiveInfinity;
        }

        /// <summary>
        /// Whether a railing of any of some surfaces stands across the walk from
        /// a point to another.
        /// </summary>
        private bool Railed(Vec3 from, Vec3 to, List<int> surfaces)
        {
            foreach (int surface in surfaces)
            {
                if (_surfaces.Railed(from, to, surface, _rules))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// How high the feet of a walk from a point straight to another's x/z come,
        /// a step at a time: up a stair, its top is a deck to walk onto, not a wall. Where
        /// the walk leaves every surface, the height they had there.
        /// </summary>
        public double FeetAt(Vec3 from, Vec3 to)
        {
            Vec2 start = new Vec2(from.X, from.Z);
            Vec2 end = new Vec2(to.X, to.Z);
            int samples = SimMath.Max(1, SimMath.CeilToInt(start.DistanceTo(end) / _rules.StepHeight));
            double feet = from.Y;
            for (int index = 1; index < samples + 1; index++)
            {
                Vec2 at = start.Lerp(end, (double)index / samples);
                Vec3 point = new Vec3(at.X, feet, at.Y);
                int surface = _surfaces.Under(point, _rules.StepHeight);
                if (surface == Core.Surfaces.None)
                {
                    break;
                }

                feet = _surfaces.HeightAt(surface, point);
            }

            return feet;
        }

        /// <summary>
        /// Whether feet at a point would stand inside something that holds a body back
        /// — a stair's solid side, a deck's edge too high to step onto — as the sim asks it of
        /// a body on its feet, which ducks under what it can crawl under.
        /// </summary>
        public bool Walled(Vec3 point)
        {
            return _surfaces.AnyObstacle(
                point,
                _rules.BodyRadius * 0.1,
                _rules.BodyHeight,
                _rules.StepHeight,
                Core.Surfaces.None,
                _rules.CrawlHeight,
                _rules.BodyRadius);
        }

        /// <summary>
        /// A wish turned as little as it can, a probe direction at a time either way,
        /// so that the walk's next edge margin neither runs into a blocker or a stair's side
        /// nor, when keepTo lists surfaces, steps onto any surface but those or a
        /// platform of the zones keepZones; unturned when every way does.
        /// </summary>
        public Vec2 ClearHeading(Vec3 myPos, Vec2 wish, IReadOnlyList<int> keepTo, IReadOnlyList<int> keepZones)
        {
            if (wish == Vec2.Zero)
            {
                return wish;
            }

            foreach (int turn in Turns)
            {
                Vec2 heading = wish.Rotated(SimMath.Tau * turn / Probes);
                Vec3 ahead = myPos + (new Vec3(heading.X, 0.0, heading.Y) * _lookAhead);
                ahead = ahead.WithY(FeetAt(myPos, ahead));
                double height = _rules.HeightAt(_surfaces, myPos);
                if (_surfaces.Blocked(myPos, ahead, height, _rules.StepHeight))
                {
                    continue;
                }

                if (Walled(ahead) || Walled(myPos.Lerp(ahead, 0.5)))
                {
                    continue;
                }

                int onto = _surfaces.Under(ahead, _rules.StepHeight);
                if (keepTo.Count != 0
                    && onto != Core.Surfaces.None
                    && !Has(keepTo, onto)
                    && (_surfaces.IsRamp(onto) || !Has(keepZones, _walkGraph.ZoneAt(ahead, onto))))
                {
                    continue;
                }

                return heading;
            }

            return wish;
        }

        /// <summary>
        /// The share of her deck area under water under a pose: each platform by its
        /// area, under once the water stands over its middle — a small platform going under
        /// floods little of her: its walk graph's answer (WalkGraph.FloodedShare), worked out
        /// once per pose for every bot reading that graph.
        /// </summary>
        public double FloodedShare(ShipPose pose)
        {
            return _walkGraph.FloodedShare(pose);
        }

        /// <summary>
        /// Whether a mark stands between the bot and a probe — nearer the probe
        /// than the bot, inside the shove cone toward it.
        /// </summary>
        private bool LinedUp(Vec3 myPos, Vec3 probe, Dictionary<string, object>? mark)
        {
            if (mark == null || mark.ContainsKey(BotView.Remembered))
            {
                return false;
            }

            Vec3 markPos = (Vec3)mark["pos"];
            Vec2 towardProbe = new Vec2(probe.X - myPos.X, probe.Z - myPos.Z);
            Vec2 towardMark = new Vec2(markPos.X - myPos.X, markPos.Z - myPos.Z);
            return markPos.DistanceTo(probe) < Margin
                && SimMath.Abs(towardProbe.AngleTo(towardMark)) <= SimMath.DegToRad(_rules.ShoveConeDeg);
        }

        private static bool Has(IReadOnlyList<int> among, int wanted)
        {
            for (int index = 0; index < among.Count; index++)
            {
                if (among[index] == wanted)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
