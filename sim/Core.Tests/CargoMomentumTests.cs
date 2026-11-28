using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_cargo_momentum.gd, test for test. Cargo keeps
    /// its momentum (§6, SH10): a crate running into another hands it its speed by their masses
    /// — parting with crate_restitution of the speed they met at, from crate_impact_speed up,
    /// and going on together below it — and its shover with it; a staggered body slamming into
    /// a crate at crate_impact_speed or more sends it sliding the same way, the crate credited
    /// to the shove that sent the body. A body on its feet leans on a crate as on a wall: a
    /// laden crate does not give to a walk.
    /// </summary>
    public class CargoMomentumTests
    {
        private const int Shove = InputFrame.Shove;

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        private static ShipProp Crate()
        {
            return TestData.Layout("steamer").Props[0];
        }

        /// <summary>
        /// The flat deck on an even keel carrying a crate at each of some points, with so many
        /// seats standing well clear astern.
        /// </summary>
        private static MatchSim Crates(int seats, params Vec3[] at)
        {
            List<ShipProp> crates = new List<ShipProp>();
            foreach (Vec3 point in at)
            {
                crates.Add(TestData.Crate(point));
            }

            MatchSim sim = Sims.Sim(seats, null, TestData.Crated(crates));
            for (int seat = 0; seat < seats; seat++)
            {
                Sims.Place(sim, seat, new Vec3(-12.0, 0.0, -3.0 + (seat * 1.5)));
            }

            return sim;
        }

        /// <summary>
        /// Two crates on the deck toward the bow, the second two centimetres past the first's
        /// side — met within the tick's move — the first sliding into it at a speed.
        /// </summary>
        private static MatchSim CrateIntoCrate(double speed)
        {
            double touch = Crate().Radius * 2.0;
            MatchSim sim = Crates(1, new Vec3(-2.0, 0.0, 0.0), new Vec3(-2.0 + touch + 0.02, 0.0, 0.0));
            sim.State.Props[0].Vel = new Vec3(speed, 0.0, 0.0).Held();
            return sim;
        }

        [Test]
        public void ACrateRunningIntoAnotherHandsItItsSpeed()
        {
            BrawlRules rules = Rules();
            double speed = 3.0;
            MatchSim sim = CrateIntoCrate(speed);
            Sims.Step(sim);

            // The deck's friction takes its share before the move: the speed they meet at.
            double meeting = speed - (Crate().Friction * Ticks.SecondsPerTick);
            Assert.That(meeting, Is.GreaterThanOrEqualTo(rules.CrateImpactSpeed), "an impact");
            Vec3 runner = sim.State.Props[0].Vel;
            Vec3 struck = sim.State.Props[1].Vel;

            // The two crates weigh the same: what one loses, the other gains.
            Assert.That(runner.X + struck.X, Is.EqualTo(meeting).Within(0.0001), "the speed is shared, never lost");
            Assert.That(
                struck.X - runner.X,
                Is.EqualTo(meeting * rules.CrateRestitution).Within(0.0001),
                "parting at the restitution");
            Assert.That(runner.X, Is.GreaterThan(0.0), "the runner goes on, slower: no dead stop");
            Assert.That(struck.Z, Is.EqualTo(0.0).Within(0.0001), "along the line between them");
        }

        [Test]
        public void ASlowCratePushesAnotherOnWithIt()
        {
            BrawlRules rules = Rules();
            double speed = 1.5;
            MatchSim sim = CrateIntoCrate(speed);
            Sims.Step(sim);
            double meeting = speed - (Crate().Friction * Ticks.SecondsPerTick);
            Assert.That(meeting, Is.LessThan(rules.CrateImpactSpeed), "no impact");
            Assert.That(sim.State.Props[0].Vel.X, Is.EqualTo(meeting * 0.5).Within(0.0001), "they go on together");
            Assert.That(sim.State.Props[1].Vel.X, Is.EqualTo(meeting * 0.5).Within(0.0001));
        }

        [Test]
        public void AShovedCratePassesItsShoverOnToTheCrateItHits()
        {
            BrawlRules rules = Rules();
            double radius = Crate().Radius;
            Vec3 first = new Vec3(rules.BodyRadius + radius + 0.3, 0.0, 0.0).Held();
            Vec3 second = (first + new Vec3((radius * 2.0) + 0.5, 0.0, 0.0).Held()).Held();
            MatchSim sim = Crates(1, first, second);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Shove));
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            PropState struck = sim.State.Props[1];
            Assert.That(struck.Pos.X, Is.GreaterThan(second.X), "the second crate is sent sliding");
            Assert.That(struck.ShovedBy, Is.EqualTo(0), "and whoever shoved the first is what sent it");
        }

        [Test]
        public void AFlyingBodySlamsACrateIntoASlide()
        {
            BrawlRules rules = Rules();
            Vec3 crateAt = new Vec3(-2.0, 0.0, 0.0);
            MatchSim sim = Crates(2, crateAt);
            double speed = rules.Knockback;
            PlayerState body = sim.State.Seats[0];
            Sims.Place(sim, 0, crateAt - new Vec3(rules.BodyRadius + Crate().Radius + 0.05, 0, 0));
            body.Vel = new Vec3(speed, 0.0, 0.0).Held();
            body.StaggerTicks = Ticks.FromSeconds(rules.Stagger);

            // Seat 1's shove sent it, a tick ago.
            body.LastHitBy = 1;
            body.LastHitAt = 0;
            Sims.Step(sim);
            double dt = Ticks.SecondsPerTick;
            double meeting = speed - (rules.StaggerFriction * dt);
            PropState crate = sim.State.Props[0];
            double mass = Crate().Mass;
            double total = mass + rules.BodyMass;
            double sent = (1.0 + rules.CrateRestitution) * rules.BodyMass / total * meeting;

            // The cargo steps after the bodies: the deck's friction has had its share of the tick.
            double slid = crate.Vel.X + (Crate().Friction * dt);
            Assert.That(slid, Is.EqualTo(sent).Within(0.0001), "the crate takes its share, by the masses");
            double momentum = (body.Vel.X * rules.BodyMass) + (slid * mass);
            Assert.That(momentum, Is.EqualTo(meeting * rules.BodyMass).Within(0.001), "and none is lost");
            Assert.That(crate.ShovedBy, Is.EqualTo(1), "credited to the shove that sent the body");
            Sims.Step(sim, Ticks.Rate);
            Assert.That(crate.Pos.X, Is.GreaterThan(crateAt.X + 0.5), "sliding on down the deck");
        }

        [Test]
        public void AWalkerLeansOnACrateAsOnAWall()
        {
            BrawlRules rules = Rules();
            Vec3 crateAt = new Vec3(-2.0, 0.0, 0.0);
            MatchSim sim = Crates(1, crateAt);
            Sims.Place(sim, 0, crateAt - new Vec3(rules.BodyRadius + Crate().Radius + 1.0, 0, 0));
            Sims.Step(sim, Sims.Frame(0, Vec2.Right), Ticks.Rate);
            PropState crate = sim.State.Props[0];
            Assert.That(crate.Pos, Is.EqualTo(crateAt), "a walk does not move a laden crate");
            Assert.That(crate.Vel, Is.EqualTo(Vec3.Zero));
            double touching = crateAt.X - rules.BodyRadius - Crate().Radius;
            Assert.That(
                sim.State.Seats[0].Pos.X, Is.EqualTo(touching).Within(0.0001), "the walker stands against it");
        }
    }
}
