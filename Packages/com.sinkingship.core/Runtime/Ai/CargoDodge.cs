using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// The way out of the path of a crate a bot sees sliding at it (SH10) — a solid prop:
    /// any other cannot run into it (#273), and a harmless one only nudges it — for one bot's
    /// profile: square to the path of the nearest one coming at it — ahead of it, no
    /// farther than it slides in the bot's reaction and stopping time plus the edge margin,
    /// and passing within a body's radius and the edge margin of the bot — toward the side
    /// of the path the bot stands on. Crates are seen as old as the rest of the view and
    /// carried on by their speed as the bot carries itself and, on a deck the pose tilts
    /// past a crate's grip, by the pull downhill: one seen still as the deck swings is
    /// coming too. A crate behind a wall from the bot is not coming at it: a bot stepping
    /// aside from one, into the wall, stood there for minutes (the Rust game's ADR 0059). It
    /// knows nothing of edges: the brain keeps them after it. Nothing here remembers a tick,
    /// and nothing here rolls the bot's stream.
    /// </summary>
    public sealed class CargoDodge
    {
        private readonly BotProfile _profile;
        private readonly BrawlRules _rules;

        /// <summary>
        /// The layout's cargo: each crate's grip, against the deck's slope; and the crates worth
        /// stepping out of the way of, by index.
        /// </summary>
        private readonly List<ShipProp> _cargo;
        private readonly List<int> _dodged = new List<int>();

        public CargoDodge(BotProfile profile, BrawlRules rules, List<ShipProp> cargo)
        {
            _profile = profile;
            _rules = rules;
            _cargo = cargo;
            for (int index = 0; index < cargo.Count; index++)
            {
                PropKind kind = cargo[index].PropKind()!;
                if (kind.Solid && !kind.Harmless)
                {
                    _dodged.Add(index);
                }
            }
        }

        /// <summary>
        /// The unit walk out of the path of the nearest crate in a snapshot coming at a bot
        /// reckoned at a point, under a pose, on its surfaces; zero for none, and always for a
        /// tier that does not dodge cargo.
        /// </summary>
        public Vec2 WayOut(Dictionary<string, object> seen, Vec3 nowPos, ShipPose pose, Surfaces surfaces)
        {
            if (!_profile.DodgesCargo)
            {
                return Vec2.Zero;
            }

            double reactionS = _profile.ReactionTicks * Ticks.SecondsPerTick;
            double leadS = reactionS + (_rules.WalkSpeed / _rules.GroundFriction);
            double clearance = _rules.BodyRadius + _profile.EdgeMarginM;
            Vec3 gravity = pose.ShipGravity(_rules.Gravity);
            Vec2 pull = new Vec2(gravity.X, gravity.Z) * reactionS;
            double slope = pose.SlopeDeg();
            Vec2 dodge = Vec2.Zero;
            double nearest = double.PositiveInfinity;
            List<Dictionary<string, object>> entries = (List<Dictionary<string, object>>)seen["props"];
            foreach (int index in _dodged)
            {
                Dictionary<string, object> entry = entries[index];
                if ((int)entry["state"] == (int)PropState.PropBody.Lost)
                {
                    continue;
                }

                Vec3 vel = (Vec3)entry["vel"];
                Vec2 path = new Vec2(vel.X, vel.Z);
                if ((int)entry["state"] == (int)PropState.PropBody.Grounded
                    && slope > _cargo[(int)entry["prop"]].GripAngleDeg)
                {
                    path += pull;
                }

                Vec3 pos = (Vec3)entry["pos"];
                if (path == Vec2.Zero || SimMath.Abs(pos.Y - nowPos.Y) >= _rules.BodyHeight)
                {
                    continue;
                }

                Vec3 now = pos + (new Vec3(path.X, 0.0, path.Y) * reactionS);
                Vec2 offset = new Vec2(nowPos.X - now.X, nowPos.Z - now.Z);
                Vec2 way = path.Normalized();
                double ahead = offset.Dot(way);
                Vec2 aside = offset - (way * ahead);
                if (ahead <= 0.0 || ahead > (path.Length() * leadS) + _profile.EdgeMarginM)
                {
                    continue;
                }

                if (aside.Length() >= clearance || ahead >= nearest)
                {
                    continue;
                }

                // Behind a wall from the bot, at a body's middle, it slides into the wall.
                Vec3 middle = new Vec3(0.0, _rules.BodyHeight * 0.5, 0.0);
                if (!surfaces.LineOfSight(pos + middle, nowPos + middle, pose))
                {
                    continue;
                }

                nearest = ahead;
                dodge = aside != Vec2.Zero ? aside.Normalized() : way.Orthogonal();
            }

            return dodge;
        }
    }
}
