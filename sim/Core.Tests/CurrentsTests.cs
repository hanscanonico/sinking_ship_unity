using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_currents.gd, test for test. Moving water
    /// moves things (#616, Currents): the flow through an opening draws the water on its
    /// upstream side in toward it and throws a jet out of it downstream; the sea draws toward a
    /// hull opening taking water. A swimmer swims relative to the water, a wader is pushed by
    /// it and swept off its feet once depth times speed reaches topple_hv, and a prop afloat
    /// drifts with it.
    /// </summary>
    public class CurrentsTests
    {
        [Test]
        public void TheRulesRejectANegativeReachShareOrToppleLimit()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(rules.Problems(), Is.Empty, "the shipped numbers hold");
            (string, Action<BrawlRules>, string)[] checks =
            {
                ("current_reach", bad => bad.CurrentReach = -1.0, "brawl rules: current_reach must be positive"),
                (
                    "current_wade_share",
                    bad => bad.CurrentWadeShare = -1.0,
                    "brawl rules: current_wade_share must be within 0…1"),
                ("topple_hv", bad => bad.ToppleHv = -1.0, "brawl rules: topple_hv must be positive"),
                ("current_least", bad => bad.CurrentLeast = -1.0, "brawl rules: current_least must not be negative"),
                (
                    "current_least_flow",
                    bad => bad.CurrentLeastFlow = -1.0,
                    "brawl rules: current_least_flow must not be negative"),
            };
            foreach ((string field, Action<BrawlRules> set, string problem) in checks)
            {
                BrawlRules bad = rules.Copy();
                set(bad);
                Assert.That(bad.Problems(), Is.EqualTo(new List<string> { problem }), field);
            }
        }

        /// <summary>The doorway between the flat deck's after and fore halves (Structure), in metres.</summary>
        private const double DoorWide = 1.0;
        private const double DoorTall = 2.0;

        /// <summary>
        /// A schedule of the test's own: her poses as a calm deck's, every one with a
        /// structure's cells' water at some levels (world heights) and some flows through the
        /// openings named.
        /// </summary>
        private sealed class Flowing : SinkSchedule
        {
            public ShipStructure Structure = null!;
            public double[] Levels = Array.Empty<double>();
            public List<string> Names = new List<string>();
            public double[] Flows = Array.Empty<double>();
            private CellMap? _flowingCells;

            public Flowing(
                SinkScenario scenario,
                double freeboard,
                SimRng? sinkStream,
                ShipStructure? structure,
                SeaPhysics? sea,
                MustSink.Choice? chosen,
                string? dataRoot)
                : base(scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot)
            {
            }

            protected override ShipPose Posed(int tick)
            {
                ShipPose pose = base.Posed(tick);
                _flowingCells ??= new CellMap(Structure);
                pose.Cells = _flowingCells;
                pose.Levels = Levels;
                pose.Passages = Names;
                pose.Flows = Flows;
                return pose;
            }
        }

        private static FloodCell Cell(string cellName, Vec3 low, Vec3 high)
        {
            FloodCell made = new FloodCell();
            made.Name = cellName;
            made.Low = low;
            made.High = high;
            return made;
        }

        private static ShipOpening Opening(
            string openingName, ShipOpening.OpeningKind kind, string[] joins, Vec3 centre, Vec3 size)
        {
            ShipOpening made = new ShipOpening();
            made.Name = openingName;
            made.Kind = kind;
            made.Joins = new List<string>(joins);
            made.Centre = centre;
            made.Size = size;
            return made;
        }

        /// <summary>
        /// The flat deck's structure: its after and fore halves over the deck, joined by a
        /// doorway at x = 0, and a hold under its after half with a gash to the sea in its port
        /// side and, in its starboard side, a door its data names to the sky, as a deckhouse's
        /// is — under the sea here, as her decks' are in the plunge.
        /// </summary>
        private static ShipStructure Structure()
        {
            ShipStructure made = new ShipStructure();
            made.Cells = new List<FloodCell>
            {
                Cell("aft", new Vec3(-15.0, 0.0, -4.0), new Vec3(0.0, 3.0, 4.0)),
                Cell("fore", new Vec3(0.0, 0.0, -4.0), new Vec3(15.0, 3.0, 4.0)),
                Cell("hold", new Vec3(-15.0, -6.0, -4.0), new Vec3(0.0, 0.0, 4.0)),
            };
            made.Openings = new List<ShipOpening>
            {
                Opening(
                    "door",
                    ShipOpening.OpeningKind.Door,
                    new[] { "aft", "fore" },
                    new Vec3(0.0, DoorTall * 0.5, 0.0),
                    new Vec3(0.0, DoorTall, DoorWide)),
                Opening(
                    "gash",
                    ShipOpening.OpeningKind.Gash,
                    new[] { "hold", ShipOpening.Sea },
                    new Vec3(-5.0, -4.0, -4.0),
                    new Vec3(2.0, 1.0, 0.0)),
                Opening(
                    "sky_door",
                    ShipOpening.OpeningKind.Door,
                    new[] { "hold", ShipOpening.Sky },
                    new Vec3(-5.0, -4.0, 4.0),
                    new Vec3(2.0, 1.0, 0.0)),
            };
            return made;
        }

        /// <summary>
        /// A match of so many seats on the flat deck — with some props aboard — whose cells
        /// stand so deep over their floors (aft, fore, hold), door, gash and sky m³ a second
        /// passing their openings.
        /// </summary>
        private static MatchSim Sim(
            int seats, Vec3 depths, double door, double gash = 0.0, List<ShipProp>? props = null, double sky = 0.0)
        {
            ShipLayout layout = props != null && props.Count != 0
                ? TestData.Crated(props)
                : TestData.Layout("flat_deck");
            layout.Structure = Structure();
            MatchConfig config = TestData.Config(seats, TestData.Calm(), 1, layout);
            Flowing flowing = (Flowing)config.ScheduleAs(
                (scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot) =>
                    new Flowing(scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot))!;
            flowing.Structure = layout.Structure;
            double deck = layout.Freeboard;
            flowing.Levels = new[] { deck + depths.X, deck + depths.Y, deck - 6.0 + depths.Z };
            flowing.Names = new List<string> { "door", "gash", "sky_door" };
            flowing.Flows = new[] { door, gash, sky };
            return MatchSim.Create(config);
        }

        /// <summary>Where a seat has got to, x/z, after a second of pressing nothing.</summary>
        private static Vec2 Drift(MatchSim sim, int seat)
        {
            Sims.Step(sim, Sims.Frame(seat), Ticks.Rate);
            PlayerState player = sim.State.Seats[seat];
            return new Vec2(player.Pos.X, player.Pos.Z).Held();
        }

        /// <summary>
        /// Puts a seat afloat at a point over her deck: on it, where the water there is
        /// shallower than a swimmer floats.
        /// </summary>
        private static void Swim(MatchSim sim, int seat, Vec3 pos)
        {
            Sims.Swim(sim, seat, pos);
            PlayerState player = sim.State.Seats[seat];
            player.Pos = player.Pos.WithY(SimMath.Max(player.Pos.Y, pos.Y)).Held();
        }

        /// <summary>Whether some events have a seat going into the water.</summary>
        private static bool EnteredWater(List<SimEvent> events, int seat)
        {
            foreach (SimEvent simEvent in events)
            {
                if (simEvent.Kind == SimEvent.EventKind.EnteredWater && simEvent.Seat == seat)
                {
                    return true;
                }
            }

            return false;
        }

        [Test]
        public void AnIdleSwimmerUpstreamOfADoorwayDriftsTowardItFasterNearer()
        {
            MatchSim far = Sim(1, new Vec3(1.2, 0.6, 0.0), 2.4);
            Swim(far, 0, new Vec3(-3.0, 0.0, 0.0));
            MatchSim near = Sim(1, new Vec3(1.2, 0.6, 0.0), 2.4);
            Swim(near, 0, new Vec3(-1.5, 0.0, 0.0));
            MatchSim still = Sim(1, new Vec3(1.2, 0.6, 0.0), 0.0);
            Swim(still, 0, new Vec3(-1.5, 0.0, 0.0));
            Vec2 wentFar = (Drift(far, 0) - new Vec2(-3.0, 0.0)).Held();
            Vec2 wentNear = (Drift(near, 0) - new Vec2(-1.5, 0.0)).Held();
            Assert.That(far.State.Seats[0].Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
            Assert.That(wentFar.X, Is.GreaterThan(0.1), "drawn toward the doorway");
            Assert.That(wentFar.Y, Is.EqualTo(0.0).Within(0.001), "straight at it");
            Assert.That(wentNear.X, Is.GreaterThan(wentFar.X), "faster nearer");
            Assert.That(Drift(still, 0), Is.EqualTo(new Vec2(-1.5, 0.0)), "with no flow it stays put");
        }

        [Test]
        public void ASwimmerInTheJetIsCarriedAlongItsNormalAndOneBesideItIsNot()
        {
            MatchSim sim = Sim(2, new Vec3(1.2, 0.6, 0.0), 2.4);
            Swim(sim, 0, new Vec3(2.0, 0.0, 0.0));
            Swim(sim, 1, new Vec3(2.0, 0.0, 2.5));
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Sims.Frame(1)), Ticks.Rate);
            PlayerState jet = sim.State.Seats[0];
            PlayerState beside = sim.State.Seats[1];
            Assert.That(jet.Pos.X, Is.GreaterThan(3.0), "carried away from the doorway along its normal");
            Assert.That(jet.Pos.Z, Is.EqualTo(0.0).Within(0.001), "along it");
            Assert.That(
                new Vec2(beside.Pos.X, beside.Pos.Z).Held(), Is.EqualTo(new Vec2(2.0, 2.5)), "beside the jet: still");
        }

        [Test]
        public void ASwimmerBesideAGashTakingWaterIsDrawnTowardHerSide()
        {
            MatchSim sim = Sim(2, new Vec3(0.0, 0.0, 1.0), 0.0, 6.0);
            Sims.Swim(sim, 0, new Vec3(-5.0, 0.0, -6.0));
            Sims.Swim(sim, 1, new Vec3(-5.0, 0.0, -14.0));
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Sims.Frame(1)), Ticks.Rate);
            PlayerState near = sim.State.Seats[0];
            PlayerState far = sim.State.Seats[1];
            Assert.That(near.Pos.Z, Is.GreaterThan(-5.9), "drawn toward her side");
            Assert.That(near.Pos.X, Is.EqualTo(-5.0).Within(0.01), "square to the gash");
            Assert.That(
                new Vec2(far.Pos.X, far.Pos.Z).Held(), Is.EqualTo(new Vec2(-5.0, -14.0)), "beyond current_reach: still");
        }

        [Test]
        public void ASwimmerBesideADoorNamedToTheSkyUnderTheSeaIsDrawnTowardIt()
        {
            MatchSim sim = Sim(2, new Vec3(0.0, 0.0, 1.0), 0.0, 0.0, null, 6.0);
            Sims.Swim(sim, 0, new Vec3(-5.0, 0.0, 6.0));
            Sims.Swim(sim, 1, new Vec3(-5.0, 0.0, 14.0));
            Sims.Step(sim, Sims.Frames(Sims.Frame(0), Sims.Frame(1)), Ticks.Rate);
            PlayerState near = sim.State.Seats[0];
            PlayerState far = sim.State.Seats[1];
            Assert.That(
                near.Pos.Z, Is.LessThan(5.9), "the sea drawn in through her deckhouse door draws it in");
            Assert.That(near.Pos.X, Is.EqualTo(-5.0).Within(0.01), "square to the door");
            Assert.That(
                new Vec2(far.Pos.X, far.Pos.Z).Held(), Is.EqualTo(new Vec2(-5.0, 14.0)), "beyond current_reach: still");
        }

        [Test]
        public void AWaderInShallowFlowingWaterIsPushedDownstream()
        {
            MatchSim sim = Sim(1, new Vec3(0.1, 0.0, 0.0), 0.3);
            Sims.Place(sim, 0, new Vec3(-2.0, 0.0, 0.0));
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            PlayerState wader = sim.State.Seats[0];
            Assert.That(wader.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "still on its feet");
            Assert.That(wader.Pos.X, Is.GreaterThan(-1.97), "pushed toward the doorway the water goes through");
            Assert.That(EnteredWater(events, 0), Is.False);
        }

        [Test]
        public void AWaderWhereDepthTimesSpeedReachesTheLimitIsSweptOffItsFeet()
        {
            MatchSim sim = Sim(1, new Vec3(0.29, 0.0, 0.0), 2.0);
            Sims.Place(sim, 0, new Vec3(-0.8, 0.0, 0.0));
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0));
            PlayerState swept = sim.State.Seats[0];
            Assert.That(swept.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "swept off its feet");
            Assert.That(EnteredWater(events, 0), Is.True, "into the water, as any fall in");
            Sims.Step(sim, Sims.Frame(0));
            Assert.That(swept.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "no footing where it was swept");
        }

        [Test]
        public void APropAfloatDriftsWithTheCurrent()
        {
            List<ShipProp> Props() => new List<ShipProp> { TestData.Crate(new Vec3(-2.0, 0.0, 0.0)) };
            MatchSim flowing = Sim(1, new Vec3(0.6, 0.3, 0.0), 1.0, 0.0, Props());
            MatchSim still = Sim(1, new Vec3(0.6, 0.3, 0.0), 0.0, 0.0, Props());
            foreach (MatchSim sim in new[] { flowing, still })
            {
                Sims.Place(sim, 0, new Vec3(10.0, 0.0, 3.0));
                Sims.Step(sim, Sims.Frame(0), Ticks.Rate * 3);
                Assert.That(sim.State.Props[0].Body, Is.EqualTo(PropState.PropBody.Floating), "afloat");
            }

            Vec3 drifted = flowing.State.Props[0].Pos;
            Vec3 stayed = still.State.Props[0].Pos;
            Assert.That(drifted.X, Is.GreaterThan(stayed.X + 0.1), "carried toward the doorway");
            Assert.That(drifted.Z, Is.EqualTo(stayed.Z).Within(0.001), "straight at it");
        }
    }
}
