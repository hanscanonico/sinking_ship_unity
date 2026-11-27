using System;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_hydrostatics.gd: the tests of a cell's
    /// water at any attitude (TiltedBox).
    /// test_box_cut_matches_monte_carlo_at_random_attitudes, test_box_cut_is_exact_upright,
    /// test_box_barge_floats_at_its_draught, test_section_cut_works_upside_down and
    /// test_tilted_box_water_matches_the_cut_at_random_attitudes wait for Hydrostatics;
    /// until then TiltedBoxGoldenTests holds the box's volumes, centres and heights to Godot's.
    /// </summary>
    public class HydrostaticsTests
    {
        [Test]
        public void TiltedBoxHeightFollowsItsTurns()
        {
            // The same water asked of one box at one attitude after another, and turned back: at
            // each the height a box only ever turned there gives it, to the last bit.
            Vec3 low = new Vec3(4.0, -2.5, -3.75);
            Vec3 high = new Vec3(15.0, 0.0, 3.75);
            double capacity = 11.0 * 2.5 * 7.5;
            TiltedBox box = new TiltedBox(low, high, capacity, 1.0);
            double water = capacity * 0.3;
            double[][] ups =
            {
                new[] { 0.0, 1.0, 0.0 },
                new[] { 0.28, 0.95, 0.14 },
                new[] { -0.6, 0.7, 0.39 },
                new[] { 0.28, 0.95, 0.14 },
                new[] { 0.0, 1.0, 0.0 },
            };
            for (int at = 0; at < ups.Length; at++)
            {
                double[] up = ups[at];
                double length = Math.Sqrt((up[0] * up[0]) + (up[1] * up[1]) + (up[2] * up[2]));
                box.Turn(up[0] / length, up[1] / length, up[2] / length);
                TiltedBox fresh = new TiltedBox(low, high, capacity, 1.0);
                fresh.Turn(up[0] / length, up[1] / length, up[2] / length);
                Assert.That(box.Height(water), Is.EqualTo(fresh.Height(water)), "attitude " + at);
            }
        }

        [Test]
        public void TiltedBoxSidewaysShareScalesItsWaterShiftAcross()
        {
            // The same water in the same box at the same heel: with a sideways share of 0.25 its
            // centre lies a quarter as far across from the box's middle as with the whole shift,
            // and along her and up it lies where the whole box puts it.
            Vec3 low = new Vec3(-40.0, -3.0, -14.0);
            Vec3 high = new Vec3(40.0, 0.0, 14.0);
            double capacity = 80.0 * 3.0 * 28.0 * 0.95;
            double heel = 12.0 * Math.PI / 180.0;
            TiltedBox whole = new TiltedBox(low, high, capacity, 1.0);
            TiltedBox quarter = new TiltedBox(low, high, capacity, 1.0, 0.25);
            double water = capacity * 0.3;
            foreach (TiltedBox box in new[] { whole, quarter })
            {
                box.Turn(0.0, Math.Cos(heel), Math.Sin(heel));
            }

            double[] full = whole.Centre(whole.Height(water));
            double[] cut = quarter.Centre(quarter.Height(water));
            Assert.That(Math.Abs(full[2]), Is.GreaterThan(1.0), "the whole shift moves her water across");
            Assert.That(cut[2], Is.EqualTo(full[2] * 0.25).Within(1e-9), "a quarter as far across");
            Assert.That(cut[0], Is.EqualTo(full[0]), "along her as the whole box");
            Assert.That(cut[1], Is.EqualTo(full[1]), "up as the whole box");
        }

        [Test]
        public void ACellShiftsItsWaterWhollyUnlessTold()
        {
            // A cell's sideways share is 1 unless its data says otherwise, and a box given it is
            // the box given none, to the last bit.
            Assert.That(new FloodCell().Sideways, Is.EqualTo(1.0), "a cell's water shifts wholly by default");
            Vec3 low = new Vec3(4.0, -2.5, -3.75);
            Vec3 high = new Vec3(15.0, 0.0, 3.75);
            double capacity = 11.0 * 2.5 * 7.5;
            TiltedBox plain = new TiltedBox(low, high, capacity, 1.0);
            TiltedBox whole = new TiltedBox(low, high, capacity, 1.0, 1.0);
            foreach (TiltedBox box in new[] { plain, whole })
            {
                box.Turn(0.28, 0.95, 0.14);
            }

            double water = capacity * 0.4;
            Assert.That(whole.Centre(whole.Height(water)), Is.EqualTo(plain.Centre(plain.Height(water))));
        }
    }
}
