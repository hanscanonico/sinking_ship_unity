using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_water_fronts.gd. A cell's first water runs
    /// out from where it comes in (#642, WaterFronts): a gravity current whose front goes at
    /// dr/dt = Fr^(2/3)·(g·Q/w(r))^(1/3), beyond which its floor holds no water — WetAt false,
    /// WaterHeight its floor — until a front covers it.
    /// Left out: test_inner_waters_mask_agrees_with_wet, which asks FrontMask, of the Godot
    /// game's scenes.
    /// </summary>
    public class WaterFrontsTests
    {
        /// <summary>The hall's door: how wide, and the m³ a second through it.</summary>
        private const double DoorWide = 0.9;
        private const double DoorFlow = 0.5;

        /// <summary>How long the hall is, and how wide.</summary>
        private const double HallLong = 20.0;
        private const double HallWide = 6.0;

        /// <summary>The hold under the hole, a square this wide, and the m³ a second pouring into it.</summary>
        private const double HoldWide = 20.0;
        private const double HoleFlow = 2.0;
        private const double Froude = 1.19;
        private const double Gravity = 9.81;

        /// <summary>How deep the hall's water stands while it spreads, in metres.</summary>
        private const double Film = 0.05;

        private static FloodCell Cell(string cellName, Vec3 low, Vec3 high)
        {
            FloodCell made = new FloodCell();
            made.Name = cellName;
            made.Low = low.Held();
            made.High = high.Held();
            return made;
        }

        private static ShipOpening Opening(
            string openingName, ShipOpening.OpeningKind kind, List<string> joins, Vec3 centre, Vec3 size)
        {
            ShipOpening made = new ShipOpening();
            made.Name = openingName;
            made.Kind = kind;
            made.Joins = joins;
            made.Centre = centre.Held();
            made.Size = size.Held();
            return made;
        }

        /// <summary>
        /// A level hall from x = 0 to HallLong, its door at x = 0 from a lobby aft of it whose
        /// water stands high.
        /// </summary>
        private static ShipStructure Hall()
        {
            ShipStructure made = new ShipStructure();
            double half = HallWide * 0.5;
            made.Cells = new List<FloodCell>
            {
                Cell("lobby", new Vec3(-5.0, 0.0, -half), new Vec3(0.0, 3.0, half)),
                Cell("hall", new Vec3(0.0, 0.0, -half), new Vec3(HallLong, 3.0, half)),
            };
            made.Openings = new List<ShipOpening>
            {
                Opening(
                    "door",
                    ShipOpening.OpeningKind.Door,
                    new List<string> { "lobby", "hall" },
                    new Vec3(0.0, 1.0, 0.0),
                    new Vec3(0.0, 2.0, DoorWide)),
            };
            return made;
        }

        /// <summary>A square hold under a deck, a hatch in the deck's middle pouring into it.</summary>
        private static ShipStructure Hold()
        {
            ShipStructure made = new ShipStructure();
            double half = HoldWide * 0.5;
            made.Cells = new List<FloodCell>
            {
                Cell("hold", new Vec3(-half, 0.0, -half), new Vec3(half, 3.0, half)),
                Cell("deck", new Vec3(-half, 3.0, -half), new Vec3(half, 6.0, half)),
            };
            made.Openings = new List<ShipOpening>
            {
                Opening(
                    "hatch",
                    ShipOpening.OpeningKind.Hatch,
                    new List<string> { "deck", "hold" },
                    new Vec3(0.0, 3.0, 0.0),
                    new Vec3(1.0, 0.0, 1.0)),
            };
            return made;
        }

        /// <summary>
        /// A timeline of some seconds kept a second apart, a flow through its one passage
        /// between its two cells, whose heads stand at the two given.
        /// </summary>
        private static SinkTimeline Timeline(string passage, double flow, int seconds, double first = 3.0, double second = 0.0)
        {
            SinkTimeline made = new SinkTimeline();
            made.Cells = 2;
            made.Passages = new List<string> { passage };
            for (int at = 0; at < seconds + 1; at++)
            {
                made.Times.Add(at);
                made.Heads.Add(first);
                made.Heads.Add(second);
                made.Flows.Add(at > 0 ? flow : 0.0);
            }

            return made;
        }

        private static WaterFronts Fronts(SinkTimeline timeline, ShipStructure structure, byte[]? wet = null)
        {
            return new WaterFronts(
                timeline, structure, new List<ShipOpening>(), new[] { 0, 1 }, wet ?? new byte[] { 0, 0 }, Froude, Gravity);
        }

        /// <summary>
        /// A level pose of a structure some seconds after the hit, its cells' water at world
        /// heights, its fronts as the fronts given have them then.
        /// </summary>
        private static ShipPose Pose(ShipStructure structure, WaterFronts fronts, double seconds, double[] levels)
        {
            ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity);
            pose.Cells = new CellMap(structure);
            pose.Levels = levels;
            pose.Pockets = new[] { 0.0, 0.0 };
            fronts.Pose(pose, seconds);
            return pose;
        }

        /// <summary>
        /// The first second, to a hundredth, a front reaches a distance out: infinity for never
        /// within a time.
        /// </summary>
        private static double Arrival(WaterFronts fronts, int front, double distance, double until)
        {
            double seconds = 0.0;
            while (seconds <= until)
            {
                if (fronts.ReachOf(front, seconds) >= distance)
                {
                    return seconds;
                }

                seconds += 0.01;
            }

            return double.PositiveInfinity;
        }

        /// <summary>
        /// The integral of dr/dt = Fr^(2/3)·(g·Q/w(r))^(1/3), w = max(b, π·r) at most the
        /// widest, from 0 to a distance: the seconds it takes.
        /// </summary>
        private static double Integral(double flow, double least, double widest, double distance)
        {
            double pull = SimMath.Pow(Froude, 2.0 / 3.0) * SimMath.Pow(Gravity, 1.0 / 3.0);
            double reach = 0.0;
            double seconds = 0.0;
            double step = 1e-4;
            while (reach < distance)
            {
                double wide = SimMath.Clamp(SimMath.Pi * reach, least, widest);
                reach += pull * SimMath.Pow(flow / wide, 1.0 / 3.0) * step;
                seconds += step;
            }

            return seconds;
        }

        [Test]
        public void ADoorFloodsTheNearFloorFirst()
        {
            ShipStructure structure = Hall();
            WaterFronts fronts = Fronts(Timeline("door", DoorFlow, 60), structure);
            Assert.That(fronts.OfCell(1), Is.EqualTo(new Vec2i(0, 1)), "the hall has the door's front");
            Assert.That(fronts.OfCell(0).Y, Is.EqualTo(0), "the lobby, upstream, has none");
            Vec3 near = new Vec3(1.0, 0.0, 0.0);
            Vec3 far = new Vec3(15.0, 0.0, 0.0);
            double nearAt = double.PositiveInfinity;
            double farAt = double.PositiveInfinity;
            for (int tick = 0; tick < 60 * Ticks.Rate; tick++)
            {
                double seconds = Ticks.ToSeconds(tick);
                ShipPose pose = Pose(structure, fronts, seconds, new[] { 3.0, Film });
                if (double.IsInfinity(nearAt) && pose.WetAt(near, 0.0, 1))
                {
                    nearAt = seconds;
                }

                if (double.IsInfinity(farAt) && pose.WetAt(far, 0.0, 1))
                {
                    farAt = seconds;
                }

                if (double.IsInfinity(farAt))
                {
                    Assert.That(pose.WaterHeight(far), Is.EqualTo(0.0), "15 m off, before it comes, the floor");
                }
            }

            Assert.That(nearAt, Is.LessThan(farAt), "1 m from the door is wet before 15 m");
            double arrives = Arrival(fronts, 0, 5.0, 60.0);
            double integral = Integral(DoorFlow, DoorWide, HallWide, 5.0);
            Assert.That(arrives, Is.EqualTo(integral).Within(1.0 / Ticks.Rate), "at 5 m when the integral says");
        }

        [Test]
        public void AHoleSpreadsRoundItself()
        {
            ShipStructure structure = Hold();
            WaterFronts fronts = Fronts(Timeline("hatch", HoleFlow, 120, 0.0, 3.0), structure);
            Assert.That(fronts.OfCell(0), Is.EqualTo(new Vec2i(0, 1)), "the hold under the hatch has its front");
            double corner = WaterFronts.Apart(fronts.RectOf(0), HoldWide * 0.5, HoldWide * 0.5);
            double quarter = Arrival(fronts, 0, corner * 0.25, 120.0);
            double whole = Arrival(fronts, 0, corner, 120.0);
            Assert.That(quarter, Is.LessThan(whole), "a quarter of the way out sooner than all of it");
            ShipPose pose = Pose(structure, fronts, quarter + 0.05, new[] { Film, 6.0 });
            foreach (Vec2 way in new[] { new Vec2(1, 0), new Vec2(-1, 0), new Vec2(0, 1), new Vec2(0, -1) })
            {
                Vec3 at = (new Vec3(way.X, 0.0, way.Y) * (0.5 + (corner * 0.2))).Held();
                Assert.That(pose.WetAt(at, 0.0, 0), Is.True, "wet round it every way: " + TestData.Text(way));
            }

            Assert.That(pose.WetAt(new Vec3(9.0, 0.0, 9.0), 0.0, 0), Is.False, "not yet in the far corner");
        }

        [Test]
        public void ACoveredFloorIsWetEverywhere()
        {
            ShipStructure structure = Hall();
            WaterFronts fronts = Fronts(Timeline("door", DoorFlow, 120), structure);
            double done = fronts.SpanOf(1).Y;
            Assert.That(double.IsFinite(done), Is.True, "the door's front covers the hall");
            ShipPose pose = Pose(structure, fronts, done + 0.01, new[] { 3.0, Film });
            Assert.That(pose.Spreading, Is.Empty, "no cell spreading once covered");
            foreach (double x in new[] { 0.5, 5.0, 10.0, 19.9 })
            {
                foreach (double z in new[] { -2.9, 0.0, 2.9 })
                {
                    Assert.That(
                        pose.WetAt(new Vec3(x, 0.0, z).Held(), 0.0, 1),
                        Is.True,
                        "wet at " + TestData.Text(x) + ", " + TestData.Text(z));
                }
            }
        }

        [Test]
        public void WaterThereAtTheHitIsEverywhere()
        {
            ShipStructure structure = Hall();
            WaterFronts fronts = Fronts(Timeline("door", DoorFlow, 60), structure, new byte[] { 0, 1 });
            Assert.That(fronts.OfCell(1).Y, Is.EqualTo(0), "a cell wet at the hit has no front");
            ShipPose pose = Pose(structure, fronts, 0.5, new[] { 3.0, Film });
            Assert.That(pose.WetAt(new Vec3(15.0, 0.0, 0.0), 0.0, 1), Is.True, "wet at once, far from the door");
            Assert.That(pose.WaterHeight(new Vec3(15.0, 0.0, 0.0)), Is.EqualTo(Film).Within(1e-9), "its level");
        }

        [Test]
        public void SameSeedSameFrontsAndARestoredMatchGoesOnTheSame()
        {
            MatchConfig config = TestData.Config(
                2, TestData.Scenario("steamer_open_sea"), 1, TestData.Layout("steamer"));
            SinkSchedule schedule = config.Schedule();
            Assert.That(schedule.WaterFronts(), Is.Not.Null, "her flooding spreads");
            int spreading = -1;
            int tick = schedule.HitTick() + 1;
            while (tick < schedule.EndTick() && spreading == -1)
            {
                if (schedule.PoseAt(tick).Spreading.Length != 0)
                {
                    spreading = tick;
                }

                tick += Ticks.Rate;
            }

            Assert.That(spreading, Is.GreaterThan(0), "some cell spreading at some tick");
            MatchConfig again = TestData.Config(
                2, TestData.Scenario("steamer_open_sea"), 1, TestData.Layout("steamer"));
            ShipPose other = again.Schedule().PoseAt(spreading);
            Assert.That(other.Spreading, Is.EqualTo(schedule.PoseAt(spreading).Spreading), "the same cells spread");
            Assert.That(other.Reaches, Is.EqualTo(schedule.PoseAt(spreading).Reaches), "their fronts as far");
            List<InputFrame?> idle = new List<InputFrame?>();
            for (int seat = 0; seat < config.Seats; seat++)
            {
                idle.Add(new InputFrame(seat, 0, Vec2i.Zero));
            }

            MatchSim played = MatchSim.FromSnapshot(MatchJump.Snapshot(config, spreading), config);
            MatchSim restored = MatchSim.FromSnapshot(played.Snapshot(), again);
            for (int step = 0; step < Ticks.Rate; step++)
            {
                played.Step(idle);
                restored.Step(idle);
            }

            Assert.That(restored.Pose().Reaches, Is.EqualTo(played.Pose().Reaches), "the fronts run on the same");
            Assert.That(Snapshots.Same(restored.Snapshot(), played.Snapshot()), Is.True, "the match goes on");
        }
    }
}
