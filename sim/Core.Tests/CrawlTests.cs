using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_crawl.gd: the tests of it that ask the
    /// brawl's rules and a ship's Surfaces alone. Crawling (#148, part 2): a body crawls
    /// wherever the headroom over its floor is less than body_height and at least crawl_height.
    /// Where the Godot test reads a match's Surfaces, they are made here as a match makes them
    /// (TestData.MatchSurfaces).
    /// Left out until MatchSim is ported (#11), each playing a match:
    /// test_a_body_walking_under_a_low_ceiling_crawls_and_stands_again_past_it,
    /// test_no_body_goes_under_a_ceiling_lower_than_crawl_height, test_a_crawler_cannot_jump,
    /// test_a_crawler_in_a_flooding_crawl_space_swims_and_breathes_in_its_pocket and
    /// test_the_roof_parts_a_crawler_from_those_on_it_and_a_shove_beside_it_lands.
    /// </summary>
    public class CrawlTests
    {
        [Test]
        public void TheRulesHoldACrawlUnderAStandingBody()
        {
            Assert.That(TestData.Rules().Problems(), Is.Empty, "the shipped numbers hold");
            Assert.That(TestData.Rules().CrawlHeight, Is.LessThan(TestData.Rules().BodyHeight));
            Assert.That(TestData.Rules().CrawlSpeed, Is.LessThan(TestData.Rules().WalkSpeed));
            BrawlRules tall = TestData.Rules();
            tall.CrawlHeight = tall.BodyHeight;
            Assert.That(tall.Problems(), Is.EqualTo(new List<string> { "brawl rules: crawl_height must be below body_height" }));
            BrawlRules flat = TestData.Rules();
            flat.CrawlHeight = 0.0;
            Assert.That(flat.Problems(), Is.EqualTo(new List<string> { "brawl rules: crawl_height must be positive" }));
            BrawlRules still = TestData.Rules();
            still.CrawlSpeed = 0.0;
            Assert.That(still.Problems(), Is.EqualTo(new List<string> { "brawl rules: crawl_speed must be positive" }));
            BrawlRules quick = TestData.Rules();
            quick.CrawlSpeed = quick.WalkSpeed + 1.0;
            Assert.That(quick.Problems(), Is.EqualTo(new List<string> { "brawl rules: crawl_speed must not exceed walk_speed" }));
        }

        /// <summary>The flat deck with a roof over x 0…4 at a height, as a match's Surfaces have her.</summary>
        private static Surfaces Roofed(double height)
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            layout.Platforms = new List<ShipPlatform>(layout.Platforms);
            ShipPlatform roof = new ShipPlatform();
            roof.Name = "roof";
            roof.Area = new Rect2(0.0, -4.0, 4.0, 8.0);
            roof.Height = height;
            layout.Platforms.Add(roof);
            return TestData.MatchSurfaces(layout, TestData.MatchPose(layout));
        }

        [Test]
        public void ALandingFoundAlreadyGivesTheHeightAndHeadroomAskedAfresh()
        {
            // MatchView finds each body's landing once a frame and hands it on (height_on).
            BrawlRules rules = TestData.Rules();
            Surfaces surfaces = Roofed(1.0);
            foreach (Vec3 feet in new[]
                {
                    new Vec3(2.0, 0.0, 0.0),
                    new Vec3(-3.0, 0.0, 0.0),
                    new Vec3(6.0, 0.0, 1.0),
                    new Vec3(2.0, 1.0, 0.0),
                    new Vec3(0.0, -30.0, 0.0),
                    new Vec3(400.0, 0.0, 0.0),
                })
            {
                int ground = surfaces.Landing(feet);
                Assert.That(
                    rules.HeightOn(surfaces, feet, ground), Is.EqualTo(rules.HeightAt(surfaces, feet)), TestData.Text(feet));
                Assert.That(
                    rules.HeadroomOn(surfaces, feet, ground), Is.EqualTo(rules.Headroom(surfaces, feet)), TestData.Text(feet));
            }

            Vec3 underRoof = new Vec3(2.0, 0.0, 0.0);
            int landing = surfaces.Landing(underRoof);
            Assert.That(rules.HeightOn(surfaces, underRoof, landing), Is.EqualTo(rules.CrawlHeight), "under the roof");
            Assert.That(
                rules.HeadroomOn(surfaces, underRoof, Surfaces.None), Is.EqualTo(double.PositiveInfinity), "over nothing");
        }
    }
}
