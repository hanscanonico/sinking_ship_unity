using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_bodies.gd: the one test of it that asks the
    /// brawl's rules alone. Bodies push bodies (§6): their circles separate, and a body that
    /// runs into another hands over part of its speed.
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_a_body_running_into_another_hands_over_part_of_its_speed,
    /// test_a_shoved_body_bowls_over_the_body_it_runs_into,
    /// test_an_exit_a_bowling_causes_is_credited_to_the_shover,
    /// test_walking_into_a_body_pushes_it_on_without_bowling_it_over,
    /// test_a_walker_running_into_a_staggered_body_is_only_stopped_by_it,
    /// test_bodies_already_off_their_feet_only_part,
    /// test_a_front_brace_takes_the_speed_but_keeps_its_feet and
    /// test_a_body_frozen_in_a_hit_stop_takes_no_part.
    /// </summary>
    public class BodiesTests
    {
        [Test]
        public void TheRulesPartBodiesBetweenStickingAndBouncing()
        {
            Assert.That(TestData.Rules().Problems(), Is.Empty, "the shipped numbers hold");
            BrawlRules springy = TestData.Rules();
            springy.BodyRestitution = 1.5;
            Assert.That(springy.Problems(), Is.EqualTo(new List<string> { "brawl rules: body_restitution must be within 0…1" }));
            BrawlRules touchy = TestData.Rules();
            touchy.BodyImpactSpeed = 0.0;
            Assert.That(touchy.Problems(), Is.EqualTo(new List<string> { "brawl rules: body_impact_speed must be positive" }));
        }
    }
}
