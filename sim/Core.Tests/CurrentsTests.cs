using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_currents.gd: the one test of it that asks the
    /// brawl's rules alone. Moving water moves things (#616, Currents).
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_an_idle_swimmer_upstream_of_a_doorway_drifts_toward_it_faster_nearer,
    /// test_a_swimmer_in_the_jet_is_carried_along_its_normal_and_one_beside_it_is_not,
    /// test_a_swimmer_beside_a_gash_taking_water_is_drawn_toward_her_side,
    /// test_a_swimmer_beside_a_door_named_to_the_sky_under_the_sea_is_drawn_toward_it,
    /// test_a_wader_in_shallow_flowing_water_is_pushed_downstream,
    /// test_a_wader_where_depth_times_speed_reaches_the_limit_is_swept_off_its_feet and
    /// test_a_prop_afloat_drifts_with_the_current.
    /// </summary>
    public class CurrentsTests
    {
        [Test]
        public void TheRulesRejectANegativeReachShareOrToppleLimit()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(rules.Problems(), Is.Empty, "the shipped numbers hold");
            (string, Action<BrawlRules>, string)[] checks =
            {
                ("current_reach", bad => bad.CurrentReach = -1.0, "brawl rules: current_reach must be positive"),
                (
                    "current_wade_share",
                    bad => bad.CurrentWadeShare = -1.0,
                    "brawl rules: current_wade_share must be within 0…1"),
                ("topple_hv", bad => bad.ToppleHv = -1.0, "brawl rules: topple_hv must be positive"),
                ("current_least", bad => bad.CurrentLeast = -1.0, "brawl rules: current_least must not be negative"),
                (
                    "current_least_flow",
                    bad => bad.CurrentLeastFlow = -1.0,
                    "brawl rules: current_least_flow must not be negative"),
            };
            foreach ((string field, Action<BrawlRules> set, string problem) in checks)
            {
                BrawlRules bad = rules.Copy();
                set(bad);
                Assert.That(bad.Problems(), Is.EqualTo(new List<string> { problem }), field);
            }
        }
    }
}
