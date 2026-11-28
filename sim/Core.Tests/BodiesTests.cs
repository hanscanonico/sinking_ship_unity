using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_bodies.gd, test for test. Bodies push bodies
    /// (§6): their circles separate, and a body that runs into another hands over part of its
    /// speed — the two part along the line between them as bodies of one mass do, with
    /// body_restitution of the speed they closed at — and a staggered body running into one
    /// still on its feet at body_impact_speed or more bowls it over: staggered as by a shove,
    /// and credited to whatever sent the first. Shoving into a crowd is a bowling ball.
    /// </summary>
    public class BodiesTests
    {
        [Test]
        public void TheRulesPartBodiesBetweenStickingAndBouncing()
        {
            Assert.That(TestData.Rules().Problems(), Is.Empty, "the shipped numbers hold");
            BrawlRules springy = TestData.Rules();
            springy.BodyRestitution = 1.5;
            Assert.That(springy.Problems(), Is.EqualTo(new List<string> { "brawl rules: body_restitution must be within 0…1" }));
            BrawlRules touchy = TestData.Rules();
            touchy.BodyImpactSpeed = 0.0;
            Assert.That(touchy.Problems(), Is.EqualTo(new List<string> { "brawl rules: body_impact_speed must be positive" }));
        }

        private const int Shove = InputFrame.Shove;
        private const int Brace = InputFrame.Brace;

        private static BrawlRules Rules()
        {
            return TestData.Rules();
        }

        /// <summary>
        /// A seat at a point sliding toward the bow at a speed, staggered — as a shove sends a
        /// body once its hit-stop is over.
        /// </summary>
        private static void Sliding(MatchSim sim, int seat, Vec3 pos, double speed)
        {
            Sims.Place(sim, seat, pos);
            PlayerState player = sim.State.Seats[seat];
            player.Vel = new Vec3(speed, 0.0, 0.0).Held();
            player.StaggerTicks = Ticks.FromSeconds(Rules().Stagger);
        }

        [Test]
        public void ABodyRunningIntoAnotherHandsOverPartOfItsSpeed()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            double speed = 6.0;

            // Seat 1 stands a hand's width past seat 0's edge: met within the tick's move.
            Sliding(sim, 0, new Vec3(-5.0, 0.0, 0.0), speed);
            Sims.Place(sim, 1, new Vec3(-5.0 + (rules.BodyRadius * 2.0) + 0.05, 0.0, 0.0));
            Sims.Step(sim);

            // The slide's friction takes its share before the move: the speed they close at.
            double closing = speed - (rules.StaggerFriction * Ticks.SecondsPerTick);
            Vec3 runner = sim.State.Seats[0].Vel;
            Vec3 struck = sim.State.Seats[1].Vel;
            Assert.That(runner.X + struck.X, Is.EqualTo(closing).Within(0.0001), "the speed is shared, never lost");
            Assert.That(
                struck.X - runner.X,
                Is.EqualTo(closing * rules.BodyRestitution).Within(0.0001),
                "parting at the restitution");
            Assert.That(runner.X, Is.GreaterThan(0.0), "the runner goes on, slower");
            Assert.That(runner.Z, Is.EqualTo(0.0).Within(0.0001), "along the line between them");
            Assert.That(struck.Z, Is.EqualTo(0.0).Within(0.0001));
        }

        [Test]
        public void AShovedBodyBowlsOverTheBodyItRunsInto()
        {
            BrawlRules rules = Rules();
            double touch = rules.BodyRadius * 2.0;
            MatchSim sim = Sims.Sim(3);
            Sims.Place(sim, 0, Vec3.Zero, 0.0);
            Sims.Place(sim, 1, new Vec3(touch + 0.3, 0.0, 0.0), 180.0);
            Vec3 pinFrom = new Vec3((2.0 * touch) + 1.3, 0.0, 0.0).Held();
            Sims.Place(sim, 2, pinFrom, 180.0);
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, Shove));
            List<SimEvent> bowled = new List<SimEvent>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                List<SimEvent> events = Sims.Of(Sims.Step(sim, Sims.Frame(0)), SimEvent.EventKind.Bowled);
                if (events.Count != 0 && bowled.Count == 0)
                {
                    PlayerState pin = sim.State.Seats[2];
                    Assert.That(pin.IsStaggered(), Is.True, "knocked off its feet");
                    Assert.That(pin.LastHitBy, Is.EqualTo(0), "by the shove that sent seat 1");
                    double runner = Sims.Sent(sim.State.Seats[1]).X;
                    Assert.That(Sims.Sent(pin).X, Is.GreaterThan(runner), "sent on ahead of the one that hit it");
                    Assert.That(runner, Is.GreaterThan(0.0), "which goes on, slower");
                }

                bowled.AddRange(events);
            }

            Assert.That(bowled.Count, Is.EqualTo(1), "one impact");
            if (bowled.Count != 1)
            {
                return;
            }

            Assert.That(new[] { bowled[0].Seat, bowled[0].Target }, Is.EqualTo(new[] { 2, 1 }), "seat 1 bowls seat 2 over");
            Assert.That(sim.State.Seats[2].Pos.X - pinFrom.X, Is.GreaterThan(1.0), "sliding on, a bowling pin");
        }

        [Test]
        public void AnExitABowlingCausesIsCreditedToTheShover()
        {
            BrawlRules rules = Rules();
            double touch = rules.BodyRadius * 2.0;
            double edge = TestData.Layout("flat_deck").Platforms[0].Area.End.Y;
            Vec2 gap = Sims.RailGap(edge);
            MatchSim sim = Sims.Sim(3);

            // Seat 0 shoves seat 1 to starboard, into seat 2 standing in the railing's gap.
            double pinZ = edge - rules.BodyRadius - 0.1;
            double sentZ = pinZ - touch - 1.0;
            Sims.Place(sim, 2, new Vec3(gap.X, 0.0, pinZ), 270.0);
            Sims.Place(sim, 1, new Vec3(gap.X, 0.0, sentZ), 270.0);
            Sims.Place(sim, 0, new Vec3(gap.X, 0.0, sentZ - touch - 0.3), 90.0);
            List<SimEvent> outs = new List<SimEvent>();
            int ticks = Sims.ToTheCold();
            for (int tick = 0; tick < ticks; tick++)
            {
                int buttons = tick == 0 ? Shove : 0;
                List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Zero, buttons));
                outs.AddRange(Sims.Of(events, SimEvent.EventKind.SeatOut));
                if (sim.IsOver())
                {
                    break;
                }
            }

            SimEvent? pinOut = null;
            foreach (SimEvent seatOut in outs)
            {
                if (seatOut.Seat == 2)
                {
                    pinOut = seatOut;
                }
            }

            Assert.That(pinOut, Is.Not.Null, "seat 2 goes over the edge and out");
            if (pinOut != null)
            {
                Assert.That(pinOut.Credit, Is.EqualTo(0), "credited to the shover who bowled it");
            }
        }

        [Test]
        public void WalkingIntoABodyPushesItOnWithoutBowlingItOver()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 0, new Vec3(-3.0, 0.0, 0.0));
            Vec3 idleFrom = new Vec3(-3.0 + (rules.BodyRadius * 2.0) + 0.5, 0.0, 0.0).Held();
            Sims.Place(sim, 1, idleFrom);
            List<SimEvent> bowled = new List<SimEvent>();
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Right));
                bowled.AddRange(Sims.Of(events, SimEvent.EventKind.Bowled));
                Assert.That(sim.State.Seats[1].IsStaggered(), Is.False, "a walk is no impact");
            }

            Assert.That(bowled, Is.Empty);
            PlayerState walker = sim.State.Seats[0];
            PlayerState idler = sim.State.Seats[1];
            Assert.That(idler.Pos.X - idleFrom.X, Is.GreaterThan(1.0), "pushed on ahead of the walker");
            Assert.That(
                idler.Pos.X - walker.Pos.X, Is.EqualTo(rules.BodyRadius * 2.0).Within(0.0001), "touching");
        }

        [Test]
        public void AWalkerRunningIntoAStaggeredBodyIsOnlyStoppedByIt()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);

            // Seat 1 still staggered where it came to rest — from a fall, say — and seat 0
            // walking into it at full speed, faster than a bowling.
            Vec3 rest = new Vec3(-3.0 + (rules.BodyRadius * 2.0) + 0.3, 0.0, 0.0).Held();
            Sims.Place(sim, 1, rest);
            sim.State.Seats[1].StaggerTicks = Ticks.FromSeconds(rules.Stagger);
            Sims.Place(sim, 0, new Vec3(-3.0, 0.0, 0.0));
            sim.State.Seats[0].Vel = new Vec3(rules.WalkSpeed, 0.0, 0.0).Held();
            Assert.That(
                rules.WalkSpeed, Is.GreaterThanOrEqualTo(rules.BodyImpactSpeed), "a walk as fast as an impact");
            List<SimEvent> bowled = new List<SimEvent>();
            for (int tick = 0; tick < 10; tick++)
            {
                List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Right));
                bowled.AddRange(Sims.Of(events, SimEvent.EventKind.Bowled));
            }

            Assert.That(bowled, Is.Empty, "nobody is bowled over");
            Assert.That(sim.State.Seats[0].IsStaggered(), Is.False, "the walker keeps its feet");
            Assert.That(sim.State.Seats[1].Pos.X, Is.GreaterThan(rest.X), "and pushes the other on");
        }

        [Test]
        public void BodiesAlreadyOffTheirFeetOnlyPart()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            Sliding(sim, 0, new Vec3(-5.0, 0.0, 0.0), rules.Knockback);
            Sims.Place(sim, 1, new Vec3(-5.0 + (rules.BodyRadius * 2.0) + 0.05, 0.0, 0.0));

            // Seat 1 is near the end of a stagger of its own: sent by the same shove, say.
            int left = 5;
            sim.State.Seats[1].StaggerTicks = left;
            List<SimEvent> events = Sims.Step(sim);
            Assert.That(Sims.Of(events, SimEvent.EventKind.Bowled), Is.Empty, "no bowling");
            Assert.That(sim.State.Seats[1].Vel.X, Is.GreaterThan(0.0), "though the speed is handed on");
            Assert.That(sim.State.Seats[1].StaggerTicks, Is.EqualTo(left - 1), "and its stagger runs on as it was");
            Assert.That(sim.State.Seats[0].StaggerTicks, Is.EqualTo(Ticks.FromSeconds(rules.Stagger) - 1));
        }

        [Test]
        public void AFrontBraceTakesTheSpeedButKeepsItsFeet()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            Sims.Place(sim, 1, new Vec3(-5.0 + (rules.BodyRadius * 2.0) + 0.05, 0.0, 0.0), 180.0);
            InputFrame planted = Sims.Frame(1, Vec2.Zero, Brace);
            Sims.Step(sim, planted);
            Assert.That(sim.State.Seats[1].Bracing, Is.True, "planted, facing the one coming");
            Sliding(sim, 0, new Vec3(-5.0, 0.0, 0.0), rules.Knockback);
            List<SimEvent> events = Sims.Step(sim, planted);
            PlayerState braced = sim.State.Seats[1];
            Assert.That(Sims.Of(events, SimEvent.EventKind.Bowled), Is.Empty, "not bowled over");
            Assert.That(braced.IsStaggered(), Is.False);
            Assert.That(braced.Bracing, Is.True, "still planted");
            Assert.That(braced.Vel.X, Is.GreaterThan(0.0), "though it takes its share of the speed");
        }

        [Test]
        public void ABodyFrozenInAHitStopTakesNoPart()
        {
            BrawlRules rules = Rules();
            MatchSim sim = Sims.Sim(2);
            double speed = 6.0;
            Sliding(sim, 0, new Vec3(-5.0, 0.0, 0.0), speed);
            Sims.Place(sim, 1, new Vec3(-5.0 + (rules.BodyRadius * 2.0) + 0.05, 0.0, 0.0));
            sim.State.Seats[1].Freeze(new Vec3(-1.0, 0.0, 0.0), 3);
            List<SimEvent> events = Sims.Step(sim);
            PlayerState frozen = sim.State.Seats[1];
            Assert.That(frozen.IsFrozen(), Is.True);
            Assert.That(Sims.Sent(frozen).X, Is.EqualTo(-1.0).Within(0.0001), "the stop holds what it held");
            Assert.That(frozen.IsStaggered(), Is.False, "nor is it bowled over");
            Assert.That(Sims.Of(events, SimEvent.EventKind.Bowled), Is.Empty);
            double kept = speed - (rules.StaggerFriction * Ticks.SecondsPerTick);
            Assert.That(sim.State.Seats[0].Vel.X, Is.EqualTo(kept).Within(0.0001), "the runner keeps its speed");
        }
    }
}
