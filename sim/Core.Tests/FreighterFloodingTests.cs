using System;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_freighter_flooding.gd, test for test. §5b.4
    /// layer 3, the ore freighter (SH38): her signature, breaking in two — the
    /// explicit hit hold, a gash in her starboard side amidships through her wing tanks into
    /// her middle hold, whose water sags her long, shallow girder past what her hatch row
    /// keeps until she parts there —, and bow, the same gash into her fore tank, that sinks
    /// her whole; her sure hit founding her in both her scenarios, and light_hit, a scrape at
    /// her bow over her waterline that leaves her afloat and whole. The signature baked alone
    /// and again with its holes' area × 0.9 and × 1.1 to the same outcome, so it sits far
    /// from every threshold and a Mac and Linux agree (R21).
    /// Outcomes are labels and bands, never exact times.
    /// </summary>
    public class FreighterFloodingTests
    {
        /// <summary>
        /// hold: she parts within this many seconds of the hit, and at least BeforeGone before
        /// the last of her is gone.
        /// </summary>
        private const double PartsWithin = 1800.0;
        private const double BeforeGone = 10.0;

        private static readonly string[] Scenarios = { "freighter_open_sea", "freighter_coast" };

        private ShipStructure _structure = null!;
        private SeaPhysics _sea = null!;

        /// <summary>Her open sea, then her coast.</summary>
        private SinkScenario[] _scenarios = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("freighter");
            _sea = TestData.Sea();
            _scenarios = new[] { TestData.Scenario(Scenarios[0]), TestData.Scenario(Scenarios[1]) };
        }

        [Test]
        public void HerHoldFloodedBreaksHerInTwo()
        {
            // The gash floods her middle hold faster than its screen bulkheads let the water on
            // into the holds either side: its weight on top of her ore's sags her amidships past
            // what her hatch row keeps there, the hinge runs, and she parts — two pieces, each
            // going down on its own.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Bake(TestData.Hit("freighter_hold"), _scenarios[0], scale);
                double parted = PartedAt(timeline);
                TestContext.Out.WriteLine(
                    what + ": parted at " + Whole(parted) + " s, gone at " + Whole(timeline.GoneAt) + " s");
                Assert.That(timeline.Leaves.Length, Is.EqualTo(2), what + ": in two pieces");
                Assert.That(
                    OutcomeClassifier.Labels(timeline),
                    Does.Contain(OutcomeClassifier.Outcome.BrokeInTwo),
                    what + ": broke in two");
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), what + ": every piece gone");
                Assert.That(parted, Is.LessThan(PartsWithin), what + ": parted within 30 min");
                Assert.That(parted + BeforeGone, Is.LessThan(timeline.GoneAt), what + ": parted before she went");
            }
        }

        [Test]
        public void HerForeEndFloodedSinksHerWhole()
        {
            // The same gash forward of her holds, through her fore tank into her fore peak: she
            // goes down by the head, her water at her end and not on her hatch row, whose bending
            // never comes to what her weakest spot keeps — she parts under a load amidships, not
            // under any hit. One bake: her sag is the same at × 0.9 and × 1.1, about 0.6.
            SinkTimeline timeline = Bake(TestData.Hit("freighter_bow"), _scenarios[0]);
            double weakest = 1.0;
            foreach (WeakSpot spot in _structure.Strength!.Weak)
            {
                weakest = Math.Min(weakest, spot.Share);
            }

            TestContext.Out.WriteLine(
                "gone at " + Whole(timeline.GoneAt) + " s, " + timeline.Leaves.Length + " pieces, bending "
                + timeline.Bending.ToString("F2", CultureInfo.InvariantCulture) + " at "
                + timeline.BendingX.ToString("F1", CultureInfo.InvariantCulture) + " m");
            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), "gone");
            Assert.That(timeline.Leaves.Length, Is.EqualTo(1), "whole");
            Assert.That(PartedAt(timeline), Is.EqualTo(double.PositiveInfinity), "never parted");
            Assert.That(Math.Abs(timeline.Bending), Is.LessThan(weakest), "her bending short of her weakest spot's");
        }

        [Test]
        public void SheFoundersOnHerSureHitInBothScenarios()
        {
            // The must-sink rule's last rung, her hull breaking as it may: gone in the open sea,
            // gone or aground with part of her dry on the coast — what a match plays.
            for (int index = 0; index < _scenarios.Length; index++)
            {
                SinkTimeline timeline = Bake(_structure.SureHit!, _scenarios[index]);
                string path = Scenarios[index];
                TestContext.Out.WriteLine(
                    path + ": " + timeline.End + " at " + Whole(timeline.Length()) + " s, " + timeline.Leaves.Length
                    + " pieces");
                Assert.That(MustSink.Played(timeline.End), Is.True, path + ": she founders");
            }
        }

        [Test]
        public void LightHitEndsAfloatAndWhole()
        {
            // Validation only: no match draws it (the must-sink rule throws it out). A scrape
            // along her bow over her waterline, in the roughest sea her matches draw: it opens her
            // fore peak, the sea never reaches it, and her own ore's sag never parts her.
            SinkTimeline timeline = Bake(TestData.Hit("freighter_light"), _scenarios[0]);
            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "afloat");
            Assert.That(timeline.Leaves.Length, Is.EqualTo(1), "whole");
            int last = timeline.Count() - 1;
            Assert.That(Math.Abs(Flooding.LastHeel(timeline)), Is.LessThan(7.0), "listing under 7°");
            Assert.That(timeline.Seas[last], Is.LessThan(SinkTimeline.MainDeck), "her spar deck clear");
        }

        /// <summary>
        /// A hit on her, as a scenario maps it, baked with every hole of its gash scale times
        /// as big, her hull breaking as the sea's physics has it.
        /// </summary>
        private SinkTimeline Bake(IcebergHit hit, SinkScenario scenario, double scale = 1.0)
        {
            HitDamage damage = HitMapper.MapExplicit(hit, _structure, scenario.Hit!);
            HitDamage scaled = Flooding.Scaled(damage, scale);
            scaled.SeaDepth = scenario.SeaDepth;
            scaled.WaveHeight = scenario.WaveHeight.Y;
            return SinkBake.Of(_structure, scaled, _sea, scenario.BakeCap).Timeline();
        }

        /// <summary>The moment a timeline first parts, in seconds; infinite for never.</summary>
        private static double PartedAt(SinkTimeline timeline)
        {
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Kind == SinkTimeline.EventKind.Parted)
                {
                    return happened.Seconds;
                }
            }

            return double.PositiveInfinity;
        }

        private static string Whole(double seconds)
        {
            return seconds.ToString("F0", CultureInfo.InvariantCulture);
        }
    }
}
