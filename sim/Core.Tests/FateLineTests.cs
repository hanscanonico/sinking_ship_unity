using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_fate_line.gd, test for test. The results'
    /// fate line (MatchTranscript.FateLine): the ship's name, how her sinking ends and how much
    /// of it the match played — all read off the baked sinking (D7).
    /// </summary>
    public class FateLineTests
    {
        private const long Seed = 1701;

        private static readonly object Baking = new object();
        private static SinkSchedule? _schedule;

        /// <summary>The steamer's sinking on Seed, as her match bakes it: once for the whole class.</summary>
        private static SinkSchedule Steamer()
        {
            lock (Baking)
            {
                if (_schedule == null)
                {
                    SinkScenario scenario = TestData.Scenario("steamer_open_sea");
                    _schedule = TestData.Config(8, scenario, Seed, TestData.Layout("steamer")).Schedule();
                }

                return _schedule;
            }
        }

        private static List<OutcomeClassifier.Outcome> Labels(params OutcomeClassifier.Outcome[] labels)
        {
            return new List<OutcomeClassifier.Outcome>(labels);
        }

        [Test]
        public void TheLineNamesTheShipHerEndAndTheSharePlayed()
        {
            List<OutcomeClassifier.Outcome> labels = Labels(
                OutcomeClassifier.Outcome.ByTheHead, OutcomeClassifier.Outcome.Fast);
            Assert.That(
                MatchTranscript.FateTold("Steamer", labels, 0.54),
                Is.EqualTo("Steamer · down by the head · 54% of her sinking played"));
            Assert.That(
                MatchTranscript.FateTold("Steamer", labels, 1.3), Does.EndWith(" · 100% of her sinking played"));
        }

        [Test]
        public void HerEndIsToldByTheLabelThatSaysIt()
        {
            Dictionary<OutcomeClassifier.Outcome, string> cases = new Dictionary<OutcomeClassifier.Outcome, string>
            {
                { OutcomeClassifier.Outcome.ByTheStern, "down by the stern" },
                { OutcomeClassifier.Outcome.OntoHerSide, "over on her side" },
                { OutcomeClassifier.Outcome.Afloat, "stays afloat" },
                { OutcomeClassifier.Outcome.Aground, "aground" },
                { OutcomeClassifier.Outcome.AfloatUpsideDown, "afloat upside down" },
            };
            foreach (KeyValuePair<OutcomeClassifier.Outcome, string> told in cases)
            {
                List<OutcomeClassifier.Outcome> labels = Labels(told.Key, OutcomeClassifier.Outcome.Fast);
                Assert.That(MatchTranscript.Founders(labels), Is.EqualTo(told.Value));
            }
        }

        [Test]
        public void AHullPartingIsToldBeforeTheWaySheGoes()
        {
            List<OutcomeClassifier.Outcome> labels = Labels(
                OutcomeClassifier.Outcome.ByTheHead, OutcomeClassifier.Outcome.BrokeInTwo);
            Assert.That(MatchTranscript.Founders(labels), Is.EqualTo("breaks in two"));
            labels = Labels(OutcomeClassifier.Outcome.ByTheStern, OutcomeClassifier.Outcome.BrokeInThree);
            Assert.That(MatchTranscript.Founders(labels), Is.EqualTo("breaks in three"));
        }

        [Test]
        public void TheLineReadsTheBakedSinking()
        {
            SinkSchedule schedule = Steamer();
            List<OutcomeClassifier.Outcome> told = OutcomeClassifier.Labels(schedule.Timeline()!);
            int hit = schedule.HitTick();
            Assert.That(
                MatchTranscript.FateLine("Steamer", schedule, hit),
                Is.EqualTo(MatchTranscript.FateTold("Steamer", told, 0.0)),
                "none of it played at the hit");
            int gone = schedule.Timeline()!.IsGone() ? schedule.GoneTick() : schedule.EndTick();
            Assert.That(
                MatchTranscript.FateLine("Steamer", schedule, gone), Does.EndWith(" · 100% of her sinking played"));
            int midway = (hit + gone) / 2;
            Assert.That(MatchTranscript.SharePlayed(schedule, midway), Is.EqualTo(0.5).Within(0.001));
            Assert.That(
                MatchTranscript.FateLine("Steamer", schedule, midway),
                Is.EqualTo(MatchTranscript.FateTold("Steamer", told, 0.5)),
                "half of it played halfway from the hit to her going");

            // The share is the match's time, not the physics': her paced clock (Q20) has run
            // well past half her physics by then, drawing her end out.
            double physics = schedule.PhysicsAt(midway) / schedule.Timeline()!.GoneAt;
            Assert.That(physics, Is.GreaterThan(0.6), "the physics runs ahead of the match");
            Assert.That(
                MatchTranscript.FateLine("Steamer", schedule, midway),
                Is.EqualTo(MatchTranscript.FateLine("Steamer", schedule, midway)),
                "the same line every time it is asked");
        }

        [Test]
        public void AMatchWithoutASinkingTellsNoFate()
        {
            SinkSchedule calm = TestData.Config(2).Schedule();
            Assert.That(calm.Timeline(), Is.Null);
            Assert.That(MatchTranscript.FateLine("Deck", calm, 900), Is.EqualTo(""));
            Assert.That(MatchTranscript.SharePlayed(calm, 900), Is.EqualTo(0.0));
        }
    }
}
