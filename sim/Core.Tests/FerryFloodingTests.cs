using System;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_ferry_flooding.gd, test for test. §5b.4
    /// layer 3, the ferry (SH35): her signature, the open car deck's capsize — the
    /// explicit hit bow_door, a gash in her starboard wing tanks forward with her bow door
    /// left open as the Herald of Free Enterprise sailed, and the same hit with it shut —
    /// and light_hit, a scrape over her waterline. Each baked alone and again with its
    /// holes' area × 0.9 and × 1.1 to the same outcome, so they sit far from every
    /// threshold and a Mac and Linux agree (R21). Outcomes are labels and bands, never exact
    /// times.
    /// </summary>
    public class FerryFloodingTests
    {
        /// <summary>
        /// bow_door: open, she rolls past her beam ends within this many seconds of the hit, and
        /// at least SoonerBy sooner than with it shut.
        /// </summary>
        private const double CapsizesWithin = 1200.0;
        private const double SoonerBy = 3600.0;

        /// <summary>bow_door shut: she survives the hit, or goes no sooner than this after it.</summary>
        private const double ShutHolds = 1800.0;

        private ShipStructure _structure = null!;
        private SeaPhysics _sea = null!;
        private SinkScenario _scenario = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("ferry");
            _sea = TestData.Sea();
            _scenario = TestData.Scenario("ferry_open_sea");
        }

        [Test]
        public void HerBowDoorLeftOpenRollsHerOver()
        {
            // The gash floods her starboard wing tanks forward: she lists to starboard and goes
            // down by the head until her bow door is under. Left open, the sea pours onto her car
            // deck, runs to her low side across a deck no wall divides, and she rolls over in
            // minutes; shut, its seals weep and she holds for hours before the same water takes
            // her over.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline opened = Bake(TestData.Hit("ferry_bow_door"), scale);
                SinkTimeline shut = Bake(TestData.Hit("ferry_bow_door_shut"), scale);
                double over = Flooding.CapsizedAt(opened);
                TestContext.Out.WriteLine(
                    what + ": open, over at " + Whole(over) + " s; shut, over at " + Whole(Flooding.CapsizedAt(shut))
                    + " s, gone at " + Whole(shut.GoneAt) + " s");
                Assert.That(
                    OutcomeClassifier.Labels(opened), Does.Contain(OutcomeClassifier.Outcome.Capsized), what + ": over");
                Assert.That(over, Is.LessThan(CapsizesWithin), what + ": over within 20 min");
                Assert.That(over + SoonerBy, Is.LessThan(Flooding.CapsizedAt(shut)), what + ": open, over an hour sooner");
            }
        }

        [Test]
        public void HerBowDoorShutSheSurvivesOrGoesSlowly()
        {
            // Validation only: bow_door's hit with every opening shut leaves her afloat, or going
            // after half an hour (§5b.4, the research's small-boat pair).
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Bake(TestData.Hit("ferry_bow_door_shut"), scale);
                Assert.That(
                    !timeline.IsGone() || timeline.GoneAt >= ShutHolds,
                    Is.True,
                    Flooding.Times(scale) + ": afloat, or gone after 30 min (gone at " + Whole(timeline.GoneAt) + " s)");
            }
        }

        [Test]
        public void LightHitEndsAfloat()
        {
            // Validation only: no match draws it (the must-sink rule throws it out). A scrape
            // along her bow over her waterline, in the roughest sea her matches draw: it opens her
            // fore peak, and the sea never reaches it.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Bake(TestData.Hit("ferry_light"), scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "afloat, " + what);
                int last = timeline.Count() - 1;
                Assert.That(Math.Abs(Flooding.LastHeel(timeline)), Is.LessThan(7.0), "listing under 7°, " + what);
                Assert.That(timeline.Seas[last], Is.LessThan(SinkTimeline.MainDeck), "her car deck clear, " + what);
            }
        }

        /// <summary>
        /// A hit on her, as her open sea maps it, baked with every hole of its gash scale
        /// times as big, every state the physics stepped through kept.
        /// </summary>
        private SinkTimeline Bake(IcebergHit hit, double scale)
        {
            HitDamage damage = HitMapper.MapExplicit(hit, _structure, _scenario.Hit!);
            HitDamage scaled = Flooding.Scaled(damage, scale);
            scaled.WaveHeight = _scenario.WaveHeight.Y;
            return Flooding.Uncompacted(_structure, scaled, _sea, _scenario.BakeCap);
        }

        private static string Whole(double seconds)
        {
            return seconds.ToString("F0", CultureInfo.InvariantCulture);
        }
    }
}
