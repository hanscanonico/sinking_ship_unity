using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// Where a bot stands now (D10): its view shows it as it was reaction_ticks ago, so it
    /// reckons on from there — by the velocity it was seen at, or, on its feet and free to
    /// walk, by the walks it has sent since, which it knows: what it pressed and has yet to see
    /// itself do, stepped at full pace or as its feet take them. Asked of the footing and the
    /// Surfaces of the floors it stands on (StandOn); nothing here rolls the bot's stream.
    /// </summary>
    public sealed class BotReckoning
    {
        private readonly BrawlRules _rules;
        private readonly int _reactionTicks;
        private BotFooting _footing = null!;
        private Surfaces _surfaces = null!;

        /// <summary>
        /// The walks it has sent and the ticks it sent them on, for as long as its view lags:
        /// what it pressed and has yet to see itself do. A tick of -1 is none.
        /// </summary>
        private readonly Vec2[] _sentMoves;
        private readonly int[] _sentTicks;

        /// <summary>
        /// The railings that hold it at a tick it steps (Walked), found into this list tick
        /// after tick: read before the next is asked.
        /// </summary>
        private readonly List<Surfaces.Contact> _held = new List<Surfaces.Contact>();

        public BotReckoning(BotProfile profile, BrawlRules rules)
        {
            _rules = rules;
            _reactionTicks = profile.ReactionTicks;
            _sentMoves = new Vec2[SimMath.Max(profile.ReactionTicks, 1)];
            _sentTicks = new int[_sentMoves.Length];
            for (int index = 0; index < _sentTicks.Length; index++)
            {
                _sentTicks[index] = -1;
            }
        }

        /// <summary>It stands on floors a footing reads, and their surfaces, from now.</summary>
        public void StandOn(BotFooting footing, Surfaces surfaces)
        {
            _footing = footing;
            _surfaces = surfaces;
        }

        /// <summary>Keeps the walk a frame sends, on its tick: one it has yet to see itself make.</summary>
        public void Sent(InputFrame frame)
        {
            _sentMoves[frame.Tick % _sentMoves.Length] = frame.MoveVector();
            _sentTicks[frame.Tick % _sentTicks.Length] = frame.Tick;
        }

        /// <summary>
        /// Where the bot stands now, from where its view shows it: carried on by the
        /// velocity it was seen at. Its feet have risen or sunk with the walk, up a stair or onto
        /// the next deck.
        /// </summary>
        public Vec3 Reckon(Dictionary<string, object> me)
        {
            Vec3 seenPos = (Vec3)me["pos"];
            Vec3 myVel = (Vec3)me["vel"];
            double reactionS = _reactionTicks * Ticks.SecondsPerTick;
            Vec3 nowPos = seenPos + (new Vec3(myVel.X, 0.0, myVel.Z) * reactionS);
            if ((int)me["surface"] != Surfaces.None)
            {
                nowPos = nowPos.WithY(_footing.FeetAt(seenPos, nowPos));
            }

            return nowPos;
        }

        /// <summary>
        /// Where the bot stands now — on its feet and free to walk — by the walks it has sent
        /// since its view's tick, each taken at full pace on the tick it was sent: it
        /// knows what it pressed, so a turn since is no surprise to it. Its body is held by every
        /// railing it meets on the way, as BySteps holds it (#589); position only. Otherwise, or
        /// where a wall stands across the walk, where it reckoned by its seen velocity.
        /// </summary>
        public Vec3 ByWalks(Dictionary<string, object> me, int seenTick, Vec3 reckoned)
        {
            return Stepped(me, seenTick, reckoned, false);
        }

        /// <summary>
        /// As ByWalks, but stepped as its feet take the walks, tick by tick: from the velocity it
        /// was seen at, toward each walk by ground_accel, or slowing by ground_friction with none
        /// pressed — a turn or a stop since is no surprise to it, nor the ticks its feet take to
        /// make it — its body held by every railing it meets on the way as the sim holds one on its
        /// feet (Surfaces.RailContacts), walking there from where the tick before left it — on the
        /// side it came from, whatever floor it stepped from (#592): pushed back out, losing the
        /// speed into it, it slides along the railing, round its end only once its body is past it
        /// (#557). Otherwise, or where a wall stands across the walk, where it reckoned by its
        /// seen velocity.
        /// </summary>
        public Vec3 BySteps(Dictionary<string, object> me, int seenTick, Vec3 reckoned)
        {
            return Stepped(me, seenTick, reckoned, true);
        }

        /// <summary>
        /// Where the walks sent since a tick take a seat, tick by tick, its body held
        /// by every railing it meets: by its feet's velocity, eased toward each walk when
        /// eased (BySteps), else at each walk's full pace (ByWalks).
        /// </summary>
        private Vec3 Stepped(Dictionary<string, object> me, int seenTick, Vec3 reckoned, bool eased)
        {
            if (!Walking(me))
            {
                return reckoned;
            }

            Vec3 seenPos = (Vec3)me["pos"];
            Vec3 seenVel = (Vec3)me["vel"];
            double height = _rules.HeightAt(_surfaces, seenPos);
            double pace = Pace(height);
            int surface = (int)me["surface"];
            Vec3 at = Walked(seenPos, seenVel, surface, seenTick, pace, eased);
            if (_surfaces.Blocked(seenPos, at, height, _rules.StepHeight))
            {
                return reckoned;
            }

            return at;
        }

        /// <summary>
        /// Where the walks sent since a tick take a body seen at a point going
        /// a velocity on a surface, at a pace, as Stepped steps them.
        /// </summary>
        private Vec3 Walked(Vec3 seenPos, Vec3 seenVel, int surface, int seenTick, double pace, bool eased)
        {
            double dt = Ticks.SecondsPerTick;
            Vec2 vel = new Vec2(seenVel.X, seenVel.Z);
            Vec3 at = seenPos;
            for (int tick = seenTick; tick < seenTick + _sentTicks.Length; tick++)
            {
                int index = tick % _sentTicks.Length;
                if (_sentTicks[index] != tick)
                {
                    break;
                }

                Vec2 wish = _sentMoves[index] * pace;
                if (eased)
                {
                    double rate = wish != Vec2.Zero ? _rules.GroundAccel * OwnPace() : _rules.GroundFriction;
                    vel = vel.MoveToward(wish, rate * dt);
                }
                else
                {
                    vel = wish;
                }

                Vec2 came = new Vec2(at.X, at.Z);
                at += new Vec3(vel.X, 0.0, vel.Y) * dt;
                double radius = _rules.BodyRadius;
                double railing = _rules.RailingHeight;
                foreach (Surfaces.Contact held in _surfaces.RailContacts(
                    at, radius, surface, _rules.StepHeight, railing, came, _held))
                {
                    at += new Vec3(held.Normal.X, 0.0, held.Normal.Y) * held.Depth;
                    vel += held.Normal * SimMath.Max(-vel.Dot(held.Normal), 0.0);
                }

                int under = _surfaces.Under(at, _rules.StepHeight);
                if (under != Surfaces.None)
                {
                    surface = under;
                    at = at.WithY(_surfaces.HeightAt(under, at));
                }
            }

            return at;
        }

        /// <summary>
        /// Whether a seat stands on its feet, free to walk: neither in the air, the sea nor a
        /// stagger or a hitstop.
        /// </summary>
        private bool Walking(Dictionary<string, object> me)
        {
            return (int)me["state"] == (int)PlayerState.PlayerBody.Grounded
                && (int)me["stagger"] == 0
                && (int)me["hitstop"] == 0;
        }

        /// <summary>
        /// How fast a body walks where its headroom is a height: crawling under a low one; both at
        /// its own pace.
        /// </summary>
        private double Pace(double height)
        {
            return (height >= _rules.BodyHeight ? _rules.WalkSpeed : _rules.CrawlSpeed) * OwnPace();
        }

        /// <summary>Its paces' multiple by its own rules (SeatRules.Pace: Sprint; the Rust game's ADR 0111).</summary>
        private double OwnPace()
        {
            return _footing != null && _footing.SeatRules != null ? _footing.SeatRules.Pace : 1.0;
        }
    }
}
