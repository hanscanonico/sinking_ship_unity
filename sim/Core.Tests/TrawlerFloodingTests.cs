using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_trawler_flooding.gd, test for test. §5b.4
    /// layer 3, the trawler (SH30): her pinned seeds' match hits — open_hatch, from
    /// SH32 capsize_inverted — and the explicit hits light_hit and everything_shut, the
    /// research's small-boat pair, each baked alone and again with its holes' area × 0.9
    /// and × 1.1 to the same outcome, so the seeds sit far from every threshold and a Mac
    /// and Linux agree (R21). Outcomes are labels and bands, never exact times.
    /// </summary>
    public class TrawlerFloodingTests
    {
        /// <summary>open_hatch: she goes at least this many seconds sooner than with her hatch shut.</summary>
        private const double SoonerBy = 60.0;

        /// <summary>everything_shut: she survives the hit, or goes no sooner than this after it.</summary>
        private const double ShutHolds = 1800.0;

        /// <summary>capsize_inverted: she rolls past this, in degrees.</summary>
        private const double RollsPast = 150.0;

        /// <summary>capsize_inverted: she floats upside down at least this many seconds on end.</summary>
        private const double FloatsInverted = 60.0;

        private ShipStructure _structure = null!;
        private SeaPhysics _sea = null!;
        private SinkScenario _scenario = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("trawler");
            _sea = TestData.Sea();
            _scenario = TestData.ReferenceScenario("trawler_open_sea");
        }

        [Test]
        public void OpenHatchTakesHerDownByTheHeadAndSooner()
        {
            // Her fish hatch left open: once water stands over it, the hold under it fills from
            // the well, and its weight forward takes her down by the head, sooner than the same
            // hit with only the hatch shut, which lays her on her side or capsizes her. What her
            // seaway ships over her low bulwark (ShippedWater) the hatch lets down into the hold,
            // low and amidships, rather than leaving it loose on the low side of her deck — so
            // she founders rather than capsizes. With her failures on (SH31) no match hit in 200
            // that leaves her hatch open lays her on her side with it shut; on this one she rolls
            // over before she goes.
            MustSink.Choice choice = MatchHit("open_hatch");
            Assert.That(choice.Damage!.LeftOpen, Does.Contain("fish_hatch"), "her fish hatch left open");
            HitDamage battened = WithShut(choice.Damage, "fish_hatch");
            ShipOpening hatch = Flooding.Opening(_structure, "fish_hatch")!;
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline opened = Bake(choice.Damage, scale);
                SinkTimeline shut = Bake(battened, scale);
                string what = Flooding.Times(scale);
                List<OutcomeClassifier.Outcome> labels = OutcomeClassifier.Labels(opened);
                Assert.That(labels, Does.Contain(OutcomeClassifier.Outcome.ByTheHead), what + ": open, by the head");
                Assert.That(labels, Does.Not.Contain(OutcomeClassifier.Outcome.Capsized), what);
                Assert.That(
                    Flooding.Under(opened, hatch), Is.LessThan(opened.GoneAt), what + ": her hatch goes under first");
                List<OutcomeClassifier.Outcome> over = OutcomeClassifier.Labels(shut);
                Assert.That(
                    over.Contains(OutcomeClassifier.Outcome.OntoHerSide) || over.Contains(OutcomeClassifier.Outcome.Capsized),
                    Is.True,
                    what + ": shut, onto her side or over");
                Assert.That(opened.GoneAt + SoonerBy, Is.LessThan(shut.GoneAt), what + ": open, gone sooner than shut");
            }
        }

        [Test]
        public void EverythingShutSheSurvivesOrGoesSlowly()
        {
            // Validation only: open_hatch's hit with every opening shut — her hatch battened, her
            // portholes shut and her watertight door shut at the hit — in the same sea leaves her
            // afloat, or going after half an hour (§5b.4, the research's small-boat pair).
            MustSink.Choice choice = MatchHit("open_hatch");
            IcebergHit shut = choice.Hit!.Copy();
            shut.Jammed = new List<string>();
            shut.LeftOpen = new List<string>();
            HitDamage damage = HitMapper.MapExplicit(shut, _structure, _scenario.Hit!);
            damage.WaveHeight = choice.Damage!.WaveHeight;
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Bake(damage, scale);
                Assert.That(
                    !timeline.IsGone() || timeline.GoneAt >= ShutHolds,
                    Is.True,
                    Flooding.Times(scale) + ": afloat, or gone after 30 min (gone at "
                    + timeline.GoneAt.ToString("F0", CultureInfo.InvariantCulture) + " s)");
            }
        }

        [Test]
        public void LightHitEndsAfloat()
        {
            // Validation only: no match draws it (the must-sink rule throws it out). A scrape
            // along her fo'c'sle over her waterline, in the roughest sea her matches draw: it
            // opens her, and the sea never reaches it.
            HitDamage damage = HitMapper.MapExplicit(TestData.Hit("trawler_light"), _structure, _scenario.Hit!);
            damage.WaveHeight = _scenario.WaveHeight.Y;
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline timeline = Bake(damage, scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "afloat, " + what);
                int last = timeline.Count() - 1;
                Assert.That(Math.Abs(Flooding.LastHeel(timeline)), Is.LessThan(7.0), "listing under 7°, " + what);
                Assert.That(timeline.Seas[last], Is.LessThan(SinkTimeline.MainDeck), "her deck clear, " + what);
            }
        }

        [Test]
        public void CapsizeInvertedFloatsUpsideDownThenGoes()
        {
            // Holed in her port hold wing and her stores, a fo'c'sle porthole left open: she lists
            // to port, the sea comes in over her low side and she rolls past 150° in under a
            // minute, floating upside down on the air kept in her hold, its bilge, her starboard
            // wings and her stores under the mess's plated floor — 1½–3½ min of it on end,
            // measured — until it leaks and she goes under within the bake's cap (SH32).
            MustSink.Choice choice = MatchHit("capsize_inverted");
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Bake(choice.Damage!, scale);
                string what = Flooding.Times(scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Gone), what + ": gone within the cap");
                double[] inverted = Inverted(timeline);
                Assert.That(inverted[1], Is.GreaterThan(RollsPast), what + ": past 150°");
                Assert.That(
                    inverted[0], Is.GreaterThanOrEqualTo(FloatsInverted), what + ": upside down a minute and more");
            }
        }

        /// <summary>A pinned seed's match hit on her, as the must-sink rule chooses it.</summary>
        private MustSink.Choice MatchHit(string seedName)
        {
            SimRng stream = SeedStreams.Derive(TestData.PinnedSeed(seedName), "sink");
            return MustSink.Choose(_structure, _scenario, stream, _sea);
        }

        /// <summary>
        /// A damage baked with every hole of its gash scale times as big, every
        /// state the physics stepped through kept.
        /// </summary>
        private SinkTimeline Bake(HitDamage damage, double scale)
        {
            HitDamage scaled = Flooding.Scaled(damage, scale);
            scaled.WaveHeight = damage.WaveHeight;
            return Flooding.Uncompacted(_structure, scaled, _sea, _scenario.BakeCap);
        }

        /// <summary>A damage with an opening shut as her data has it, not left open.</summary>
        private static HitDamage WithShut(HitDamage damage, string openingName)
        {
            HitDamage shut = new HitDamage();
            shut.WaveHeight = damage.WaveHeight;
            shut.Jammed = damage.Jammed;
            shut.Weakened = damage.Weakened;
            shut.WeakenedTo = damage.WeakenedTo;
            shut.LeftOpen = new List<string>(damage.LeftOpen);
            shut.LeftOpen.Remove(openingName);
            shut.Openings = damage.Openings;
            return shut;
        }

        /// <summary>
        /// The longest a timeline floats upside down on end before she is gone, in seconds,
        /// and the most she rolls meanwhile, in degrees: past her beam ends and not stood on
        /// end, as OutcomeClassifier reads a capsize.
        /// </summary>
        private static double[] Inverted(SinkTimeline timeline)
        {
            double gone = timeline.IsGone() ? timeline.GoneAt : timeline.Length();
            double[] most = { 0.0, 0.0 };
            double since = -1.0;
            for (int frame = 0; frame < timeline.FrameAt(gone) + 1; frame++)
            {
                double[] leans = OutcomeClassifier.LeansAt(timeline, frame);
                bool onEnd = Math.Abs(leans[0]) >= OutcomeClassifier.OnEndDeg;
                if (onEnd || Math.Abs(leans[1]) <= OutcomeClassifier.CapsizedDeg)
                {
                    since = -1.0;
                    continue;
                }

                if (since < 0.0)
                {
                    since = timeline.Times[frame];
                }

                most[0] = Math.Max(most[0], timeline.Times[frame] - since);
                most[1] = Math.Max(most[1], Math.Abs(leans[1]));
            }

            return most;
        }
    }
}
