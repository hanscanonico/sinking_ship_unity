using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>Ported from the Godot tests/unit/core/test_movement.gd, test for test.</summary>
    public class MovementTests
    {
        private static double PlanarSpeed(PlayerState player)
        {
            return new Vec2(player.Vel.X, player.Vel.Z).Length();
        }

        [Test]
        public void AcceleratesToWalkSpeed()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            InputFrame walk = Sims.Frame(0, new Vec2(1.0, 0.0));
            int toFull = SimMath.CeilToInt(rules.WalkSpeed / (rules.GroundAccel * Ticks.SecondsPerTick));
            double previous = 0.0;
            for (int tick = 0; tick < toFull - 1; tick++)
            {
                Sims.Step(sim, walk);
                double speed = PlanarSpeed(sim.State.Seats[0]);
                Assert.That(speed, Is.GreaterThan(previous), "still speeding up");
                Assert.That(speed, Is.LessThan(rules.WalkSpeed));
                previous = speed;
            }

            Sims.Step(sim, walk, 10);
            Assert.That(PlanarSpeed(sim.State.Seats[0]), Is.EqualTo(rules.WalkSpeed).Within(0.0001));
            Assert.That(sim.State.Seats[0].Pos.X, Is.GreaterThan(0.0), "toward the bow");
        }

        [Test]
        public void StopsUnderFriction()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            Sims.Step(sim, Sims.Frame(0, new Vec2(0.0, 1.0)), 15);
            Assert.That(PlanarSpeed(sim.State.Seats[0]), Is.EqualTo(rules.WalkSpeed).Within(0.0001));
            int toRest = SimMath.CeilToInt(rules.WalkSpeed / (rules.GroundFriction * Ticks.SecondsPerTick));
            Sims.Step(sim, Sims.Frame(0), toRest - 1);
            Assert.That(PlanarSpeed(sim.State.Seats[0]), Is.GreaterThan(0.0), "still sliding to a stop");
            Sims.Step(sim, Sims.Frame(0));
            Assert.That(PlanarSpeed(sim.State.Seats[0]), Is.EqualTo(0.0));
            Vec3 resting = sim.State.Seats[0].Pos;
            Sims.Step(sim, Sims.Frame(0), 5);
            Assert.That(sim.State.Seats[0].Pos, Is.EqualTo(resting));
        }

        [Test]
        public void WalkingOffTheDeckFallsIntoTheSea()
        {
            ShipLayout deck = TestData.Layout("flat_deck");
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 1, new Vec3(-10.0, 0.0, 0.0));

            // Level with the gap in the starboard railing.
            Vec2 gap = Sims.RailGap(deck.Platforms[0].Area.End.Y);
            Sims.Place(sim, 0, new Vec3(gap.X, 0.0, 3.0));
            InputFrame toStarboard = Sims.Frame(0, new Vec2(0.0, 1.0));
            int fellAt = -1;
            List<SimEvent> events = new List<SimEvent>();
            int ticks = Sims.ToTheCold();
            for (int tick = 0; tick < ticks; tick++)
            {
                events.AddRange(Sims.Step(sim, toStarboard));
                PlayerState player = sim.State.Seats[0];
                if (fellAt == -1 && player.Body == PlayerState.PlayerBody.Airborne)
                {
                    fellAt = tick;
                    Assert.That(player.Surface, Is.EqualTo(Surfaces.None));
                    Assert.That(player.Pos.Z, Is.GreaterThan(deck.Platforms[0].Area.End.Y));
                }

                if (player.IsOut())
                {
                    break;
                }
            }

            PlayerState walker = sim.State.Seats[0];
            Assert.That(fellAt, Is.GreaterThan(-1), "walked off the edge");
            Assert.That(walker.IsOut(), Is.True, "and into the sea, where the cold took it");
            Assert.That(walker.OutCause, Is.EqualTo(PlayerState.Cause.Cold));
            Assert.That(walker.Pos.Y, Is.LessThan(0.0), "fell below the deck first");
            Assert.That(walker.OutTick, Is.GreaterThan(fellAt));
            List<SimEvent.EventKind> kinds = new List<SimEvent.EventKind>();
            foreach (SimEvent simEvent in events)
            {
                kinds.Add(simEvent.Kind);
            }

            Assert.That(
                kinds,
                Is.EqualTo(
                    new List<SimEvent.EventKind>
                    {
                        SimEvent.EventKind.Fell,
                        SimEvent.EventKind.EnteredWater,
                        SimEvent.EventKind.SeatOut,
                        SimEvent.EventKind.MatchEnded,
                    }),
                "it fell, swam and went out; the last one dry has won then (Rust ADR 0107)");
            Assert.That(new[] { events[0].Tick, events[0].Seat }, Is.EqualTo(new[] { fellAt, 0 }));
            Assert.That(events[1].Seat, Is.EqualTo(0));
        }

        /// <summary>The steamer's bridge, a deck standing over her boat deck with no railing round it.</summary>
        private static Rect2 SteamerBridge(ShipLayout layout)
        {
            return layout.Platforms[TestData.PlatformNamed(layout, "bridge")].Area;
        }

        /// <summary>
        /// A body falling past the steamer's bridge's aft edge, its feet a little under the deck,
        /// flying forward into it: held off the edge from outside, its circle against it, every
        /// tick on — never let in over it with its middle and pushed back out (#472) — and down
        /// to the boat deck.
        /// </summary>
        [Test]
        public void ABodyFallingIntoADeckEdgeIsHeldOffIt()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout("steamer");
            double edge = SteamerBridge(layout).Position.X;
            double deck = layout.Platforms[TestData.PlatformNamed(layout, "bridge")].Height;
            double below = layout.Platforms[TestData.PlatformNamed(layout, "boat deck")].Height;
            MatchSim sim = Sims.Sim(1, null, layout);
            Vec3 start = new Vec3(edge - 0.6, deck - (rules.StepHeight * 0.4), 0.0);
            Sims.Fly(sim, 0, start, new Vec3(2.0, 0.0, 0.0));
            double x = start.X;
            PlayerState body = sim.State.Seats[0];
            for (int tick = 0; tick < 30; tick++)
            {
                Sims.Step(sim);
                body = sim.State.Seats[0];
                Assert.That(body.Pos.X, Is.GreaterThanOrEqualTo(x), "tick " + tick + ": on forward, never back out");
                Assert.That(body.Pos.X, Is.LessThanOrEqualTo(edge - rules.BodyRadius + 1e-4), "tick " + tick + ": off the edge");
                x = body.Pos.X;
            }

            Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "landed");
            Assert.That(body.Pos.Y, Is.EqualTo(below).Within(0.0001), "on the boat deck, not up on the bridge");
            Assert.That(body.Pos.X, Is.EqualTo(edge - rules.BodyRadius).Within(0.0001), "against its edge");
        }

        /// <summary>
        /// A body dropping straight down past the steamer's bridge's aft edge, its middle off it and
        /// its circle over it, its feet a little under the deck: pushed out of the edge, only ever
        /// away from the deck, down to the boat deck (#472).
        /// </summary>
        [Test]
        public void ABodyDroppingPastADeckEdgeMovesOnlyAwayFromIt()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = TestData.Layout("steamer");
            double edge = SteamerBridge(layout).Position.X;
            double deck = layout.Platforms[TestData.PlatformNamed(layout, "bridge")].Height;
            double below = layout.Platforms[TestData.PlatformNamed(layout, "boat deck")].Height;
            MatchSim sim = Sims.Sim(1, null, layout);
            Vec3 start = new Vec3(edge - (rules.BodyRadius * 0.5), deck - (rules.StepHeight * 0.4), 0.0);
            Sims.Fly(sim, 0, start, Vec3.Zero);
            double x = start.X;
            PlayerState body = sim.State.Seats[0];
            for (int tick = 0; tick < 30; tick++)
            {
                Sims.Step(sim);
                body = sim.State.Seats[0];
                Assert.That(body.Pos.X, Is.LessThanOrEqualTo(x), "tick " + tick + ": out of the edge, never into it");
                x = body.Pos.X;
            }

            Assert.That(body.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "landed");
            Assert.That(body.Pos.Y, Is.EqualTo(below).Within(0.0001), "on the boat deck under it");
            Assert.That(body.Pos.X, Is.EqualTo(edge - rules.BodyRadius).Within(0.0001), "clear of the bridge");
        }
    }
}
