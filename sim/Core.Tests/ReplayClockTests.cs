using System;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_replay_clock.gd: the replay clock steps the
    /// timeline as many ticks as the speed and the frames add up to, caps a stall, steps
    /// nothing paused or at the end, and walks the speed ladder the replay data gives it,
    /// clamped at both ends (R4, #212).
    /// </summary>
    public class ReplayClockTests
    {
        private static readonly double[] Ladder = { 0.25, 0.5, 1.0, 2.0, 4.0, 8.0 };
        private const double Frame = 1.0 / 60.0;

        private static ReplayClock Clock()
        {
            return new ReplayClock((double[])Ladder.Clone());
        }

        private static int TicksOver(ReplayClock clock, int frames, double delta)
        {
            int ticks = 0;
            for (int frame = 0; frame < frames; frame++)
            {
                ticks += clock.Advance(delta, false);
            }

            return ticks;
        }

        [Test]
        public void ASecondOfFramesStepsASecondOfMatchAtOneTimes()
        {
            Assert.That(TicksOver(Clock(), 60, Frame), Is.EqualTo(Ticks.Rate));
        }

        [Test]
        public void TheSpeedScalesTheTicksStepped()
        {
            ReplayClock slow = Clock();
            slow.SpeedDown();
            slow.SpeedDown();
            Assert.That(slow.Speed(), Is.EqualTo(0.25));
            Assert.That(TicksOver(slow, 60, Frame), Is.EqualTo(7), "a quarter of a second of match, rounded down");
            ReplayClock fast = Clock();
            for (int step = 0; step < 3; step++)
            {
                fast.SpeedUp();
            }

            Assert.That(fast.Speed(), Is.EqualTo(8.0));
            Assert.That(fast.Advance(Frame, false), Is.EqualTo(4), "eight times 1/60 s is four ticks");
        }

        [Test]
        public void AStallIsCappedAndNeverFastForwards()
        {
            ReplayClock clock = Clock();
            Assert.That(clock.Advance(1.0, false), Is.EqualTo(ReplayClock.MaxStepsPerFrame), "a second's stall");
            Assert.That(clock.Advance(Frame, false), Is.EqualTo(1), "the next frame steps one, not the rest");
        }

        [Test]
        public void PausedOrAtTheEndNothingSteps()
        {
            ReplayClock clock = Clock();
            clock.Paused = true;
            Assert.That(TicksOver(clock, 60, Frame), Is.EqualTo(0), "paused");
            Assert.That(clock.Alpha(), Is.EqualTo(0.0), "and nothing is carried");
            clock.Paused = false;
            Assert.That(clock.Advance(1.0, true), Is.EqualTo(0), "at the end");
        }

        [Test]
        public void AlphaIsHowFarIntoTheNextTick()
        {
            ReplayClock clock = Clock();
            Assert.That(clock.Advance(Frame, false), Is.EqualTo(0));
            Assert.That(clock.Alpha(), Is.EqualTo(0.5).Within(0.001), "half a tick in");
            clock.Reset();
            Assert.That(clock.Alpha(), Is.EqualTo(0.0), "dropped by a reset");
        }

        [Test]
        public void TheLadderClampsAtBothEnds()
        {
            ReplayClock clock = Clock();
            for (int step = 0; step < 10; step++)
            {
                clock.SpeedUp();
            }

            Assert.That(clock.Speed(), Is.EqualTo(8.0));
            for (int step = 0; step < 10; step++)
            {
                clock.SpeedDown();
            }

            Assert.That(clock.Speed(), Is.EqualTo(0.25));
            Assert.That(new ReplayClock(Array.Empty<double>()).Speed(), Is.EqualTo(1.0), "no ladder: one times");
        }
    }
}
