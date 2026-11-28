using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_wading.gd, test for test. Wading graded by
    /// depth: a walk on a wet floor is capped at wade_speed in a film of water, easing to
    /// wade_speed_deep as the water over the floor deepens to wade_depth.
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

        /// <summary>
        /// The planar speed of a lone walker after a second walking toward the bow on the flat
        /// deck standing 0.4 out of the sea, flooded so deep, under some rules.
        /// </summary>
        private static double Wade(BrawlRules rules, double depth)
        {
            SinkScenario flooded = TestData.ScenarioOf(new[] { new[] { 0.0, 0.4 + depth, 0.0, 0.0 } });
            MatchConfig config = TestData.Config(1, flooded, 1, Sims.LowDeck(0.4));
            config.Rules = rules;
            MatchSim sim = MatchSim.Create(config);
            Sims.Place(sim, 0, new Vec3(-4.0, 0.0, 0.0));
            PlayerState walker = sim.State.Seats[0];
            Sims.Step(sim, Sims.Frame(0, Vec2.Right), Ticks.Rate);
            Assert.That(walker.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "wading, not swimming");
            return SimMath.RoundToSingle(new Vec2(walker.Vel.X, walker.Vel.Z).Held().Length());
        }

        [Test]
        public void DeeperWaterDragsAWadeHarder()
        {
            BrawlRules rules = TestData.Rules();
            rules.WadeSpeedDeep = 1.0;
            double film = Wade(rules, 0.02);
            double deep = Wade(rules, 0.25);
            Assert.That(deep, Is.LessThan(film), "slower in 0.25 m than in 0.02 m");
            double eased = SimMath.Lerp(rules.WadeSpeed, rules.WadeSpeedDeep, 0.25 / rules.WadeDepth);
            Assert.That(deep, Is.EqualTo(eased).Within(0.0001), "eased toward wade_speed_deep by depth");
        }

        /// <summary>
        /// The drag on the legs grows with depth (#616): knee-deep, a walk runs at about 60% of
        /// a dry one.
        /// </summary>
        [Test]
        public void TheShippedWadeIsSlowerDeepThanInAFilm()
        {
            BrawlRules rules = TestData.Rules();
            double film = Wade(rules, 0.02);
            double deep = Wade(rules, 0.29);
            Assert.That(deep, Is.LessThan(film), "slower 0.29 m deep than in a film of water");
            double eased = SimMath.Lerp(rules.WadeSpeed, rules.WadeSpeedDeep, 0.29 / rules.WadeDepth);
            Assert.That(deep, Is.EqualTo(eased).Within(0.0001));
        }

        /// <summary>
        /// Shin-deep water is a wade, not a swim (#800): a body standing in 0.45 m of water
        /// over its floor stays on its feet for longer than a cold meter lasts, and loses no
        /// warmth.
        /// </summary>
        [Test]
        public void ABodyStandsInShinDeepWaterWithoutTheCold()
        {
            BrawlRules rules = TestData.Rules();
            SinkScenario flooded = TestData.ScenarioOf(new[] { new[] { 0.0, 0.4 + 0.45, 0.0, 0.0 } });
            MatchSim sim = Sims.Sim(1, flooded, Sims.LowDeck(0.4));
            Sims.Place(sim, 0, new Vec3(-4.0, 0.0, 0.0));
            PlayerState wader = sim.State.Seats[0];
            double seconds = rules.ColdMeter + 2.0;
            Sims.Step(sim, Sims.Frame(0), Ticks.FromSeconds(seconds));
            Assert.That(wader.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on its feet in 0.45 m");
            Assert.That(wader.IsOut(), Is.False, "the cold never took it");
            Assert.That(wader.Cold, Is.EqualTo(rules.ColdMeter), "wading is not swimming");
        }

        /// <summary>
        /// Where a heeled deck runs down into the sea, a swimmer walking up out of it stands
        /// once and stays standing (#777): it finds its feet only where the water is
        /// stand_depth deep or less, so the first step up the slope never puts it back in.
        /// </summary>
        [Test]
        public void ASwimmerWalkingUpAHeeledDeckOutOfTheSeaStaysOut()
        {
            BrawlRules rules = TestData.Rules();

            // Heeled 14° with the waterline across the middle of the deck: one side under, one dry.
            SinkScenario heeled = TestData.ScenarioOf(new[] { new[] { 0.0, 0.4, 0.0, 14.0 } });
            MatchSim sim = Sims.Sim(1, heeled, Sims.LowDeck(0.4));
            ShipPose pose = sim.Pose();
            double low = pose.WaterHeight(new Vec3(0, 0, 3)) > pose.WaterHeight(new Vec3(0, 0, -3)) ? 1.0 : -1.0;
            Vec3 start = new Vec3(-4.0, 0.0, 3.8 * low).Held();
            double deep = pose.WaterHeight(start) - start.Y;
            Assert.That(deep, Is.GreaterThan(rules.WadeDepth + 0.1), "it starts where the water over the deck swims");
            Sims.Swim(sim, 0, start);
            PlayerState swimmer = sim.State.Seats[0];
            Vec2 up = new Vec2(0.0, -low);
            double stoodIn = -1.0;
            int backIn = 0;
            for (int tick = 0; tick < 4 * Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in Sims.Step(sim, Sims.Frame(0, up)))
                {
                    if (simEvent.Kind == SimEvent.EventKind.ClimbedOut && stoodIn < 0.0)
                    {
                        stoodIn = sim.Pose().WaterHeight(swimmer.Pos) - swimmer.Pos.Y;
                    }
                    else if (simEvent.Kind == SimEvent.EventKind.EnteredWater && stoodIn >= 0.0)
                    {
                        backIn += 1;
                    }
                }
            }

            Assert.That(stoodIn, Is.GreaterThanOrEqualTo(0.0), "it got out of the water");
            Assert.That(
                stoodIn, Is.LessThan(rules.StandDepth), "where the water is shallow enough to find its feet");
            Assert.That(backIn, Is.EqualTo(0), "and never went back in walking up the slope");
            Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded));
        }

        /// <summary>
        /// A swimmer climbing out of the sea onto a deck awash finds its feet only where the
        /// water is shallower than stand_depth, as one floating over a floor does (#777): never
        /// in water a hair under wade_depth, which the next rise or the next step would swim it
        /// in.
        /// </summary>
        [Test]
        public void ASwimmerClimbsOutOnlyWhereTheWaterIsStandDepthShallow()
        {
            BrawlRules rules = TestData.Rules();
            foreach (double depth in new[] { rules.StandDepth - 0.05, (rules.StandDepth + rules.WadeDepth) * 0.5 })
            {
                SinkScenario awash = TestData.ScenarioOf(new[] { new[] { 0.0, 0.4 + depth, 0.0, 0.0 } });
                MatchSim sim = Sims.Sim(1, awash, Sims.LowDeck(0.4));
                Sims.Swim(sim, 0, new Vec3(0.0, 0.0, 4.6));
                PlayerState swimmer = sim.State.Seats[0];
                bool stood = false;
                for (int tick = 0; tick < 3 * Ticks.Rate; tick++)
                {
                    foreach (SimEvent simEvent in Sims.Step(sim, Sims.Frame(0, Vec2.Up)))
                    {
                        stood = stood || simEvent.Kind == SimEvent.EventKind.ClimbedOut;
                    }
                }

                if (depth < rules.StandDepth)
                {
                    Assert.That(stood, Is.True, "out onto a deck " + SimText.Fixed(depth, 2) + " m awash");
                }
                else
                {
                    Assert.That(stood, Is.False, "still swimming over a deck " + SimText.Fixed(depth, 2) + " m awash");
                    Assert.That(swimmer.Body, Is.EqualTo(PlayerState.PlayerBody.Swimming));
                }
            }
        }
    }
}
