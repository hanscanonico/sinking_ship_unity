using System;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_shipped_water.gd. §5b.4 layer 1: green
    /// water (ShippedWater) against closed forms — an open well in a still sea takes nothing
    /// over its edge until the edge is under; in a seaway it ships the weir's depth^1.5 over
    /// an edge, level or sloping.
    /// Of test_a_still_sea_ships_nothing_until_the_edge_is_under only what asks
    /// ShippedWater itself is here: its first and last parts step a SinkStepper.
    /// test_freeing_ports_hold_the_well_where_shipping_equals_draining and
    /// test_water_on_a_wide_deck_heels_her_more_than_in_a_narrow_tank wait for SinkStepper;
    /// test_the_sea_is_drawn_once_after_the_first_hits_draws and
    /// test_a_still_sea_draws_nothing for HitMapper, SinkScenario and ShipLayout.
    /// </summary>
    public class ShippedWaterTests
    {
        /// <summary>A barge so broad the water in her well barely moves the sea up her.</summary>
        private const double Broad = 1000.0;

        /// <summary>
        /// The well: 20 m along her, 10 m across, its deck 0.25 m under the sea and its two
        /// long edges — its bulwarks' tops — 0.25 m over it (heights a float holds exactly).
        /// </summary>
        private const double WellLength = 20.0;
        private const double WellBreadth = 10.0;
        private const double WellDeck = -0.25;
        private const double WellEdge = 0.25;

        /// <summary>Freeing ports at the well's deck, both sides together, in m².</summary>
        private const double Ports = 16.0;

        /// <summary>Flows within this share of their closed forms.</summary>
        private const double Share = 1e-9;

        [Test]
        public void AStillSeaShipsNothingUntilTheEdgeIsUnder()
        {
            ShipStructure structure = BargeWithWell(false);

            // The same edges under a still sea 0.25 m over them: a weir into the dry well.
            SeaPhysics sea = Flows();
            ShippedWater shipped = new ShippedWater(structure, 0.0, sea);
            shipped.Begin(Attitude.Level(), 0.0);
            Assert.That(shipped.Into(0, WellDeck), Is.EqualTo(0.0), "the edge over the sea: nothing");
            shipped.Begin(Attitude.Level(), 0.5);
            double weir = sea.ShippingDischarge * Math.Sqrt(2.0 * sea.Gravity) * 2.0 * WellLength;
            double expected = weir * Math.Pow(0.25, 1.5);
            Assert.That(
                shipped.Into(0, WellDeck),
                Is.EqualTo(expected).Within(expected * Share),
                "the edge 0.25 m under: discharge × 2L × √(2g) × 0.25^1.5");
        }

        [Test]
        public void AWaveShipsTheWeirsDepthToTheOneAndAHalfOverAnEdge()
        {
            // A crest 0.5 m over the still sea; the edges 0.25 m over it: q = discharge × L ×
            // √(2g) × 0.25^1.5 an edge. Pitched, each edge slopes: along it the crest's depth over
            // it runs straight from u0 to u1, and q = discharge × √(2g) × L (u0^2.5 − u1^2.5) /
            // (2.5 (u0 − u1)), where it stays over the edge. Once the well's own water stands over
            // the edge, the crest comes over that water and it goes back over the edge into the
            // trough: halfway between the edge and the crest, as much each way.
            SeaPhysics sea = Flows();
            ShipStructure structure = BargeWithWell(false);
            ShippedWater shipped = new ShippedWater(structure, WavesReaching(0.5), sea);
            double rate = sea.ShippingDischarge * Math.Sqrt(2.0 * sea.Gravity);
            shipped.Begin(Attitude.Level(), 0.0);
            double levelEdges = rate * 2.0 * WellLength * Math.Pow(0.25, 1.5);
            Assert.That(
                shipped.Into(0, WellDeck), Is.EqualTo(levelEdges).Within(levelEdges * Share), "level edges, a dry well");
            Assert.That(shipped.Into(0, 0.375), Is.EqualTo(0.0), "its water halfway to the crest: no more");
            Assert.That(shipped.Into(0, 0.4), Is.LessThan(0.0), "over that, it goes back over");
            double[] pitch = Attitude.Pitched(Attitude.Level(), 0.5 * Math.PI / 180.0);
            double[] up = Attitude.Up(pitch);
            shipped.Begin(pitch, 0.0);
            double u0 = 0.5 - ((up[0] * 0.0) + (up[1] * WellEdge));
            double u1 = 0.5 - ((up[0] * WellLength) + (up[1] * WellEdge));
            Assert.That(u1, Is.GreaterThan(0.0), "the crest over the whole sloping edge");
            double sloping = 2.0 * rate * WellLength * (Math.Pow(u0, 2.5) - Math.Pow(u1, 2.5)) / (2.5 * (u0 - u1));
            Assert.That(
                shipped.Into(0, WellDeck), Is.EqualTo(sloping).Within(sloping * 1e-6), "a sloping edge's integral");
        }

        /// <summary>
        /// The sea's constants with the attitude and air stages off: water moves, every cell's
        /// air goes free, and she only heaves.
        /// </summary>
        private static SeaPhysics Flows()
        {
            SeaPhysics flows = SeaPhysics.LoadDefault(TestData.Root);
            flows.Attitude = false;
            flows.Air = false;
            return flows;
        }

        /// <summary>The wave height whose crest stands reach over the still sea.</summary>
        private static double WavesReaching(double reach)
        {
            return reach / SeaPhysics.LoadDefault(TestData.Root).WaveReach;
        }

        /// <summary>
        /// A broad barge, the sea at 0 up her, with the open well and — when ports — its
        /// freeing ports.
        /// </summary>
        private static ShipStructure BargeWithWell(bool ports)
        {
            BoxBarge barge = new BoxBarge(Broad, Broad, 20.0, 10.0, 0.0);
            barge.SectionLength = Broad / 4.0;
            FloodCell well = barge.Cell(
                "well", new Vec3(0.0, WellDeck, 0.0), new Vec3(WellLength, WellEdge, WellBreadth));
            well.Kind = FloodCell.CellKind.OpenWell;
            well.ShippingEdges = new[]
            {
                new Vec3(0.0, WellEdge, 0.0),
                new Vec3(WellLength, WellEdge, 0.0),
                new Vec3(0.0, WellEdge, WellBreadth),
                new Vec3(WellLength, WellEdge, WellBreadth),
            };
            if (ports)
            {
                ShipOpening port = new ShipOpening();
                port.Name = "freeing_ports";
                port.Kind = ShipOpening.OpeningKind.FreeingPort;
                port.Joins = new System.Collections.Generic.List<string> { "well", ShipOpening.Sea };
                port.Centre = new Vec3(WellLength * 0.5, WellDeck + 0.05, 0.0);
                port.Size = new Vec3(2.0, 0.1, 0.0);
                port.Area = Ports;
                barge.Openings.Add(port);
            }

            return barge.Structure();
        }
    }
}
