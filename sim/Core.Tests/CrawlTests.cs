using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_crawl.gd, test for test. Crawling (#148, part
    /// 2): a body crawls wherever the headroom over its floor is less than body_height and at
    /// least crawl_height — no button, nothing new in its frames (D3) — at crawl_speed,
    /// crawl_height tall, and never jumps; a floor with less headroom than crawl_height takes
    /// no body.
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

        private static double PlanarSpeed(PlayerState player)
        {
            return SimMath.RoundToSingle(new Vec2(player.Vel.X, player.Vel.Z).Held().Length());
        }

        /// <summary>
        /// The flat deck with a roof so high over it from x 0 to 4, across her beam: test
        /// data, no ship has a space this low yet.
        /// </summary>
        private static MatchSim RoofedSim(int seats, double height)
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            ShipPlatform roof = new ShipPlatform();
            roof.Name = "roof";
            roof.Area = new Rect2(0.0, -4.0, 4.0, 8.0);
            roof.Height = height;
            layout.Platforms.Add(roof);
            return Sims.Sim(seats, null, layout);
        }

        [Test]
        public void ABodyWalkingUnderALowCeilingCrawlsAndStandsAgainPastIt()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = RoofedSim(1, 1.0);
            Sims.Place(sim, 0, new Vec3(-3.0, 0.0, 0.0));
            PlayerState walker = sim.State.Seats[0];
            InputFrame towardBow = Sims.Frame(0, Vec2.Right);
            int crawled = 0;
            for (int tick = 0; tick < 10 * Ticks.Rate; tick++)
            {
                if (walker.Pos.X >= 8.0)
                {
                    break;
                }

                Sims.Step(sim, towardBow);
                Assert.That(
                    walker.Body,
                    Is.EqualTo(PlayerState.PlayerBody.Grounded),
                    "on the deck at x " + SimText.Fixed(walker.Pos.X, 2));
                Assert.That(walker.Pos.Y, Is.EqualTo(0.0));
                double height = rules.HeightAt(sim.Surfaces, walker.Pos);
                if (walker.Pos.X > 1.0 && walker.Pos.X < 4.0)
                {
                    crawled += 1;
                    Assert.That(height, Is.EqualTo(rules.CrawlHeight), "crawling under the roof");
                    Assert.That(PlanarSpeed(walker), Is.EqualTo(rules.CrawlSpeed).Within(0.0001), "at a crawl");
                }
                else if (walker.Pos.X < -0.5 || walker.Pos.X > 4.5)
                {
                    Assert.That(height, Is.EqualTo(rules.BodyHeight), "standing in the open");
                }

                if (walker.Pos.X > 5.0)
                {
                    Assert.That(PlanarSpeed(walker), Is.EqualTo(rules.WalkSpeed).Within(0.0001), "walking again");
                }
            }

            Assert.That(crawled, Is.GreaterThan(0), "it went under");
            Assert.That(walker.Pos.X, Is.GreaterThanOrEqualTo(8.0), "and out the far side");
        }

        [Test]
        public void NoBodyGoesUnderACeilingLowerThanCrawlHeight()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = RoofedSim(1, 0.6);
            Sims.Place(sim, 0, new Vec3(-3.0, 0.0, 0.0));
            PlayerState walker = sim.State.Seats[0];
            Sims.Step(sim, Sims.Frame(0, Vec2.Right), 3 * Ticks.Rate);
            Assert.That(walker.Pos.X, Is.EqualTo(-rules.BodyRadius).Within(0.0001), "held at the roof's edge");
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
            Assert.That(
                rules.HeightAt(sim.Surfaces, walker.Pos), Is.EqualTo(rules.BodyHeight), "standing outside it");
        }

        [Test]
        public void ACrawlerCannotJump()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = RoofedSim(2, 1.0);
            Sims.Place(sim, 0, new Vec3(2.0, 0.0, 0.0));
            Sims.Place(sim, 1, new Vec3(-3.0, 0.0, 0.0));
            PlayerState crawler = sim.State.Seats[0];
            double stamina = crawler.Stamina;
            List<SimEvent> events = Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump), Ticks.Rate);
            Assert.That(crawler.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "still on the deck");
            Assert.That(crawler.Pos.Y, Is.EqualTo(0.0));
            Assert.That(crawler.Stamina, Is.EqualTo(stamina), "and nothing spent");
            Assert.That(crawler.Jumped, Is.False);
            Assert.That(events, Is.Empty, "no take-off, no landing");

            // Out from under the roof, the same press jumps.
            Sims.Step(sim, Sims.Frame(0));
            sim.State.Seats[1].Pos = new Vec3(-6.0, 0.0, 0.0);
            Sims.Place(sim, 0, new Vec3(-3.0, 0.0, 0.0));
            Sims.Step(sim, Sims.Frame(0, Vec2.Zero, InputFrame.Jump));
            Assert.That(crawler.Body, Is.EqualTo(PlayerState.PlayerBody.Airborne), "standing, it jumps");
            Assert.That(crawler.Stamina, Is.LessThan(stamina), "for jump_cost");
            Assert.That(stamina - crawler.Stamina, Is.EqualTo(rules.JumpCost).Within(0.0001));
        }

        [Test]
        public void ACrawlerInAFloodingCrawlSpaceSwimsAndBreathesInItsPocket()
        {
            // The steamer's aft port cabin with a roof a metre over its floor, aft of x −10.4 —
            // test data — and its cell flooded 0.8 m deep, 0.2 m under that roof, its air
            // trapped over the water. A crawler under the roof floats, its head under the roof
            // and in the trapped air, and its meter drains at the pocket's rate.
            BrawlRules rules = TestData.Rules();
            double floorY = -2.6;
            double roofY = floorY + 1.0;
            double water = floorY + 0.8;
            ShipLayout layout = TestData.Layout("steamer");
            ShipPlatform roof = new ShipPlatform();
            roof.Name = "cabin roof";
            roof.Area = new Rect2(-12.9, -4.7, 2.5, 4.0);
            roof.Height = roofY;
            layout.Platforms.Add(roof);
            MatchSim sim = Sims.Sim(2, null, layout);
            HeldPose.Hold(
                sim,
                HeldPose.Flooded(layout, 0.5, new Dictionary<string, double[]> { ["aft_cabins"] = new[] { water, 0.5 } }));
            Sims.Place(sim, 1, new Vec3(-2.5, 4.7, 0.0));

            // Clear of the scuttle in the cabin's floor down to the shaft tunnel (#148).
            Sims.Place(sim, 0, new Vec3(-11.5, floorY, -1.5));
            PlayerState crawler = sim.State.Seats[0];
            Assert.That(
                rules.HeightAt(sim.Surfaces, crawler.Pos), Is.EqualTo(rules.CrawlHeight), "in a crawl space");
            Sims.Step(sim, Ticks.Rate);
            Assert.That(
                crawler.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming), "the water took it off its knees");
            Assert.That(crawler.Pos.Y, Is.GreaterThan(floorY + 0.01), "afloat");
            Vec3 head = (crawler.Pos + (Vec3.Up * rules.HeadHeight(rules.CrawlHeight))).Held();
            Assert.That(head.Y, Is.LessThan(roofY), "its head under the roof");
            Assert.That(head.Y, Is.GreaterThan(water), "over the water");
            Assert.That(sim.Pose().InPocket(head), Is.True, "in the trapped air");
            double cold = crawler.Cold;
            Sims.Step(sim, Ticks.Rate);
            Assert.That(cold - crawler.Cold, Is.EqualTo(rules.PocketColdRate).Within(0.0001), "at the pocket's rate");
            Assert.That(crawler.Pos.Y + rules.CrawlHeight, Is.LessThan(roofY + 0.0001), "never through the roof");
        }

        [Test]
        public void TheRoofPartsACrawlerFromThoseOnItAndAShoveBesideItLands()
        {
            // Seat 1 stands on the roof just over seat 0, crawling under it: the roof keeps
            // them apart, and seat 1's shove down through it misses. Seat 2, standing clear of
            // the roof's edge, shoves seat 0 as it would anyone: a crawler is shoved as it
            // always was.
            MatchSim sim = RoofedSim(3, 1.0);
            PlayerState crawler = sim.State.Seats[0];
            Sims.Place(sim, 0, new Vec3(1.0, 0.0, 0.0), 180.0);
            Sims.Place(sim, 1, new Vec3(1.0, 1.0, 0.3), -90.0);
            Sims.Place(sim, 2, new Vec3(-0.5, 0.0, 0.0), 0.0);
            Sims.Step(sim);
            Assert.That(crawler.Pos, Is.EqualTo(new Vec3(1.0, 0.0, 0.0)), "not pushed by the body over the roof");
            Assert.That(
                sim.State.Seats[1].Pos, Is.EqualTo(new Vec3(1.0, 1.0, 0.3).Held()), "nor it by the crawler");
            Sims.Step(sim, Sims.Frame(1, Vec2.Zero, InputFrame.Shove));
            Sims.Step(sim, Sims.Frame(1), Ticks.Rate);
            Assert.That(crawler.IsStaggered(), Is.False, "a shove through the roof misses");
            Sims.Step(sim, Sims.Frame(2, Vec2.Zero, InputFrame.Shove));
            Sims.Step(sim, Sims.Frame(2), 5);
            Assert.That(crawler.IsStaggered(), Is.True, "a shove from beside the roof lands");
        }
    }
}
