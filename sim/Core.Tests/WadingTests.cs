using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_wading.gd: the one test of it that asks the
    /// brawl's rules alone. Wading graded by depth: a walk on a wet floor is capped at
    /// wade_speed in a film of water, easing to wade_speed_deep as the water deepens.
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_deeper_water_drags_a_wade_harder, test_the_shipped_wade_is_slower_deep_than_in_a_film,
    /// test_a_body_stands_in_shin_deep_water_without_the_cold,
    /// test_a_swimmer_walking_up_a_heeled_deck_out_of_the_sea_stays_out and
    /// test_a_swimmer_climbs_out_only_where_the_water_is_stand_depth_shallow.
    /// </summary>
    public class WadingTests
    {
        [Test]
        public void TheRulesHoldADeepWadeNoFasterThanAShallowOne()
        {
            Assert.That(TestData.Rules().Problems(), Is.Empty, "the shipped numbers hold");
            Assert.That(TestData.Rules().WadeSpeedDeep, Is.LessThanOrEqualTo(TestData.Rules().WadeSpeed));
            BrawlRules still = TestData.Rules();
            still.WadeSpeedDeep = 0.0;
            Assert.That(still.Problems(), Is.EqualTo(new List<string> { "brawl rules: wade_speed_deep must be positive" }));
            BrawlRules quick = TestData.Rules();
            quick.WadeSpeedDeep = quick.WadeSpeed + 1.0;
            Assert.That(quick.Problems(), Is.EqualTo(new List<string> { "brawl rules: wade_speed_deep must not exceed wade_speed" }));
        }
    }
}
