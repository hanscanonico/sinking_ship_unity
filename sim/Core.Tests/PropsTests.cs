using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_props.gd: the tests of it that ask the
    /// steamer's layout and its Surfaces, or the rules and the match's config, alone.
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_crate_holds_below_its_grip_angle, test_sliding_crate_staggers_a_brawler,
    /// test_shoved_crate_moves_less_than_a_brawler,
    /// test_crate_state_survives_snapshot_continuation, test_a_wall_stops_a_crate,
    /// test_a_crate_breaks_a_span_and_goes_through_it_into_the_sea,
    /// test_a_slow_crate_is_held_by_a_span, test_a_crate_meets_another_where_a_railing_held_it,
    /// test_a_restored_crate_meets_the_spans_its_snapshot_has,
    /// test_a_brace_halves_a_crate_s_knockback_but_does_not_stop_it,
    /// test_a_crate_hit_freezes_the_brawler_and_the_crate_keeps_moving,
    /// test_a_slow_crate_pushes_a_brawler_without_staggering_it,
    /// test_a_push_takes_no_credit_from_a_fresh_shove,
    /// test_a_push_keeps_its_crate_s_fresh_shover_credit,
    /// test_an_exit_a_crate_causes_credits_the_crate_and_its_shover,
    /// test_the_water_floats_a_standing_crate_off_its_floor_and_it_rises_with_it,
    /// test_an_open_deck_s_crate_is_swept_away_at_crate_adrift_depth,
    /// test_a_roofed_crate_is_lost_as_its_top_meets_the_ceiling,
    /// test_a_floating_crate_still_stops_a_body_walking_into_it,
    /// test_a_floating_crate_settles_on_its_floor_as_the_water_falls_back,
    /// test_a_floating_crate_survives_snapshot_continuation,
    /// test_a_brawler_jumps_onto_a_still_crate_and_drops_off_a_sliding_one and
    /// test_a_crate_goes_down_a_stair_opening.
    /// </summary>
    public class PropsTests
    {
        [Test]
        public void TheSteamerSCratesStandClearByTheHatch()
        {
            ShipLayout layout = TestData.Layout("steamer");
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = TestData.Surfaces(layout);

            // Her cargo: the props of hers that are crates, not her lifebuoys (#273).
            List<int> cargo = new List<int>();
            for (int index = 0; index < layout.Props.Count; index++)
            {
                if (layout.Props[index].Kind == "cargo")
                {
                    cargo.Add(index);
                }
            }

            Assert.That(cargo.Count, Is.EqualTo(4), "the hatch carries four crates");
            Rect2 hatch = new Rect2(4.0, -1.0, 4.0, 2.0);
            int onTheLid = 0;
            foreach (int index in cargo)
            {
                ShipProp prop = layout.Props[index];
                int under = surfaces.Under(prop.Pos, rules.StepHeight);
                Assert.That(under, Is.Not.EqualTo(Surfaces.None), "crate " + index + " stands on something");
                Assert.That(surfaces.HeightAt(under, prop.Pos), Is.EqualTo(prop.Pos.Y).Within(0.0001));
                List<Surfaces.Contact> contacts = surfaces.ObstacleContacts(
                    prop.Pos, prop.Radius, prop.Height, rules.StepHeight);
                Assert.That(contacts, Is.Empty, "crate " + index + " is clear of everything");
                if (hatch.HasPoint(new Vec2(prop.Pos.X, prop.Pos.Z)))
                {
                    onTheLid += 1;
                }
                else
                {
                    Assert.That(prop.Pos.Z, Is.LessThan(hatch.Position.Y), "crate " + index + " stowed to port");
                    Assert.That(prop.Pos.X, Is.GreaterThan(hatch.End.X), "forward of the hatch");
                }

                Assert.That(prop.Problems(), Is.Empty);
            }

            Assert.That(onTheLid, Is.EqualTo(2), "two on the hatch's lid");
        }

        [Test]
        public void ACrateDraftAsTallAsACrateIsRefused()
        {
            BrawlRules rules = TestData.Rules();
            ShipProp crateDef = TestData.Layout("steamer").Props[0];
            MatchConfig config = TestData.Config(1, null, 1, TestData.Layout("steamer"));
            Assert.That(config.Problems(), Is.Empty, "the shipped rules float her crates");
            rules.CrateDraft = crateDef.Height;
            config = new MatchConfig(TestData.Root, 1, 1, rules, TestData.Layout("steamer"), TestData.Calm());
            Assert.That(
                config.Problems(),
                Does.Contain("match: crate_draft must be below every crate's height"),
                "a crate floats with its top out of the water");
            rules = TestData.Rules();
            rules.CrateFloatDrag = 1.5;
            rules.CrateFloatPull = 1.5;
            rules.CrateAdriftDepth = rules.CrateLiftDepth;
            Assert.That(
                rules.Problems(),
                Is.EqualTo(
                    new List<string>
                    {
                        "brawl rules: crate_float_drag must not exceed 1",
                        "brawl rules: crate_float_pull must not exceed 1",
                        "brawl rules: crate_adrift_depth must be more than crate_lift_depth",
                    }));
            rules.CrateDraft = 0.0;
            rules.CrateFloatPull = 0.0;
            Assert.That(rules.Problems(), Does.Contain("brawl rules: crate_draft must be positive"));
            Assert.That(rules.Problems(), Does.Contain("brawl rules: crate_float_pull must be positive"));
        }
    }
}
