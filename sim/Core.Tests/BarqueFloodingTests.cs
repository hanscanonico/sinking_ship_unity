using System;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_barque_flooding.gd, test for test. §5b.4
    /// layer 3, the barque (SH37): her signature, the knockdown — the explicit hit
    /// knockdown, a gash in her starboard side tank under her waterline with her four
    /// companionways and her main hatch left open, as the Marques sailed, and the same hit
    /// with them shut — and light_hit, a scrape over her waterline. Each baked alone and
    /// again with its holes' area × 0.9 and × 1.1 to the same outcome, so they sit far from
    /// every threshold and a Mac and Linux agree (R21). Outcomes are labels and bands, never
    /// exact times.
    /// </summary>
    public class BarqueFloodingTests
    {
        /// <summary>
        /// knockdown: open, she is laid past her beam ends within this many seconds of the hit,
        /// and at least SoonerBy sooner than with them shut.
        /// </summary>
        private const double CapsizesWithin = 600.0;
        private const double SoonerBy = 3600.0;

        /// <summary>
        /// knockdown shut: heeled by her flooded tank, she lies over between these lists, in
        /// degrees, from HangsFrom to HangsUntil seconds after the hit, neither righted nor over.
        /// </summary>
        private const double HangsListLeast = 20.0;
        private const double HangsListMost = 60.0;
        private const double HangsFrom = 300.0;
        private const double HangsUntil = 1200.0;

        private ShipStructure _structure = null!;
        private SeaPhysics _sea = null!;
        private SinkScenario _scenario = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("barque");
            _sea = TestData.Sea();
            _scenario = TestData.Scenario("barque_open_sea");
        }

        [Test]
        public void HerCompanionwaysLeftOpenLayHerOver()
        {
            // The gash floods her starboard side tank: her weight aloft and her small GM let it
            // heel her far, until her main deck's edge is under and the sea stands at her
            // companionways. Left open, it pours down them onto her 'tween deck, runs to her low
            // side across a deck no wall divides, and lays her on her side in minutes; shut, she
            // lies over on her tank's water and holds there before the leaks take her over.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline opened = Bake(TestData.Hit("barque_knockdown"), scale);
                SinkTimeline shut = Bake(TestData.Hit("barque_knockdown_shut"), scale);
                double over = Flooding.CapsizedAt(opened);
                TestContext.Out.WriteLine(
                    what + ": open, over at " + Whole(over) + " s; shut, over at " + Whole(Flooding.CapsizedAt(shut))
                    + " s, gone at " + Whole(shut.GoneAt) + " s");
                Assert.That(
                    OutcomeClassifier.Labels(opened), Does.Contain(OutcomeClassifier.Outcome.Capsized), what + ": over");
                Assert.That(over, Is.LessThan(CapsizesWithin), what + ": over within 10 min");
                Assert.That(over + SoonerBy, Is.LessThan(Flooding.CapsizedAt(shut)), what + ": open, over an hour sooner");
            }
        }

        [Test]
        public void HerCompanionwaysShutSheLiesOverAndHolds()
        {
            // Validation only: knockdown's hit with every opening shut heels her far over on her
            // flooded tank, and she lies there, neither righted nor laid over, for a quarter of an
            // hour.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                double[] lists = ListsWithin(Bake(TestData.Hit("barque_knockdown_shut"), scale), HangsFrom, HangsUntil);
                TestContext.Out.WriteLine(
                    what + ": lists " + lists[0].ToString("F1", CultureInfo.InvariantCulture) + "°…"
                    + lists[1].ToString("F1", CultureInfo.InvariantCulture) + "° from 5 to 20 min");
                Assert.That(lists[0], Is.GreaterThan(HangsListLeast), what + ": heeled past 20°");
                Assert.That(lists[1], Is.LessThan(HangsListMost), what + ": not past 60°");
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
                SinkTimeline timeline = Bake(TestData.Hit("barque_light"), scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "afloat, " + what);
                int last = timeline.Count() - 1;
                Assert.That(Math.Abs(Flooding.LastHeel(timeline)), Is.LessThan(7.0), "listing under 7°, " + what);
                Assert.That(timeline.Seas[last], Is.LessThan(SinkTimeline.MainDeck), "her main deck clear, " + what);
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

        /// <summary>Her least and her most list, in degrees, from one second to another.</summary>
        private static double[] ListsWithin(SinkTimeline timeline, double from, double until)
        {
            double[] lists = { double.PositiveInfinity, double.NegativeInfinity };
            for (int frame = 0; frame < timeline.Count(); frame++)
            {
                double at = timeline.Times[frame];
                if (at < from || at > until)
                {
                    continue;
                }

                double list = Math.Abs(OutcomeClassifier.LeansAt(timeline, frame)[1]);
                lists[0] = Math.Min(lists[0], list);
                lists[1] = Math.Max(lists[1], list);
            }

            return lists;
        }

        private static string Whole(double seconds)
        {
            return seconds.ToString("F0", CultureInfo.InvariantCulture);
        }
    }
}
