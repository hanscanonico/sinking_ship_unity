using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_flood_over_capacity.gd. No cell keeps water
    /// its box cannot hold while the cell over it has room: past its capacity a cell holds
    /// only the thin surface's few m³, however its held cells' solve together ends. Where
    /// that solve does not close, a pocket of squeezed air one small pipe away must not leave
    /// the rest of the group holding each other at one level, the water each should have
    /// passed on stuck in its box.
    /// </summary>
    public class FloodOverCapacityTests
    {
        private const double StepSeconds = 5.0;
        private const double WingFull = 200.0;

        /// <summary>What the wing holds at the start: three times its box.</summary>
        private const double WingStart = 600.0;
        private const double PocketStart = 100.0;

        /// <summary>A little in the hold, or nothing would hold its head with the wing's.</summary>
        private const double HoldStart = 50.0;

        /// <summary>
        /// The most a full wing holds past its box here: its thin surface of 1 m², over its ceiling
        /// as far as the hold's ceiling stands.
        /// </summary>
        private const double Thin = 5.0;

        /// <summary>
        /// A wing tank 2 m deep under a hold 5 m deep, each 10 × 10 m, a hole of half their floor
        /// between them; beside both, closed but for a pipe low in its side, a tank whose water
        /// stands over that pipe, so its air is trapped. The barge's sea stands at 0.
        /// </summary>
        private static readonly Vec3 WingLow = new Vec3(-5.0, -10.0, -5.0);
        private static readonly Vec3 WingHigh = new Vec3(5.0, -8.0, 5.0);
        private static readonly Vec3 HoldLow = new Vec3(-5.0, -8.0, -5.0);
        private static readonly Vec3 HoldHigh = new Vec3(5.0, -3.0, 5.0);
        private static readonly Vec3 PocketLow = new Vec3(5.0, -10.0, -5.0);
        private static readonly Vec3 PocketHigh = new Vec3(10.0, -3.0, 5.0);

        [Test]
        public void ACellOverCapacityGivesItUpToTheRoomAbove()
        {
            SinkStepper stepper = Stepper();
            FloodState state = Overfilled(stepper);
            Assert.That(state.Water[0], Is.GreaterThan(stepper.CapacityOf(0)), "the wing starts over its box");
            for (int step = 0; step < 4; step++)
            {
                state = stepper.Step(state, StepSeconds);
            }

            Assert.That(state.Water[0], Is.LessThanOrEqualTo(WingFull + Thin), "the wing is back within its box");
            Assert.That(state.Water[1], Is.GreaterThan(WingStart - WingFull), "and the hold has what it gave up");
        }

        [Test]
        public void TheWaterIsConservedOnTheWay()
        {
            SinkStepper stepper = Stepper();
            FloodState state = Overfilled(stepper);
            double before = state.Total();
            for (int step = 0; step < 4; step++)
            {
                state = stepper.Step(state, StepSeconds);
            }

            Assert.That(
                state.Total(), Is.EqualTo(before + state.SeaGiven).Within(1e-6), "water is neither made nor lost");
        }

        private static SeaPhysics Sea()
        {
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            sea.Attitude = false;
            return sea;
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
            barge.Cell("wing", WingLow, WingHigh);
            barge.Cell("hold", HoldLow, HoldHigh);
            barge.Cell("pocket", PocketLow, PocketHigh);
            barge.Vent("hold", new Vec3(0.0, HoldHigh.Y, 0.0), 1.0);
            Vec3 hole = new Vec3(Math.Sqrt(50.0), 0.0, Math.Sqrt(50.0));
            barge.Openings.Add(Opening("wide", "wing", "hold", new Vec3(0.0, WingHigh.Y, 0.0), hole));
            ShipOpening pipe = Opening(
                "pipe", "wing", "pocket", new Vec3(PocketLow.X, -9.5, 0.0), new Vec3(0.0, 0.5, 0.5));
            barge.Openings.Add(pipe);
            return new NeverCloses(barge.Structure(), new HitDamage(), Sea());
        }

        /// <summary>
        /// The state with the wing over its capacity, as a slip leaves it, and the pocket's air
        /// trapped under its water.
        /// </summary>
        private static FloodState Overfilled(SinkStepper stepper)
        {
            FloodState state = stepper.Start();
            state.Water[0] = WingStart;
            state.Water[1] = HoldStart;
            state.Water[2] = PocketStart;
            state.Heads[0] = stepper.Head(0, WingStart);
            state.Heads[1] = stepper.Head(1, HoldStart);
            state.Heads[2] = stepper.Head(2, PocketStart);
            state.Air[2] = 250.0;
            return state;
        }

        /// <summary>
        /// A stepper whose solve together never closes, so every group of held cells takes the
        /// way out it takes on a real ship's kinks.
        /// </summary>
        private sealed class NeverCloses : SinkStepper
        {
            public NeverCloses(ShipStructure structure, HitDamage damage, SeaPhysics sea)
                : base(structure, damage, sea)
            {
            }

            protected override bool SolveTogether(
                int[] held, FloodState state, double[] heads, double sea, double seconds)
            {
                return false;
            }
        }
    }
}
