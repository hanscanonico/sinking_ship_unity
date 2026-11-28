using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_sink_events.gd. The scheduled events of an
    /// authored sinking — SH6's script, kept as a fixture for the mechanics it exercises
    /// (§5b.4): lurches, collapses, failing railings and the plunge, all pure in (scenario,
    /// tick) (D7) and none of them snapshot state (D5).
    /// Left out until MatchSim is ported, each stepping a match:
    /// test_lurch_slides_bodies_downhill, test_collapse_drops_the_bodies_on_it,
    /// test_a_collapsed_roof_no_longer_caps_a_jump,
    /// test_a_jumper_in_the_air_as_the_bridge_goes_lands_in_the_wheelhouse,
    /// test_a_jump_in_a_lurch_keeps_the_downhill_pull,
    /// test_body_frozen_on_a_collapse_falls_when_its_stop_ends,
    /// test_failed_railing_stops_holding,
    /// test_the_cold_settles_swimmers_once_every_surface_is_under,
    /// test_a_climb_whose_deck_collapses_drops_the_climber_back_in and
    /// test_continues_across_a_lurch_and_a_collapse; and the end of
    /// test_mirrored_scenario_also_goes_under, a match played on the mirrored scenario until
    /// everyone is out (what it asks of the schedule alone is here).
    /// </summary>
    public class SinkEventsTests
    {
        private static SinkSchedule SteamerSchedule(long seedValue, SinkScenario? scenario = null)
        {
            return new SinkSchedule(
                scenario ?? TestData.FixtureScenario("steamer"),
                TestData.Layout("steamer").Freeboard,
                SeedStreams.Derive(seedValue, "sink"));
        }

        /// <summary>Every event a schedule holds, happened or not.</summary>
        private static List<SinkSchedule.Scheduled> All(SinkSchedule schedule)
        {
            return schedule.Fired(1 << 30);
        }

        /// <summary>The kinds of some events, in order.</summary>
        private static List<SimEvent.EventKind> Kinds(List<SimEvent> events)
        {
            List<SimEvent.EventKind> kinds = new List<SimEvent.EventKind>();
            foreach (SimEvent simEvent in events)
            {
                kinds.Add(simEvent.Kind);
            }

            return kinds;
        }

        /// <summary>The highest world height, under a pose, of a layout's surfaces.</summary>
        private static double Top(ShipLayout layout, ShipPose pose)
        {
            double top = double.NegativeInfinity;
            foreach (Vec3 point in TestData.SurfacePoints(layout))
            {
                top = SimMath.Max(top, pose.WorldHeight(point));
            }

            return top;
        }

        /// <summary>
        /// The steamer's scenario turned end for end and side for side: stern down, listing
        /// and lurching the other way. The steamer's mast stands forward and tall, so a stern
        /// going down lifts it: the mirror sinks deeper to put it under.
        /// </summary>
        private static SinkScenario Mirrored()
        {
            SinkScenario mirror = TestData.FixtureScenario("steamer");
            foreach (SinkKeyframe keyframe in mirror.Keyframes)
            {
                keyframe.TrimDeg = -keyframe.TrimDeg;
                keyframe.HeelDeg = -keyframe.HeelDeg;
            }

            mirror.Keyframes[mirror.Keyframes.Count - 1].Sink = 21.5;
            foreach (SinkEvent sinkEvent in mirror.Events)
            {
                sinkEvent.HeelDeg = -sinkEvent.HeelDeg;
            }

            return mirror;
        }

        [Test]
        public void EventsArePureInSeedAndTick()
        {
            SinkSchedule first = SteamerSchedule(1701);
            SinkSchedule second = SteamerSchedule(1701);
            List<int> ticks = new List<int>();
            for (int tick = 0; tick < 220 * Ticks.Rate; tick += 7)
            {
                ticks.Add(tick);
            }

            ticks.Reverse();
            Dictionary<int, List<SimEvent.EventKind>> toldKinds = new Dictionary<int, List<SimEvent.EventKind>>();
            Dictionary<int, Transform3D> toldPoses = new Dictionary<int, Transform3D>();
            foreach (int tick in ticks)
            {
                toldKinds[tick] = Kinds(first.EventsAt(tick));
                toldPoses[tick] = first.PoseAt(tick).Transform;
            }

            // Array.shuffle() draws on the global RNG; this order is seeded.
            SimRng rng = new SimRng();
            rng.Seed = 1701;
            for (int index = ticks.Count - 1; index > 0; index--)
            {
                int other = rng.RandiRange(0, index);
                int held = ticks[index];
                ticks[index] = ticks[other];
                ticks[other] = held;
            }

            foreach (int tick in ticks)
            {
                Assert.That(Kinds(second.EventsAt(tick)), Is.EqualTo(toldKinds[tick]), "events at " + tick);
                Assert.That(second.PoseAt(tick).Transform, Is.EqualTo(toldPoses[tick]), "pose at " + tick);
            }
        }

        [Test]
        public void TelegraphComesFirstThenTheEvent()
        {
            SinkEvent lurch = TestData.Lurch(2.0, 18.0);
            SinkEvent going = TestData.Collapse(4.0, "bridge");
            SinkScenario scenario = TestData.WithEvents(TestData.Calm(), new List<SinkEvent> { lurch, going });
            SinkSchedule schedule = new SinkSchedule(scenario, 3.4, SeedStreams.Derive(1, "sink"));
            Dictionary<SimEvent.EventKind, int> announced = new Dictionary<SimEvent.EventKind, int>();
            for (int tick = 0; tick < 6 * Ticks.Rate; tick++)
            {
                foreach (SimEvent simEvent in schedule.EventsAt(tick))
                {
                    announced[simEvent.Kind] = tick;
                    Assert.That(simEvent.Seat, Is.EqualTo(-1));
                }
            }

            Assert.That(announced[SimEvent.EventKind.ShipLurching], Is.EqualTo(Ticks.FromSeconds(1.0)));
            Assert.That(announced[SimEvent.EventKind.ShipLurched], Is.EqualTo(Ticks.FromSeconds(2.0)));
            Assert.That(announced[SimEvent.EventKind.PlatformCollapsing], Is.EqualTo(Ticks.FromSeconds(1.0)));
            Assert.That(announced[SimEvent.EventKind.PlatformCollapsed], Is.EqualTo(Ticks.FromSeconds(4.0)));
            ShipPose warned = schedule.PoseAt(Ticks.FromSeconds(1.5));
            Assert.That(warned.LurchWarning, Is.EqualTo(18.0), "the telegraph names the heel to come");
            Assert.That(warned.HeelDeg, Is.EqualTo(0.0), "and moves nothing yet");
            Assert.That(warned.Collapsing, Is.EqualTo(new List<string> { "bridge" }));
            ShipPose swinging = schedule.PoseAt(Ticks.FromSeconds(3.5));
            Assert.That(swinging.HeelDeg, Is.EqualTo(18.0).Within(0.01), "the height of the swing");
            Assert.That(swinging.Lurch, Is.EqualTo(18.0));
            Assert.That(schedule.PoseAt(Ticks.FromSeconds(5.0)).HeelDeg, Is.EqualTo(0.0), "and back");
            Assert.That(schedule.PoseAt(Ticks.FromSeconds(5.0)).Collapsed, Is.EqualTo(new List<string> { "bridge" }));
        }

        [Test]
        public void HighestPlatformReadsThePoseItIsHanded()
        {
            ShipLayout layout = TestData.Layout("steamer");
            Surfaces surfaces = TestData.Surfaces(layout);
            int bridge = TestData.PlatformNamed(layout, "bridge");
            ShipPose standing = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            ShipPose gone = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            gone.Collapsed = new List<string> { "bridge" };
            Assert.That(surfaces.HighestPlatform(standing), Is.EqualTo(bridge));
            Assert.That(surfaces.HighestPlatform(gone), Is.Not.EqualTo(bridge), "gone in the pose, never honoured");
            surfaces.Honour(gone);
            Assert.That(surfaces.HighestPlatform(standing), Is.EqualTo(bridge), "standing in the pose, honoured gone");
        }

        [Test]
        public void MirroredScenarioAlsoGoesUnder()
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario mirror = Mirrored();
            SinkSchedule schedule = new SinkSchedule(mirror, layout.Freeboard, SeedStreams.Derive(7, "sink"));
            int lurches = 0;
            foreach (SinkSchedule.Scheduled scheduled in All(schedule))
            {
                if (scheduled.Event.Kind != SinkEvent.EventKind.Lurch)
                {
                    continue;
                }

                lurches += 1;
                int middle = (scheduled.At + scheduled.EndsAt) / 2;
                double swing = schedule.PoseAt(middle).HeelDeg - schedule.PoseAt(scheduled.At).HeelDeg;
                Assert.That(Math.Sign(swing), Is.EqualTo(Math.Sign(scheduled.Event.HeelDeg)), "the lurch swings its own way");
            }

            Assert.That(lurches, Is.EqualTo(3));
            Vec3 bow = new Vec3(18.0, 1.8, 0.0).Held();
            Vec3 stern = new Vec3(-18.0, 1.2, 0.0).Held();
            ShipPose late = schedule.PoseAt(Ticks.FromSeconds(200.0));
            Assert.That(late.WorldHeight(bow), Is.GreaterThan(late.WorldHeight(stern)), "stern down");
            Assert.That(Top(layout, schedule.PoseAt(schedule.EndTick())), Is.LessThanOrEqualTo(-0.5), "all under");
        }

        [Test]
        public void AnAuthoredTickSPoseIsBuiltOnceAndShared()
        {
            // An authored sinking's pose is shared as a baked one's is (SinkSchedule.pose_at):
            // asked for again, the same pose — mid-lurch and with platforms collapsed, its values
            // a fresh schedule's for that tick.
            SinkSchedule schedule = SteamerSchedule(7);
            SinkSchedule fresh = SteamerSchedule(7);
            List<int> ticks = new List<int> { 0 };
            foreach (SinkSchedule.Scheduled scheduled in All(schedule))
            {
                ticks.Add((scheduled.At + scheduled.EndsAt) / 2);
            }

            bool swung = false;
            foreach (int tick in ticks)
            {
                ShipPose pose = schedule.PoseAt(tick);
                schedule.PoseAt(tick + 1);
                Assert.That(schedule.PoseAt(tick), Is.SameAs(pose), "tick " + tick + ": the same pose again");
                ShipPose expected = fresh.PoseAt(tick);
                Assert.That(pose.Transform, Is.EqualTo(expected.Transform), "tick " + tick + ": where she stands");
                Assert.That(pose.HeelDeg, Is.EqualTo(expected.HeelDeg), "tick " + tick + ": her heel");
                Assert.That(pose.Lurch, Is.EqualTo(expected.Lurch), "tick " + tick + ": her lurch");
                Assert.That(pose.Collapsed, Is.EqualTo(expected.Collapsed), "tick " + tick + ": what has collapsed");
                Assert.That(pose.BrokenRailings, Is.EqualTo(expected.BrokenRailings), "tick " + tick + ": railings");
                swung = swung || pose.Lurch != 0.0;
            }

            Assert.That(swung, Is.True, "asked mid-lurch");
            Assert.That(schedule.PoseAt(ticks[ticks.Count - 1]).Collapsed, Is.Not.Empty, "and once collapsed");
        }
    }
}
