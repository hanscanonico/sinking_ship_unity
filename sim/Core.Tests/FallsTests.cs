using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_falls.gd: the one test of it that asks the
    /// brawl's rules alone. Falling water and air going free hit bodies (#631, Falls).
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_a_body_under_a_pouring_stairwell_is_staggered_and_one_beside_it_is_not,
    /// test_a_body_knocked_down_under_a_pour_is_washed_out_from_under_it,
    /// test_a_pour_under_the_topple_staggers_no_one,
    /// test_a_body_knocked_down_in_water_deep_enough_to_swim_goes_into_it,
    /// test_a_swimmer_under_a_pour_is_dunked_and_thrown_outward and
    /// test_a_swimmer_by_a_pockets_way_out_is_blown_clear_as_its_air_goes_free.
    /// </summary>
    public class FallsTests
    {
        [Test]
        public void TheRulesRejectNegativePourAndBlastValues()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(rules.Problems(), Is.Empty, "the shipped numbers hold");
            (string, Action<BrawlRules>)[] fields =
            {
                ("pour_topple", bad => bad.PourTopple = -1.0),
                ("blast_time", bad => bad.BlastTime = -1.0),
                ("blast_reach", bad => bad.BlastReach = -1.0),
                ("blast_speed", bad => bad.BlastSpeed = -1.0),
                ("blast_full_air", bad => bad.BlastFullAir = -1.0),
            };
            foreach ((string field, Action<BrawlRules> set) in fields)
            {
                BrawlRules bad = rules.Copy();
                set(bad);
                Assert.That(
                    bad.Problems(), Is.EqualTo(new List<string> { "brawl rules: " + field + " must be positive" }), field);
            }
        }
    }
}
