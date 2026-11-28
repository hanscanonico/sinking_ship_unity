using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot on the stair its route runs along (D10): onto, up or down one no wider than its
    /// profile's narrow_stair_m it walks the stair's middle, along it, and keeps off its open
    /// sides by that alone — on a ladder a body's width wide the edge margin's probes find a
    /// drop on every side and turn it any way at all, off the side among them (#447). Asked of
    /// the Surfaces and the walk graph of the floors it stands on; nothing here rolls the
    /// bot's stream.
    /// </summary>
    public sealed class BotStair
    {
        /// <summary>
        /// How long a walk short of a stair's end a bot turning onto it follows its route from
        /// where its own walks have stepped it (Nears): a second's, room enough to turn and the
        /// lag of its view several times over.
        /// </summary>
        public const double TurningS = 1.0;

        private readonly Surfaces _surfaces;
        private readonly WalkGraph _walkGraph;
        private readonly BrawlRules _rules;
        private readonly double _narrow;

        public BotStair(WalkGraph walkGraph, BrawlRules rules, BotProfile profile)
        {
            _walkGraph = walkGraph;
            _surfaces = walkGraph.Surfaces();
            _rules = rules;
            _narrow = profile.NarrowStairM;
        }

        /// <summary>
        /// The walk onto and along a leg's stair from a point, a unit vector, when the leg
        /// runs along a stair no wider than narrow_stair_m; else zero. Seen on the stair,
        /// seenSurface, or reckoned on it, along it, closing on its middle over the next
        /// two bodies' widths of it. Beside its near end, a body's width onto it, straight: a
        /// stair's side is a step up there, and a narrow stair's foot may be crowded — a capstan
        /// before the docking bridge's — so that a body steps onto it only from beside it.
        /// </summary>
        public Vec2 Heading(WalkGraph.Portal leg, int seenSurface, Vec3 at)
        {
            if (leg.Ramp == WalkGraph.None || leg.HalfWidth * 2.0 > _narrow)
            {
                return Vec2.Zero;
            }

            double radius = _rules.BodyRadius;
            Vec2 offset = new Vec2(at.X - leg.Entry.X, at.Z - leg.Entry.Z);
            double ahead = offset.Dot(leg.Along);
            int stair = _surfaces.RampSurface(leg.Ramp);
            if (seenSurface == stair || _surfaces.Under(at, _rules.StepHeight) == stair)
            {
                Vec2 aside = offset - (leg.Along * ahead);
                return ((leg.Along * radius * 4.0) - aside).Normalized();
            }

            Vec2 onto = (leg.Along * radius) - offset;
            if (ahead >= -radius && onto.Length() <= leg.HalfWidth + (radius * 2.0))
            {
                return onto.Normalized();
            }

            return Vec2.Zero;
        }

        /// <summary>
        /// Whether a point stands within TurningS's walk of the near end of a leg's
        /// stair, where a bot turns onto it: there its view, a lag behind, still shows the walk
        /// it turned from, and it follows the route from where its own walks have stepped it
        /// (BotReckoning.BySteps) — past its railing's end, short of the berth that stops it.
        /// </summary>
        public bool Nears(WalkGraph.Portal leg, Vec3 at)
        {
            if (leg.Ramp == WalkGraph.None)
            {
                return false;
            }

            double off = new Vec2(at.X - leg.Entry.X, at.Z - leg.Entry.Z).Length();
            return off <= _rules.WalkSpeed * TurningS;
        }

        /// <summary>
        /// Whether a point stands at the head of a leg's stair — or its foot, the way the
        /// leg runs — within its width and no more than a body's width short of its end: where the
        /// walk graph reads the zone the leg leaves from (WalkGraph.EndZone). The floor there
        /// may be laid in another room, or between rooms, but a body there is at the stair, and
        /// turns onto it.
        /// </summary>
        public bool AtHead(WalkGraph.Portal leg, Vec3 at)
        {
            if (leg.Ramp == WalkGraph.None)
            {
                return false;
            }

            Vec2 offset = new Vec2(at.X - leg.Entry.X, at.Z - leg.Entry.Z);
            double ahead = offset.Dot(leg.Along);
            double lead = _rules.BodyRadius * 2.0;
            return ahead <= 0.0 && ahead >= -lead && SimMath.Abs(offset.Cross(leg.Along)) <= leg.HalfWidth;
        }

        /// <summary>
        /// Whether legs are down to one, down a stair, and a point stands on that stair
        /// within a step of the floor at its foot: there the bot is in the zone the stair leads to
        /// (WalkGraph.ZoneAt), the stair's sides a step up off that floor, and it steps off straight
        /// for what it goes to take in that zone. Beside the foot, that is back across the foot it
        /// would otherwise come on down past: on to the leg's end, and round, with its view a lag
        /// behind (#562). Up a stair, its sides drop away at its head: it goes on through the head.
        /// </summary>
        public bool Through(List<WalkGraph.Portal> legs, Vec3 at)
        {
            if (legs.Count != 1 || legs[0].Ramp == WalkGraph.None || legs[0].Exit.Y >= legs[0].Entry.Y)
            {
                return false;
            }

            if (_surfaces.Under(at, _rules.StepHeight) != _surfaces.RampSurface(legs[0].Ramp))
            {
                return false;
            }

            return SimMath.Abs(at.Y - legs[0].Exit.Y) <= _rules.StepHeight;
        }

        /// <summary>
        /// The way along the stair the bot stands on — seen there, mySurface, and still
        /// there at a point — when legs run down it off a deck giving way under
        /// a pose, else zero: fleeing, the stair's far end is the way off, not an edge to
        /// back away from.
        /// </summary>
        public Vec2 Ahead(List<WalkGraph.Portal> legs, int mySurface, Vec3 myPos, ShipPose pose)
        {
            if (legs.Count == 0
                || legs[0].Ramp == WalkGraph.None
                || mySurface != _surfaces.RampSurface(legs[0].Ramp)
                || _surfaces.Under(myPos, _rules.StepHeight) != mySurface
                || !_walkGraph.Doomed(legs[0].FromZone, pose))
            {
                return Vec2.Zero;
            }

            return legs[0].Along;
        }
    }
}
