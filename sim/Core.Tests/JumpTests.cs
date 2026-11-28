using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_jump.gd: the one test of it that asks the
    /// brawl's rules alone. The jump (SH4b, D8): a press from the ground lifts the feet
    /// jump_height and gravity brings them down.
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_a_jump_rises_to_its_height_and_lands, test_holding_jump_does_not_hop_again,
    /// test_a_jump_does_not_clear_a_railing, test_a_jump_reaches_the_hatch_top,
    /// test_a_jump_under_a_low_deck_stops_at_the_ceiling,
    /// test_a_jump_under_a_slab_lands_where_it_rose, test_an_exhausted_seat_cannot_jump,
    /// test_a_jump_costs_stamina, test_no_jump_while_bracing_charging_or_staggered,
    /// test_a_shove_misses_feet_above_its_reach_and_hits_a_low_jumper,
    /// test_a_jumper_shoved_in_the_air_flies_with_full_knockback,
    /// test_a_jump_goes_up_the_worlds_up, test_a_jump_landing_does_not_stagger,
    /// test_air_control_is_limited and test_a_jump_continues_exactly_from_any_snapshot.
    /// </summary>
    public class JumpTests
    {
        [Test]
        public void TheRulesRefuseAJumpOverARailing()
        {
            Assert.That(TestData.Rules().Problems(), Is.Empty, "the shipped numbers hold");
            BrawlRules high = TestData.Rules();
            high.JumpHeight = high.RailingHeight;
            Assert.That(high.Problems(), Is.EqualTo(new List<string> { "brawl rules: jump_height must be below railing_height" }));
            BrawlRules floaty = TestData.Rules();
            floaty.AirControl = 1.5;
            Assert.That(floaty.Problems(), Is.EqualTo(new List<string> { "brawl rules: air_control must be within 0…1" }));
            BrawlRules dear = TestData.Rules();
            dear.JumpCost = dear.StaminaMax + 1.0;
            Assert.That(dear.Problems(), Is.EqualTo(new List<string> { "brawl rules: jump_cost must not exceed stamina_max" }));
        }
    }
}
