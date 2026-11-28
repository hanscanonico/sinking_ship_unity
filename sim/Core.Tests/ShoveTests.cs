using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_shove.gd, test for test. Where a body is
    /// stood (At) is a Godot Vector3 there, and held here as one holds it.
    /// </summary>
    public class ShoveTests
    {
        private static InputFrame Shove(int seat, double lookDeg = double.NaN)
        {
            return Sims.Frame(seat, Vec2.Zero, InputFrame.Shove, lookDeg);
        }

        /// <summary>
        /// Seat 0 at the origin facing the bow, seat 1 at a point; seat 0 shoves and the
        /// shove's active window runs out.
        /// </summary>
        private static MatchSim ShoveAt(Vec3 targetPos)
        {
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, targetPos, 180.0);
            Sims.Step(sim, Shove(0));
            Sims.Step(sim, Sims.Frame(0), 5);
            return sim;
        }

        /// <summary>Where a body stands at a gap beyond both bodies' edges, an angle off seat 0's facing.</summary>
        private static Vec3 At(double gap, double angleDeg)
        {
            BrawlRules rules = TestData.Rules();
            Vec2 along = (Vec2.FromAngle(SimMath.DegToRad(angleDeg)).Held() * ((rules.BodyRadius * 2.0) + gap)).Held();
            return new Vec3(along.X, 0.0, along.Y);
        }

        [Test]
        public void ShoveGoesWhereYouLook()
        {
            // The body stands to starboard of the shover, which looks at it or away from it
            // while walking every which way: the look, not the walk, aims the shove.
            Vec2[] moves = { Vec2.Zero, new Vec2(1.0, 0.0), new Vec2(-1.0, 0.0), new Vec2(0.0, -1.0), new Vec2(0.0, 1.0) };
            foreach (Vec2 move in moves)
            {
                foreach (double lookDeg in new[] { 90.0, -90.0 })
                {
                    MatchSim sim = Sims.Sim(2);
                    Sims.Place(sim, 0, Vec3.Zero, 0.0);
                    Sims.Place(sim, 1, At(0.2, 90.0));
                    Sims.Step(sim, Sims.Frames(Sims.Frame(0, move * 0.3, InputFrame.Shove, lookDeg), Sims.Frame(1)));
                    Sims.Step(sim, Sims.Frame(0, move * 0.3, 0, lookDeg), 5);
                    bool hit = sim.State.Seats[1].IsStaggered();
                    if (lookDeg > 0.0)
                    {
                        Assert.That(hit, Is.True, "dead ahead of the look, walking " + move);
                    }
                    else
                    {
                        Assert.That(hit, Is.False, "behind the look, walking " + move);
                    }
                }
            }
        }

        [Test]
        public void LookTurnsAnyAmountInOneTick()
        {
            foreach (double lookDeg in new[] { 179.0, -120.0, 90.0, 0.5, -179.9 })
            {
                MatchSim turning = Sims.Sim(1);
                Sims.Place(turning, 0, Vec3.Zero, 0.0);
                int look = InputFrame.QuantizeYaw(SimMath.DegToRad(lookDeg));
                Sims.Step(turning, Sims.Frame(0, new Vec2(1.0, 0.0), 0, lookDeg));
                Assert.That(turning.State.Seats[0].Facing, Is.EqualTo(InputFrame.YawAngle(look)), lookDeg + "° at once");
            }

            // Mid-shove too: the view is free, the shove keeps the facing it started with.
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, At(0.2, 0.0));
            Sims.Step(sim, Shove(0));
            Sims.Step(sim, Sims.Frame(0), 3);
            Assert.That(sim.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Active));
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, 0, 180.0));
            // Godot's angle_difference, written out: the sim has no call for it.
            double apart = SimMath.Pi - sim.State.Seats[0].Facing;
            double behind = apart - (SimMath.Tau * System.Math.Floor((apart + SimMath.Pi) / SimMath.Tau));
            Assert.That(behind, Is.EqualTo(0.0).Within(0.0001), "looked behind in one tick");
            Assert.That(sim.State.Seats[0].ShoveFacing, Is.EqualTo(0.0).Within(0.0001), "the shove stays aimed");
            Assert.That(sim.State.Seats[1].IsStaggered(), Is.True);
        }

        [Test]
        public void WouldHitMatchesTheResolvedShove()
        {
            BrawlRules rules = TestData.Rules();
            HashSet<bool> answers = new HashSet<bool>();
            foreach (double lookDeg in new[] { 0.0, 90.0, -150.0 })
            {
                foreach (double offDeg in new[] { 0.0, 20.0, -29.0, 35.0, 39.0, -41.0, 60.0, 180.0 })
                {
                    foreach (double gap in new[] { 0.1, rules.ShoveReach - 0.05, rules.ShoveReach + 0.05 })
                    {
                        MatchSim sim = Sims.Sim(2);
                        Sims.Place(sim, 0, Vec3.Zero, lookDeg);
                        Sims.Place(sim, 1, At(gap, lookDeg + offDeg));
                        bool asked = ShoveResolver.WouldHit(sim.Snapshot(), 0, rules, sim.Surfaces);
                        Sims.Step(sim, Sims.Frames(Shove(0, lookDeg), Sims.Frame(1)));
                        Sims.Step(sim, Sims.Frame(0), 5);
                        bool landed = sim.State.Seats[1].IsStaggered();
                        Assert.That(asked, Is.EqualTo(landed), "look " + lookDeg + "°, " + offDeg + "° off, gap " + gap);
                        answers.Add(asked);
                    }
                }
            }

            Assert.That(answers.Count, Is.EqualTo(2), "both answers came up");

            // Nobody to hit, or a shover already out: no.
            MatchSim alone = Sims.Sim(1);
            Assert.That(ShoveResolver.WouldHit(alone.Snapshot(), 0, rules, alone.Surfaces), Is.False);
        }

        [Test]
        public void WindupActiveRecoveryTickCounts()
        {
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            List<int> phases = new List<int>();
            Sims.Step(sim, Shove(0));
            phases.Add((int)sim.State.Seats[0].Action);
            for (int tick = 0; tick < 20; tick++)
            {
                Sims.Step(sim, Sims.Frame(0));
                phases.Add((int)sim.State.Seats[0].Action);
            }

            Assert.That(phases.FindAll(phase => phase == (int)PlayerState.PlayerAction.Windup).Count, Is.EqualTo(3));
            Assert.That(phases.FindAll(phase => phase == (int)PlayerState.PlayerAction.Active).Count, Is.EqualTo(3));
            Assert.That(phases.FindAll(phase => phase == (int)PlayerState.PlayerAction.Recovery).Count, Is.EqualTo(8));
            Assert.That(phases.GetRange(0, 14), Is.EqualTo(new List<int> { 1, 1, 1, 2, 2, 2, 3, 3, 3, 3, 3, 3, 3, 3 }));
            Assert.That(phases[14], Is.EqualTo((int)PlayerState.PlayerAction.Idle));
        }

        [Test]
        public void HitNeedsReachAndCone()
        {
            double reach = TestData.Rules().ShoveReach;
            Assert.That(ShoveAt(At(reach - 0.1, 0.0)).State.Seats[1].IsStaggered(), Is.True, "in reach");
            Assert.That(ShoveAt(At(reach + 0.1, 0.0)).State.Seats[1].IsStaggered(), Is.False, "too far");
            Assert.That(ShoveAt(At(0.3, 35.0)).State.Seats[1].IsStaggered(), Is.True, "inside the cone");
            Assert.That(ShoveAt(At(0.3, 50.0)).State.Seats[1].IsStaggered(), Is.False, "outside the cone");
            Assert.That(ShoveAt(At(0.3, 180.0)).State.Seats[1].IsStaggered(), Is.False, "behind");
        }

        [Test]
        public void KnockbackFollowsShoveDirection()
        {
            BrawlRules rules = TestData.Rules();

            // 35° off the shover's facing: outside autoaim, inside the cone, so the facing
            // the shove started with — not the line between the bodies — is where it sends.
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, At(0.3, 35.0), 180.0);
            Sims.Step(sim, Shove(0), 3);
            Assert.That(sim.State.Seats[1].IsStaggered(), Is.False, "nothing lands during the windup");
            Sims.Step(sim, Sims.Frame(0));
            PlayerState target = sim.State.Seats[1];
            Assert.That(target.IsStaggered(), Is.True);
            Assert.That(target.LastHitBy, Is.EqualTo(0));
            Vec2 sent = Sims.Sent(target);
            Assert.That(sent.Length(), Is.EqualTo(rules.Knockback).Within(0.0001));
            Assert.That(sent.Angle(), Is.EqualTo(0.0).Within(0.0001), "along the shover's facing");
            PlayerState shover = sim.State.Seats[0];
            Assert.That(Sims.Sent(shover).X, Is.EqualTo(-rules.Recoil).Within(0.0001), "the shover rocks back");

            // A body that is still staggered when the shove lands takes more.
            MatchSim combo = Sims.Sim(2);
            Sims.Place(combo, 0, Vec3.Zero, 0.0);
            Sims.Place(combo, 1, At(0.3, 0.0), 180.0);
            combo.State.Seats[1].StaggerTicks = 20;
            Sims.Step(combo, Shove(0));
            Sims.Step(combo, Sims.Frame(0), 3);
            Vec2 again = Sims.Sent(combo.State.Seats[1]);
            Assert.That(again.Length(), Is.EqualTo(rules.Knockback * rules.RestaggerMult).Within(0.0001));
        }

        [Test]
        public void SimultaneousShovesBothLand()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, new Vec3(-0.6, 0.0, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(0.6, 0.0, 0.0), 180.0);
            Sims.Step(sim, Sims.Frames(Shove(0), Shove(1)));
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Sims.Frame(1)), 3);
            PlayerState west = sim.State.Seats[0];
            PlayerState east = sim.State.Seats[1];
            Assert.That(west.IsStaggered() && east.IsStaggered(), Is.True, "both land");
            Assert.That(west.LastHitBy, Is.EqualTo(1));
            Assert.That(east.LastHitBy, Is.EqualTo(0));
            Assert.That(new[] { west.Shoves, east.Shoves }, Is.EqualTo(new[] { 1, 1 }), "each counts the shove it landed");
            Assert.That(Sims.Sent(west).X, Is.EqualTo(-(rules.Knockback + rules.Recoil)).Within(0.0001));
            Assert.That(Sims.Sent(east).X, Is.EqualTo(rules.Knockback + rules.Recoil).Within(0.0001));
        }

        [Test]
        public void StaggeredSeatCannotShove()
        {
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, At(0.3, 0.0), 180.0);
            sim.State.Seats[0].StaggerTicks = 6;
            Sims.Step(sim, Shove(0));
            Assert.That(sim.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "the press is ignored");
            Sims.Step(sim, Shove(0), 10);
            Assert.That(sim.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Idle), "and holding is no press");
            Assert.That(sim.State.Seats[1].IsStaggered(), Is.False);

            // Shoved mid-windup, the shove is lost.
            MatchSim duel = Sims.Sim(2);
            Sims.Place(duel, 0, Vec3.Zero, 0.0);
            Sims.Place(duel, 1, At(0.3, 0.0), 180.0);
            Sims.Step(duel, Sims.Frames(Shove(1)));
            Sims.Step(duel, Sims.Frames(Shove(0), Sims.Frame(1)), 3);
            Assert.That(duel.State.Seats[0].IsStaggered(), Is.True);
            Assert.That(duel.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Idle));
            Sims.Step(duel, Sims.Frame(0), 3);
            Assert.That(duel.State.Seats[1].IsStaggered(), Is.False, "the cancelled shove never lands");
        }

        [Test]
        public void ResolverReadsCandidatesNotLiveSeats()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3(10.0, 0.0, 0.0), 180.0);
            ShoveResolver.Attempt attempt = new ShoveResolver.Attempt(0, Vec3.Zero, rules.BodyRadius, new Vec2(1.0, 0.0));
            List<ShoveResolver.Attempt> attempts = new List<ShoveResolver.Attempt> { attempt };

            // Seat 1 is 10 m away in the sim; the candidate says where it was — in reach.
            ShoveResolver.Candidate rewound = new ShoveResolver.Candidate(1, At(0.2, 0.0), rules.BodyRadius, rules.BodyHeight);
            List<ShoveResolver.Candidate> candidates = new List<ShoveResolver.Candidate> { rewound };
            List<ShoveResolver.Hit> hits = ShoveResolver.Resolve(
                attempts, candidates, rules.ShoveReach, rules.ShoveConeDeg, sim.Surfaces, rules.StepHeight);
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].Shover, Is.EqualTo(0));
            Assert.That(hits[0].Target, Is.EqualTo(1));
            Assert.That(hits[0].Direction, Is.EqualTo(new Vec2(1.0, 0.0)));

            // And the other way round: a live seat in reach that is not a candidate is not hit.
            Sims.Place(sim, 1, At(0.2, 0.0), 180.0);
            ShoveResolver.Candidate elsewhere = new ShoveResolver.Candidate(
                1, new Vec3(10.0, 0.0, 0.0), rules.BodyRadius, rules.BodyHeight);
            candidates = new List<ShoveResolver.Candidate> { elsewhere };
            hits = ShoveResolver.Resolve(
                attempts, candidates, rules.ShoveReach, rules.ShoveConeDeg, sim.Surfaces, rules.StepHeight);
            Assert.That(hits, Is.Empty);
        }

        /// <summary>
        /// Seat 0 shoves seat 1, standing in its reach facing it and winding up a shove of its
        /// own, last staggered so many seconds ago — that stagger run out — and last hit so
        /// many seconds ago (by default then). Returns the sim once seat 0's shove landed.
        /// </summary>
        private static MatchSim ShovedAgain(double since, double hit = double.NaN)
        {
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, At(0.3, 0.0), 180.0);
            Sims.Step(sim, 2 * Ticks.Rate);
            PlayerState cornered = sim.State.Seats[1];
            cornered.LastHitBy = 0;
            cornered.StaggeredAt = sim.State.Tick - Ticks.FromSeconds(since);
            cornered.LastHitAt = sim.State.Tick - Ticks.FromSeconds(double.IsNaN(hit) ? since : hit);
            Sims.Step(sim, Shove(0));
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Shove(1)));
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Sims.Frame(1)), 2);
            return sim;
        }

        /// <summary>
        /// A body shoved again soon after its stagger has run out is pushed, not staggered
        /// (#776): backed into a corner, it gets the moment to shove back that a stagger after
        /// every shove would never give it. Once stagger_guard has passed, a shove staggers again.
        /// </summary>
        [Test]
        public void AShoveSoonAfterAStaggerPushesButDoesNotStagger()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim guarded = ShovedAgain(rules.Stagger + 0.1);
            PlayerState cornered = guarded.State.Seats[1];
            Assert.That(Sims.Sent(cornered).Length(), Is.GreaterThan(0.0), "the shove still pushes it");
            Assert.That(cornered.IsStaggered(), Is.False, "but it keeps its feet");
            Assert.That(cornered.Action, Is.Not.EqualTo(PlayerState.PlayerAction.Idle), "and its own shove comes on");
            Sims.Step(guarded, Sims.Frames(Sims.Frame(0), Sims.Frame(1)), 6);
            Assert.That(guarded.State.Seats[0].LastHitBy, Is.EqualTo(1), "to land on the one that cornered it");
            MatchSim later = ShovedAgain(rules.StaggerGuard + 0.1);
            Assert.That(later.State.Seats[1].IsStaggered(), Is.True, "past stagger_guard a shove staggers");
            Assert.That(later.State.Seats[1].Action, Is.EqualTo(PlayerState.PlayerAction.Idle));

            // The guard runs from the stagger, not from the pushes since: hit again and again under
            // a second apart, a body is staggered once more as soon as the guard has run out.
            MatchSim pushed = ShovedAgain(rules.StaggerGuard + 0.1, 0.5);
            Assert.That(pushed.State.Seats[1].IsStaggered(), Is.True, "pushes in the guard do not renew it");
        }

        /// <summary>
        /// A body never staggered — its last hit a braced one, or a crate's nudge — has no guard
        /// to keep its feet with: the next shove staggers it (#776).
        /// </summary>
        [Test]
        public void AHitThatDidNotStaggerGivesNoGuard()
        {
            MatchSim fresh = Sims.Sim(2);
            Sims.Place(fresh, 0, Vec3.Zero, 0.0);
            Sims.Place(fresh, 1, At(0.3, 0.0), 180.0);
            Sims.Step(fresh, 2 * Ticks.Rate);
            PlayerState nudged = fresh.State.Seats[1];
            nudged.LastHitAt = fresh.State.Tick - Ticks.FromSeconds(0.3);
            Sims.Step(fresh, Shove(0));
            Sims.Step(fresh, Sims.Frame(0), 3);
            Assert.That(nudged.IsStaggered(), Is.True, "hit 0.3 s ago, never staggered: this shove staggers");
        }
    }
}
