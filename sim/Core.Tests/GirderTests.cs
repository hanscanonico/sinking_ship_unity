using System;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_girder.gd. §5b.4 layer 1: her hull as a
    /// girder (HullGirder) against the textbook's closed forms — a load in the middle of a
    /// girder held up evenly bends it by PL/8 there; a load at one end, held up by a lift
    /// that grows toward it as a trimmed box's does, bends it by 4PL/27 a third of the way
    /// along from it — two-thirds of the way from the other end (Rawson &amp; Tupper); and
    /// what no lift meets is taken off along her, so her ends carry none.
    /// </summary>
    public class GirderTests
    {
        /// <summary>A girder cut into this many stations, and the share its moments come within.</summary>
        private const int Stations = 300;
        private const double Within = 0.01;

        [Test]
        public void UniformBoxHasNoBending()
        {
            // A box barge, her weight spread along her as evenly as her lift, nothing in her:
            // afloat and at rest, every station carries no bending at all.
            BoxBarge barge = new BoxBarge(40.0, 10.0, 8.0, 4.0, 3.0);
            barge.SectionLength = 2.0;
            ShipStructure structure = barge.Structure();
            structure.Strength = new GirderStrength();
            structure.Strength.Hog = 50e6;
            structure.Strength.Sag = 50e6;
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            SinkStepper stepper = new SinkStepper(structure, new HitDamage(), sea);
            FloodState state = stepper.Start();
            Assert.That(state.Bending, Is.EqualTo(0.0).Within(1e-9), "no bending in her at rest");
            SinkBake bake = new SinkBake(stepper, sea, 60.0);
            bake.Run(SinkBake.EveryStep);
            Assert.That(bake.Bending(), Is.EqualTo(0.0).Within(1e-9), "nor at any state the bake kept");
        }

        [Test]
        public void LoadAmidshipsGivesPlOver8()
        {
            // A girder 40 m long held up evenly, P in its middle: PL/8, sagging, at its middle.
            double length = 40.0;
            double load = 100.0;
            double[] loads = new double[Stations];
            for (int station = 0; station < Stations; station++)
            {
                loads[station] = -load / Stations;
            }

            loads[(Stations / 2) - 1] += load * 0.5;
            loads[Stations / 2] += load * 0.5;
            double[] bounds = Bounds(length, Stations);
            double[] moments = HullGirder.Moments(bounds, loads);
            int worst = 0;
            for (int at = 0; at < moments.Length; at++)
            {
                if (Math.Abs(moments[at]) > Math.Abs(moments[worst]))
                {
                    worst = at;
                }
            }

            double expected = load * length / 8.0;
            Assert.That(moments[worst], Is.EqualTo(-expected).Within(expected * Within), "PL/8, sagging");
            Assert.That(bounds[worst], Is.EqualTo(0.0).Within(length / Stations), "at her middle");
            Assert.That(moments[0], Is.EqualTo(0.0).Within(1e-9), "none at one end");
            Assert.That(moments[Stations], Is.EqualTo(0.0).Within(1e-9), "nor at the other");
        }

        [Test]
        public void LoadAtOneEndGives4PlOver27AtTwoThirds()
        {
            // P at the after end, held up by a lift (P/L)(4 − 6x/L), x from that end — the lift
            // of a box trimmed by it, its force and its moment the load's: 4PL/27, hogging, a third
            // of the way from the loaded end, two-thirds of the way from the other.
            double length = 40.0;
            double load = 100.0;
            double[] bounds = Bounds(length, Stations);
            double[] loads = new double[Stations];
            for (int station = 0; station < Stations; station++)
            {
                double from = (bounds[station] - bounds[0]) / length;
                double to = (bounds[station + 1] - bounds[0]) / length;

                // The lift on the station: (P/L)(4x − 3x²/L) between its ends, x from the end.
                double lift = load * (((4.0 * to) - (3.0 * to * to)) - ((4.0 * from) - (3.0 * from * from)));
                loads[station] = -lift;
            }

            loads[0] += load;
            double[] moments = HullGirder.Moments(bounds, loads);
            int worst = 0;
            for (int at = 0; at < moments.Length; at++)
            {
                if (Math.Abs(moments[at]) > Math.Abs(moments[worst]))
                {
                    worst = at;
                }
            }

            double expected = 4.0 * load * length / 27.0;
            Assert.That(Math.Abs(moments[worst]), Is.EqualTo(expected).Within(expected * Within), "4PL/27");
            double fromFarEnd = bounds[Stations] - bounds[worst];
            Assert.That(fromFarEnd, Is.EqualTo(length * 2.0 / 3.0).Within(length / Stations), "two-thirds along");
        }

        [Test]
        public void ALoadNoLiftMeetsLeavesHerEndsFree()
        {
            // A load her lift does not meet — she is moving, not at rest — is taken off along her:
            // spread as evenly as her weight it only moves her as one and bends no station; a lone
            // load at her bow leaves neither end carrying any.
            double length = 40.0;
            double load = 100.0;
            double[] bounds = Bounds(length, Stations);
            double[] even = new double[Stations];
            for (int station = 0; station < Stations; station++)
            {
                even[station] = load / Stations;
            }

            double worst = 0.0;
            foreach (double moment in HullGirder.Moments(bounds, even))
            {
                worst = Math.Max(worst, Math.Abs(moment));
            }

            Assert.That(worst, Is.EqualTo(0.0).Within(load * length * 1e-9), "even, no bending anywhere");
            double[] atBow = new double[Stations];
            atBow[Stations - 1] = load;
            double[] moments = HullGirder.Moments(bounds, atBow);
            Assert.That(moments[0], Is.EqualTo(0.0).Within(load * length * 1e-9), "none at her stern");
            Assert.That(moments[Stations], Is.EqualTo(0.0).Within(load * length * 1e-9), "nor at her bow");
            Assert.That(Math.Abs(moments[Stations / 2]), Is.GreaterThan(load * length * 0.01), "but bending between");
        }

        /// <summary>The ends of count even stations along a girder length long.</summary>
        private static double[] Bounds(double length, int count)
        {
            double[] bounds = new double[count + 1];
            for (int at = 0; at < count + 1; at++)
            {
                bounds[at] = (-length * 0.5) + (length * at / count);
            }

            return bounds;
        }
    }
}
