using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>Ported from the Godot tests/unit/core/test_slope.gd, test for test.</summary>
    public class SlopeTests
    {
        private static Vec2 Planar(Vec3 vector)
        {
            return new Vec2(vector.X, vector.Z);
        }

        /// <summary>The ship-plane downhill, as a unit vector, under a sim's pose now.</summary>
        private static Vec2 Downhill(MatchSim sim)
        {
            return Planar(sim.Pose().ShipGravity(TestData.Rules().Gravity)).Normalized();
        }

        [Test]
        public void IdleHoldsBelowGripAngle()
        {
            double grip = TestData.Rules().GripAngleDeg;

            // Past the grip angle neither way on its own, and not together either.
            Vec2[] leans = { new Vec2(0.0, grip - 1.0), new Vec2(grip - 1.0, 0.0), new Vec2(grip * 0.6, -grip * 0.6) };
            foreach (Vec2 lean in leans)
            {
                string what = "trim " + lean.X + " heel " + lean.Y;
                MatchSim sim = Sims.Sim(1, Sims.Tilted(lean.X, lean.Y));
                Assert.That(sim.Pose().SlopeDeg(), Is.LessThan(grip), what);
                Vec3 start = new Vec3(-8.0, 0.0, 0.0);
                Sims.Place(sim, 0, start);
                Sims.Step(sim, Sims.Frame(0), 3 * Ticks.Rate);
                PlayerState player = sim.State.Seats[0];
                Assert.That(player.Pos, Is.EqualTo(start), what + ": held");
                Assert.That(player.Vel, Is.EqualTo(Vec3.Zero));
            }
        }

        [Test]
        public void IdleSlidesAboveGripAngle()
        {
            double grip = TestData.Rules().GripAngleDeg;

            // Past it heeled alone, and past it with trim and heel each below it: the combined
            // slope is what counts.
            Vec2[] leans = { new Vec2(0.0, grip + 2.0), new Vec2(grip - 3.0, grip - 3.0) };
            foreach (Vec2 lean in leans)
            {
                string what = "trim " + lean.X + " heel " + lean.Y;
                MatchSim sim = Sims.Sim(1, Sims.Tilted(lean.X, lean.Y));
                Assert.That(sim.Pose().SlopeDeg(), Is.GreaterThan(grip), what);
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0));
                double previous = 0.0;
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    Sims.Step(sim, Sims.Frame(0));
                    double speed = Planar(sim.State.Seats[0].Vel).Length();
                    Assert.That(speed, Is.GreaterThan(previous), what + ": speeding up");
                    previous = speed;
                }

                PlayerState player = sim.State.Seats[0];
                Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "sliding, not falling");
                Assert.That(player.Pos.DistanceTo(new Vec3(-8.0, 0.0, 0.0)), Is.GreaterThan(0.1), "it slid");
            }
        }

        [Test]
        public void StaggeredSlidesAtAnyTilt()
        {
            BrawlRules rules = TestData.Rules();

            // Seat 0 shoves seat 1 toward the bow, across the slope of a deck heeled by less
            // than the grip angle: an idle body holds there, a staggered one has no grip and
            // its slide bends downhill — starboard under a starboard list, port under port.
            foreach (double heel in new[] { 0.0, 1.0, 5.0, rules.GripAngleDeg - 1.0, -5.0 })
            {
                MatchSim sim = Sims.Sim(3, Sims.Tilted(0.0, heel));
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0), 0.0);
                Sims.Place(sim, 1, new Vec3(-6.9, 0.0, 0.0), 180.0);
                Vec3 idleAt = new Vec3(-8.0, 0.0, -2.5);
                Sims.Place(sim, 2, idleAt);
                double drift = 0.0;
                for (int tick = 0; tick < Ticks.Rate; tick++)
                {
                    InputFrame shove = Sims.Frame(0, Vec2.Zero, tick == 0 ? InputFrame.Shove : 0);
                    Sims.Step(sim, Sims.Frames(shove, Sims.Frame(1), Sims.Frame(2)));
                    if (sim.State.Seats[1].IsStaggered())
                    {
                        drift = sim.State.Seats[1].Pos.Z;
                    }
                }

                Assert.That(sim.State.Seats[1].Pos.X, Is.GreaterThan(-6.0), "heel " + heel + ": the shove landed");
                Assert.That(sim.State.Seats[2].Pos, Is.EqualTo(idleAt), "heel " + heel + ": the idle body holds");
                if (heel == 0.0)
                {
                    Assert.That(drift, Is.EqualTo(0.0), "a level deck sends it straight");
                }
                else
                {
                    Assert.That(drift * SimMath.Sign(heel), Is.GreaterThan(0.0), "heel " + heel + ": the slide bends downhill");
                }
            }
        }

        [Test]
        public void SlideRunsDownhillInShipSpace()
        {
            // Bow down and listing to port together: downhill is neither along nor across.
            MatchSim sim = Sims.Sim(1, Sims.Tilted(10.0, -12.0));
            Vec3 start = new Vec3(-8.0, 0.0, 1.0);
            Sims.Place(sim, 0, start);
            double heightBefore = sim.Pose().WorldHeight(start);
            Sims.Step(sim, Sims.Frame(0), Ticks.Rate);
            PlayerState player = sim.State.Seats[0];
            Vec2 moved = Planar(player.Pos - start);
            Vec2 downhill = Downhill(sim);
            Assert.That(moved.Length(), Is.GreaterThan(0.1), "it slid");
            Assert.That(moved.AngleTo(downhill), Is.EqualTo(0.0).Within(0.001), "straight downhill");
            Assert.That(downhill.X, Is.GreaterThan(0.0), "toward the low bow");
            Assert.That(downhill.Y, Is.LessThan(0.0), "and the low port side");
            Assert.That(sim.Pose().WorldHeight(player.Pos), Is.LessThan(heightBefore), "and lower in the world");
        }

        [Test]
        public void WalkingUphillOutpacesTheSlide()
        {
            BrawlRules rules = TestData.Rules();
            MatchSim sim = Sims.Sim(2, Sims.Tilted(rules.GripAngleDeg + 4.0, 0.0));
            Vec3 walkerFrom = new Vec3(10.0, 0.0, 2.0);
            Vec3 idlerFrom = new Vec3(-10.0, 0.0, -2.0);
            Sims.Place(sim, 0, walkerFrom);
            Sims.Place(sim, 1, idlerFrom);
            Vec2 uphill = -Downhill(sim);
            double seconds = 2.0;
            Sims.Step(sim, Sims.Frames(Sims.Frame(0, uphill), Sims.Frame(1)), Ticks.FromSeconds(seconds));
            double walked = Planar(sim.State.Seats[0].Pos - walkerFrom).Dot(uphill);
            double slid = Planar(sim.State.Seats[1].Pos - idlerFrom).Dot(uphill);
            Assert.That(slid, Is.LessThan(0.0), "standing still, the deck takes you down");
            Assert.That(walked, Is.GreaterThan(rules.WalkSpeed * seconds * 0.9), "walking up, you climb near full speed");
            Assert.That(
                sim.Pose().WorldHeight(sim.State.Seats[0].Pos), Is.GreaterThan(sim.Pose().WorldHeight(walkerFrom)));
        }

        [Test]
        public void HeelSignDecidesWhichRailYouSlideTo()
        {
            BrawlRules rules = TestData.Rules();
            Rect2 area = TestData.Layout("flat_deck").Platforms[0].Area;
            double lean = rules.GripAngleDeg + 4.0;
            (double Heel, double Rail)[] railTo =
            {
                (lean, area.End.Y - rules.BodyRadius), (-lean, area.Position.Y + rules.BodyRadius),
            };
            foreach ((double heel, double rail) in railTo)
            {
                MatchSim sim = Sims.Sim(1, Sims.Tilted(0.0, heel));
                Sims.Place(sim, 0, new Vec3(-8.0, 0.0, 0.0));
                Sims.Step(sim, Sims.Frame(0), 4 * Ticks.Rate);
                PlayerState player = sim.State.Seats[0];
                Assert.That(player.Body, Is.EqualTo(PlayerState.PlayerBody.Grounded), "heel " + heel + ": held by the rail");
                Assert.That(player.Pos.Z, Is.EqualTo(rail).Within(0.0001), "heel " + heel + ": against its rail");
                Assert.That(player.Pos.X, Is.EqualTo(-8.0).Within(0.0001), "straight across");
                Assert.That(player.Vel.Z, Is.EqualTo(0.0).Within(0.0001), "no speed left into the rail");
            }
        }
    }
}
