using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_blockers.gd, test for test. Blockers on the
    /// steamer: they push bodies out in the deck plane, and a shove does not pass through one.
    /// </summary>
    public class BlockersTests
    {
        private const int Shove = InputFrame.Shove;

        private static ShipLayout Steamer()
        {
            return TestData.Layout("steamer");
        }

        /// <summary>The steamer's blocker of a shape whose footprint holds a point (x/z).</summary>
        private static ShipBlocker? Blocker(ShipBlocker.BlockerShape shape, Vec2 at)
        {
            foreach (ShipBlocker blocker in Steamer().Blockers)
            {
                if (blocker.Shape != shape)
                {
                    continue;
                }

                if (shape == ShipBlocker.BlockerShape.Box && blocker.Area.HasPoint(at))
                {
                    return blocker;
                }

                if (shape == ShipBlocker.BlockerShape.Cylinder
                    && BoxBarge.Held(new Vec2(blocker.Centre.DistanceTo(at), 0.0)).X < blocker.Radius)
                {
                    return blocker;
                }
            }

            return null;
        }

        /// <summary>
        /// A steamer match held level and unsunk; seats past the first are parked apart on the
        /// poop deck.
        /// </summary>
        private static MatchSim SteamerSim(int seats)
        {
            MatchSim sim = Sims.Sim(seats, null, Steamer());
            for (int seat = 1; seat < seats; seat++)
            {
                Sims.Place(sim, seat, new Vec3(-18.0, 1.2, -3.0 + (2.0 * seat)));
            }

            return sim;
        }

        [Test]
        public void BoxStopsABody()
        {
            BrawlRules rules = TestData.Rules();

            // The cargo hatch on the main deck, approached from forward.
            ShipBlocker hatch = Blocker(ShipBlocker.BlockerShape.Box, new Vec2(6.0, 0.0))!;
            Assert.That(hatch, Is.Not.Null);
            MatchSim sim = SteamerSim(2);
            Vec3 start = new Vec3(hatch.Area.End.X + rules.BodyRadius + 0.4, 0.0, 0.0);
            Sims.Place(sim, 0, start);
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Left), 2 * Ticks.Rate);
            PlayerState walker = sim.State.Seats[0];
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(TestData.NameOf(Steamer(), walker.Surface), Is.EqualTo("main deck"));
            Assert.That(
                walker.Pos.X, Is.EqualTo(hatch.Area.End.X + rules.BodyRadius).Within(0.0001), "at its face");
            Assert.That(walker.Pos.Z, Is.EqualTo(0.0).Within(0.0001), "pushed straight back");
            Assert.That(walker.Vel.X, Is.EqualTo(0.0).Within(0.0001), "no speed into it");
            Assert.That(events, Is.Empty, "nothing happened");
        }

        [Test]
        public void CylinderStopsABody()
        {
            BrawlRules rules = TestData.Rules();

            // The funnel on the boat deck, approached square from starboard.
            ShipBlocker funnel = Blocker(ShipBlocker.BlockerShape.Cylinder, new Vec2(-6.0, 0.0))!;
            Assert.That(funnel, Is.Not.Null);
            ShipLayout layout = Steamer();
            ShipPlatform boatDeck = layout.Platforms[TestData.PlatformNamed(layout, "boat deck")];
            double reach = funnel.Radius + rules.BodyRadius;
            MatchSim sim = SteamerSim(2);
            Sims.Place(sim, 0, new Vec3(funnel.Centre.X, boatDeck.Height, funnel.Centre.Y + reach + 0.5));
            Sims.Step(sim, Sims.Frame(0, Vec2.Up), 2 * Ticks.Rate);
            PlayerState walker = sim.State.Seats[0];
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(walker.Pos.Z, Is.EqualTo(funnel.Centre.Y + reach).Within(0.0001), "held at its round side");
            Assert.That(walker.Pos.X, Is.EqualTo(funnel.Centre.X).Within(0.0001), "on the line it came in on");
            Assert.That(walker.Vel.Z, Is.EqualTo(0.0).Within(0.0001), "no speed into it");
        }

        [Test]
        public void ARaisedDeckIsAWallFromTheDeckBelow()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = Steamer();

            // Walked square into the after face of the forecastle, which stands taller than
            // a body, and the forward face of the poop deck, which does not — each clear of
            // its ramps and of the companionway openings. Neither is walked onto, under or off.
            // Each deck laid round its hatches is in pieces (#148): its face is its pieces'.
            string[] decks = { "forecastle", "poop deck" };
            Vec2[] directions = { Vec2.Right, Vec2.Left };
            double[] lanes = { 3.5, 1.2 };
            for (int index = 0; index < decks.Length; index++)
            {
                string deckName = decks[index];
                Vec2 direction = directions[index];
                double face = direction == Vec2.Right ? double.PositiveInfinity : double.NegativeInfinity;
                foreach (ShipPlatform deck in layout.Platforms)
                {
                    if (deck.Name == deckName && direction == Vec2.Right)
                    {
                        face = SimMath.Min(face, deck.Area.Position.X);
                    }
                    else if (deck.Name == deckName)
                    {
                        face = SimMath.Max(face, deck.Area.End.X);
                    }
                }

                MatchSim sim = SteamerSim(2);
                Sims.Place(sim, 0, new Vec3(face - (direction.X * 1.5), 0.0, lanes[index]));
                List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, direction), 2 * Ticks.Rate);
                PlayerState walker = sim.State.Seats[0];
                Assert.That(walker.IsOut(), Is.False, deckName + ": still aboard");
                Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), deckName + ": never fell");
                Assert.That(TestData.NameOf(layout, walker.Surface), Is.EqualTo("main deck"), deckName + ": on it");
                Assert.That(
                    walker.Pos.X,
                    Is.EqualTo(face - (direction.X * rules.BodyRadius)).Within(0.0001),
                    deckName + ": at its face");
                Assert.That(events, Is.Empty, deckName + ": nothing happened");
            }
        }

        [Test]
        public void ABodyFitsBetweenTheHatchAndTheBoatDeckRamps()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = Steamer();
            ShipBlocker hatch = Blocker(ShipBlocker.BlockerShape.Box, new Vec2(6.0, 0.0))!;
            Assert.That(hatch, Is.Not.Null);

            // The lane between the hatch's starboard side and the inboard side of the ramp
            // beside it on the main deck, walked aft from forward of the hatch: the strip between
            // the hatch and the deckhouse is never a pocket a body cannot leave.
            double rampSide = double.PositiveInfinity;
            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (SimMath.Min(ramp.EndPoint(0).Y, ramp.EndPoint(1).Y) < 0.0)
                {
                    continue;
                }

                bool beside = ramp.Area.Position.X < hatch.Area.End.X && ramp.Area.End.X > hatch.Area.Position.X;
                if (ramp.Area.Position.Y >= hatch.Area.End.Y && beside)
                {
                    rampSide = SimMath.Min(rampSide, ramp.Area.Position.Y);
                }
            }

            // Or the inboard side of the ramp's side rail standing on the deck by its foot (#587).
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                bool beside = blocker.Area.Position.X < hatch.Area.End.X
                    && blocker.Area.End.X > hatch.Area.Position.X;
                bool standing = blocker.Bottom < rules.BodyHeight && blocker.Top > rules.StepHeight;
                if (blocker.Area.Position.Y >= hatch.Area.End.Y && beside && standing)
                {
                    rampSide = SimMath.Min(rampSide, blocker.Area.Position.Y);
                }
            }

            Assert.That(
                rampSide - hatch.Area.End.Y, Is.GreaterThanOrEqualTo(rules.BodyRadius * 2.0), "a body's width");
            double lane = (hatch.Area.End.Y + rampSide) * 0.5;

            // The deckhouse's forward wall, across the end of the lane.
            ShipBlocker deckhouse = Blocker(ShipBlocker.BlockerShape.Box, BoxBarge.Held(new Vec2(2.9, lane)))!;
            Assert.That(deckhouse, Is.Not.Null);
            MatchSim sim = SteamerSim(2);
            Sims.Place(sim, 0, new Vec3(hatch.Area.End.X + 0.6, 0.0, lane));
            Sims.Step(sim, Sims.Frame(0, Vec2.Left), 3 * Ticks.Rate);
            PlayerState walker = sim.State.Seats[0];
            Assert.That(
                walker.Pos.X, Is.EqualTo(deckhouse.Area.End.X + rules.BodyRadius).Within(0.0001), "aft to it");
            Assert.That(walker.Pos.Z, Is.EqualTo(lane).Within(0.0001), "never pushed aside");
        }

        [Test]
        public void ShoveDoesNotPassThroughABlocker()
        {
            BrawlRules rules = TestData.Rules();

            // The mast on the forecastle: thin enough that two bodies either side of it are
            // within a shove's reach of each other.
            ShipBlocker mast = Blocker(ShipBlocker.BlockerShape.Cylinder, new Vec2(16.0, 0.0))!;
            Assert.That(mast, Is.Not.Null);
            double deck = mast.Bottom;
            double apart = mast.Radius + rules.BodyRadius + 0.1;
            double gap = (apart * 2.0) - (rules.BodyRadius * 2.0);
            Assert.That(gap, Is.LessThan(rules.ShoveReach), "in reach of each other");

            string[] lanes = { "through the mast", "beside it" };
            double[] zs = { 0.0, mast.Radius + rules.BodyRadius + 0.1 };
            bool[] hit = new bool[2];
            for (int index = 0; index < lanes.Length; index++)
            {
                double z = zs[index];
                MatchSim laneSim = SteamerSim(2);
                Sims.Place(laneSim, 0, new Vec3(mast.Centre.X - apart, deck, z), 0.0);
                Sims.Place(laneSim, 1, new Vec3(mast.Centre.X + apart, deck, z), 180.0);
                Sims.Step(laneSim, Sims.Frames(Sims.Frame(0, Vec2.Zero, Shove), Sims.Frame(1)));
                Sims.Step(laneSim, Sims.Frame(0), 9);
                hit[index] = laneSim.State.Seats[1].IsStaggered();
            }

            Assert.That(hit[0], Is.False, "the mast takes the shove");
            Assert.That(hit[1], Is.True, "the same shove beside the mast lands");

            // And a body shoved into the mast stops against it.
            MatchSim sim = SteamerSim(2);
            double targetX = mast.Centre.X - mast.Radius - rules.BodyRadius - 0.1;
            Sims.Place(sim, 0, new Vec3(targetX - (rules.BodyRadius * 2.0) - 0.1, deck, 0.0), 0.0);
            Sims.Place(sim, 1, new Vec3(targetX, deck, 0.0), 180.0);
            double farthest = double.NegativeInfinity;
            for (int tick = 0; tick < Ticks.Rate; tick++)
            {
                int buttons = tick == 0 ? Shove : 0;
                Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, buttons), Sims.Frame(1)));
                farthest = SimMath.Max(farthest, sim.State.Seats[1].Pos.X);
            }

            Assert.That(farthest, Is.GreaterThan(targetX), "the shove landed and sent it toward the mast");
            Assert.That(
                farthest,
                Is.EqualTo(mast.Centre.X - mast.Radius - rules.BodyRadius).Within(0.0001),
                "stopped at the mast");
        }

        /// <summary>
        /// The surface number of a steamer's blocker's top: after every platform and ramp, in
        /// layout order.
        /// </summary>
        private static int TopOf(ShipBlocker blocker)
        {
            ShipLayout layout = Steamer();
            for (int index = 0; index < layout.Blockers.Count; index++)
            {
                if (layout.Blockers[index].Area == blocker.Area && layout.Blockers[index].Top == blocker.Top)
                {
                    return layout.Platforms.Count + layout.Ramps.Count + index;
                }
            }

            return Surfaces.None;
        }

        /// <summary>
        /// Seat 0 walks a way every tick until it lands somewhere; returns the events of the
        /// walk.
        /// </summary>
        private static List<SimEvent> WalkUntilLanded(MatchSim sim, Vec2 move)
        {
            List<SimEvent> events = new List<SimEvent>();
            for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
            {
                List<SimEvent> stepped = Sims.Step(sim, Sims.Frame(0, move));
                events.AddRange(stepped);
                foreach (SimEvent simEvent in stepped)
                {
                    if (simEvent.Kind == SimEvent.EventKind.Landed)
                    {
                        return events;
                    }
                }
            }

            return events;
        }

        [Test]
        public void ABodyLandsOnABlockerTop()
        {
            ShipLayout layout = Steamer();
            ShipBlocker hatch = Blocker(ShipBlocker.BlockerShape.Box, new Vec2(6.0, 0.0))!;
            Assert.That(hatch, Is.Not.Null);
            int hatchTop = TopOf(hatch);
            ShipPlatform boatDeck = layout.Platforms[TestData.PlatformNamed(layout, "boat deck")];

            // Off the boat deck's forward edge between its two ramps, at a walk: the hatch
            // stands below, lower than the boat deck and too tall to step onto from the deck.
            MatchSim sim = SteamerSim(2);
            double edge = boatDeck.Area.End.X;
            Sims.Place(sim, 0, new Vec3(edge - 0.2, boatDeck.Height, hatch.Area.GetCenter().Y));
            List<SimEvent> events = WalkUntilLanded(sim, Vec2.Right);
            List<SimEvent> landed = Sims.Of(events, SimEvent.EventKind.Landed);
            Assert.That(Sims.Of(events, SimEvent.EventKind.Fell).Count, Is.EqualTo(1), "it fell off the edge");
            Assert.That(landed.Count, Is.EqualTo(1), "and landed");
            if (landed.Count == 0)
            {
                return;
            }

            Assert.That(landed[0].Surface, Is.EqualTo(hatchTop), "on the hatch");
            PlayerState walker = sim.State.Seats[0];
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(walker.Surface, Is.EqualTo(hatchTop));
            Assert.That(walker.Pos.Y, Is.EqualTo(hatch.Top).Within(0.0001), "on top of it, not through it");
            Assert.That(
                hatch.Area.HasPoint(BoxBarge.Held(new Vec2(walker.Pos.X, walker.Pos.Z))),
                Is.True,
                "inside its footprint");
            Assert.That(walker.StaggerTicks, Is.GreaterThan(0), "staggered by the drop");

            // Standing still, it stays up there.
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(walker.Surface, Is.EqualTo(hatchTop));
            Assert.That(walker.Pos.Y, Is.EqualTo(hatch.Top).Within(0.0001));
        }

        [Test]
        public void WalkingOffABlockerTopFalls()
        {
            BrawlRules rules = TestData.Rules();
            ShipLayout layout = Steamer();
            ShipBlocker hatch = Blocker(ShipBlocker.BlockerShape.Box, new Vec2(6.0, 0.0))!;
            Assert.That(hatch, Is.Not.Null);
            MatchSim sim = SteamerSim(2);
            Vec2 middle = hatch.Area.GetCenter();
            Sims.Place(sim, 0, new Vec3(middle.X, hatch.Top, middle.Y));
            Assert.That(sim.State.Seats[0].Surface, Is.EqualTo(TopOf(hatch)), "standing on the hatch");

            // Aft off its after side at a stroll, toward the open bay before the deckhouse.
            List<SimEvent> events = WalkUntilLanded(sim, BoxBarge.Held(Vec2.Left * 0.2));
            List<SimEvent> fell = Sims.Of(events, SimEvent.EventKind.Fell);
            List<SimEvent> landed = Sims.Of(events, SimEvent.EventKind.Landed);
            Assert.That(fell.Count, Is.EqualTo(1), "it fell off the edge");
            Assert.That(landed.Count, Is.EqualTo(1), "and landed");
            if (fell.Count == 0 || landed.Count == 0)
            {
                return;
            }

            Assert.That(landed[0].Tick, Is.GreaterThan(fell[0].Tick));
            Assert.That(TestData.NameOf(layout, landed[0].Surface), Is.EqualTo("main deck"), "on the main deck");
            PlayerState walker = sim.State.Seats[0];
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(walker.Pos.Y, Is.EqualTo(0.0), "on the main deck's planks");
            Assert.That(
                walker.Pos.X,
                Is.LessThan(hatch.Area.Position.X - rules.BodyRadius + 0.0001),
                "clear of the hatch");
            Assert.That(walker.StaggerTicks, Is.GreaterThan(0), "staggered by the drop");
        }

        [Test]
        public void ABodyOnABlockerTopCanBeShovedFromTheDeck()
        {
            BrawlRules rules = TestData.Rules();
            ShipBlocker hatch = Blocker(ShipBlocker.BlockerShape.Box, new Vec2(6.0, 0.0))!;
            Assert.That(hatch, Is.Not.Null);
            Vec2 middle = hatch.Area.GetCenter();

            // A body on the hatch at its forward edge; a shover on the main deck forward of
            // it, facing aft, within a shove's reach.
            Vec3 target = new Vec3(hatch.Area.End.X - rules.BodyRadius, hatch.Top, middle.Y).Held();
            Vec3 shover = new Vec3(hatch.Area.End.X + rules.BodyRadius + 0.1, 0.0, middle.Y).Held();
            double gap = shover.X - target.X - (rules.BodyRadius * 2.0);
            Assert.That(gap, Is.LessThan(rules.ShoveReach), "in reach of each other");
            MatchSim sim = SteamerSim(2);
            Sims.Place(sim, 0, shover, 180.0);
            Sims.Place(sim, 1, target);
            Assert.That(sim.State.Seats[1].Surface, Is.EqualTo(TopOf(hatch)), "the target stands on the hatch");
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, Vec2.Zero, Shove), Sims.Frame(1)));
            Sims.Step(sim, Sims.Frame(0), 9);
            Assert.That(sim.State.Seats[1].IsStaggered(), Is.True, "the shove lands on it");
        }
    }
}
