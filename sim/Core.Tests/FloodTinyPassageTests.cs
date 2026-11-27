using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_tiny_passage.gd. A tiny cell held
    /// between two big rooms, its whole ends open to both, as the Titanic's tunnels stand
    /// between their boiler rooms: water runs through it from the room filling from the sea
    /// to the dry one beyond. Its solve passes the step's water in and on out, and the sweep,
    /// turning round every step, reaches the way out first one step in two: there the tiny
    /// cell must not give only what it held, then take all the step's water in and stand
    /// metres past its box (the Titanic's tunnel 5, 20 m³ in its 11.5 on seed 3, #627).
    /// </summary>
    public class FloodTinyPassageTests
    {
        /// <summary>The filling room's water at the start: its surface 1.9 m over its floor.</summary>
        private const double FullStart = 700.0;
        private const int Steps = 60;

        /// <summary>How much past its box the tiny cell may go: the slip of its solve, in m³.</summary>
        private const double Over = 0.2;

        /// <summary>
        /// The room filling, 14 × 10 × 26 m, its floor 8 m under the barge's sea, holed to the sea
        /// low in its side; the tiny cell abaft it, 2.6 × 2.44 × 1.9 m; the dry room abaft that.
        /// </summary>
        private static readonly Vec3 FullLow = new Vec3(0.0, -8.0, -13.0);
        private static readonly Vec3 FullHigh = new Vec3(14.0, 2.0, 13.0);
        private static readonly Vec3 TinyLow = new Vec3(-2.6, -8.0, 0.0);
        private static readonly Vec3 TinyHigh = new Vec3(0.0, -5.56, 1.9);
        private static readonly Vec3 DryLow = new Vec3(-16.6, -8.0, -13.0);
        private static readonly Vec3 DryHigh = new Vec3(-2.6, 2.0, 13.0);

        [Test]
        public void WaterRunningThroughATinyCellKeepsItWithinItsBox()
        {
            SinkStepper stepper = Stepper();
            FloodState state = Started(stepper);
            double most = 0.0;
            for (int step = 0; step < Steps; step++)
            {
                state = stepper.Advance(state);
                most = Math.Max(most, state.Water[1]);
            }

            Assert.That(most, Is.LessThanOrEqualTo(stepper.CapacityOf(1) + Over), "within its box by a small slip");
        }

        [Test]
        public void WaterRunningThroughTwoTinyCellsKeepsBothWithinTheirBoxes()
        {
            SinkStepper stepper = Stepper(true);
            FloodState state = Started(stepper);
            double most = 0.0;
            for (int step = 0; step < Steps; step++)
            {
                state = stepper.Advance(state);
                for (int cell = 0; cell < stepper.Capacities().Length; cell++)
                {
                    if (stepper.CellName(cell).StartsWith("tiny", StringComparison.Ordinal))
                    {
                        most = Math.Max(most, state.Water[cell] - stepper.CapacityOf(cell));
                    }
                }
            }

            Assert.That(most, Is.LessThanOrEqualTo(Over), "within their boxes by a small slip");
        }

        [Test]
        public void WaterRunningThroughATinyCellIsConserved()
        {
            SinkStepper stepper = Stepper();
            FloodState state = Started(stepper);
            double before = state.Total();
            for (int step = 0; step < Steps; step++)
            {
                state = stepper.Advance(state);
            }

            Assert.That(state.Total(), Is.EqualTo(before + state.SeaGiven).Within(1e-6), "neither made nor lost");
        }

        private static ShipOpening Opening(string openingName, string first, string second, Vec3 centre, Vec3 size)
        {
            ShipOpening made = new ShipOpening();
            made.Name = openingName;
            made.Kind = ShipOpening.OpeningKind.Gash;
            made.Joins = new List<string> { first, second };
            made.Centre = centre;
            made.Size = size;
            made.Area = (size.X * size.Y) + (size.Y * size.Z) + (size.X * size.Z);
            return made;
        }

        /// <summary>
        /// With twice, a second tiny cell abaft the first, the dry room abaft that: the
        /// sweep turned round reaches both ways out before either way in.
        /// </summary>
        private static SinkStepper Stepper(bool twice = false)
        {
            BoxBarge barge = new BoxBarge(1000.0, 1000.0, 40.0, 20.0, 10.0);
            barge.SectionLength = 100.0;
            Vec3 shift = twice ? new Vec3(-TinyHigh.X + TinyLow.X, 0.0, 0.0) : Vec3.Zero;
            barge.Cell("full", FullLow, FullHigh);
            barge.Cell("tiny", TinyLow, TinyHigh);
            barge.Cell("dry", DryLow + shift, DryHigh + shift);
            barge.Vent("full", new Vec3(7.0, FullHigh.Y, 0.0), 1.0);
            barge.Vent("tiny", new Vec3(-1.3, TinyHigh.Y, 1.0), 0.05);
            barge.Vent("dry", new Vec3(-9.6, DryHigh.Y, 0.0) + shift, 1.0);
            barge.Openings.Add(Opening("gash", "full", "sea", new Vec3(7.0, -7.0, FullLow.Z), new Vec3(0.6, 0.0, 1.0)));
            barge.Openings.Add(Opening("in", "tiny", "full", new Vec3(0.0, -6.78, 0.95), new Vec3(0.0, 2.44, 1.9)));
            string last = "tiny";
            if (twice)
            {
                barge.Cell("tiny_aft", TinyLow + shift, TinyHigh + shift);
                barge.Vent("tiny_aft", new Vec3(-3.9, TinyHigh.Y, 1.0), 0.05);
                barge.Openings.Add(
                    Opening("between", "tiny_aft", "tiny", new Vec3(-2.6, -6.78, 0.95), new Vec3(0.0, 2.44, 1.9)));
                last = "tiny_aft";
            }

            barge.Openings.Add(
                Opening("out", "dry", last, new Vec3(-2.6, -6.78, 0.95) + shift, new Vec3(0.0, 2.44, 1.9)));
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            sea.Attitude = false;
            return new SinkStepper(barge.Structure(), new HitDamage(), sea);
        }

        private static FloodState Started(SinkStepper stepper)
        {
            FloodState state = stepper.Start();
            state.Water[0] = FullStart;
            state.Heads[0] = stepper.Head(0, FullStart);
            return state;
        }
    }
}
