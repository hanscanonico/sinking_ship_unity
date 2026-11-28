using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_furniture.gd: the tests of it that ask
    /// a prop's kind or the brawl's rules alone.
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_a_table_stands_in_the_water_until_it_floats,
    /// test_a_chair_afloat_in_water_wavering_at_its_draft_is_announced_once,
    /// test_furniture_afloat_rides_pressed_under_a_roof_where_cargo_is_lost,
    /// test_furniture_falling_into_the_water_comes_down_afloat_where_cargo_is_lost,
    /// test_a_walker_pushes_a_chair_before_it_and_leans_on_cargo,
    /// test_a_shove_sends_a_light_prop_no_faster_than_itself,
    /// test_a_laden_crate_is_sent_to_the_bit_as_before_furniture,
    /// test_a_chair_running_into_a_body_never_staggers_it_as_a_table_does and
    /// test_a_table_has_a_lid_to_stand_on_and_a_chair_none.
    /// </summary>
    public class FurnitureTests
    {
        [Test]
        public void AKindOfFurnitureIsChecked()
        {
            PropKind kind = new PropKind();
            kind.Lid = true;
            kind.GivesWay = true;
            Assert.That(
                kind.Problems(), Does.Contain("prop kind: only a solid one has a lid, gives way or is harmless"));
            kind.Solid = true;
            kind.Radius = 0.5;
            kind.Height = 0.75;
            kind.Draft = 0.8;
            Assert.That(
                kind.Problems(), Does.Contain("prop kind: a draft is 0 or more, and no deeper than its height"));
            kind.Draft = 0.6;
            Assert.That(kind.Problems(), Is.Empty);
            PropKinds kinds = new PropKinds(TestData.Root);
            foreach (string name in new[] { "dining_table", "dining_chair" })
            {
                Assert.That(kinds.Named(name)!.Problems(), Is.Empty, name);
            }
        }

        [Test]
        public void AnAgroundSlackAsDeepAsTheWaterThatLiftsCargoIsRefused()
        {
            BrawlRules rules = TestData.Rules();
            rules.CrateAgroundSlack = rules.CrateLiftDepth;
            Assert.That(
                rules.Problems(), Does.Contain("brawl rules: crate_aground_slack must be less than crate_lift_depth"));
        }
    }
}
