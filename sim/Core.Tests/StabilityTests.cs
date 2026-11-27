using System;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_stability.gd. §5b.4 layer 1: the ship's
    /// motion against closed forms on box barges (BoxBarge) — her righting arm on the
    /// wall-sided formula.
    /// test_bow_room_flooded_trims_the_barge_to_7_41_and_3_70_m,
    /// test_free_surface_loss_matches_its_formula,
    /// test_negative_stability_falls_to_the_loll_angle_on_the_seeded_side,
    /// test_rotation_stays_square_through_a_full_roll and test_a_capsize_keeps_its_history
    /// wait for SinkStepper.
    /// </summary>
    public class StabilityTests
    {
        /// <summary>Lever arms within this.</summary>
        private const double Lever = 1e-3;

        [Test]
        public void WallSidedRightingArm()
        {
            // 40 by 10 by 6 m, 3 m deep, her weight 3.78 m over her keel: GM 0.5 m, BM 2.78 m.
            // Wall-sided, until her deck edge dips at 31°: GZ = sin φ (GM + BM tan² φ / 2).
            BoxBarge barge = new BoxBarge(40.0, 10.0, 6.0, 3.0, 3.78);
            ShipStructure structure = barge.Structure();
            SeaPhysics sea = SeaPhysics.LoadDefault(TestData.Root);
            ShipMotion motion = new ShipMotion(structure, sea, 0.0);
            double own = 40.0 * 10.0 * 3.0;
            double[] centre = motion.Centre();
            double bm = 10.0 * 10.0 / (12.0 * 3.0);
            double gm = 1.5 + bm - 3.78;
            foreach (double degrees in new[] { 5.0, 10.0, 15.0, 20.0, 25.0 })
            {
                double[] rotation = Attitude.Rolled(Attitude.Level(), degrees * Math.PI / 180.0);

                // The sea where she displaces her own weight at this list.
                double low = -10.0;
                double high = 10.0;
                for (int step = 0; step < 80; step++)
                {
                    double middle = (low + high) * 0.5;
                    if (motion.LiftUnder(rotation, middle)[(int)ShipMotion.Lift.Volume] < own)
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                double[] lift = motion.LiftUnder(rotation, (low + high) * 0.5);
                double arm = Attitude.Abeam(
                    rotation,
                    lift[(int)ShipMotion.Lift.X] - centre[0],
                    lift[(int)ShipMotion.Lift.Y] - centre[1],
                    lift[(int)ShipMotion.Lift.Z] - centre[2]);
                double phi = degrees * Math.PI / 180.0;
                double expected = Math.Sin(phi) * (gm + (bm * Math.Tan(phi) * Math.Tan(phi) * 0.5));
                Assert.That(arm, Is.EqualTo(expected).Within(Lever), "GZ at " + degrees + "°");
            }
        }
    }
}
