using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_wet_grip.gd, test for test. Wet grip (#620):
    /// a body standing in water holds a tilted deck less — its wet soles keep wet_grip of their
    /// dry friction, and the water carries the share of its weight the depth is of its height
    /// — at its grip angle and at its stand limit alike.
    /// </summary>
    public class WetGripTests
    {
        [Test]
        public void TheRulesHoldWetGripWithin0To1()
        {
            Assert.That(TestData.Rules().Problems(), Is.Empty, "the shipped numbers hold");
            foreach (double grip in new[] { -0.1, 1.1 })
            {
                BrawlRules rules = TestData.Rules();
                rules.WetGrip = grip;
                Assert.That(rules.Problems(), Is.EqualTo(new List<string> { "brawl rules: wet_grip must be within 0…1" }), "wet_grip " + grip);
            }
        }

        /// <summary>How far the flat deck stands out of the sea in these matches, in metres.</summary>
        private const double Freeboard = 0.4;
        private const double StartX = -8.0;

        /// <summary>
        /// A match of one seat on the flat deck standing Freeboard out of the sea, heeled so
        /// far and sunk by as much again as sunk, the seat with Sure footing when sure says so.
        /// </summary>
        private static MatchSim Sim(double heelDeg, double sunk, bool sure = false)
        {
            SinkScenario sinking = TestData.ScenarioOf(new[] { new[] { 0.0, Freeboard + sunk, 0.0, heelDeg } });
            ShipLayout layout = Sims.LowDeck(Freeboard);
            return Sims.KindSim(TestData.SureFooting(), sure, 1, layout, sinking);
        }

        /// <summary>
        /// Where on the deck at x StartX the sea stands so deep over it under a sim's pose, to
        /// a centimetre; fails the test when nowhere does.
        /// </summary>
        private static Vec3 Spot(MatchSim sim, double depth)
        {
            ShipPlatform deck = Sims.LowDeck(Freeboard).Platforms[0];
            Vec3 best = Vec3.Inf;
            double off = double.PositiveInfinity;
            double z = deck.Area.Position.Y + TestData.Rules().BodyRadius;
            while (z < deck.Area.End.Y - TestData.Rules().BodyRadius)
            {
                Vec3 at = new Vec3(StartX, deck.Height, z).Held();
                double over = sim.Pose().WaterHeight(at) - deck.Height;
                if (SimMath.Abs(over - depth) < off)
                {
                    off = SimMath.Abs(over - depth);
                    best = at;
                }

                z += 0.01;
            }

            Assert.That(off, Is.LessThan(0.01), "the sea stands " + TestData.Text(depth) + " m deep somewhere on the deck");
            return best;
        }

        /// <summary>Seat 0 of a sim placed at a point and left idle a second: how far it went.</summary>
        private static double Idle(MatchSim sim, Vec3 at)
        {
            Sims.Place(sim, 0, at);
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            PlayerState player = sim.State.Seats[0];
            Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "on its feet");
            return player.Pos.DistanceTo(at);
        }

        [Test]
        public void ABodyHoldsADeckDryThatItSlidesOnInWater()
        {
            double heel = 12.0;
            Assert.That(heel, Is.LessThan(TestData.Rules().GripAngleDeg), "under the dry grip angle");
            MatchSim dry = Sim(heel, -1.0);
            Assert.That(Idle(dry, new Vec3(StartX, 0.0, 0.0)), Is.EqualTo(0.0), "dry, it holds");
            MatchSim wet = Sim(heel, 0.0);
            Assert.That(Idle(wet, Spot(wet, 0.1)), Is.GreaterThan(0.01), "0.1 m deep, it slides");
        }

        /// <summary>
        /// Past the wet stand limit a walker uphill only slides into the corner
        /// (Movement.Slid): at 21° a body walks up out of a film of water but not out of water
        /// 0.25 m deep.
        /// </summary>
        [Test]
        public void DeeperWaterLowersTheSlopeABodyHoldsAt()
        {
            BrawlRules rules = TestData.Rules();
            Assert.That(
                rules.WetAngle(rules.GripAngleDeg, 0.1), Is.GreaterThan(rules.WetAngle(rules.GripAngleDeg, 0.25)));
            double heel = 21.0;
            Assert.That(heel, Is.LessThan(rules.WetAngle(rules.StandLimitDeg, 0.05)), "a film holds it");
            Assert.That(heel, Is.GreaterThan(rules.WetAngle(rules.StandLimitDeg, 0.25)), "0.25 m deep does not");
            Dictionary<double, double> climbed = new Dictionary<double, double>();
            foreach (double depth in new[] { 0.05, 0.25 })
            {
                MatchSim sim = Sim(heel, 0.0);
                Vec3 at = Spot(sim, depth);
                Sims.Place(sim, 0, at);
                Vec3 gravity = sim.Pose().ShipGravity(rules.Gravity);
                Vec2 uphill = (-new Vec2(gravity.X, gravity.Z).Held().Normalized()).Held();
                Sims.Step(sim, Sims.Frame(0, uphill), 5);
                PlayerState player = sim.State.Seats[0];
                Assert.That(
                    player.Body,
                    Is.EqualTo(PlayerState.PlayerBody.Grounded),
                    TestData.Text(depth) + " m deep: on its feet");
                Vec3 moved = (player.Pos - at).Held();
                climbed[depth] = new Vec2(moved.X, moved.Z).Dot(uphill);
            }

            Assert.That(climbed[0.05], Is.GreaterThan(0.0), "it walks up out of a film of water");
            Assert.That(climbed[0.25], Is.LessThan(0.0), "it slides down in water 0.25 m deep");
        }

        [Test]
        public void SureFootingStillHoldsSteeperInTheSameWater()
        {
            double heel = 12.5;
            foreach (bool sure in new[] { false, true })
            {
                MatchSim sim = Sim(heel, 0.0, sure);
                double went = Idle(sim, Spot(sim, 0.1));
                if (sure)
                {
                    Assert.That(went, Is.EqualTo(0.0), "with Sure footing it holds 0.1 m deep");
                }
                else
                {
                    Assert.That(went, Is.GreaterThan(0.01), "without, it slides there");
                }
            }
        }
    }
}
