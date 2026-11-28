using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_wet_grip.gd: the one test of it that asks the
    /// brawl's rules alone. Wet grip (#620): a body standing in water holds a tilted deck less.
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_a_body_holds_a_deck_dry_that_it_slides_on_in_water,
    /// test_deeper_water_lowers_the_slope_a_body_holds_at and
    /// test_sure_footing_still_holds_steeper_in_the_same_water.
    /// </summary>
    public class WetGripTests
    {
        [Test]
        public void TheRulesHoldWetGripWithin0To1()
        {
            Assert.That(TestData.Rules().Problems(), Is.Empty, "the shipped numbers hold");
            foreach (double grip in new[] { -0.1, 1.1 })
            {
                BrawlRules rules = TestData.Rules();
                rules.WetGrip = grip;
                Assert.That(rules.Problems(), Is.EqualTo(new List<string> { "brawl rules: wet_grip must be within 0…1" }), "wet_grip " + grip);
            }
        }
    }
}
