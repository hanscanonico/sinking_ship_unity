using System;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_input_frame.gd, test for test.
    /// </summary>
    public class InputFrameTests
    {
        [Test]
        public void ButtonsAreHeldState()
        {
            MatchSim sim = Sims.Sim(1);
            Sims.Place(sim, 0, Vec3.Zero);
            InputFrame shove = Sims.Frame(0, Vec2.Zero, InputFrame.Shove);
            int starts = 0;
            for (int tick = 0; tick < 40; tick++)
            {
                PlayerState.PlayerAction before = sim.State.Seats[0].Action;
                Sims.Step(sim, shove);
                if (before != PlayerState.PlayerAction.Windup
                    && sim.State.Seats[0].Action == PlayerState.PlayerAction.Windup)
                {
                    starts += 1;
                }
            }

            Assert.That(starts, Is.EqualTo(1), "holding shove is one press");

            // Let go, and the held shove is thrown and recovered from before the next press.
            Sims.Step(sim, Sims.Frame(0), 20);
            Sims.Step(sim, shove);
            Assert.That(
                sim.State.Seats[0].Action, Is.EqualTo(PlayerState.PlayerAction.Windup), "release and press again");
        }

        private const int Max = InputFrame.AxisMax;
        private const int Steps = InputFrame.YawSteps;

        private static double Angle(Vec2 v) => Math.Atan2(v.Y, v.X);

        private static double AngleTo(Vec2 from, Vec2 to) =>
            Math.Atan2((from.X * to.Y) - (from.Y * to.X), (from.X * to.X) + (from.Y * to.Y));

        [Test]
        public void MoveIsClampedToUnitLength()
        {
            foreach (Vec2 direction in new[] { new Vec2(3.0, 4.0), new Vec2(1.0, 1.0), new Vec2(-9.0, 0.5) })
            {
                Vec2i move = InputFrame.Quantize(direction);
                Assert.That(move.LengthSquared(), Is.LessThanOrEqualTo(Max * Max));
                Assert.That(Angle(move.ToVec2()), Is.EqualTo(Angle(direction)).Within(0.02));
            }

            InputFrame wild = new InputFrame(0, 0, new Vec2i(500, -500));
            Assert.That(wild.Validated(0, 0).Move.LengthSquared(), Is.LessThanOrEqualTo(Max * Max));
        }

        [Test]
        public void QuantizationRoundTrips()
        {
            int mismatches = 0;
            for (int x = -Max; x <= Max; x++)
            {
                for (int y = -Max; y <= Max; y++)
                {
                    Vec2i axes = new Vec2i(x, y);
                    if (axes.LengthSquared() > Max * Max)
                    {
                        continue;
                    }

                    InputFrame frame = new InputFrame(0, 0, axes);
                    if (InputFrame.Quantize(frame.MoveVector()) != axes)
                    {
                        mismatches++;
                    }
                }
            }

            Assert.That(mismatches, Is.EqualTo(0));
        }

        [Test]
        public void LookYawQuantizesOneTurnTo65536Steps()
        {
            double step = SimMath.Tau / Steps;
            Assert.That(Steps, Is.EqualTo(65536));
            Assert.That(InputFrame.QuantizeYaw(0.0), Is.EqualTo(0));
            Assert.That(InputFrame.QuantizeYaw(step), Is.EqualTo(1));
            Assert.That(InputFrame.QuantizeYaw(SimMath.Pi * 0.5), Is.EqualTo(Steps / 4), "a quarter turn to starboard");
            Assert.That(InputFrame.QuantizeYaw(SimMath.Pi), Is.EqualTo(Steps / 2));
            Assert.That(InputFrame.QuantizeYaw(step * 0.49), Is.EqualTo(0), "rounds to the nearest step");
            int mismatches = 0;
            for (int yaw = 0; yaw < Steps; yaw++)
            {
                if (InputFrame.QuantizeYaw(InputFrame.YawAngle(yaw)) != yaw)
                {
                    mismatches++;
                }
            }

            Assert.That(mismatches, Is.EqualTo(0), "every step is its own angle");
        }

        [Test]
        public void LookYawWrapsIntoRange()
        {
            double step = SimMath.Tau / Steps;
            Assert.That(InputFrame.QuantizeYaw(SimMath.Tau), Is.EqualTo(0), "a whole turn is no turn");
            Assert.That(InputFrame.QuantizeYaw(-step), Is.EqualTo(Steps - 1));
            Assert.That(InputFrame.QuantizeYaw((3.0 * SimMath.Tau) + SimMath.Pi), Is.EqualTo(Steps / 2));
            Assert.That(InputFrame.QuantizeYaw(-SimMath.Pi * 0.5), Is.EqualTo(Steps * 3 / 4));
            foreach (int wild in new[] { Steps, Steps + 7, -1, -Steps - 3, (5 * Steps) + 100 })
            {
                InputFrame valid = new InputFrame(0, 0, Vec2i.Zero, 0, wild).Validated(0, 0);
                Assert.That(valid.LookYaw, Is.EqualTo(SimMath.PosMod(wild, Steps)), "look " + wild);
                Assert.That(valid.LookYaw, Is.InRange(0, Steps - 1));
            }

            Assert.That(InputFrame.YawAngle(Steps - 1), Is.EqualTo(-step).Within(1e-9), "just short of a turn");
            Assert.That(InputFrame.YawAngle(Steps / 2), Is.EqualTo(-SimMath.Pi).Within(1e-9));
        }

        [Test]
        public void MoveIsRelativeToLook()
        {
            int quarter = Steps / 4;
            Vec2 up = new Vec2(0.0, -1.0);
            Vec2 down = new Vec2(0.0, 1.0);
            Vec2 right = new Vec2(1.0, 0.0);

            // Stick up walks where you look; stick right steps to the look's right.
            Assert.That(InputFrame.FromScreen(up, 0), Is.EqualTo(new Vec2i(Max, 0)), "look at the bow");
            Assert.That(InputFrame.FromScreen(up, quarter), Is.EqualTo(new Vec2i(0, Max)), "look starboard");
            Assert.That(InputFrame.FromScreen(right, 0), Is.EqualTo(new Vec2i(0, Max)), "bow: right is starboard");
            Assert.That(InputFrame.FromScreen(down, quarter), Is.EqualTo(new Vec2i(0, -Max)), "back to port");
            foreach (int look in new[] { 0, 1000, quarter, 40000, Steps - 1 })
            {
                Vec2 ahead = Vec2.FromAngle(InputFrame.YawAngle(look));
                Vec2 walked = InputFrame.FromScreen(up, look).ToVec2();
                Assert.That(AngleTo(walked, ahead), Is.EqualTo(0.0).Within(0.01), "stick up under look " + look);
                foreach (Vec2 stick in new[] { new Vec2(1.0, 0.0), new Vec2(0.0, -1.0), new Vec2(0.6, 0.8) })
                {
                    Vec2i oneWay = InputFrame.FromScreen(stick, look);
                    Vec2i turnedRound = InputFrame.FromScreen(stick, (look + (Steps / 2)) % Steps);
                    Assert.That(oneWay, Is.Not.EqualTo(Vec2i.Zero));
                    Assert.That(AngleTo(turnedRound.ToVec2(), -oneWay.ToVec2()), Is.EqualTo(0.0).Within(0.02));
                }
            }
        }

        [Test]
        public void ValidatedFrameKeepsTheLook()
        {
            foreach (int look in new[] { 0, 1, 12345, Steps / 2, Steps - 1 })
            {
                InputFrame frame = new InputFrame(3, 9, new Vec2i(10, -20), InputFrame.Shove, look);
                InputFrame valid = frame.Validated(3, 9);
                Assert.That(valid.LookYaw, Is.EqualTo(look));
                Assert.That(valid.Move, Is.EqualTo(frame.Move));
                Assert.That(valid.Buttons, Is.EqualTo(frame.Buttons));
                Assert.That(valid.IsHeld(InputFrame.Shove), Is.True);
                Assert.That(valid.IsHeld(InputFrame.Jump), Is.False);
            }
        }
    }
}
