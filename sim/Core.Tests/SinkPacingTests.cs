using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_sink_pacing.gd. SinkPacing: the paced clock
    /// (Q20) — physics seconds to match seconds by how far she has flooded, its phases' shares
    /// of the match's length, its limits and the plunge's least. Every expected number is
    /// worked by hand from the default data: 900 s, phases at 0.3 and 0.8, shares 25 / 50 /
    /// 25, the plunge the last 0.05 for 20 s at least, 0.15×…6×.
    /// </summary>
    public class SinkPacingTests
    {
        [Test]
        public void TheDataIsTheDecidedPacing()
        {
            SinkPacing pacing = Pacing();
            Assert.That(pacing.Problems(), Is.Empty, "the shared data is sound");
            Assert.That(pacing.Length, Is.EqualTo(900.0), "about 15 minutes");
            Assert.That(
                new[] { pacing.OpeningUntil, pacing.MiddleUntil, pacing.PlungeFrom }, Is.EqualTo(new[] { 0.3, 0.8, 0.95 }));
            Assert.That(new[] { pacing.OpeningShare, pacing.MiddleShare }, Is.EqualTo(new[] { 0.25, 0.5 }));
            Assert.That(
                new[] { pacing.Slowest, pacing.Fastest, pacing.PlungeLeast }, Is.EqualTo(new[] { 0.15, 6.0, 20.0 }));
        }

        [Test]
        public void AnHourOfEvenFloodingPlaysInFifteenMinutes()
        {
            // 3600 s, 90 s a fortieth: the opening's 12 run at 4.8×, the middle's 20 at 4×, the
            // end's 8 at 3.2× — inside the limits, so the phases land on 225, 675 and 900 s.
            PacedClock clock = Pacing().ClockOf(Even(3600.0));
            Assert.That(clock.MatchOf(1080.0), Is.EqualTo(225.0).Within(1e-6), "the opening, a quarter");
            Assert.That(clock.MatchOf(2880.0), Is.EqualTo(675.0).Within(1e-6), "the middle, half");
            Assert.That(clock.MatchOf(3600.0), Is.EqualTo(900.0).Within(1e-6), "gone at 15 minutes");
            Assert.That(clock.MatchOf(45.0), Is.EqualTo(45.0 / 4.8).Within(1e-6), "even inside a fortieth");
        }

        [Test]
        public void ASlowOpeningRunsAtMostSixTimesThePhysics()
        {
            // Five hours evenly: the opening asks for 24×, the middle 20× and the end 16×; all
            // held to 6×, so the opening's 5400 s take 900 s and she goes at 3000 s.
            PacedClock clock = Pacing().ClockOf(Even(18000.0));
            Assert.That(clock.MatchOf(5400.0), Is.EqualTo(900.0).Within(1e-6), "realism over the length");
            Assert.That(clock.MatchOf(18000.0), Is.EqualTo(3000.0).Within(1e-6));
        }

        [Test]
        public void ARushedSinkingRunsAtLeastFifteenHundredthsOfThePhysics()
        {
            // Ninety seconds evenly, 2.25 s a fortieth: the opening asks for 0.12×, the middle 0.1×
            // and the end 0.08×; all held to 0.15×, 15 s a fortieth — 180, 480 and 600 s.
            PacedClock clock = Pacing().ClockOf(Even(90.0));
            Assert.That(clock.MatchOf(27.0), Is.EqualTo(180.0).Within(1e-6));
            Assert.That(clock.MatchOf(72.0), Is.EqualTo(480.0).Within(1e-6));
            Assert.That(clock.MatchOf(90.0), Is.EqualTo(600.0).Within(1e-6), "shorter than asked, never slower");
        }

        [Test]
        public void SlowThenFastIsEvenedOut()
        {
            // The real shape: 300 s a fortieth through the opening, 30 s through the middle, 2 s
            // through the end. The opening's 16× is held to 6× (50 s a fortieth, 600 s); the
            // middle runs at 30 / 22.5 (450 s); the end's 0.07× is held to 0.15× (13⅓ s each).
            double[] sunk = new double[SinkTimeline.SunkSteps];
            double at = 0.0;
            for (int step = 1; step < SinkTimeline.SunkSteps + 1; step++)
            {
                at += step <= 12 ? 300.0 : (step <= 32 ? 30.0 : 2.0);
                sunk[step - 1] = at;
            }

            PacedClock clock = Pacing().ClockOf(sunk);
            Assert.That(clock.MatchOf(3600.0), Is.EqualTo(600.0).Within(1e-6), "the opening, much sooner");
            Assert.That(clock.MatchOf(4200.0), Is.EqualTo(1050.0).Within(1e-6), "the middle, its half");
            Assert.That(
                clock.MatchOf(4216.0), Is.EqualTo(1050.0 + (320.0 / 3.0)).Within(1e-6), "the end, slowed far as it goes");
            Assert.That(clock.MatchOf(4216.0) - clock.MatchOf(4212.0), Is.EqualTo(80.0 / 3.0).Within(1e-6), "the plunge");
        }

        [Test]
        public void AShortLengthStillGivesThePlungeTwentySeconds()
        {
            // 80 s of match over six minutes evenly: the end's fortieths would get 2.5 s each, but
            // the plunge's two take 10 s each — 0.9× — so the plunge lasts 20 s.
            SinkPacing pacing = Pacing();
            pacing.Length = 80.0;
            PacedClock clock = pacing.ClockOf(Even(360.0));
            Assert.That(clock.MatchOf(360.0) - clock.MatchOf(342.0), Is.EqualTo(20.0).Within(1e-6));
        }

        [Test]
        public void ASinkingThatStopsKeepsItsLastPace()
        {
            // She floods evenly to half her water in 1800 s and no further: past that the clock
            // runs on at the middle's 4×.
            double[] sunk = Even(3600.0);
            for (int step = 20; step < SinkTimeline.SunkSteps; step++)
            {
                sunk[step] = -1.0;
            }

            PacedClock clock = Pacing().ClockOf(sunk);
            Assert.That(clock.MatchOf(1800.0), Is.EqualTo(225.0 + (8 * 22.5)).Within(1e-6));
            Assert.That(clock.MatchOf(2200.0), Is.EqualTo(405.0 + 100.0).Within(1e-6), "on at 4×");
        }

        [Test]
        public void NoFloodingIsThePhysicsItself()
        {
            PacedClock clock = Pacing().ClockOf(Array.Empty<double>());
            Assert.That(clock.MatchOf(1234.5), Is.EqualTo(1234.5), "one to one");
            Assert.That(clock.PhysicsOf(77.0), Is.EqualTo(77.0));
        }

        [Test]
        public void MatchTimeReadsBackToPhysicsTime()
        {
            PacedClock clock = Pacing().ClockOf(Even(3600.0));
            foreach (double seconds in new[] { 0.0, 13.0, 1080.0, 2000.5, 3599.0, 3600.0, 4000.0 })
            {
                Assert.That(clock.PhysicsOf(clock.MatchOf(seconds)), Is.EqualTo(seconds).Within(1e-6));
            }
        }

        [Test]
        public void ItsProblems()
        {
            SinkPacing bad = Pacing();
            bad.MiddleUntil = 0.2;
            bad.Slowest = 7.0;
            bad.Length = 0.0;
            Assert.That(
                bad.Problems(),
                Is.EqualTo(new List<string>
                {
                    "pacing: the length must be over 0",
                    "pacing: the phases' marks must rise within 0…1",
                    "pacing: the limits must run from over 0 up",
                }));
        }

        /// <summary>
        /// The physics seconds she first holds each fortieth of her water, flooding evenly over
        /// some seconds: the k-th at k/40 of them.
        /// </summary>
        private static double[] Even(double seconds)
        {
            double[] sunk = new double[SinkTimeline.SunkSteps];
            for (int step = 1; step < SinkTimeline.SunkSteps + 1; step++)
            {
                sunk[step - 1] = seconds * step / SinkTimeline.SunkSteps;
            }

            return sunk;
        }

        private static SinkPacing Pacing()
        {
            return SinkPacing.LoadDefault(TestData.Root);
        }
    }
}
