using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Net;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/net/test_contact_watch.gd. The online prediction's
    /// contact watch counts her water (#626, ContactWatch): a body a current carries comes
    /// faster than the rules move anything (BrawlRules.FastestSpeed), so a seat it may reach
    /// over the span is not clear of it; far from any flowing opening the watch answers as it
    /// did without water.
    /// </summary>
    public class ContactWatchTests
    {
        /// <summary>How long the seat's predicted path runs, in seconds.</summary>
        private const double Span = 0.3;

        /// <summary>
        /// The water through the doorway, m³ a second: u0 there is √(2 g Δh) across its 2.4 m
        /// head, near 6.9 m/s.
        /// </summary>
        private const double Flow = 20.0;

        /// <summary>
        /// A schedule of the test's own: her poses as a calm deck's, the after half's water to
        /// the deckhead and the fore half's 0.6 m deep, its flow passing the doorway between.
        /// </summary>
        private sealed class Flowing : SinkSchedule
        {
            public ShipStructure Structure = null!;
            public double[] Levels = Array.Empty<double>();
            public double Flow;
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
                pose.Passages = new List<string> { "door" };
                pose.Flows = new[] { Flow };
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

        /// <summary>The flat deck's after and fore halves, joined by a doorway 1 m wide at x = 0.</summary>
        private static ShipStructure Structure()
        {
            ShipStructure made = new ShipStructure();
            made.Cells = new List<FloodCell>
            {
                Cell("aft", new Vec3(-15.0, 0.0, -4.0), new Vec3(0.0, 3.0, 4.0)),
                Cell("fore", new Vec3(0.0, 0.0, -4.0), new Vec3(15.0, 3.0, 4.0)),
            };
            ShipOpening door = new ShipOpening();
            door.Name = "door";
            door.Kind = ShipOpening.OpeningKind.Door;
            door.Joins = new List<string> { "aft", "fore" };
            door.Centre = new Vec3(0.0, 1.0, 0.0);
            door.Size = new Vec3(0.0, 2.0, 1.0);
            made.Openings = new List<ShipOpening> { door };
            return made;
        }

        /// <summary>A two-seat match on the flat deck, so many m³ a second passing its doorway.</summary>
        private static MatchSim Sim(double flow)
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            layout.Structure = Structure();
            MatchConfig config = TestData.Config(2, TestData.Calm(), 1, layout);
            Flowing flowing = (Flowing)config.ScheduleAs(
                (scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot) =>
                    new Flowing(scenario, freeboard, sinkStream, structure, sea, chosen, dataRoot))!;
            flowing.Structure = layout.Structure;
            flowing.Levels = new[] { layout.Freeboard + 3.0, layout.Freeboard + 0.6 };
            flowing.Flow = flow;
            return MatchSim.Create(config);
        }

        /// <summary>
        /// Seat 0 standing at a point for Span, seat 1 just beyond the reach the rules alone
        /// give over it, at the point plus a way: whether the watch has seat 0 clear.
        /// </summary>
        private static bool Clear(MatchSim sim, Vec3 at, Vec3 way)
        {
            BrawlRules rules = sim.Config.Rules;
            List<Vec3> path = new List<Vec3>();
            for (int index = 0; index < Ticks.FromSeconds(Span) + 1; index++)
            {
                path.Add(at);
            }

            double span = (path.Count - 1) * Ticks.SecondsPerTick;
            double reach = (2.0 * rules.BodyRadius) + rules.ShoveReach + (rules.FastestSpeed() * span);
            Sims.Place(sim, 0, at);
            Sims.Place(sim, 1, at + (way * (reach + 0.05)));
            return new ContactWatch(sim.Config, sim.Schedule).Clear(sim.Snapshot(), 0, path, 0);
        }

        [Test]
        public void ABodyTheCurrentCarriesTowardTheSeatIsNear()
        {
            Vec3 at = new Vec3(0.5, 0.0, 0.0);
            Vec3 left = new Vec3(-1.0, 0.0, 0.0);
            Assert.That(Clear(Sim(0.0), at, left), Is.True, "still water: beyond the rules' reach");
            Assert.That(Clear(Sim(Flow), at, left), Is.False, "drawn to the doorway, it may reach her");
        }

        [Test]
        public void FarFromAnyFlowingOpeningTheWatchAnswersAsWithoutWater()
        {
            Vec3 at = new Vec3(14.0, 0.0, 0.0);
            Vec3 left = new Vec3(-1.0, 0.0, 0.0);
            Assert.That(Clear(Sim(Flow), at, left), Is.True, "beyond the rules' reach");
            Assert.That(Clear(Sim(0.0), at, left), Is.True, "the same in still water");
        }
    }
}
