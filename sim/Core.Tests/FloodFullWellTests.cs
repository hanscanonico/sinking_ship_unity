using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_full_well.gd. A full open well whose
    /// edges stand under the still sea is the sea's own: nothing comes over its edges
    /// (ShippedWater.Ship), and the solve of its head counts nothing coming over them either —
    /// or its freeing ports pass out what that solve counted on coming in, and the well
    /// drains under the sea it stands open to (#619: the tug's towing deck, 14 cm under the
    /// sea in one step of her seed 1's bake).
    /// </summary>
    public class FloodFullWellTests
    {
        /// <summary>A barge so broad the water in her well barely moves the sea up her.</summary>
        private const double Broad = 1000.0;

        /// <summary>
        /// The well: 20 m along her, 10 m across, its deck 0.6 m under the sea and its edges
        /// 0.1 m under it, full; its freeing ports at its deck; waves cresting 0.25 m over the
        /// sea.
        /// </summary>
        private const double WellLength = 20.0;
        private const double WellBreadth = 10.0;
        private const double WellDeck = -0.6;
        private const double WellEdge = -0.1;
        private const double Ports = 16.0;
        private const double Crest = 0.25;
        private const double StepSeconds = 5.0;

        private static WatchedStepper Stepper()
        {
            BoxBarge barge = new BoxBarge(Broad, Broad, 20.0, 10.0, 0.0);
            barge.SectionLength = Broad / 4.0;
            FloodCell well = barge.Cell(
                "well", new Vec3(0.0, WellDeck, 0.0), new Vec3(WellLength, WellEdge, WellBreadth));
            well.Kind = FloodCell.CellKind.OpenWell;
            well.ShippingEdges = new[]
            {
                BoxBarge.Held(new Vec3(0.0, WellEdge, 0.0)),
                BoxBarge.Held(new Vec3(WellLength, WellEdge, 0.0)),
                BoxBarge.Held(new Vec3(0.0, WellEdge, WellBreadth)),
                BoxBarge.Held(new Vec3(WellLength, WellEdge, WellBreadth)),
            };
            ShipOpening port = new ShipOpening();
            port.Name = "freeing_ports";
            port.Kind = ShipOpening.OpeningKind.FreeingPort;
            port.Joins = new System.Collections.Generic.List<string> { "well", ShipOpening.Sea };
            port.Centre = BoxBarge.Held(new Vec3(WellLength * 0.5, WellDeck + 0.05, 0.0));
            port.Size = BoxBarge.Held(new Vec3(2.0, 0.1, 0.0));
            port.Area = Ports;
            barge.Openings.Add(port);
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            sea.Attitude = false;
            sea.Air = false;
            HitDamage damage = new HitDamage();
            damage.WaveHeight = Crest / sea.WaveReach;
            return new WatchedStepper(barge.Structure(), damage, sea);
        }

        [Test]
        public void AFullWellUnderTheSeaStaysFull()
        {
            WatchedStepper stepper = Stepper();
            FloodState state = stepper.Start();
            double full = stepper.CapacityOf(0);
            state.Water[0] = full;
            state.Heads[0] = stepper.Head(0, full);
            FloodState next = stepper.Step(state, StepSeconds);
            FloodWatch watch = stepper.Watch;
            Assert.That(
                next.Water[0],
                Is.GreaterThanOrEqualTo(full - SinkStepper.SurplusTolerance),
                "it stays full, the sea over it");
            Assert.That(next.Heads[0], Is.GreaterThanOrEqualTo(next.Sea - 1e-3), "its water stands no lower than the sea");
            watch.Close();

            // A step taken outside advance is a cut one, its breaches counted apart.
            FloodWatch.Law law = FloodWatch.Law.DownhillCut;
            Assert.That(
                watch.Counts[(int)law],
                Is.EqualTo(0),
                "its ports pass no water up its head: " + string.Join("; ", watch.Breaches(law)));
        }
    }
}
