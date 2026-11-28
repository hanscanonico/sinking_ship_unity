using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_bot_footing.gd: what a bot's footing finds
    /// round it: water, open edges and the trench between two decks, looked for at the edge
    /// margin and further out.
    /// </summary>
    [Category("Bots")]
    public class BotFootingTests
    {
        /// <summary>
        /// Two decks 20 × 6 m at one height, 0.5 m apart across x = 0…0.5: a trench, with
        /// floor beyond it.
        /// </summary>
        private static ShipLayout Trenched()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>();
            foreach (Rect2 area in new[] { new Rect2(-20.0, -3.0, 20.0, 6.0), new Rect2(0.5, -3.0, 20.0, 6.0) })
            {
                ShipPlatform deck = new ShipPlatform();
                deck.Area = area;
                platforms.Add(deck);
            }

            layout.Platforms = platforms;
            return layout;
        }

        private static BotFooting Footing(ShipLayout layout, Surfaces surfaces)
        {
            BrawlRules rules = TestData.Rules();
            double margin = TestData.Bot().EdgeMarginM;
            return new BotFooting(surfaces, new WalkGraph(layout, surfaces, rules), rules, margin);
        }

        private static SinkSchedule Schedule(SinkScenario scenario, double freeboard)
        {
            return new SinkSchedule(scenario, freeboard, SeedStreams.Derive(1, "sink"), null, null, null, TestData.Root);
        }

        private static ShipPose Calm(ShipLayout layout)
        {
            return Schedule(TestData.Calm(), layout.Freeboard).PoseAt(0);
        }

        [Test]
        public void TheLookFurtherOutFindsATrenchWithFloorBeyondIt()
        {
            ShipLayout layout = Trenched();
            Surfaces surfaces = TestData.Surfaces(layout);
            BotFooting footing = Footing(layout, surfaces);
            ShipPose pose = Calm(layout);
            double step = TestData.Rules().StepHeight;
            double reach = 1.8;
            Vec3 byTheTrench = new Vec3(-0.4, 0.0, 0.0);
            for (int index = 0; index < BotFooting.Probes; index++)
            {
                Vec2 direction = BotFooting.Probe(index);
                Vec3 probe = byTheTrench + (new Vec3(direction.X, 0.0, direction.Y) * reach);
                Assert.That(surfaces.Under(probe, step), Is.Not.EqualTo(Surfaces.None), "every probe lands on a deck");
            }

            Assert.That(
                surfaces.Drops(byTheTrench, byTheTrench + new Vec3(reach, 0.0, 0.0), step),
                Is.True,
                "though the walk across drops into the trench");
            Assert.That(footing.DangerWithin(byTheTrench, pose, reach), Is.True, "the trench is an edge");
            Assert.That(footing.DangerWithin(new Vec3(-6.0, 0.0, 0.0), pose, reach), Is.False, "a whole deck has none");
        }

        /// <summary>
        /// A deck 20 × 10 m out of the sea and a well 2 × 2 m sunk under it: a small platform
        /// flooded floods little of her. The share under water is of her deck area, not of
        /// her platforms — a stokehold's walks going under are no half of the ship.
        /// </summary>
        [Test]
        public void TheShareFloodedIsOfHerDeckArea()
        {
            ShipLayout layout = Welled();
            Surfaces surfaces = TestData.Surfaces(layout);
            ShipPose pose = Calm(layout);
            Assert.That(surfaces.Flooded(0, pose), Is.False, "the deck is dry");
            Assert.That(surfaces.Flooded(1, pose), Is.True, "the well is under");
            Assert.That(
                Footing(layout, surfaces).FloodedShare(pose), Is.EqualTo(4.0 / 204.0).Within(1e-6), "the well's area");
        }

        /// <summary>
        /// The share is worked out once per pose and shared by every footing on the graph: the
        /// cached answer is the loop's, and a new pose is worked out afresh, never the last one's.
        /// </summary>
        [Test]
        public void TheShareFloodedIsWorkedOutAgainForANewPose()
        {
            ShipLayout layout = Welled();
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            double margin = TestData.Bot().EdgeMarginM;
            WalkGraph graph = new WalkGraph(layout, surfaces, rules);
            BotFooting one = new BotFooting(surfaces, graph, rules, margin);
            BotFooting other = new BotFooting(surfaces, graph, rules, margin);
            ShipPose calm = Calm(layout);
            Assert.That(one.FloodedShare(calm), Is.EqualTo(Share(graph, surfaces, calm)).Within(1e-9), "the loop's");
            Assert.That(other.FloodedShare(calm), Is.EqualTo(4.0 / 204.0).Within(1e-9), "shared, the well's area");
            ShipPose sunk = Schedule(TestData.Calm(), -1.0).PoseAt(0);
            Assert.That(surfaces.Flooded(0, sunk), Is.True, "the deck is under");
            Assert.That(Share(graph, surfaces, sunk), Is.EqualTo(1.0).Within(1e-9), "all of her, by the loop");
            Assert.That(one.FloodedShare(sunk), Is.EqualTo(1.0).Within(1e-9), "worked out again, not the calm's");
            Assert.That(other.FloodedShare(calm), Is.EqualTo(4.0 / 204.0).Within(1e-9), "and again on going back");
        }

        /// <summary>A deck 20 × 10 m at the main deck and a well 2 × 2 m 4 m under it.</summary>
        private static ShipLayout Welled()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>();
            ShipPlatform deck = new ShipPlatform();
            deck.Area = new Rect2(-10.0, -5.0, 20.0, 10.0);
            deck.Height = 0.0;
            platforms.Add(deck);
            ShipPlatform well = new ShipPlatform();
            well.Area = new Rect2(-1.0, -1.0, 2.0, 2.0);
            well.Height = -4.0;
            platforms.Add(well);
            layout.Platforms = platforms;
            return layout;
        }

        /// <summary>
        /// The share of her deck area under water under a pose, platform by platform,
        /// with nothing cached: what WalkGraph.FloodedShare must answer.
        /// </summary>
        private static double Share(WalkGraph graph, Surfaces surfaces, ShipPose pose)
        {
            double flooded = 0.0;
            double whole = 0.0;
            for (int platform = 0; platform < surfaces.PlatformCount(); platform++)
            {
                double area = graph.PlatformArea(platform);
                whole += area;
                flooded += surfaces.Flooded(platform, pose) ? area : 0.0;
            }

            return whole > 0.0 ? flooded / whole : 0.0;
        }

        [Test]
        public void ARailingOnTheNextPieceOfDeckStopsTheWalkToTheEdge()
        {
            // A deck in two pieces side by side, the railing along the outer one's edge: a walk
            // from the inner one out to the side meets that railing, not a drop (#148 lays her
            // decks in pieces round hatches).
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            List<ShipPlatform> platforms = new List<ShipPlatform>();
            foreach (Rect2 area in new[] { new Rect2(-10.0, -3.0, 20.0, 3.0), new Rect2(-10.0, 0.0, 20.0, 2.0) })
            {
                ShipPlatform deck = new ShipPlatform();
                deck.Area = area;
                platforms.Add(deck);
            }

            layout.Platforms = platforms;
            ShipRailing railing = new ShipRailing();
            railing.Platform = 1;
            railing.From = new Vec2(-10.0, 2.0);
            railing.To = new Vec2(10.0, 2.0);
            layout.Railings = new List<ShipRailing> { railing };
            Surfaces surfaces = TestData.Surfaces(layout);
            BotFooting footing = Footing(layout, surfaces);
            ShipPose pose = Calm(layout);
            Vec3 inner = new Vec3(0.0, 0.0, -1.0);
            Assert.That(
                footing.EdgeToward(inner, 0, Vec2.Down, 4.0, pose, false), Is.EqualTo(double.PositiveInfinity), "railed");
            Assert.That(
                footing.EdgeToward(inner, 0, Vec2.Down, 4.0, pose, true), Is.LessThan(double.PositiveInfinity), "over it");
        }

        /// <summary>
        /// A bot with Sure footing still gets uphill of its target before it shoves, on a deck
        /// listing past the brawl rules' grip angle and under its own (#341): its shove carries the
        /// target downhill by the target's grip — the brawl rules', short of a bonus — not by its own.
        /// </summary>
        [Test]
        public void ASureFootedBotGetsUphillOfItsTargetPastTheBrawlRulesGrip()
        {
            ShipLayout layout = TestData.Layout("flat_deck");
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            double heel = (rules.GripAngleDeg + TestData.SureFooting().GripAngleDeg) * 0.5;
            ShipPose pose = Schedule(Sims.Tilted(0.0, heel), layout.Freeboard).PoseAt(0);
            Assert.That(pose.SlopeDeg(), Is.EqualTo(heel).Within(0.5), "listing between the two grip angles");
            Vec3 below = new Vec3(0.0, 0.0, 2.0);
            Vec3 target = new Vec3(0.0, 0.0, 0.0);
            foreach (bool sure in new[] { false, true })
            {
                BotFooting footing = Footing(layout, surfaces);
                List<BonusKind> bonuses = new List<BonusKind>();
                if (sure)
                {
                    bonuses.Add(TestData.SureFooting());
                }

                footing.SeatRules = SeatRules.Of(rules, null, bonuses);
                Assert.That(footing.Slides(pose), Is.EqualTo(!sure), "Sure footing " + sure + ": the deck pulls it");
                Vec3 at = footing.Approach(below, target, pose);
                Assert.That(at.Z, Is.LessThan(target.Z), "Sure footing " + sure + ": round to its uphill side first");
            }
        }

        /// <summary>
        /// A bot standing in water grips the deck less, as a body does (#620): on a deck listing
        /// under the grip angle it finds the deck pulling it where the sea stands 0.1 m deep over
        /// its floor, and holding it where the floor is dry.
        /// </summary>
        [Test]
        public void ABotStandingInWaterFindsTheDeckPullingIt()
        {
            ShipLayout layout = Sims.LowDeck(0.4);
            Surfaces surfaces = TestData.Surfaces(layout);
            BrawlRules rules = TestData.Rules();
            double heel = rules.GripAngleDeg - 2.0;
            SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, layout.Freeboard, 0.0, heel } });
            ShipPose pose = Schedule(sinking, layout.Freeboard).PoseAt(0);
            BotFooting footing = Footing(layout, surfaces);
            Vec3 wet = Vec3.Inf;
            Vec3 dry = Vec3.Inf;
            for (int step = -25; step < 26; step++)
            {
                Vec3 feet = new Vec3(0.0, 0.0, step * 0.1).Held();
                double depth = pose.WaterHeight(feet);
                if (Math.Abs(depth - 0.1) < 0.05 && surfaces.Wet(feet, pose))
                {
                    wet = feet;
                }
                else if (!surfaces.Wet(feet, pose))
                {
                    dry = feet;
                }
            }

            Assert.That(wet, Is.Not.EqualTo(Vec3.Inf), "the sea stands about 0.1 m deep somewhere on her deck");
            Assert.That(dry, Is.Not.EqualTo(Vec3.Inf), "and somewhere it is dry");
            Assert.That(footing.Slides(pose), Is.False, "before it stands anywhere, by the dry grip");
            footing.Stand(wet, surfaces.Under(wet, rules.StepHeight), pose);
            Assert.That(footing.Slides(pose), Is.True, "0.1 m deep, the deck pulls it");
            footing.Stand(dry, surfaces.Under(dry, rules.StepHeight), pose);
            Assert.That(footing.Slides(pose), Is.False, "dry, it holds");
        }
    }
}
