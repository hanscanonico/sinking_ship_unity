using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_tiny_cell.gd. A tiny cell held beside
    /// a big room filling from the sea, joined by a wide open hole, as the Titanic's tunnels
    /// stand beside their boiler rooms: it follows the room's level. Held for its stiffness it
    /// passes what its solve said, not all the room's rise in the step, so its water neither
    /// swings each step nor runs past its box and reads as metres of head.
    /// </summary>
    public class FloodTinyCellTests
    {
        /// <summary>The room's water at the start: its surface 1.9 m over its floor.</summary>
        private const double BigStart = 700.0;
        private const int Steps = 80;

        /// <summary>
        /// How far a held tiny cell may stand from the room, how much past its box it may go, and
        /// how much its water may move in a step, the room rising a few cm: the slips of the solve,
        /// in metres and m³.
        /// </summary>
        private const double Level = 0.1;
        private const double Over = 0.2;
        private const double Swing = 1.0;

        /// <summary>
        /// The big room, 14 × 26 m, its floor 8 m under the barge's sea, holed to the sea low in its
        /// side and vented; the tiny cell abaft it, 2.6 × 1.9 × 2.44 m, its whole after end open.
        /// </summary>
        private static readonly Vec3 BigLow = new Vec3(0.0, -8.0, -13.0);
        private static readonly Vec3 BigHigh = new Vec3(14.0, 2.0, 13.0);
        private static readonly Vec3 TinyLow = new Vec3(-2.6, -8.0, 0.0);
        private static readonly Vec3 TinyHigh = new Vec3(0.0, -5.56, 1.9);

        [Test]
        public void ATinyCellStaysWithinItsBox()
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
        public void ATinyCellStandsAtTheRoomsLevel()
        {
            SinkStepper stepper = Stepper();
            FloodState state = Started(stepper);
            double furthest = 0.0;
            for (int step = 0; step < Steps; step++)
            {
                state = stepper.Advance(state);
                furthest = Math.Max(furthest, Math.Abs(state.Heads[1] - state.Heads[0]));
            }

            Assert.That(furthest, Is.LessThanOrEqualTo(Level), "no metres of head a slip past its box would read as");
        }

        [Test]
        public void ATinyCellsWaterDoesNotSwing()
        {
            SinkStepper stepper = Stepper();
            FloodState state = Started(stepper);
            double widest = 0.0;
            for (int step = 0; step < Steps; step++)
            {
                double was = state.Water[1];
                state = stepper.Advance(state);
                widest = Math.Max(widest, Math.Abs(state.Water[1] - was));
            }

            Assert.That(widest, Is.LessThanOrEqualTo(Swing), "it rises with the room, not to and fro");
        }

        [Test]
        public void TheWaterIsConservedOnTheWay()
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

        private static SinkStepper Stepper()
        {
            BoxBarge barge = new BoxBarge(1000.0, 1000.0, 40.0, 20.0, 10.0);
            barge.SectionLength = 100.0;
            barge.Cell("big", BigLow, BigHigh);
            barge.Cell("tiny", TinyLow, TinyHigh);
            barge.Vent("big", new Vec3(7.0, BigHigh.Y, 0.0), 1.0);
            barge.Vent("tiny", new Vec3(-1.3, TinyHigh.Y, 1.0), 0.05);
            barge.Openings.Add(Opening("gash", "big", "sea", new Vec3(7.0, -7.0, BigLow.Z), new Vec3(0.18, 0.0, 1.0)));
            barge.Openings.Add(Opening("join", "tiny", "big", new Vec3(0.0, -6.78, 0.95), new Vec3(0.0, 2.44, 1.9)));
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            sea.Attitude = false;
            return new SinkStepper(barge.Structure(), new HitDamage(), sea);
        }

        private static FloodState Started(SinkStepper stepper)
        {
            FloodState state = stepper.Start();
            state.Water[0] = BigStart;
            state.Heads[0] = stepper.Head(0, BigStart);
            state.Water[1] = stepper.VolumeAt(1, state.Heads[0]);
            state.Heads[1] = stepper.Head(1, state.Water[1]);
            return state;
        }
    }
}
