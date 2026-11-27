using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_tug_flooding.gd, test for test. §5b.4
    /// layer 3, the tug (SH36): her signature, how fast she goes by the stern once the
    /// sea stands on her low towing deck — the explicit hit casing_door, a gash in her aft
    /// peak with the casing door left open onto the towing deck, and the same hit with it
    /// shut — light_hit, a scrape over her waterline, and her sure hit on her coast. Each of
    /// the first three baked alone and again with its holes' area × 0.9 and × 1.1 to the same
    /// outcome, so they sit far from every threshold and a Mac and Linux agree (R21).
    /// Outcomes are labels and bands, never exact times.
    /// Her wheelhouse's floor is read off her exported rooms (TestData.RoomFloors) until
    /// ShipRoom and ShipLayout are ported.
    /// </summary>
    public class TugFloodingTests
    {
        /// <summary>
        /// casing_door: open, she is gone within this many seconds of the hit, and at least
        /// SoonerBy sooner than with it shut.
        /// </summary>
        private const double GoneWithin = 1200.0;
        private const double SoonerBy = 1800.0;

        /// <summary>casing_door shut: she survives the hit, or goes no sooner than this after it.</summary>
        private const double ShutHolds = 1800.0;

        private ShipStructure _structure = null!;
        private SeaPhysics _sea = null!;
        private SinkScenario _scenario = null!;

        [OneTimeSetUp]
        public void BeforeAll()
        {
            _structure = TestData.Structure("tug");
            _sea = TestData.Sea();
            _scenario = TestData.Scenario("tug_open_sea");
        }

        [Test]
        public void HerCasingDoorLeftOpenTakesHerDownByTheSternInMinutes()
        {
            // The gash floods her aft peak: she settles by the stern until the sea stands on her
            // towing deck, its bulwarks no help with so little freeboard. Left open, her casing door
            // lets that water in and down the casing's stair into her engine room — the one big
            // space that holds her up — and she goes by the stern in minutes; shut, her towing
            // deck awash is all the hit does, and she floats on.
            foreach (double scale in Flooding.Margins)
            {
                string what = Flooding.Times(scale);
                SinkTimeline opened = Bake(TestData.Hit("tug_casing_door"), scale);
                SinkTimeline shut = Bake(TestData.Hit("tug_casing_door_shut"), scale);
                TestContext.Out.WriteLine(
                    what + ": open, gone at " + Whole(opened.GoneAt) + " s; shut, " + shut.End + " at "
                    + Whole(shut.Length()) + " s");
                Assert.That(opened.IsGone(), Is.True, what + ": open, gone");
                Assert.That(
                    OutcomeClassifier.Labels(opened),
                    Does.Contain(OutcomeClassifier.Outcome.ByTheStern),
                    what + ": by the stern");
                Assert.That(opened.GoneAt, Is.LessThan(GoneWithin), what + ": open, gone within 20 min");
                double shutGone = shut.IsGone() ? shut.GoneAt : double.PositiveInfinity;
                Assert.That(opened.GoneAt + SoonerBy, Is.LessThan(shutGone), what + ": open, half an hour sooner");
            }
        }

        [Test]
        public void HerCasingDoorShutSheSurvivesOrGoesSlowly()
        {
            // Validation only: casing_door's hit with every opening shut leaves her afloat, or
            // going after half an hour (§5b.4, the research's small-boat pair).
            foreach (double scale in Flooding.Margins)
            {
                SinkTimeline timeline = Bake(TestData.Hit("tug_casing_door_shut"), scale);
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
                SinkTimeline timeline = Bake(TestData.Hit("tug_light"), scale);
                Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Afloat), "afloat, " + what);
                int last = timeline.Count() - 1;
                Assert.That(Math.Abs(Flooding.LastHeel(timeline)), Is.LessThan(7.0), "listing under 7°, " + what);
                Assert.That(timeline.Seas[last], Is.LessThan(SinkTimeline.MainDeck), "her deck clear, " + what);
            }
        }

        [Test]
        public void OnHerCoastHerSureHitRestsHerOnTheBottomHerWheelhouseDry()
        {
            // Her coast is shallow for her draught, and her wheelhouse stands high for her size:
            // her sure hit sets her down on the bottom with its floor still out of the sea.
            SinkScenario coast = TestData.Scenario("tug_coast");
            HitDamage damage = HitMapper.MapExplicit(_structure.SureHit!, _structure, coast.Hit!);
            damage.SeaDepth = coast.SeaDepth;
            SinkTimeline timeline = Flooding.Uncompacted(_structure, damage, _sea, coast.BakeCap);
            Assert.That(timeline.End, Is.EqualTo(SinkTimeline.TimelineEnd.Aground), "at rest on the bottom");
            double dry = ClearOfSea(timeline, timeline.Count() - 1, "wheelhouse");
            TestContext.Out.WriteLine(
                "her wheelhouse's floor " + dry.ToString("F2", CultureInfo.InvariantCulture) + " m over the sea at rest");
            Assert.That(dry, Is.GreaterThan(0.0), "her wheelhouse's floor out of the sea");
        }

        /// <summary>
        /// A hit on her, as her open sea maps it in the roughest sea it draws, baked with
        /// every hole of its gash scale times as big, every state the physics stepped
        /// through kept.
        /// </summary>
        private SinkTimeline Bake(IcebergHit hit, double scale)
        {
            HitDamage damage = HitMapper.MapExplicit(hit, _structure, _scenario.Hit!);
            HitDamage scaled = Flooding.Scaled(damage, scale);
            scaled.WaveHeight = _scenario.WaveHeight.Y;
            return Flooding.Uncompacted(_structure, scaled, _sea, _scenario.BakeCap);
        }

        /// <summary>
        /// How far the sea stands under the lowest corner of a room's floor at a kept step,
        /// in metres: below 0, the floor is under.
        /// </summary>
        private static double ClearOfSea(SinkTimeline timeline, int frame, string roomName)
        {
            double lowest = double.PositiveInfinity;
            foreach (KeyValuePair<Rect2, double> room in TestData.RoomFloors("tug", roomName))
            {
                Rect2 area = room.Key;
                Vec2[] corners =
                {
                    area.Position, area.End, new Vec2(area.Position.X, area.End.Y), new Vec2(area.End.X, area.Position.Y),
                };
                foreach (Vec2 corner in corners)
                {
                    Vec3 point = new Vec3(corner.X, room.Value, corner.Y);
                    lowest = Math.Min(lowest, Flooding.UpHeight(timeline, frame, point));
                }
            }

            return lowest - timeline.Seas[frame];
        }

        private static string Whole(double seconds)
        {
            return seconds.ToString("F0", CultureInfo.InvariantCulture);
        }
    }
}
