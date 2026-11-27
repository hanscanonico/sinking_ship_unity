using System;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_air.gd. §5b.4 layer 1: the air in her
    /// cells (SinkAir) against closed forms — Boyle's law in a closed tank under the sea, a
    /// vented one filling to the sea, a pocket's leak by the orifice law, an upturned box
    /// trapping air against its old floor, and the push of squeezed air on the water coming
    /// in. Each in a barge so broad the water in her tanks barely moves the sea up her, her
    /// attitude stage off so she stays as she is set (§5b.3: the stages keep a test
    /// meaningful).
    /// </summary>
    public class AirTests
    {
        /// <summary>The barge: a kilometre square, 40 m deep, floating 20 m deep, so the sea stands at 0.</summary>
        private const double Broad = 1000.0;

        /// <summary>The tank: 10 × 10 m, its floor 10 m under the sea and its ceiling 5 m over that.</summary>
        private const double Floor = -10.0;
        private const double Ceiling = -5.0;

        /// <summary>Its hole to the sea, in its floor.</summary>
        private const double Hole = 0.1;

        [Test]
        public void ClosedTank10MDownFills218M()
        {
            double closed = Boyle();
            Assert.That(closed, Is.EqualTo(2.18).Within(0.005), "the research's worked example");
            foreach (double seconds in new[] { 1.0, 30.0 })
            {
                SinkStepper stepper = Tank(new Vec3(-5.0, Floor, -5.0), new Vec3(5.0, Ceiling, 5.0));
                FloodState state = stepper.Start();
                Assert.That(state.Air[0], Is.EqualTo(500.0).Within(1e-9), "sealed: all its air trapped from the start");
                double risen = 0.0;
                while (state.Seconds < 3600.0)
                {
                    state = stepper.Step(state, seconds);
                    double fill = state.Heads[0] - Floor;

                    // Down by no more than the solve's own slip over its floor (SinkStepper).
                    double slip = SinkStepper.SurplusTolerance / 100.0;
                    Assert.That(
                        fill, Is.GreaterThanOrEqualTo(risen - slip), "never back down at a " + seconds + " s step (R22)");
                    risen = fill;
                }

                Assert.That(risen, Is.EqualTo(closed).Within(1e-3), "2.18 m of its 5 m at a " + seconds + " s step");
                double push = stepper.Pressures(state)[0] - Atmosphere();
                Assert.That(push, Is.EqualTo(state.Sea - state.Heads[0]).Within(1e-3), "its air at the sea's pressure");
            }
        }

        [Test]
        public void VentedCellFillsToTheSeaLevel()
        {
            // The same tank, reaching 5 m out of the sea, its ceiling's vent clear of it.
            SinkStepper stepper = Tank(new Vec3(-5.0, Floor, -5.0), new Vec3(5.0, 5.0, 5.0), 0.0, true);
            FloodState state = Run(stepper, stepper.Start(), 1.0, 3600.0);
            Assert.That(state.Air[0], Is.EqualTo(SinkAir.Free), "its air goes free");
            Assert.That(state.Heads[0], Is.EqualTo(state.Sea).Within(1e-3), "to the sea's level");
            Assert.That(stepper.Pressures(state)[0], Is.EqualTo(0.0), "and holds no pocket");
        }

        [Test]
        public void PocketLeaksAtItsLeakRate()
        {
            // A 1 000 m³ tank under the sea to its ceiling, leaking 10⁻³ m²: the research's
            // pocket that lasts about 2 h (§5b.1).
            double leak = 1e-3;
            SinkStepper stepper = Tank(new Vec3(-5.0, -10.0, -5.0), new Vec3(5.0, 0.0, 5.0), leak);
            FloodState state = Run(stepper, stepper.Start(), 1.0, 600.0);
            SeaPhysics sea = Sea();
            double h = Atmosphere();
            double push = stepper.Pressures(state)[0] - h;

            // The orifice law for air: Cd a √(2 Δp / ρ) at its own density, as free air — Δp the
            // pocket's pressure over the sea's at its ceiling, here at the surface.
            double over = push - Math.Max(state.Sea - 0.0, 0.0);
            double law = sea.Discharge * leak
                * Math.Sqrt(2.0 * sea.Gravity * over * sea.SeaDensity / sea.AirDensity * (h + push) / h);
            double before = state.Air[0];
            FloodState after = stepper.Step(state, 1.0);
            Assert.That(before - after.Air[0], Is.EqualTo(law).Within(law * 1e-6), "the orifice law, a second's leak");
            FloodState gone = state;
            while (gone.Air[0] > sea.PocketLeast && gone.Seconds < 6.0 * 3600.0)
            {
                gone = stepper.Step(gone, 10.0);
            }

            Assert.That(gone.Air[0], Is.LessThan(sea.PocketLeast), "it leaks away");
            double hours = gone.Seconds / 3600.0;
            Assert.That(hours, Is.InRange(1.5, 2.5), "in about 2 h: " + hours + " h");
            Assert.That(gone.Heads[0], Is.EqualTo(0.0).Within(0.01), "the water up to its ceiling");
        }

        [Test]
        public void UpsideDownBoxTrapsAirUnderItsOldFloor()
        {
            // The same box, its hatch in its ceiling, 5 to 10 m under the sea either way up.
            // Upright, the air goes up through the hatch and the sea fills it; upside down, the
            // hatch is under it and the air stays against its old floor, squeezed as the closed
            // tank's is — read from world heights, with no rule for which way up she is.
            SinkStepper upright = Box(new Vec3(-5.0, -10.0, -5.0), new Vec3(5.0, -5.0, 5.0));
            FloodState state = Run(upright, upright.Start(), 1.0, 3600.0);
            Assert.That(upright.Pressures(state)[0], Is.EqualTo(0.0), "upright: its air goes up the hatch");
            Assert.That(state.Heads[0], Is.GreaterThan(-5.0), "and the sea fills it");
            SinkStepper upturned = Box(new Vec3(-5.0, 5.0, -5.0), new Vec3(5.0, 10.0, 5.0));
            FloodState turned = upturned.Start();
            turned.Rotation = new[] { 1.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0, 0.0, -1.0 };

            // The sea meets its hatch the moment it is over: a millisecond, then a second a step.
            turned = Run(upturned, upturned.Step(turned, 1e-3), 1.0, 3600.0);
            Assert.That(turned.Air[0], Is.GreaterThanOrEqualTo(0.0), "upside down: trapped");
            Assert.That(
                turned.Heads[0] - -10.0, Is.EqualTo(Boyle()).Within(2e-3), "against its old floor, as Boyle has it");
        }

        [Test]
        public void TrappedAirSlowsTheInflow()
        {
            // With its water 1 m over its floor, the sea comes into the vented tank by the 9 m
            // head across its hole, and into the closed one by what its squeezed air leaves of
            // it: the orifice law, the pocket's pressure taken off the push.
            SeaPhysics sea = Sea();
            double h = Atmosphere();
            double[] rates = new double[2];
            int which = 0;
            foreach (bool vented in new[] { true, false })
            {
                double top = vented ? 5.0 : Ceiling;
                SinkStepper stepper = Tank(new Vec3(-5.0, Floor, -5.0), new Vec3(5.0, top, 5.0), 0.0, vented);
                FloodState state = stepper.Start();
                while (state.Heads[0] - Floor < 1.0)
                {
                    state = stepper.Step(state, 0.01);
                }

                double push = 0.0;
                if (!vented)
                {
                    push = stepper.Pressures(state)[0] - h;
                    double squeezed = (5.0 * h / (Ceiling - state.Heads[0])) - h;
                    Assert.That(push, Is.EqualTo(squeezed).Within(1e-9), "Boyle's law: 5 H / (5 − fill) − H");
                }

                FloodState next = stepper.Step(state, 0.01);
                double rate = next.Moved[0] / 0.01;
                double law = sea.Discharge * Hole * Math.Sqrt(2.0 * sea.Gravity * (state.Sea - state.Heads[0] - push));
                Assert.That(Math.Abs(rate), Is.EqualTo(law).Within(law * 0.01), "vented " + vented + ": the orifice law");
                rates[which] = Math.Abs(rate);
                which++;
            }

            Assert.That(rates[1], Is.LessThan(rates[0] * 0.9), "the trapped air holds the sea back");
        }

        private static SeaPhysics Sea()
        {
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            sea.Attitude = false;
            return sea;
        }

        /// <summary>The atmosphere's pressure as metres of sea.</summary>
        private static double Atmosphere()
        {
            SeaPhysics sea = Sea();
            return sea.AirPressure / (sea.SeaDensity * sea.Gravity);
        }

        /// <summary>
        /// The broad barge holding one tank from low to high, its air leaking
        /// through leak m², a hole of Hole m² to the sea in its floor; vented to the sky
        /// through its ceiling when vented.
        /// </summary>
        private static SinkStepper Tank(Vec3 low, Vec3 high, double leak = 0.0, bool vented = false)
        {
            BoxBarge barge = new BoxBarge(Broad, Broad, 40.0, 20.0, 10.0);
            barge.SectionLength = 100.0;
            barge.Cell("tank", low, high).LeakArea = leak;
            Vec3 middle = (low + high) * 0.5;
            barge.Hole("tank", new Vec3(middle.X, low.Y, middle.Z), Hole, true);
            if (vented)
            {
                barge.Vent("tank", new Vec3(middle.X, high.Y, middle.Z), 0.01);
            }

            return new SinkStepper(barge.Structure(), new HitDamage(), Sea());
        }

        /// <summary>
        /// The closed tank's water over its floor once it stops: Boyle's law, the air squeezed
        /// from its 5 m to 5 − h until its pressure is the sea's 10 − h under the surface —
        /// (5 − h)(H + 10 − h) = 5 H, H the atmosphere's metres of sea.
        /// </summary>
        private static double Boyle()
        {
            double h = Atmosphere();
            return ((h + 15.0) - Math.Sqrt(((h + 15.0) * (h + 15.0)) - 200.0)) * 0.5;
        }

        /// <summary>A state stepped seconds at a time for span seconds more.</summary>
        private static FloodState Run(SinkStepper stepper, FloodState state, double seconds, double span)
        {
            double until = state.Seconds + span;
            while (state.Seconds < until - 1e-9)
            {
                state = stepper.Step(state, seconds);
            }

            return state;
        }

        /// <summary>
        /// The broad barge holding one box from low to high, a hatch of Hole m²
        /// to the sky in its ceiling.
        /// </summary>
        private static SinkStepper Box(Vec3 low, Vec3 high)
        {
            BoxBarge barge = new BoxBarge(Broad, Broad, 40.0, 20.0, 10.0);
            barge.SectionLength = 100.0;
            barge.Cell("box", low, high);
            Vec3 middle = (low + high) * 0.5;
            barge.Vent("box", new Vec3(middle.X, high.Y, middle.Z), Hole);
            return new SinkStepper(barge.Structure(), new HitDamage(), Sea());
        }
    }
}
