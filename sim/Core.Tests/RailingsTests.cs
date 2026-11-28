using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_railings.gd: the one test of it that asks
    /// Surfaces alone.
    /// Left out until MatchSim is ported, each stepping a match:
    /// test_walking_into_a_railing_is_stopped,
    /// test_quick_shove_from_mid_deck_is_held_by_the_rail, test_quick_shove_when_pinned_vaults,
    /// test_downhill_shove_vaults_from_farther, test_gap_lets_a_body_through,
    /// test_touching_spans_hold_a_body_once, test_a_rail_holds_a_body_that_steps_off_beside_it
    /// and test_a_rail_never_pulls_back_a_vaulter.
    /// </summary>
    public class RailingsTests
    {
        [Test]
        public void ARailingGuardsOnlyItsOwnPlatform()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            int mainDeck = surfaces.Under(new Vec3(-13.0, 0.0, 4.9).Held(), TestData.Rules().StepHeight);
            int poopDeck = TestData.PlatformNamed(layout, "poop deck");

            // From the poop deck's open forward corner, out over the main deck's starboard
            // railing, which stands 1.2 m below.
            Vec3 from = new Vec3(-14.1, 1.2, 4.0).Held();
            Vec3 to = new Vec3(-13.0, 1.2, 5.1).Held();
            Assert.That(
                surfaces.Railed(from, to, mainDeck, TestData.Rules()), Is.True, "the main deck's railing is on that line");
            Assert.That(
                surfaces.Railed(from, to, poopDeck, TestData.Rules()), Is.False, "but it guards nobody on the poop deck");
        }
    }
}
