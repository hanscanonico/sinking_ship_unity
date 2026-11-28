using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_sink_schedule.gd: every test of it.
    /// Where the Godot suite asks a MatchConfig for its schedule, the schedule is built here
    /// as a match builds it (TestData.MatchSchedule), the must-sink rule's choice on the
    /// match's seed handed to it as the config hands its own; and MatchConfig.quickened, which
    /// comes with the match, is the scenario loaded again and set on its clock.
    /// </summary>
    public class SinkScheduleTests
    {
        private const long Seed = 1701;
        private const string FastHit = "fast";

        /// <summary>A wide gash forward: she lurches before she is gone.</summary>
        private const string SteepHit = "steep";

        private static SinkSchedule Schedule(SinkScenario scenario, long seedValue = Seed)
        {
            return new SinkSchedule(
                scenario, TestData.Layout("flat_deck").Freeboard, SeedStreams.Derive(seedValue, "sink"));
        }

        /// <summary>The first tick at which a point is wet, asking Surfaces, or -1.</summary>
        private static int FirstWet(SinkSchedule schedule, Vec3 point, int until = 400 * Ticks.Rate)
        {
            Surfaces surfaces = TestData.Surfaces(TestData.Layout("flat_deck"));
            for (int tick = 0; tick < until; tick++)
            {
                if (surfaces.Wet(point, schedule.PoseAt(tick)))
                {
                    return tick;
                }
            }

            return -1;
        }

        private static Vec3[] DeckEnds()
        {
            Rect2 area = TestData.Layout("flat_deck").Platforms[0].Area;
            double midZ = area.GetCenter().Y;
            return new[] { new Vec3(area.End.X, 0.0, midZ), new Vec3(area.Position.X, 0.0, midZ) };
        }

        /// <summary>The steamer's match on the suite's seed in her open sea, as a MatchConfig has its schedule.</summary>
        private static SinkSchedule MatchSchedule(ShipLayout layout)
        {
            return TestData.MatchSchedule(layout, TestData.Scenario("steamer_open_sea"), Seed, TestData.MatchHit(Seed));
        }

        [Test]
        public void PoseIsAPureFunctionOfTick()
        {
            SinkScenario scenario = TestData.FixtureScenario("flat");
            SinkSchedule forward = Schedule(scenario);
            int[] ticks = { 0, 1, 500, 1049, 1050, 2999, 3000, 4800, 9000, 12, 500, 0 };
            List<Transform3D> expected = new List<Transform3D>();
            foreach (int tick in ticks)
            {
                expected.Add(forward.PoseAt(tick).Transform);
            }

            SinkSchedule other = Schedule(scenario);
            for (int index = ticks.Length - 1; index >= 0; index--)
            {
                Assert.That(other.PoseAt(ticks[index]).Transform, Is.EqualTo(expected[index]), "tick " + ticks[index]);
            }

            Assert.That(forward.PoseAt(3000).Transform, Is.EqualTo(other.PoseAt(3000).Transform));
        }

        [Test]
        public void FlatScenarioWetsBowBeforeStern()
        {
            SinkSchedule schedule = Schedule(TestData.FixtureScenario("flat"));
            Vec3[] ends = DeckEnds();
            int bow = FirstWet(schedule, ends[0]);
            int stern = FirstWet(schedule, ends[1]);
            Assert.That(bow, Is.GreaterThan(-1), "the bow goes under");
            Assert.That(stern, Is.GreaterThan(bow), "the stern goes under after the bow");
        }

        [Test]
        public void FlatScenarioMeetsTimeline()
        {
            SinkSchedule schedule = Schedule(TestData.FixtureScenario("flat"));
            Rect2 area = TestData.Layout("flat_deck").Platforms[0].Area;
            Vec3[] ends = DeckEnds();
            Vec3 middle = new Vec3(area.GetCenter().X, 0.0, area.GetCenter().Y);
            Vec3[] corners =
            {
                new Vec3(area.Position.X, 0.0, area.Position.Y),
                new Vec3(area.Position.X, 0.0, area.End.Y),
                new Vec3(area.End.X, 0.0, area.Position.Y),
                new Vec3(area.End.X, 0.0, area.End.Y),
            };
            int allUnder = 0;
            foreach (Vec3 corner in corners)
            {
                allUnder = Math.Max(allUnder, FirstWet(schedule, corner));
            }

            // Each milestone of the timeline lands by its time, and within ten seconds of it.
            string[] labels = { "bow wet", "half the deck under", "all of it under" };
            int[] landed = { FirstWet(schedule, ends[0]), FirstWet(schedule, middle), allUnder };
            double[] times = { 35.0, 100.0, 160.0 };
            for (int index = 0; index < labels.Length; index++)
            {
                int by = Ticks.FromSeconds(times[index]);
                Assert.That(landed[index], Is.InRange(by - Ticks.FromSeconds(10.0), by), labels[index]);
            }
        }

        [Test]
        public void FlatScenarioListsToPortAfterOneMinute()
        {
            SinkSchedule schedule = Schedule(TestData.FixtureScenario("flat"));
            Rect2 area = TestData.Layout("flat_deck").Platforms[0].Area;
            Vec3 port = new Vec3(area.GetCenter().X, 0.0, area.Position.Y);
            Vec3 starboard = new Vec3(area.GetCenter().X, 0.0, area.End.Y);
            int oneMinute = Ticks.FromSeconds(60.0);
            for (int tick = 0; tick < oneMinute + 1; tick += Ticks.Rate)
            {
                Assert.That(schedule.PoseAt(tick).HeelDeg, Is.EqualTo(0.0), "upright at tick " + tick);
            }

            for (int tick = oneMinute + 1; tick < Ticks.FromSeconds(200.0); tick += Ticks.Rate)
            {
                ShipPose pose = schedule.PoseAt(tick);
                Assert.That(pose.HeelDeg, Is.LessThan(0.0), "listing to port at tick " + tick);
                Assert.That(pose.WorldHeight(port), Is.LessThan(pose.WorldHeight(starboard)), "port low, tick " + tick);
            }

            // Trim and heel together pass the grip angle by about 1:45, and not long before.
            double grip = TestData.Rules().GripAngleDeg;
            int steepFrom = -1;
            for (int tick = 0; tick < Ticks.FromSeconds(200.0); tick++)
            {
                if (schedule.PoseAt(tick).SlopeDeg() > grip)
                {
                    steepFrom = tick;
                    break;
                }
            }

            int by = Ticks.FromSeconds(105.0);
            Assert.That(steepFrom, Is.InRange(by - Ticks.FromSeconds(10.0), by), "past the grip angle");
        }

        [Test]
        public void ScenarioSignDecidesWhichEndFloods()
        {
            SinkSchedule bowDown = Schedule(
                TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 60.0, 6.0, 8.0, 0.0 } }));
            SinkSchedule sternDown = Schedule(
                TestData.ScenarioOf(new[] { new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 60.0, 6.0, -8.0, 0.0 } }));
            Vec3[] ends = DeckEnds();
            Assert.That(FirstWet(bowDown, ends[0]), Is.LessThan(FirstWet(bowDown, ends[1])), "bow first");
            Assert.That(FirstWet(sternDown, ends[1]), Is.LessThan(FirstWet(sternDown, ends[0])), "stern first");

            int tick = Ticks.FromSeconds(30.0);
            ShipPose bowPose = bowDown.PoseAt(tick);
            ShipPose sternPose = sternDown.PoseAt(tick);
            Assert.That(bowPose.WorldHeight(ends[0]), Is.LessThan(bowPose.WorldHeight(ends[1])));
            Assert.That(sternPose.WorldHeight(ends[0]), Is.GreaterThan(sternPose.WorldHeight(ends[1])));
            Assert.That(
                bowPose.WorldHeight(ends[0]), Is.EqualTo(sternPose.WorldHeight(ends[1])).Within(0.0001), "mirrored");
        }

        [Test]
        public void ShipIsLevelUntilTheHit()
        {
            // The physics' sinking: at rest, level and dry inside until the iceberg strikes;
            // after it she settles deeper and leans as her water lies (SH27), with water in the
            // cells the gash opens, and the doors the ship shuts shutting.
            ShipLayout layout = TestData.Layout("steamer");
            SinkSchedule schedule = MatchSchedule(layout);
            int hit = schedule.HitTick();
            Assert.That(hit, Is.GreaterThan(0), "struck after the start");
            ShipPose resting = schedule.PoseAt(0);
            List<FloodCell> cells = layout.Structure!.Cells;
            foreach (int tick in new[] { 0, hit / 2, hit })
            {
                ShipPose pose = schedule.PoseAt(tick);
                Assert.That(pose.Transform, Is.EqualTo(resting.Transform), "tick " + tick);
                Assert.That(new[] { pose.Sink, pose.TrimDeg, pose.HeelDeg }, Is.EqualTo(new[] { 0.0, 0.0, 0.0 }));
                for (int cell = 0; cell < cells.Count; cell++)
                {
                    FloodCell box = cells[cell];
                    Vec3 floorPoint = new Vec3((box.Low.X + box.High.X) * 0.5, box.Low.Y, 0.0).Held();
                    Assert.That(pose.WaterHeight(floorPoint), Is.EqualTo(box.Low.Y).Within(1e-6), box.Name + " dry");
                }
            }

            Assert.That(resting.Transform.Origin.Y, Is.EqualTo(layout.Freeboard).Within(0.01), "at her freeboard");
            ShipPose later = schedule.PoseAt(hit + Ticks.FromSeconds(120.0));
            Assert.That(later.Sink, Is.GreaterThan(0.0), "deeper once holed");
            Assert.That(later.Transform.Basis, Is.Not.EqualTo(Basis.Identity), "and leaning as her water lies");
            int wet = 0;
            for (int cell = 0; cell < cells.Count; cell++)
            {
                FloodCell box = cells[cell];
                double lowest = double.PositiveInfinity;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vec3 at = new Vec3(
                        (corner & 1) != 0 ? box.High.X : box.Low.X,
                        box.Low.Y,
                        (corner & 2) != 0 ? box.High.Z : box.Low.Z);
                    lowest = SimMath.Min(lowest, later.WorldHeight(at));
                }

                if (later.Levels[cell] > lowest + 0.01)
                {
                    wet += 1;
                }
            }

            Assert.That(wet, Is.GreaterThan(0), "water in her cells");
            List<string> doors = new List<string>(later.DoorsShut.Keys);
            Assert.That(doors, Is.Not.Empty, "the ship shut her watertight doors");
            foreach (string door in doors)
            {
                Assert.That(later.DoorsShut[door], Is.EqualTo(1.0), door + " shut by 2 min");
                Assert.That(
                    schedule.PoseAt(schedule.PhysicsTick(10.0)).DoorsShut[door], Is.EqualTo(0.5).Within(0.01));
            }
        }

        [Test]
        public void HighestSurfaceMigrates()
        {
            // The steamer's bow-down scenario: the stern rises as the bow goes, so the high
            // ground moves aft from the bridge to the poop deck.
            ShipLayout layout = TestData.Layout("steamer");
            SinkSchedule schedule = new SinkSchedule(
                TestData.FixtureScenario("steamer"), layout.Freeboard, SeedStreams.Derive(Seed, "sink"));
            Surfaces surfaces = TestData.Surfaces(layout);
            double[] times = { 60.0, 160.0 };
            int[] expected = { TestData.PlatformNamed(layout, "bridge"), TestData.PlatformNamed(layout, "poop deck") };
            for (int index = 0; index < times.Length; index++)
            {
                double at = times[index];
                ShipPose pose = schedule.PoseAt(Ticks.FromSeconds(at));
                int highest = surfaces.HighestPlatform(pose);
                Assert.That(highest, Is.EqualTo(expected[index]), "highest at " + TestData.Text(at) + " s");
                Assert.That(surfaces.Flooded(highest, pose), Is.False, "and dry at " + TestData.Text(at) + " s");
            }
        }

        /// <summary>The steamer's open sea struck by an explicit hit forward, on the suite's seed.</summary>
        private static SinkSchedule Struck(double from, double moment)
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            scenario.ExplicitHit = TestData.ExplicitHit(1, from, 19.0, 1.0, 0.1, 1.5);
            scenario.ExplicitHit.Moment = moment;
            return new SinkSchedule(
                scenario, layout.Freeboard, SeedStreams.Derive(Seed, "sink"), layout.Structure, null, null, TestData.Root);
        }

        [Test]
        public void PhaseIsNamedFromWhereSheStands()
        {
            // Struck forward and sinking by the head: holed, then flooding as a cell takes
            // water, then by the head once her trim passes its mark — each from her pose then.
            SinkSchedule schedule = Struck(4.0, 20.0);
            List<string> named = new List<string>();
            int tick = 0;
            while (tick < schedule.EndTick())
            {
                string phase = schedule.PhaseAt(tick);
                if (named.Count == 0 || named[named.Count - 1] != phase)
                {
                    named.Add(phase);
                }

                ShipPose pose = schedule.PoseAt(tick);
                if (phase == "By the head")
                {
                    Assert.That(pose.TrimDeg, Is.GreaterThanOrEqualTo(SinkSchedule.TrimmedDeg), "tick " + tick + ": trimmed");
                }

                // Tick by tick round the hit, every second after.
                tick += tick < schedule.HitTick() + Ticks.Rate ? 1 : Ticks.Rate;
            }

            Assert.That(named[0], Is.EqualTo(""), "nothing before the hit");
            Assert.That(named[1], Is.EqualTo("Holed"), "then holed");
            Assert.That(named[2], Is.EqualTo("Flooding"), "then flooding");
            Assert.That(named, Does.Contain("By the head"), "and by the head: [\"" + string.Join("\", \"", named) + "\"]");
            Assert.That(named, Does.Not.Contain("By the stern"), "never by the stern");
        }

        [Test]
        public void HerLeansAreReadAsHerPoseHasThemWithoutBuildingIt()
        {
            // The phase banner asks her leans every frame (#410): read alone, they are her pose's
            // to the bit, before the hit, through it and every tick after, to past her end.
            SinkSchedule schedule = Struck(4.0, 20.0);
            MethodInfo physical = typeof(SinkSchedule).GetMethod("Physical", BindingFlags.Instance | BindingFlags.NonPublic)!;
            List<string> mismatches = new List<string>();
            int leaning = 0;
            int until = schedule.EndTick() + Ticks.Rate;
            for (int tick = 0; tick < until; tick++)
            {
                ShipPose pose = (ShipPose)physical.Invoke(schedule, new object[] { tick })!;
                double[] leans = schedule.LeansAt(tick);
                if (BitConverter.DoubleToInt64Bits(leans[0]) != BitConverter.DoubleToInt64Bits(pose.TrimDeg)
                    || BitConverter.DoubleToInt64Bits(leans[1]) != BitConverter.DoubleToInt64Bits(pose.HeelDeg))
                {
                    mismatches.Add(
                        "tick " + tick + ": [" + SimText.Num(leans[0]) + ", " + SimText.Num(leans[1]) + "] vs "
                        + SimText.Num(pose.TrimDeg) + ", " + SimText.Num(pose.HeelDeg));
                }

                leaning += SimMath.Abs(pose.TrimDeg) >= SinkSchedule.TrimmedDeg ? 1 : 0;
            }

            Assert.That(
                mismatches.Count,
                Is.EqualTo(0),
                string.Join(", ", mismatches.GetRange(0, Math.Min(5, mismatches.Count))));
            Assert.That(leaning, Is.GreaterThan(Ticks.Rate), "she leans past her mark for more than a second");
        }

        [Test]
        public void APhysicsLurchIsWarnedBeforeItSwings()
        {
            // Struck forward and sinking by the head, she loses her stability and lurches over
            // as her deck goes under, warned a second or more ahead — the horn players hear, the
            // warning bots read (D10) — and the pose names the lurch while it is telegraphed and
            // while it swings.
            SinkSchedule schedule = Struck(6.0, 0.0);
            int warned = -1;
            int lurched = -1;
            double heel = 0.0;
            int end = schedule.EndTick();
            for (int tick = 0; tick < end; tick++)
            {
                foreach (SimEvent simEvent in schedule.EventsAt(tick))
                {
                    if (simEvent.Kind == SimEvent.EventKind.ShipLurching && warned == -1)
                    {
                        warned = tick;
                    }
                    else if (simEvent.Kind == SimEvent.EventKind.ShipLurched && lurched == -1)
                    {
                        lurched = tick;
                        heel = simEvent.HeelDeg;
                    }
                }

                if (lurched != -1)
                {
                    break;
                }
            }

            Assert.That(lurched, Is.GreaterThan(0), "she lurches");
            Assert.That(lurched - warned, Is.GreaterThanOrEqualTo(Ticks.FromSeconds(1.0)), "warned a second ahead or more");
            Assert.That(heel, Is.Not.EqualTo(0.0), "by so many degrees");
            Assert.That(schedule.PoseAt(lurched - 1).LurchWarning, Is.EqualTo(heel), "the pose telegraphs it");
            Assert.That(schedule.PoseAt(lurched).Lurch, Is.EqualTo(heel), "and names it as it swings");
        }

        [Test]
        public void TheClockPlaysTheSameSinkingSooner()
        {
            // A fast match's scenario (MatchConfig.quickened) plays the bake it would have played
            // on its own clock: every moment of it after the hit lands at half the match time —
            // the whole paced clock doubled, its limits too (Q20).
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            scenario.ExplicitHit = TestData.Hit(FastHit);
            SeaPhysics sea = TestData.Sea();
            MustSink.Choice chosen = MustSink.Given(layout.Structure!, scenario, sea);
            SinkScenario quick = TestData.Scenario("steamer_open_sea");
            quick.ExplicitHit = scenario.ExplicitHit;
            quick.Clock = 2.0;
            List<SinkSchedule> schedules = new List<SinkSchedule>();
            foreach (SinkScenario played in new[] { scenario, quick })
            {
                schedules.Add(
                    new SinkSchedule(
                        played,
                        layout.Freeboard,
                        SeedStreams.Derive(Seed, "sink"),
                        layout.Structure,
                        sea,
                        chosen,
                        TestData.Root));
            }

            SinkSchedule normal = schedules[0];
            SinkSchedule fast = schedules[1];
            Assert.That(fast.HitTick(), Is.EqualTo(normal.HitTick()), "the hit stays where it was");
            foreach (double seconds in new[] { 10.0, 60.0, 600.0 })
            {
                Assert.That(
                    (double)(fast.PhysicsTick(seconds) - fast.HitTick()),
                    Is.EqualTo((normal.PhysicsTick(seconds) - normal.HitTick()) / 2.0).Within(1.0),
                    "physics " + seconds.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)
                    + " s lands at half the paced time after the hit");
            }

            Assert.That(
                (double)(fast.EndTick() - fast.HitTick()),
                Is.EqualTo((normal.EndTick() - normal.HitTick()) / 2.0).Within(1.0));
            List<int> normalEvents = EventTicks(normal);
            List<int> fastEvents = EventTicks(fast);
            Assert.That(fastEvents.Count, Is.EqualTo(normalEvents.Count), "the same events");
            for (int index = 0; index < normalEvents.Count; index++)
            {
                Assert.That(
                    (double)(fastEvents[index] - fast.HitTick()),
                    Is.EqualTo((normalEvents[index] - normal.HitTick()) / 2.0).Within(1.0));
            }
        }

        /// <summary>The ticks a schedule's events land on, in order, to its end.</summary>
        private static List<int> EventTicks(SinkSchedule schedule)
        {
            List<int> ticks = new List<int>();
            int until = schedule.EndTick() + 1;
            for (int tick = 0; tick < until; tick++)
            {
                foreach (SimEvent unused in schedule.EventsAt(tick))
                {
                    ticks.Add(tick);
                }
            }

            return ticks;
        }

        /// <summary>
        /// The default scenario struck by a fixture hit, carrying a pacing when given, on the
        /// steamer.
        /// </summary>
        private static SinkSchedule Paced(SinkPacing? pacing = null, string hit = FastHit)
        {
            ShipLayout layout = TestData.Layout("steamer");
            SinkScenario scenario = TestData.Scenario("steamer_open_sea");
            scenario.ExplicitHit = TestData.Hit(hit);
            scenario.Pacing = pacing;
            return new SinkSchedule(
                scenario,
                layout.Freeboard,
                SeedStreams.Derive(Seed, "sink"),
                layout.Structure,
                TestData.Sea(),
                null,
                TestData.Root);
        }

        [Test]
        public void TheSinkingPlaysOnItsPacedClock()
        {
            // Each share of her flooding lands where the pacing's clock plays it, and a tick reads
            // back the physics second it stands at — the shared pacing, or a scenario's own.
            SinkSchedule schedule = Paced();
            double[] sunk = schedule.Timeline()!.Sunk;
            PacedClock clock = SinkPacing.LoadDefault(TestData.Root).ClockOf(sunk);
            foreach (int step in new[] { 0, 11, 31, 39 })
            {
                int expected = schedule.HitTick() + Ticks.FromSeconds(clock.MatchOf(sunk[step]));
                Assert.That(schedule.PhysicsTick(sunk[step]), Is.EqualTo(expected), "share " + (step + 1) + "/40");
                Assert.That(schedule.PhysicsAt(expected), Is.EqualTo(sunk[step]).Within(6.0 / Ticks.Rate));
            }

            Assert.That(schedule.GoneTick(), Is.EqualTo(schedule.PhysicsTick(schedule.Timeline()!.GoneAt)));
            SinkPacing own = SinkPacing.LoadDefault(TestData.Root);
            own.Length = 300.0;
            SinkSchedule shorter = Paced(own);
            Assert.That(shorter.GoneTick(), Is.LessThan(schedule.GoneTick()), "a scenario's own pacing");
            Assert.That(Paced().GoneTick(), Is.EqualTo(schedule.GoneTick()), "the same clock again");
        }

        [Test]
        public void ALurchSwingsOnThePacedClock()
        {
            // A lurch lasts its physics seconds as the clock plays them where it happens.
            SinkSchedule schedule = Paced(null, SteepHit);
            int lurches = 0;
            foreach (SinkTimeline.Event lurch in schedule.Timeline()!.Events)
            {
                if (lurch.Kind == SinkTimeline.EventKind.Lurched)
                {
                    lurches += 1;
                    int tick = schedule.PhysicsTick(lurch.Seconds);
                    int ends = schedule.PhysicsTick(lurch.Seconds + lurch.Lasts);
                    Assert.That(schedule.PoseAt(ends - 1).Lurch, Is.EqualTo(lurch.HeelDeg), "still swinging");
                    Assert.That(schedule.PoseAt(ends).Lurch, Is.Not.EqualTo(lurch.HeelDeg), "over");
                    Assert.That(schedule.PoseAt(tick).Lurch, Is.EqualTo(lurch.HeelDeg));
                }
            }

            Assert.That(lurches, Is.GreaterThan(0), "the steep hit lurches her");
        }

        [Test]
        public void APoseHasTheFlowThroughEachOpeningOnceSheIsHoled()
        {
            // The timeline's flows, read between the states the tick falls between (SinkTimeline.
            // flow), by the names of her openings; none before the hit.
            ShipLayout layout = TestData.Layout("steamer");
            SinkSchedule schedule = MatchSchedule(layout);
            SinkTimeline timeline = schedule.Timeline()!;
            int hit = schedule.HitTick();
            Assert.That(schedule.PoseAt(hit).Flows, Is.Empty, "nothing flows before the hit");
            int tick = hit + Ticks.FromSeconds(120.0);
            ShipPose pose = schedule.PoseAt(tick);
            Assert.That(pose.Passages, Is.EqualTo(timeline.Passages), "her openings, by name");
            Assert.That(pose.Flows.Length, Is.EqualTo(timeline.Passages.Count));
            double seconds = schedule.PhysicsAt(tick);
            int frame = timeline.FrameAt(seconds);
            int next = Math.Min(frame + 1, timeline.Count() - 1);
            int flowing = 0;
            for (int passage = 0; passage < pose.Flows.Length; passage++)
            {
                Assert.That(pose.Flows[passage], Is.EqualTo(timeline.Flow(frame, next, passage)), "as the timeline");
                flowing += pose.Flows[passage] > 0.0 ? 1 : 0;
            }

            Assert.That(flowing, Is.GreaterThan(0), "water passing her openings two minutes on");
        }

        [Test]
        public void APoseTakesEveryKeptStatesFlowsAsEachReadsAlone()
        {
            // A pose takes its flows as one stretch of the timeline's: at every state she keeps,
            // and past the last, each is what SinkTimeline.flow reads of it alone.
            ShipLayout layout = TestData.Layout("steamer");
            SinkSchedule schedule = MatchSchedule(layout);
            SinkTimeline timeline = schedule.Timeline()!;
            int last = timeline.Count() - 1;
            List<int> ticks = new List<int> { schedule.EndTick() + Ticks.Rate };
            for (int frame = 1; frame < timeline.Count(); frame++)
            {
                ticks.Add(schedule.PhysicsTick(timeline.Times[frame]));
            }

            foreach (int tick in ticks)
            {
                ShipPose pose = schedule.PoseAt(tick);
                int frame = timeline.FrameAt(schedule.PhysicsAt(tick));
                int next = Math.Min(frame + 1, last);
                double[] read = new double[timeline.Passages.Count];
                for (int passage = 0; passage < timeline.Passages.Count; passage++)
                {
                    read[passage] = timeline.Flow(frame, next, passage);
                }

                Assert.That(pose.Flows, Is.EqualTo(read), "tick " + tick + ": as flow reads each");
            }

            Assert.That(timeline.FrameAt(schedule.PhysicsAt(ticks[0])), Is.EqualTo(last), "past her last state");
        }
    }
}
